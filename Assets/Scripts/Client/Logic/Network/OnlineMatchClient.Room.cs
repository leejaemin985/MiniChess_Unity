using System;
using MiniChess.Protocol;
using MiniChess.Protocol.Connection;

namespace MiniChess.Client.Network
{
    // 대기방: 로비 접속, 준비, 경기가 끝난 뒤 방 복귀, 접속 토큰이 거절됐을 때 다시 로그인, 경기 배정과 인게임 연결로 옮겨 가기.
    public sealed partial class OnlineMatchClient
    {
        /// <summary>마지막으로 보낸 대기방 참가 메시지. 접속 토큰이 거절되면 새 토큰으로 바꿔 다시 보낸다. 참가한 적이 없으면 null.</summary>
        private JoinMatchMessage _join;

        /// <summary>참가가 거절되어 다시 로그인하는 중인지(그동안은 연결이 있는 것으로 본다).</summary>
        private bool _relogging;

        /// <summary>이번 참가에서 이미 다시 로그인했는지. 대기방에 들어가면(방 상태를 받으면) 풀린다. 다시 로그인해도 거절되면 그만둔다.</summary>
        private bool _reloggedIn;

        /// <summary>
        /// 인게임 연결이 닫혔을 때(다시 들어갈 수 없으면) 대기방으로 돌아갈지: 경기에 들어갔고, 방 토큰이 있고, 서버 점검이 아니고,
        /// 다른 곳의 로그인에 경기를 넘겨준 것(LoggedInElsewhere)이 아니다.
        /// </summary>
        private bool CanReturnToRoom => _entry != null && _roomToken != null
            && _lastErrorCode != ConnectionErrors.Maintenance && _lastErrorCode != ConnectionErrors.LoggedInElsewhere;

        /// <summary>
        /// serverUrl(로비 주소)로 접속해 mode 대로 대기방에 들어간다. 이전 연결은 버린다. 참가 메시지에 계정의 접속 토큰을 싣는다(로그인은 먼저 해 둔다).
        /// 방에 들어가면 서버가 방 상태를 보내 Room 이 정해진다. 방 입장이면 roomId 의 방에 들어간다(없거나 찬 방이면 서버가 거절하고 닫는다).
        /// 두 사람이 모두 준비(SetReady)하면 서버가 경기를 배정하고(GameAssignedMessage) 로비 연결을 닫으며, 이 클라이언트는 인게임 연결로 옮겨 간다(EnterGame).
        /// 경기 다시 들어가기(MatchMode.Rejoin)면 방 상태에 이어 바로 경기 배정이 온다. 진행 중인 경기가 없으면 서버가 거절하고 닫는다(RoomNotFound).
        /// </summary>
        public void Connect(string serverUrl, MatchMode mode, string roomId = null)
        {
            Reset();
            if (!ServerAddress.TryGetLobbyUri(serverUrl, out Uri uri))
            {
                Notice?.Invoke(ServerAddress.InvalidUrlText(serverUrl));
                return;
            }

            _lobbyUri = uri;
            _reloggedIn = false;
            Notice?.Invoke("서버에 접속하는 중...");
            _join = JoinMessage(mode, roomId, null);
            Open(uri, _join, mode == MatchMode.CreateRoom ? "방을 만드는 중..." : mode == MatchMode.Rejoin ? "진행 중인 경기에 다시 들어가는 중..." : "방에 들어가는 중...");
        }

        /// <summary>로비 연결의 첫 메시지(대기방 참가). 지금 접속 토큰을 싣고, 방 복귀면 방 Id 와 내 방 토큰을 싣는다.</summary>
        private JoinMatchMessage JoinMessage(MatchMode mode, string roomId, string roomToken)
        {
            return new JoinMatchMessage
            {
                ProtocolVersion = ProtocolInfo.Version, ConfigHash = OnlineMatch.ConfigHash(), Mode = mode, RoomId = roomId, RoomToken = roomToken,
                AccessToken = Account.AccessToken,
            };
        }

