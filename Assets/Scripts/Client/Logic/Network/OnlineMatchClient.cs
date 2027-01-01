using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Channels;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Protocol;
using MiniChess.Protocol.Connection;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 온라인 경기의 서버 쪽 창구. 접속, 받은 메시지 처리(메인 스레드 Tick), 보낸 명령의 결과 기다리기(시간 제한), 턴 마감 시각을 맡는다.
    /// 로비 연결로 대기방에 들어가(Room) 준비하고, 두 사람이 모두 준비해 경기가 배정되면 인게임 연결로 옮겨 가 경기를 한다(연결은 늘 하나).
    /// 대기방 참가에는 계정의 접속 토큰(Account)을 싣는다. 서버가 토큰을 거절하면(LoginRequired) 다시 로그인해 같은 참가를 한 번 더 한다.
    /// 같은 계정이 다른 곳에서 로그인했으면(LoggedInElsewhere: 참가 거절, 대기방이나 경기에서 내보내짐) 토큰을 버리고 다시 로그인하지 않은 채 닫혔다고 알린다
    /// (경기는 새 로그인이 이어받으므로 재접속하지도 방으로 돌아가지도 않는다).
    /// 경기 다시 들어가기(MatchMode.Rejoin)로 참가하면 서버가 진행 중인 경기의 방 상태와 경기 배정을 이어서 보내므로, 보통 경기처럼 인게임 연결로 옮겨 간다.
    /// 경기에 들어간 뒤 연결이 끊기면(서버가 닫는다고 알리지 않았고 경기가 끝나지 않았으면) 같은 좌석 토큰으로 다시 들어간다.
    /// 경기가 끝나면(취소, 무효 포함. 서버 점검은 빼고) 방 토큰으로 같은 대기방에 바로 돌아간다(화면이 결과를 보여 주는 동안).
    /// 서버는 상태가 바뀔 때마다 내 팀 시점의 스냅샷을 보내므로, 받을 때마다 경기를 새로 만들어(GameController.Restore) Updated 로 넘긴다.
    /// 상대에게 숨겨진 정보(상대 덫, 포격 조준 칸)는 스냅샷에 없으므로 이 클라이언트도 알 수 없다.
    /// 화면과 연출은 모른다. 안내 문구는 Notice, 상태 변화(접속/대기 여부)는 Changed 로 알린다.
    /// 부분 파일: 대기방(접속, 준비, 방 복귀, 경기 배정)은 OnlineMatchClient.Room, 재접속은 OnlineMatchClient.Reconnect,
    /// 경기(명령 보내기와 결과, 경기 시작, 상태 갱신)는 OnlineMatchClient.Match, 안내 문구와 로그 요약은 OnlineMatchClient.Text.
    /// </summary>
    public sealed partial class OnlineMatchClient : IMatchChannel, IDisposable
    {
        private readonly Func<bool> _logEnabled;
        private readonly IClientLog _log;
        private readonly Func<float> _clock;
        private readonly Func<IServerConnection> _createConnection;
        private readonly BalanceClient _balances;
        private IServerConnection _connection;
        private int _lastRequestId;

        /// <summary>접속한 로비 주소. 경기가 배정되면 이 주소 기준의 인게임 경로로 옮겨 가고, 끝나면 이 주소로 방에 돌아온다.</summary>
        private Uri _lobbyUri;

        /// <summary>
        /// 들어간 대기방의 Id 와 내 자리 토큰(마지막 방 상태에서 받음). 경기 동안에도 남겨 두고, 경기가 끝나면 이것으로 방에 돌아간다.
        /// 토큰은 남에게 보이지 않게 다룬다(로그에 남기지 않는다). 방에 들어간 적이 없으면 null.
        /// </summary>
        private string _roomId;
        private string _roomToken;

        /// <summary>경기가 끝나 방으로 돌아가는 중이다(방 상태를 받기 전까지). 이때의 RoomNotFound 는 자리가 사라졌다는 뜻이다.</summary>
        private bool _returningToRoom;

        /// <summary>마지막으로 받은 연결 오류 코드. 서버 점검(Maintenance)이면 경기가 끝나도 방으로 돌아가지 않는다.</summary>
        private string _lastErrorCode;

        /// <summary>지금 경기에 켜진 캐릭터와 스펠, 수치(경기 시작 때 서버가 알려 준다). null 이면 빌드에 든 전부.</summary>
        private ContentRelease _matchContent;

        /// <summary>서버 스냅샷으로 경기를 다시 만들 때 쓰는 경기 설정(서버와 같은 프리셋에서 _matchContent 만). 경기가 시작될 때마다 새로 만든다.</summary>
        private GameConfig _viewConfig;

        /// <summary>이 경기의 수치를 받는 동안 미뤄 둔 경기 시작(없으면 null)과 받은 시각, 다시 받을 시각(받는 중이면 null). 그동안 뒤에 온 메시지는 읽지 않는다.</summary>
        private MatchStartedMessage _waitingStart;
        private float _waitingSince;
        private float? _balanceRetryAt;

        /// <summary>서버 결과를 기다리는 내 명령. 없으면 null.</summary>
        private CommandMessage _pendingCommand;

        /// <summary>_pendingCommand 를 보낸 시각(_clock 기준).</summary>
        private float _pendingSince;

        /// <summary>앞 명령의 결과를 기다리는 동안 누른 기권. 결과가 오거나 기다리기를 그만두면 바로 보낸다. 없으면 null.</summary>
        private SurrenderMessage _queuedSurrender;

        /// <summary>서버가 알려 준 턴 마감 시각(_clock 기준). 없으면 null.</summary>
        private float? _turnDeadline;

        /// <summary>
        /// 마지막 상태(경기 시작, 상태 변화) 뒤에 받은 서버 오류. 없으면 null.
        /// 서버는 거절(버전/설정 불일치)이나 무효 처리의 이유를 오류로 보낸 뒤 연결을 닫으므로, 연결이 닫히면 이것을 닫힌 이유로 띄운다.
        /// </summary>
        private string _errorSinceLastState;

        /// <summary>들어간 경기의 인게임 주소와 입장 메시지(세션 Id, 좌석 토큰). 끊기면 이것으로 다시 들어간다. 경기에 들어가기 전이면 null.</summary>
        private Uri _gameUri;
        private EnterGameMessage _entry;

        /// <summary>서버가 연결을 닫는 오류(ConnectionErrors.ClosesConnection)를 받았다. 이때는 다시 접속하지 않는다.</summary>
        private bool _closedByServer;

        /// <summary>경기의 두 플레이어(경기 시작 때 받음). 경기가 시작되기 전이면 비었다.</summary>
        private List<MatchPlayer> _players = new List<MatchPlayer>();

        /// <summary>마지막으로 받은 경기 상태. 서버는 상태 갱신을 이것과의 차이로 보낸다(경기 시작, 다시 입장 때 전체로 다시 잡는다).</summary>
        private readonly SnapshotReceiver _snapshots = new SnapshotReceiver();

        /// <param name="logEnabled">주고받는 메시지를 로그에 남길지(인스펙터 값을 그때그때 읽는다).</param>
        /// <param name="log">로그를 남길 곳.</param>
        /// <param name="clock">지금 시각(초). 앱이 멈춰도 흐르는 시계여야 한다(Unity 는 Time.realtimeSinceStartup). 명령 결과 시간 제한, 재접속 간격, 턴 마감에 쓴다.</param>
        /// <param name="createConnection">새 서버 연결을 만든다(Unity 는 ServerConnection, 테스트는 가짜 연결).</param>
        /// <param name="account">대기방 참가에 쓸 접속 토큰을 주는 계정 로그인.</param>
        /// <param name="balances">경기의 수치를 찾거나 받는 곳.</param>
        public OnlineMatchClient(Func<bool> logEnabled, IClientLog log, Func<float> clock, Func<IServerConnection> createConnection, AccountClient account, BalanceClient balances)
        {
            _logEnabled = logEnabled;
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _createConnection = createConnection ?? throw new ArgumentNullException(nameof(createConnection));
            Account = account ?? throw new ArgumentNullException(nameof(account));
            _balances = balances ?? throw new ArgumentNullException(nameof(balances));
        }

        /// <summary>계정 로그인. 대기방에 들어가기 전에 로그인해 두고(MatchSession.ConnectLobby), 참가 메시지에 그 접속 토큰을 싣는다.</summary>
        public AccountClient Account { get; }

        /// <summary>서버 연결이 있는지(접속 시도, 재접속 중, 참가가 거절되어 다시 로그인하는 중 포함).</summary>
        public bool HasConnection => _connection != null || IsReconnecting || _relogging;

        /// <summary>보낸 명령의 서버 결과를 기다리는 중인지.</summary>
        public bool IsAwaitingResult => _pendingCommand != null;

        /// <summary>경기 중 끊긴 연결을 다시 잇는 중인지. 그동안은 명령을 보내지 않는다.</summary>
        public bool IsReconnecting { get; private set; }

        /// <summary>그 팀의 플레이어(닉네임, PlayerId). 경기가 시작되기 전이면 null.</summary>
        public MatchPlayer PlayerOf(Team team) => _players.Find(player => player.Team == team);

        /// <summary>경기가 배정되어 인게임 연결로 옮겨 갔다(입장 대기, 경기 중, 재접속 중). 방으로 돌아가면 false.</summary>
        public bool IsInGame => _entry != null;

        /// <summary>지금 경기의 수치. 경기가 시작되기 전이거나 서버가 정하지 않았으면 프리셋.</summary>
        public GameBalance MatchBalance => _matchContent?.Balance ?? GameBalance.Preset;

        /// <summary>이 클라이언트의 팀. 아직 경기가 정해지지 않았으면 null.</summary>
        public Team? LocalTeam { get; private set; }

        /// <summary>
        /// 서버에서 받은 경기 상태가 끝났는지. 화면은 마지막 행동 연출의 타격 시점까지 이전 상태를 보여 주므로,
        /// 경기 종료 직후 서버가 연결을 닫을 때 화면 상태(Updated 로 넘긴 경기)보다 먼저 끝난 것으로 바뀐다.
        /// </summary>
        public bool IsMatchOver { get; private set; }

        /// <summary>
        /// 들어가 있는 대기방의 마지막 상태(방 Id, 자리, 준비, 내 자리). 방 연결이 아니면(접속 중, 경기 중, 방으로 돌아가는 중) null.
        /// 방 토큰(RoomToken)은 남에게 보이지 않게 다룬다.
        /// </summary>
        public RoomStateMessage Room { get; private set; }

        /// <summary>
        /// 현재 턴(전투 전이면 편성이나 배치 단계)의 남은 시간(초). 시간이 다 되면 서버가 턴을 끝낸다(전투 전이면 무작위 편성이나 배치). 제한이 없으면 null.
        /// </summary>
        public float? TurnTimeLeft => _turnDeadline.HasValue ? Math.Max(0f, _turnDeadline.Value - _clock()) : (float?)null;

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
        /// 연결과 들어간 대기방, 들어간 경기(재접속 정보)와 그 경기의 상태(기다리던 명령, 턴 마감, 내 팀, 경기 종료 여부)를 버린다
        /// (새 접속 전, 방에서 나가기). 서버는 연결이 끊긴 것으로 보고 그 자리를 비운다.
        /// </summary>
        public void Reset()
        {
            _connection?.Dispose();
            _connection = null;
            _staleConnection?.Dispose();
            _staleConnection = null;
            _roomId = null;
            _roomToken = null;
            _returningToRoom = false;
            _join = null;
            _relogging = false;
            Room = null;
            ResetMatch();
        }

        /// <summary>들어간 경기와 그 상태를 버린다(나가기, 새 경기 배정). 대기방 정보는 그대로 둔다.</summary>
        private void ResetMatch()
        {
            ClearPending();
            _lastRequestId = 0;
            _turnDeadline = null;
            _errorSinceLastState = null;
            _lastErrorCode = null;
            _gameUri = null;
            _entry = null;
            _closedByServer = false;
            _players = new List<MatchPlayer>();
            _snapshots.Reset(null);
            IsReconnecting = false;
            LocalTeam = null;
            IsMatchOver = false;
        }

        /// <summary>
        /// uri 로 새로 접속해 첫 메시지를 보내고, 보냈으면 sentNotice 를 띄운다. 이 연결이 지금 연결이 된다(이전 연결은 부른 쪽이 버린다).
        /// 접속에 실패하면 연결이 닫힌 것으로 보여 Tick 이 안내와 함께 정리한다.
        /// </summary>
        private async void Open(Uri uri, ClientMessage first, string sentNotice)
        {
            IServerConnection connection = _createConnection();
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
                _log.Exception(e);
                if (connection == _connection)
                    DropConnection("서버에 접속하지 못했습니다");
            }
        }

        /// <summary>받은 서버 메시지를 메인 스레드에서 처리한다(매 프레임). 연결이 없으면 재접속 중일 때 다음 시도만 본다.</summary>
        public void Tick()
        {
            IServerConnection connection = _connection;
            if (connection == null)
            {
                TickReconnect();
                return;
            }

            connection.Tick();
            RetryBalance();
            while (connection == _connection && _waitingStart == null && connection.TryReceive(out ServerMessage message))
                Receive(message);

            if (connection != _connection)
                return;

            CheckResultTimeout();
            if (connection.IsClosed)
                OnClosed(connection);
        }

        /// <summary>받은 서버 메시지 하나를 처리한다. 핑 응답은 건너뛴다.</summary>
        private void Receive(ServerMessage message)
        {
            if (message is PongMessage)
                return;

            Log($"<= {Describe(message)}");
            switch (message)
            {
                case RoomStateMessage state:
                    OnRoomState(state);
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
                case OpponentConnectionMessage opponent:
                    Notice?.Invoke(opponent.Connected
                        ? "상대가 다시 접속했습니다"
                        : $"상대의 연결이 끊겼습니다. {(int)Math.Ceiling((opponent.ReconnectTimeLeftMs ?? 0) / 1000.0)}초 동안 기다립니다");
                    break;
                case ErrorMessage error:
                    OnError(error);
                    break;
                case null:
                    _log.Error("[OnlineMatchClient] 해석할 수 없는 서버 메시지");
                    break;
            }
        }

        /// <summary>서버는 해석할 수 없거나 받을 수 없는 명령에 결과 대신 오류를 보낸다. 기다리던 명령이 있으면 풀어 주고 이유를 알린다.</summary>
        private void OnError(ErrorMessage error)
        {
            ClearPending();
            _closedByServer |= ConnectionErrors.ClosesConnection(error.Code);
            _lastErrorCode = error.Code;
            _errorSinceLastState = ErrorText(error);
            // 접속 토큰 거절은 연결이 닫힐 때 다시 로그인해 처리하므로, 다시 할 수 없을 때만 닫힌 이유로 알린다.
            if (error.Code != ConnectionErrors.LoginRequired)
                Notice?.Invoke(_errorSinceLastState);
            Changed?.Invoke();
        }

        /// <summary>보낸 명령의 결과가 시간 안에 오지 않으면 기다리기를 그만두고 입력을 다시 받는다(늦게 온 결과는 무시된다).</summary>
        private void CheckResultTimeout()
        {
            if (_pendingCommand == null || _clock() - _pendingSince <= NetworkSettings.CommandResultTimeoutSeconds)
                return;

            Log($"no result for #{_pendingCommand.RequestId} in {NetworkSettings.CommandResultTimeoutSeconds}s");
            _pendingCommand = null;
            Notice?.Invoke("서버 응답이 없습니다");
            SendQueuedSurrender();
            Changed?.Invoke();
        }

        /// <summary>기다리던 명령과 그 뒤에 보내려던 기권, 미뤄 둔 경기 시작을 버린다(연결이 끊기거나 경기가 바뀜. 다시 들어가면 경기 시작이 다시 온다).</summary>
        private void ClearPending()
        {
            _waitingStart = null;
            _pendingCommand = null;
            _queuedSurrender = null;
        }

        /// <summary>연결이 닫혔다: 경기 중이면 같은 좌석으로 다시 들어가고, 경기가 끝났으면 대기방으로 돌아가고, 아니면 닫혔다고 알린다.</summary>
        private void OnClosed(IServerConnection connection)
        {
            Log($"connection closed: {connection.CloseReason ?? "normal"}");
            string notice = CloseNotice(connection);
            connection.Dispose();
            _connection = null;
            ClearPending();

            // 경기 중 끊겼으면 같은 좌석으로 다시 들어간다. 턴 시간은 서버에서 계속 흐르므로 마감 시각은 그대로 둔다.
            if (CanReconnect)
            {
                ScheduleReconnect("연결이 끊겨 다시 접속하는 중...");
                return;
            }

            // 경기가 끝났으면(취소, 무효, 재접속 중 끝남 포함) 대기방으로 돌아간다. 닫힌 이유는 이미 받은 상태와 오류로 알렸다.
            if (CanReturnToRoom)
            {
                ReturnToRoom();
                return;
            }

            // 대기방 참가(방 복귀 포함)가 접속 토큰 문제로 거절됐으면 다시 로그인해 한 번 더 참가한다.
            if (_lastErrorCode == ConnectionErrors.LoginRequired && TryRelogin())
                return;

            // 같은 계정이 다른 곳에서 로그인했다(참가 거절, 또는 대기방이나 경기에서 내보내짐). 다시 로그인하면 그쪽을 밀어내므로 토큰만 버린다.
            if (_lastErrorCode == ConnectionErrors.LoggedInElsewhere)
                Account.DiscardToken();

            IsReconnecting = false;
            _turnDeadline = null;
            Closed?.Invoke(notice);
        }

        public void Dispose()
        {
            _connection?.Dispose();
            _staleConnection?.Dispose();
        }

        /// <summary>연결을 끊고 안내를 띄운다(복원 실패 등 계속할 수 없는 상태). 재접속도 그만둔다.</summary>
        private void DropConnection(string message)
        {
            Log($"dropping connection: {message}");
            _connection?.Dispose();
            _connection = null;
            ClearPending();
            _turnDeadline = null;
            IsReconnecting = false;
            _entry = null;
            Notice?.Invoke(message);
            Changed?.Invoke();
        }

        private void Log(string text)
        {
            if (_logEnabled == null || _logEnabled())
                _log.Info($"[Net] {text}");
        }
    }
}
