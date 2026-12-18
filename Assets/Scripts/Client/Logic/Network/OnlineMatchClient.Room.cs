using System;
using MiniChess.Protocol;
using MiniChess.Protocol.Connection;

namespace MiniChess.Client.Network
{
    // 대기방: 로비 접속, 준비, 경기가 끝난 뒤 방 복귀, 경기 배정과 인게임 연결로 옮겨 가기.
    public sealed partial class OnlineMatchClient
    {
        /// <summary>인게임 연결이 닫혔을 때(다시 들어갈 수 없으면) 대기방으로 돌아갈지: 경기에 들어갔고, 방 토큰이 있고, 서버 점검이 아니다.</summary>
        private bool CanReturnToRoom => _entry != null && _roomToken != null && _lastErrorCode != ConnectionErrors.Maintenance;

        /// <summary>
        /// serverUrl(로비 주소)로 접속해 mode 대로 대기방에 들어간다. 이전 연결은 버린다. 닉네임은 이번 접속에서 쓸 이름이다(Nicknames 규칙).
        /// 방에 들어가면 서버가 방 상태를 보내 Room 이 정해진다. 방 입장이면 roomId 의 방에 들어간다(없거나 찬 방이면 서버가 거절하고 닫는다).
        /// 두 사람이 모두 준비(SetReady)하면 서버가 경기를 배정하고(GameAssignedMessage) 로비 연결을 닫으며, 이 클라이언트는 인게임 연결로 옮겨 간다(EnterGame).
        /// </summary>
        public void Connect(string serverUrl, MatchMode mode, string nickname, string roomId = null)
        {
            Reset();
            if (!ServerAddress.TryGetLobbyUri(serverUrl, out Uri uri))
            {
                Notice?.Invoke(ServerAddress.InvalidUrlText(serverUrl));
                return;
            }

            if (!NicknameInput.TryNormalize(nickname, out nickname))
            {
                Notice?.Invoke(NicknameInput.Rule);
                return;
            }

            _lobbyUri = uri;
            _nickname = nickname;
            Notice?.Invoke("서버에 접속하는 중...");
            Open(uri, JoinMessage(mode, roomId, null), mode == MatchMode.CreateRoom ? "방을 만드는 중..." : "방에 들어가는 중...");
        }

        /// <summary>로비 연결의 첫 메시지(대기방 참가). 방 복귀면 방 Id 와 내 방 토큰을 싣는다.</summary>
        private JoinMatchMessage JoinMessage(MatchMode mode, string roomId, string roomToken)
        {
            return new JoinMatchMessage
            {
                ProtocolVersion = ProtocolInfo.Version, ConfigHash = OnlineMatch.ConfigHash(), Mode = mode, RoomId = roomId, RoomToken = roomToken,
                Nickname = _nickname, PlayerKey = PlayerKey,
            };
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
            Open(_lobbyUri, JoinMessage(MatchMode.ReturnToRoom, _roomId, _roomToken), null);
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