        /// <summary>
        /// 대기방 참가가 접속 토큰 문제(LoginRequired)로 거절됐다. 이번 참가에서 처음이면 게스트 키로 다시 로그인해 같은 참가를 새 토큰으로 한 번 더 한다
        /// (방 복귀면 서버의 복귀 시간 안에 끝나야 한다). 다시 할 수 없으면 false(부른 쪽이 닫혔다고 알린다).
        /// </summary>
        private bool TryRelogin()
        {
            if (_join == null || _reloggedIn)
                return false;

            JoinMatchMessage join = _join;
            _reloggedIn = true;
            _relogging = true;
            Log("join refused for the access token, logging in again");
            Notice?.Invoke("다시 로그인하는 중...");
            Account.Relogin(error =>
            {
                // 그사이 새로 접속했거나 나갔으면 이 참가는 버린다.
                if (_join != join)
                    return;

                _relogging = false;
                if (error != null)
                {
                    Closed?.Invoke(error);
                    Changed?.Invoke();
                    return;
                }

                join.AccessToken = Account.AccessToken;
                _lastErrorCode = null;
                _errorSinceLastState = null;
                _closedByServer = false;
                Open(_lobbyUri, join, null);
            });
            Changed?.Invoke();
            return true;
        }

        /// <summary>대기방에서 준비하거나 준비를 푼다. 방에 있지 않으면 무시한다. 바뀐 상태는 서버의 방 상태로 온다.</summary>
        public void SetReady(bool ready)
        {
            if (Room == null || _connection == null || _connection.IsClosed)
                return;

            Log($"=> Ready {ready}");
            _ = _connection.SendAsync(new ReadyMessage { Ready = ready });
        }

        /// <summary>
        /// 경기가 끝나 인게임 연결이 닫혔다. 로비 주소로 새로 접속해 방 토큰으로 같은 대기방에 돌아간다(서버가 정한 시간 안에).
        /// 경기의 상태(내 팀, 종료 여부)는 결과 화면이 쓰므로 다음 경기가 배정될 때까지 둔다.
        /// </summary>
        private void ReturnToRoom()
        {
            Log($"returning to room {_roomId}");
            _entry = null;
            _gameUri = null;
            IsReconnecting = false;
            _turnDeadline = null;
            _errorSinceLastState = null;
            _lastErrorCode = null;
            _closedByServer = false;
            _returningToRoom = true;
            _reloggedIn = false;
            _join = JoinMessage(MatchMode.ReturnToRoom, _roomId, _roomToken);
            Open(_lobbyUri, _join, null);
        }

        /// <summary>
        /// 방 상태를 받았다(들어감, 사람이 들어오고 나감, 준비, 복귀). 방 Id 와 내 방 토큰을 남겨 두고, 상대가 들어오거나 나가면 알린다.
        /// </summary>
        private void OnRoomState(RoomStateMessage state)
        {
            RoomStateMessage previous = Room;
            Room = state;
            _roomId = state.RoomId;
            _roomToken = state.RoomToken;
            _returningToRoom = false;
            _reloggedIn = false;
            _errorSinceLastState = null;

            int before = previous?.Members?.Count ?? 0;
            int now = state.Members?.Count ?? 0;
            if (previous != null && now > before)
                Notice?.Invoke($"{state.Members[now - 1].Nickname} 님이 방에 들어왔습니다");
            else if (previous != null && now < before)
                Notice?.Invoke("상대가 방을 나갔습니다");

            Changed?.Invoke();
        }

        /// <summary>
        /// 경기가 배정되었다. 로비 연결을 버리고(서버가 닫는다) 로비 주소의 인게임 경로(ProtocolInfo.GamePath)로 새로 접속해
        /// 받은 세션 Id 와 좌석 토큰으로 들어간다. 두 사람이 다 들어오면 서버가 MatchStartedMessage 를 보낸다.
        /// 끊기면 다시 들어갈 수 있게 주소와 입장 메시지를 남겨 둔다. 앞 경기의 상태는 버린다(방 정보는 끝나고 돌아올 때 쓴다).
        /// </summary>
        private void EnterGame(GameAssignedMessage assigned)
        {
            _connection?.Dispose();
            Room = null;
            ResetMatch();
            _gameUri = new Uri(_lobbyUri, ProtocolInfo.GamePath);
            _entry = new EnterGameMessage
            {
                ProtocolVersion = ProtocolInfo.Version, ConfigHash = OnlineMatch.ConfigHash(),
                SessionId = assigned.SessionId, SessionToken = assigned.SessionToken,
            };
            Notice?.Invoke("경기에 입장하는 중...");
            Open(_gameUri, _entry, null);
        }
    }
}
