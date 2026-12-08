using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Channels;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.Snapshots;
using MiniChess.Protocol;
using MiniChess.Protocol.Connection;
using UnityEngine;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 온라인 경기의 서버 쪽 창구. 접속, 받은 메시지 처리(메인 스레드 Tick), 보낸 명령의 결과 기다리기(시간 제한), 턴 마감 시각을 맡는다.
    /// 로비 연결로 짝을 기다리다 경기가 배정되면 인게임 연결로 옮겨 가 경기를 한다(연결은 늘 하나).
    /// 서버는 상태가 바뀔 때마다 내 팀 시점의 스냅샷을 보내므로, 받을 때마다 경기를 새로 만들어(GameController.Restore) Updated 로 넘긴다.
    /// 상대에게 숨겨진 정보(상대 덫, 포격 조준 칸)는 스냅샷에 없으므로 이 클라이언트도 알 수 없다.
    /// 화면과 연출은 모른다. 안내 문구는 Notice, 상태 변화(접속/대기 여부)는 Changed 로 알린다.
    /// </summary>
    public sealed class OnlineMatchClient : IMatchChannel, IDisposable
    {
        /// <summary>명령 결과를 이 시간(초) 안에 받지 못하면 기다리기를 그만두고 입력을 다시 받는다(늦게 온 결과는 무시된다).</summary>
        private const float CommandResultTimeoutSeconds = 10f;

        private readonly Func<bool> _logEnabled;
        private ServerConnection _connection;
        private int _lastRequestId;

        /// <summary>접속한 로비 주소. 경기가 배정되면 이 주소 기준의 인게임 경로로 옮겨 간다.</summary>
        private Uri _lobbyUri;

        /// <summary>서버 스냅샷으로 경기를 다시 만들 때 쓰는 경기 설정(서버와 같은 프리셋).</summary>
        private GameConfig _viewConfig;

        /// <summary>서버 결과를 기다리는 내 명령. 없으면 null.</summary>
        private CommandMessage _pendingCommand;

        /// <summary>_pendingCommand 를 보낸 시각(Time.realtimeSinceStartup).</summary>
        private float _pendingSince;

        /// <summary>서버가 알려 준 턴 마감 시각(Time.realtimeSinceStartup 기준). 없으면 null.</summary>
        private float? _turnDeadline;

        /// <summary>
        /// 마지막 상태(경기 시작, 상태 변화) 뒤에 받은 서버 오류. 없으면 null.
        /// 서버는 거절(버전/설정 불일치)이나 무효 처리의 이유를 오류로 보낸 뒤 연결을 닫으므로, 연결이 닫히면 이것을 닫힌 이유로 띄운다.
        /// </summary>
        private string _errorSinceLastState;

        /// <param name="logEnabled">주고받는 메시지를 콘솔에 남길지(인스펙터 값을 그때그때 읽는다).</param>
        public OnlineMatchClient(Func<bool> logEnabled)
        {
            _logEnabled = logEnabled;
        }

        /// <summary>서버 연결이 있는지(접속 시도 중 포함).</summary>
        public bool HasConnection => _connection != null;

        /// <summary>보낸 명령의 서버 결과를 기다리는 중인지.</summary>
        public bool IsAwaitingResult => _pendingCommand != null;

        /// <summary>이 클라이언트의 팀. 아직 경기가 정해지지 않았으면 null.</summary>
        public Team? LocalTeam { get; private set; }

        /// <summary>
        /// 서버에서 받은 경기 상태가 끝났는지. 화면은 마지막 행동 연출의 타격 시점까지 이전 상태를 보여 주므로,
        /// 경기 종료 직후 서버가 연결을 닫을 때 화면 상태(Updated 로 넘긴 경기)보다 먼저 끝난 것으로 바뀐다.
        /// </summary>
        public bool IsMatchOver { get; private set; }

        /// <summary>방을 만들고(MatchMode.CreateRoom) 친구를 기다리는 중이면 서버가 발급한 방 코드. 그 밖에는 null.</summary>
        public string RoomCode { get; private set; }

        /// <summary>
        /// 현재 턴(배치 단계면 배치)의 남은 시간(초). 시간이 다 되면 서버가 턴을 끝낸다(배치 단계면 무작위 배치). 제한이 없으면 null.
        /// </summary>
        public float? TurnTimeLeft => _turnDeadline.HasValue ? Mathf.Max(0f, _turnDeadline.Value - Time.realtimeSinceStartup) : (float?)null;

        /// <summary>접속/결과 대기 여부가 바뀌었다(화면 갱신용).</summary>
        public event Action Changed;

        /// <summary>화면에 띄울 안내(접속 중, 상대 대기, 연결 실패, 서버 오류 등).</summary>
        public event Action<string> Notice;

        /// <summary>경기가 시작되었다(내 팀 시점 경기, 내 팀).</summary>
        public event Action<GameController, Team> MatchStarted;

        /// <summary>연결이 끊겼다. 화면에 띄울 안내를 넘기며, 경기가 끝나 서버가 닫은 것이면 null(안내 없음).</summary>
        public event Action<string> Closed;

        /// <inheritdoc />
        public event Action<GameController, IReadOnlyList<GameEvent>> Updated;

        /// <inheritdoc />
        public event Action<CommandMessage, string> Rejected;

        /// <summary>
        /// 입력한 서버 주소를 접속 주소로 바꾼다. "IP:포트"(예: 192.168.100.23:5055) 또는 "IP"(포트는 baseUrl 의 것).
        /// 경로(/ws)와 스킴은 baseUrl 을 따른다. "ws://" / "wss://" 로 시작하는 전체 주소(예: 터널 주소)는 그대로 쓴다. 형식이 잘못되었으면 false.
        /// </summary>
        public static bool TryResolveServerUrl(string baseUrl, string address, out string url)
        {
            url = null;
            try
            {
                if (address.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) || address.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
                {
                    url = new Uri(address).ToString();
                    return true;
                }

                var builder = new UriBuilder(baseUrl);
                string[] parts = address.Split(':');
                if (parts.Length > 2 || parts[0].Length == 0)
                    return false;

                builder.Host = parts[0];
                if (parts.Length == 2)
                {
                    if (!int.TryParse(parts[1], out int port) || port <= 0 || port > 65535)
                        return false;
                    builder.Port = port;
                }

                url = builder.Uri.ToString();
                return true;
            }
            catch (UriFormatException)
            {
                return false;
            }
        }

        /// <summary>연결과 기다리던 명령, 턴 마감, 내 팀, 경기 종료 여부, 방 코드를 버린다(새 접속 전, 대기 취소). 서버는 연결이 끊긴 것으로 보고 대기와 방을 정리한다.</summary>
        public void Reset()
        {
            _connection?.Dispose();
            _connection = null;
            _pendingCommand = null;
            _lastRequestId = 0;
            _turnDeadline = null;
            _errorSinceLastState = null;
            LocalTeam = null;
            IsMatchOver = false;
            RoomCode = null;
        }

        /// <summary>
        /// serverUrl(로비 주소)로 접속해 mode 대로 상대를 기다린다. 이전 연결은 버린다.
        /// 방 만들기면 서버가 방 코드를 보내 RoomCode 가 정해지고, 방 참가면 roomCode 의 방에 들어간다(없는 코드면 서버가 거절하고 닫는다).
        /// 짝지어지면 서버가 경기를 배정하고(GameAssignedMessage) 로비 연결을 닫으며, 이 클라이언트는 인게임 연결로 옮겨 간다(EnterGame).
        /// </summary>
        public void Connect(string serverUrl, MatchMode mode, string roomCode = null)
        {
            Reset();
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out Uri uri) || (uri.Scheme != "ws" && uri.Scheme != "wss"))
            {
                Notice?.Invoke($"서버 주소가 잘못되었습니다: {serverUrl}");
                return;
            }

            _lobbyUri = uri;
            Notice?.Invoke("서버에 접속하는 중...");
            Open(uri, new JoinMatchMessage
            {
                ProtocolVersion = ProtocolInfo.Version, ConfigHash = OnlineMatch.ConfigHash(), Mode = mode, RoomCode = roomCode,
            }, mode == MatchMode.CreateRoom ? "방을 만드는 중..." : "상대를 기다리는 중...");
        }

        /// <summary>
        /// 경기가 배정되었다. 로비 연결을 버리고(서버가 닫는다) 로비 주소의 인게임 경로(ProtocolInfo.GamePath)로 새로 접속해
        /// 받은 세션 Id 와 좌석 토큰으로 들어간다. 두 사람이 다 들어오면 서버가 MatchStartedMessage 를 보낸다.
        /// </summary>
        private void EnterGame(GameAssignedMessage assigned)
        {
            _connection?.Dispose();
            RoomCode = null;
            _errorSinceLastState = null;
            Notice?.Invoke("경기에 입장하는 중...");
            Open(new Uri(_lobbyUri, ProtocolInfo.GamePath), new EnterGameMessage
            {
                ProtocolVersion = ProtocolInfo.Version, ConfigHash = OnlineMatch.ConfigHash(),
                SessionId = assigned.SessionId, SessionToken = assigned.SessionToken,
            }, null);
        }

        /// <summary>
        /// uri 로 새로 접속해 첫 메시지를 보내고, 보냈으면 sentNotice 를 띄운다. 이 연결이 지금 연결이 된다(이전 연결은 부른 쪽이 버린다).
        /// 접속에 실패하면 연결이 닫힌 것으로 보여 Tick 이 안내와 함께 정리한다.
        /// </summary>
        private async void Open(Uri uri, ClientMessage first, string sentNotice)
        {
            var connection = new ServerConnection();
            _connection = connection;
            Changed?.Invoke();
            Log($"connecting to {uri}");

            try
            {
                await connection.ConnectAsync(uri);
                if (connection != _connection || connection.IsClosed)
                    return;

                await connection.SendAsync(first);
                if (sentNotice != null)
                    Notice?.Invoke(sentNotice);
            }
            catch (Exception e)
            {
                // async void 라 여기서 잡지 않으면 예외가 Unity 로 그대로 빠져나간다.
                Debug.LogException(e);
                if (connection == _connection)
                    DropConnection("서버에 접속하지 못했습니다");
            }
        }

        /// <summary>명령을 서버로 보낸다. 보냈으면 true(결과는 나중에 Updated/Rejected 로 온다). 보낼 수 없으면 안내를 띄우고 false.</summary>
        public bool Submit(Team team, CommandMessage command)
        {
            if (_connection == null || _connection.IsClosed)
            {
                Notice?.Invoke("서버에 연결되어 있지 않습니다");
                return false;
            }
            if (_pendingCommand != null)
            {
                Notice?.Invoke("이전 요청을 처리하는 중입니다");
                return false;
            }

            command.RequestId = ++_lastRequestId;
            _pendingCommand = command;
            _pendingSince = Time.realtimeSinceStartup;
            Log($"=> {MessageTypes.NameOf(command.GetType())} #{command.RequestId} ({team}, turn {command.TurnNumber})");
            _ = _connection.SendAsync(command);
            Changed?.Invoke();
            return true;
        }

        /// <summary>받은 서버 메시지를 메인 스레드에서 처리한다(매 프레임). 연결이 없으면 아무것도 안 한다.</summary>
        public void Tick()
        {
            ServerConnection connection = _connection;
            if (connection == null)
                return;

            connection.Tick();
            while (connection == _connection && connection.TryReceive(out ServerMessage message))
            {
                if (message is PongMessage)
                    continue;

                Log($"<= {Describe(message)}");
                switch (message)
                {
                    case RoomCreatedMessage created:
                        RoomCode = created.RoomCode;
                        Notice?.Invoke($"방 코드 {created.RoomCode} 를 친구에게 알려 주세요");
                        Changed?.Invoke();
                        break;
                    case GameAssignedMessage assigned:
                        // 지금 연결이 바뀌므로 로비 연결에 남은 메시지(없어야 한다)는 더 읽지 않는다.
                        EnterGame(assigned);
                        break;
                    case MatchStartedMessage started:
                        OnMatchStarted(started);
                        break;
                    case CommandResultMessage result:
                        OnCommandResult(result);
                        break;
                    case StateUpdateMessage update:
                        OnStateUpdate(update);
                        break;
                    case ErrorMessage error:
                        // 서버는 해석할 수 없거나 받을 수 없는 명령에 결과 대신 오류를 보낸다. 기다리던 명령이 있으면 풀어 준다.
                        _pendingCommand = null;
                        _errorSinceLastState = ErrorText(error);
                        Notice?.Invoke(_errorSinceLastState);
                        Changed?.Invoke();
                        break;
                    case null:
                        Debug.LogError("[OnlineMatchClient] 해석할 수 없는 서버 메시지");
                        break;
                }
            }

            if (connection != _connection)
                return;

            if (_pendingCommand != null && Time.realtimeSinceStartup - _pendingSince > CommandResultTimeoutSeconds)
            {
                Log($"no result for #{_pendingCommand.RequestId} in {CommandResultTimeoutSeconds}s");
                _pendingCommand = null;
                Notice?.Invoke("서버 응답이 없습니다");
                Changed?.Invoke();
            }

            if (connection.IsClosed)
            {
                Log($"connection closed: {connection.CloseReason ?? "normal"}");
                string notice = CloseNotice(connection);
                connection.Dispose();
                _connection = null;
                _pendingCommand = null;
                _turnDeadline = null;
                Closed?.Invoke(notice);
            }
        }

        /// <summary>
        /// 연결이 닫혔을 때 띄울 안내. 경기가 끝나 서버가 닫은 것이면 null.
        /// 닫히기 전에 받은 서버 오류(거절, 무효 처리의 이유)가 있으면 그것을 띄운다(안내 칸은 하나라 "끊겼습니다"를 띄우면 이유가 덮인다).
        /// </summary>
        private string CloseNotice(ServerConnection connection)
        {
            if (IsMatchOver)
                return null;
            if (_errorSinceLastState != null)
                return _errorSinceLastState;

            return connection.CloseReason != null ? $"서버 연결 실패: {connection.CloseReason}" : "서버 연결이 끊겼습니다";
        }

        public void Dispose()
        {
            _connection?.Dispose();
        }

        /// <summary>연결을 끊고 안내를 띄운다(복원 실패 등 계속할 수 없는 상태).</summary>
        private void DropConnection(string message)
        {
            Log($"dropping connection: {message}");
            _connection?.Dispose();
            _connection = null;
            _pendingCommand = null;
            _turnDeadline = null;
            Notice?.Invoke(message);
            Changed?.Invoke();
        }

        private void OnMatchStarted(MatchStartedMessage started)
        {
            GameController game = Restore(started.Snapshot);
            if (game == null)
                return;

            SetTurnDeadline(started.TurnTimeLeftMs);
            _errorSinceLastState = null;
            RoomCode = null;
            LocalTeam = started.YourTeam;
            IsMatchOver = game.State.IsGameOver;
            MatchStarted?.Invoke(game, started.YourTeam);
        }

        private void OnCommandResult(CommandResultMessage result)
        {
            if (_pendingCommand == null || result.RequestId != _pendingCommand.RequestId)
                return;

            CommandMessage command = _pendingCommand;
            _pendingCommand = null;
            if (!result.Success)
                Rejected?.Invoke(command, result.Reason);
            Changed?.Invoke();
        }

        /// <summary>서버의 상태 변화: 받은 스냅샷으로 경기를 새로 만들어 이벤트와 함께 넘긴다.</summary>
        private void OnStateUpdate(StateUpdateMessage update)
        {
            GameController game = Restore(update.Snapshot);
            if (game == null)
                return;

            List<GameEvent> events = (update.Events ?? new List<EventEnvelope>())
                .Select(ProtocolJson.ReadEvent)
                .Where(gameEvent => gameEvent != null)
                .ToList();

            SetTurnDeadline(update.TurnTimeLeftMs);
            _errorSinceLastState = null;
            IsMatchOver = game.State.IsGameOver;
            Updated?.Invoke(game, events);

            // 무효 처리(Aborted)의 이유(서버 오류, 서버 점검)는 서버가 이어서 오류 코드로 보낸다(ErrorText).
            foreach (GameEndedEvent ended in events.OfType<GameEndedEvent>())
            {
                if (ended.Reason == GameEndReason.Disconnect && ended.Winner == LocalTeam)
                    Notice?.Invoke("상대의 연결이 끊겼습니다");
                else if (ended.Reason == GameEndReason.Disconnect && ended.Winner == null)
                    Notice?.Invoke("전투 시작 전에 상대의 연결이 끊겨 승패 없이 끝났습니다");
            }
        }

        /// <summary>연결 오류를 화면에 띄울 문구로 바꾼다(코드 기준).</summary>
        private string ErrorText(ErrorMessage error)
        {
            switch (error.Code)
            {
                case ConnectionErrors.UpdateRequired: return "게임 버전이 서버와 다릅니다. 최신 버전으로 업데이트하세요";
                case ConnectionErrors.ServerFull: return "서버가 가득 찼습니다. 잠시 후 다시 시도하세요";
                case ConnectionErrors.TooManyConnections: return "같은 곳에서 접속한 연결이 너무 많습니다. 잠시 후 다시 시도하세요";
                case ConnectionErrors.Maintenance:
                    return LocalTeam.HasValue ? "서버 점검으로 경기가 무효 처리되었습니다" : "서버 점검 중입니다. 잠시 후 다시 접속하세요";
                case ConnectionErrors.RoomNotFound: return "방을 찾을 수 없습니다. 방 코드를 확인하세요";
                case ConnectionErrors.EntryDenied: return "경기에 입장하지 못했습니다. 다시 접속하세요";
                case ConnectionErrors.MatchCancelled: return "상대가 입장하지 않아 경기가 취소되었습니다";
                case ConnectionErrors.MatchAborted: return "서버 오류로 경기가 무효 처리되었습니다";
                case ConnectionErrors.InvalidMessage: return "서버가 요청을 처리하지 못했습니다";
                default: return $"알 수 없는 오류입니다 ({error.Code})";
            }
        }

        private void SetTurnDeadline(int? turnTimeLeftMs)
        {
            _turnDeadline = turnTimeLeftMs.HasValue ? Time.realtimeSinceStartup + turnTimeLeftMs.Value / 1000f : (float?)null;
        }

        /// <summary>
        /// 서버 스냅샷으로 경기를 만든다(표시/조회 전용). 만들 수 없으면 화면이 서버와 어긋난 채 멈추므로,
        /// 연결을 끊고 안내를 띄운 뒤 null 을 돌려준다.
        /// </summary>
        private GameController Restore(GameSnapshot snapshot)
        {
            try
            {
                _viewConfig = _viewConfig ?? OnlineMatch.CreateConfig();
                return OnlineMatch.Restore(_viewConfig, snapshot);
            }
            catch (Exception e)
            {
                Debug.LogError($"[OnlineMatchClient] 서버 상태를 복원할 수 없음: {e}");
                DropConnection("서버 상태를 화면에 옮기지 못했습니다. 다시 접속하세요");
                return null;
            }
        }

        private void Log(string text)
        {
            if (_logEnabled == null || _logEnabled())
                Debug.Log($"[Net] {text}");
        }

        /// <summary>로그용 한 줄 요약.</summary>
        private static string Describe(ServerMessage message)
        {
            switch (message)
            {
                case null: return "(해석할 수 없는 메시지)";
                case RoomCreatedMessage created: return $"RoomCreated: {created.RoomCode}";
                case GameAssignedMessage assigned: return $"GameAssigned: session {assigned.SessionId}"; // 좌석 토큰은 남기지 않는다
                case MatchStartedMessage started: return $"MatchStarted: {started.YourTeam}";
                case CommandResultMessage result: return $"CommandResult #{result.RequestId}: {(result.Success ? "ok" : result.Reason)}";
                case StateUpdateMessage update:
                    return $"StateUpdate (turn {update.Snapshot?.TurnNumber}): "
                        + string.Join(", ", (update.Events ?? new List<EventEnvelope>()).Select(e => e.Type));
                case ErrorMessage error: return $"Error {error.Code}";
                default: return MessageTypes.NameOf(message.GetType());
            }
        }
    }
}
