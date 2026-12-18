using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Channels;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.Snapshots;
using MiniChess.Protocol;
using MiniChess.Protocol.Connection;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 온라인 경기의 서버 쪽 창구. 접속, 받은 메시지 처리(메인 스레드 Tick), 보낸 명령의 결과 기다리기(시간 제한), 턴 마감 시각을 맡는다.
    /// 로비 연결로 대기방에 들어가(Room) 준비하고, 두 사람이 모두 준비해 경기가 배정되면 인게임 연결로 옮겨 가 경기를 한다(연결은 늘 하나).
    /// 경기에 들어간 뒤 연결이 끊기면(서버가 닫는다고 알리지 않았고 경기가 끝나지 않았으면) 같은 좌석 토큰으로 다시 들어간다.
    /// 경기가 끝나면(취소, 무효 포함. 서버 점검은 빼고) 방 토큰으로 같은 대기방에 바로 돌아간다(화면이 결과를 보여 주는 동안).
    /// 서버는 상태가 바뀔 때마다 내 팀 시점의 스냅샷을 보내므로, 받을 때마다 경기를 새로 만들어(GameController.Restore) Updated 로 넘긴다.
    /// 상대에게 숨겨진 정보(상대 덫, 포격 조준 칸)는 스냅샷에 없으므로 이 클라이언트도 알 수 없다.
    /// 화면과 연출은 모른다. 안내 문구는 Notice, 상태 변화(접속/대기 여부)는 Changed 로 알린다.
    /// </summary>
    public sealed class OnlineMatchClient : IMatchChannel, IDisposable
    {
        /// <summary>명령 결과를 이 시간(초) 안에 받지 못하면 기다리기를 그만두고 입력을 다시 받는다(늦게 온 결과는 무시된다).</summary>
        private const float CommandResultTimeoutSeconds = 10f;

        /// <summary>
        /// 재접속을 그만두는 시간(초). 서버의 재접속 유예(운영 설정)보다 넉넉히 잡는다.
        /// 서버가 끊김을 늦게 알아챌 수 있고, 그 전에 경기가 끝났으면 서버가 입장을 거절(EntryDenied)해 일찍 끝난다.
        /// </summary>
        private const float ReconnectWindowSeconds = 30f;

        /// <summary>재접속 시도 사이의 간격(초). 시도가 늘면 마지막 값을 계속 쓴다.</summary>
        private static readonly float[] ReconnectDelays = { 0f, 1f, 2f, 4f, 5f };

        /// <summary>
        /// 이 앱 실행의 플레이어 키(PlayerKeys). 앱을 켜 둔 동안 같은 값이라 서버가 같은 PlayerId 를 준다(다른 경기의 상대가 태그로 알아볼 수 있다).
        /// 기기에 저장하지 않으므로 앱을 끄면 사라진다. 남에게 보이지 않게 다룬다(로그에 남기지 않는다).
        /// </summary>
        private static readonly string PlayerKey = PlayerKeys.NewKey();

        /// <summary>닉네임 규칙 안내(입력이 규칙에 맞지 않을 때, 서버가 InvalidNickname 으로 거절했을 때).</summary>
        public static readonly string NicknameRule = $"닉네임은 {Nicknames.MinLength}~{Nicknames.MaxLength}자의 한글, 영문, 숫자만 쓸 수 있습니다";

        private readonly Func<bool> _logEnabled;
        private readonly IClientLog _log;
        private readonly Func<float> _clock;
        private readonly Func<IServerConnection> _createConnection;
        private IServerConnection _connection;
        private int _lastRequestId;

        /// <summary>접속한 로비 주소. 경기가 배정되면 이 주소 기준의 인게임 경로로 옮겨 가고, 끝나면 이 주소로 방에 돌아온다.</summary>
        private Uri _lobbyUri;

        /// <summary>이번 접속의 닉네임(Nicknames.Normalize 한 값). 방에 돌아올 때도 보낸다.</summary>
        private string _nickname;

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

        /// <summary>서버 스냅샷으로 경기를 다시 만들 때 쓰는 경기 설정(서버와 같은 프리셋).</summary>
        private GameConfig _viewConfig;

        /// <summary>서버 결과를 기다리는 내 명령. 없으면 null.</summary>
        private CommandMessage _pendingCommand;

        /// <summary>_pendingCommand 를 보낸 시각(_clock 기준).</summary>
        private float _pendingSince;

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

        /// <summary>재접속을 그만두는 시각과 다음 시도 시각(_clock 기준), 시도 횟수. 재접속 중일 때만 쓴다.</summary>
        private float _reconnectUntil;
        private float _nextReconnectAt;
        private int _reconnectAttempts;

        /// <summary>앱 복귀로 새로 접속하는 동안 남겨 둔 앞 연결. 새 연결이 좌석을 넘겨받으면(경기 상태가 오면) 버린다.</summary>
        private IServerConnection _staleConnection;

        /// <summary>경기의 두 플레이어(경기 시작 때 받음). 경기가 시작되기 전이면 비었다.</summary>
        private List<MatchPlayer> _players = new List<MatchPlayer>();

        /// <summary>마지막으로 받은 경기 상태. 서버는 상태 갱신을 이것과의 차이로 보낸다(경기 시작, 다시 입장 때 전체로 다시 잡는다).</summary>
        private readonly SnapshotReceiver _snapshots = new SnapshotReceiver();

        /// <param name="logEnabled">주고받는 메시지를 로그에 남길지(인스펙터 값을 그때그때 읽는다).</param>
        /// <param name="log">로그를 남길 곳.</param>
        /// <param name="clock">지금 시각(초). 앱이 멈춰도 흐르는 시계여야 한다(Unity 는 Time.realtimeSinceStartup). 명령 결과 시간 제한, 재접속 간격, 턴 마감에 쓴다.</param>
        /// <param name="createConnection">새 서버 연결을 만든다(Unity 는 ServerConnection, 테스트는 가짜 연결).</param>
        public OnlineMatchClient(Func<bool> logEnabled, IClientLog log, Func<float> clock, Func<IServerConnection> createConnection)
        {
            _logEnabled = logEnabled;
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _createConnection = createConnection ?? throw new ArgumentNullException(nameof(createConnection));
        }

        /// <summary>서버 연결이 있는지(접속 시도와 재접속 중 포함).</summary>
        public bool HasConnection => _connection != null || IsReconnecting;

        /// <summary>보낸 명령의 서버 결과를 기다리는 중인지.</summary>
        public bool IsAwaitingResult => _pendingCommand != null;

        /// <summary>경기 중 끊긴 연결을 다시 잇는 중인지. 그동안은 명령을 보내지 않는다.</summary>
        public bool IsReconnecting { get; private set; }

        /// <summary>그 팀의 플레이어(닉네임, PlayerId). 경기가 시작되기 전이면 null.</summary>
        public MatchPlayer PlayerOf(Team team) => _players.Find(player => player.Team == team);

        /// <summary>끊겼을 때 같은 좌석으로 다시 들어갈 수 있는지: 경기에 들어갔고, 경기가 끝나지 않았고, 서버가 닫는다고 알리지 않았다.</summary>
        private bool CanReconnect => _entry != null && !IsMatchOver && !_closedByServer;

        /// <summary>인게임 연결이 닫혔을 때(다시 들어갈 수 없으면) 대기방으로 돌아갈지: 경기에 들어갔고, 방 토큰이 있고, 서버 점검이 아니다.</summary>
        private bool CanReturnToRoom => _entry != null && _roomToken != null && _lastErrorCode != ConnectionErrors.Maintenance;

        /// <summary>경기가 배정되어 인게임 연결로 옮겨 갔다(입장 대기, 경기 중, 재접속 중). 방으로 돌아가면 false.</summary>
        public bool IsInGame => _entry != null;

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
        /// 현재 턴(배치 단계면 배치)의 남은 시간(초). 시간이 다 되면 서버가 턴을 끝낸다(배치 단계면 무작위 배치). 제한이 없으면 null.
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
            Room = null;
            ResetMatch();
        }

        /// <summary>들어간 경기와 그 상태를 버린다(나가기, 새 경기 배정). 대기방 정보는 그대로 둔다.</summary>
        private void ResetMatch()
        {
            _pendingCommand = null;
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
        /// serverUrl(로비 주소)로 접속해 mode 대로 대기방에 들어간다. 이전 연결은 버린다. 닉네임은 이번 접속에서 쓸 이름이다(Nicknames 규칙).
        /// 방에 들어가면 서버가 방 상태를 보내 Room 이 정해진다. 방 입장이면 roomId 의 방에 들어간다(없거나 찬 방이면 서버가 거절하고 닫는다).
        /// 두 사람이 모두 준비(SetReady)하면 서버가 경기를 배정하고(GameAssignedMessage) 로비 연결을 닫으며, 이 클라이언트는 인게임 연결로 옮겨 간다(EnterGame).
        /// </summary>
        public void Connect(string serverUrl, MatchMode mode, string nickname, string roomId = null)
        {
            Reset();
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out Uri uri) || (uri.Scheme != "ws" && uri.Scheme != "wss"))
            {
                Notice?.Invoke($"서버 주소가 잘못되었습니다: {serverUrl}");
                return;
            }

            nickname = Nicknames.Normalize(nickname);
            if (!Nicknames.IsValid(nickname))
            {
                Notice?.Invoke(NicknameRule);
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

        /// <summary>
        /// 앱이 백그라운드에서 돌아왔다. 연결 확인(Ping) 간격보다 오래 멈춰 있었으면 연결이 살아 있는지 믿을 수 없으므로 같은 좌석으로 새로 접속한다.
        /// 앞 연결은 새 연결이 좌석을 넘겨받을 때까지 남겨 둔다(먼저 닫으면 서버가 끊김으로 보고 상대에게 알린다).
        /// </summary>
        public void OnResumed(float pausedSeconds)
        {
            if (pausedSeconds < ProtocolInfo.PingIntervalSeconds || _connection == null || IsReconnecting || !CanReconnect)
                return;

            Log($"resumed after {pausedSeconds:0}s, reconnecting");
            _staleConnection?.Dispose();
            _staleConnection = _connection;
            _connection = null;
            _pendingCommand = null;
            ScheduleReconnect("서버에 다시 접속하는 중...");
        }

        /// <summary>다음 재접속 시도를 잡는다. 재접속 중이 아니었으면 시작하고 notice 를 띄운다.</summary>
        private void ScheduleReconnect(string notice)
        {
            float now = _clock();
            if (!IsReconnecting)
            {
                IsReconnecting = true;
                _reconnectAttempts = 0;
                _reconnectUntil = now + ReconnectWindowSeconds;
                Notice?.Invoke(notice);
            }

            _nextReconnectAt = now + ReconnectDelays[Math.Min(_reconnectAttempts, ReconnectDelays.Length - 1)];
            Changed?.Invoke();
        }

        /// <summary>재접속 중이면 때가 된 시도를 한다(연결이 없을 때 매 프레임). 그만둘 시간이 지났으면 연결이 끊긴 것으로 끝낸다.</summary>
        private void TickReconnect()
        {
            if (!IsReconnecting || _clock() < _nextReconnectAt)
                return;

            if (_clock() > _reconnectUntil)
            {
                Log("giving up reconnecting");
                IsReconnecting = false;
                _turnDeadline = null;
                Closed?.Invoke("서버에 다시 접속하지 못했습니다");
                return;
            }

            _reconnectAttempts++;
            _errorSinceLastState = null;
            Log($"reconnecting (attempt {_reconnectAttempts})");
            Open(_gameUri, _entry, null);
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

        /// <summary>명령을 서버로 보낸다. 보냈으면 true(결과는 나중에 Updated/Rejected 로 온다). 보낼 수 없으면 안내를 띄우고 false.</summary>
        public bool Submit(Team team, CommandMessage command)
        {
            if (IsReconnecting)
            {
                Notice?.Invoke("서버에 다시 접속하는 중입니다");
                return false;
            }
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
            _pendingSince = _clock();
            Log($"=> {MessageTypes.NameOf(command.GetType())} #{command.RequestId} ({team}, turn {command.TurnNumber})");
            _ = _connection.SendAsync(command);
            Changed?.Invoke();
            return true;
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
            while (connection == _connection && connection.TryReceive(out ServerMessage message))
            {
                if (message is PongMessage)
                    continue;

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
                        // 서버는 해석할 수 없거나 받을 수 없는 명령에 결과 대신 오류를 보낸다. 기다리던 명령이 있으면 풀어 준다.
                        _pendingCommand = null;
                        _closedByServer |= ConnectionErrors.ClosesConnection(error.Code);
                        _lastErrorCode = error.Code;
                        _errorSinceLastState = ErrorText(error);
                        Notice?.Invoke(_errorSinceLastState);
                        Changed?.Invoke();
                        break;
                    case null:
                        _log.Error("[OnlineMatchClient] 해석할 수 없는 서버 메시지");
                        break;
                }
            }

            if (connection != _connection)
                return;

            if (_pendingCommand != null && _clock() - _pendingSince > CommandResultTimeoutSeconds)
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

                IsReconnecting = false;
                _turnDeadline = null;
                Closed?.Invoke(notice);
            }
        }

        /// <summary>
        /// 연결이 닫혔을 때 띄울 안내. 끝난 경기의 인게임 연결을 서버가 닫은 것이면 null.
        /// 닫히기 전에 받은 서버 오류(거절, 무효 처리의 이유)가 있으면 그것을 띄운다(안내 칸은 하나라 "끊겼습니다"를 띄우면 이유가 덮인다).
        /// </summary>
        private string CloseNotice(IServerConnection connection)
        {
            if (IsMatchOver && _entry != null)
                return null;
            if (_errorSinceLastState != null)
                return _errorSinceLastState;

            return connection.CloseReason != null ? $"서버 연결 실패: {connection.CloseReason}" : "서버 연결이 끊겼습니다";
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
            _pendingCommand = null;
            _turnDeadline = null;
            IsReconnecting = false;
            _entry = null;
            Notice?.Invoke(message);
            Changed?.Invoke();
        }

        /// <summary>
        /// 경기 시작, 또는 같은 경기에 다시 들어갔다(재접속, 앱 복귀). 다시 들어간 것이면 경기를 새로 열지 않고
        /// 지금 상태로 화면만 맞춘다(Updated, 이벤트 없음). 끊긴 사이의 일은 연출 없이 상태로만 반영된다.
        /// </summary>
        private void OnMatchStarted(MatchStartedMessage started)
        {
            GameController game = Restore(started.Snapshot);
            if (game == null)
                return;

            _snapshots.Reset(started.Snapshot);
            bool resumed = LocalTeam.HasValue;
            _staleConnection?.Dispose();
            _staleConnection = null;
            IsReconnecting = false;
            SetTurnDeadline(started.TurnTimeLeftMs);
            _errorSinceLastState = null;
            LocalTeam = started.YourTeam;
            _players = started.Players ?? new List<MatchPlayer>();
            IsMatchOver = game.State.IsGameOver;
            if (resumed)
            {
                Notice?.Invoke("경기에 다시 접속했습니다");
                Updated?.Invoke(game, Array.Empty<GameEvent>());
            }
            else
            {
                MatchStarted?.Invoke(game, started.YourTeam);
            }

            Changed?.Invoke();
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

        /// <summary>
        /// 서버의 상태 변화: 받은 차이를 마지막 상태에 적용한 스냅샷(재동기화의 답이면 전체)으로 경기를 새로 만들어 이벤트와 함께 넘긴다.
        /// 적용한 상태가 서버의 해시와 다르면 전체 상태를 한 번 다시 요청하고, 그것이 올 때까지의 상태 변화는 버린다(그동안의 일은 연출 없이 상태로만 반영된다).
        /// </summary>
        private void OnStateUpdate(StateUpdateMessage update)
        {
            GameSnapshot snapshot = _snapshots.Receive(update, out bool resync);
            if (snapshot == null)
            {
                if (resync)
                {
                    _log.Warning("[OnlineMatchClient] 받은 상태가 서버와 어긋나 전체 상태를 다시 요청합니다");
                    _ = _connection?.SendAsync(new ResyncMessage());
                }

                return;
            }

            GameController game = Restore(snapshot);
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
                    return LocalTeam.HasValue && IsInGame ? "서버 점검으로 경기가 무효 처리되었습니다" : "서버 점검 중입니다. 잠시 후 다시 접속하세요";
                case ConnectionErrors.InvalidNickname: return NicknameRule;
                case ConnectionErrors.RoomNotFound:
                    // 방으로 돌아갈 때 거절되면 돌아오는 시간이 지나 자리가 비워졌거나 방이 사라진 것이다.
                    return _returningToRoom ? "대기방이 사라졌습니다. 다시 접속하세요" : "방을 찾을 수 없습니다. 방 Id 를 확인하세요";
                case ConnectionErrors.RoomFull: return "방이 가득 찼거나 경기 중입니다";
                case ConnectionErrors.EntryDenied:
                    // 재접속 때 거절되면 끊긴 사이 경기가 끝나 세션이 없어진 것이다.
                    return IsReconnecting ? "연결이 끊긴 사이 경기가 끝났습니다" : "경기에 입장하지 못했습니다. 다시 접속하세요";
                case ConnectionErrors.MatchCancelled: return "상대가 입장하지 않아 경기가 취소되었습니다";
                case ConnectionErrors.MatchAborted: return "서버 오류로 경기가 무효 처리되었습니다";
                case ConnectionErrors.InvalidMessage: return "서버가 요청을 처리하지 못했습니다";
                default: return $"알 수 없는 오류입니다 ({error.Code})";
            }
        }

        private void SetTurnDeadline(int? turnTimeLeftMs)
        {
            _turnDeadline = turnTimeLeftMs.HasValue ? _clock() + turnTimeLeftMs.Value / 1000f : (float?)null;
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
                _log.Error($"[OnlineMatchClient] 서버 상태를 복원할 수 없음: {e}");
                DropConnection("서버 상태를 화면에 옮기지 못했습니다. 다시 접속하세요");
                return null;
            }
        }

        private void Log(string text)
        {
            if (_logEnabled == null || _logEnabled())
                _log.Info($"[Net] {text}");
        }

        /// <summary>로그용 한 줄 요약.</summary>
        private static string Describe(ServerMessage message)
        {
            switch (message)
            {
                case null: return "(해석할 수 없는 메시지)";
                case RoomStateMessage room: // 방 토큰은 남기지 않는다
                    return $"RoomState: {room.RoomId}, you #{room.YourIndex}, "
                        + string.Join(" / ", (room.Members ?? new List<RoomMember>()).Select(m => $"{m.Nickname}{(m.Ready ? " ready" : "")}{(m.InRoom ? "" : " away")}"));
                case GameAssignedMessage assigned: return $"GameAssigned: session {assigned.SessionId}"; // 좌석 토큰은 남기지 않는다
                case MatchStartedMessage started: return $"MatchStarted: {started.YourTeam}";
                case CommandResultMessage result: return $"CommandResult #{result.RequestId}: {(result.Success ? "ok" : result.Reason)}";
                case StateUpdateMessage update:
                    return $"StateUpdate ({(update.Snapshot != null ? $"full, turn {update.Snapshot.TurnNumber}" : "changes")}): "
                        + string.Join(", ", (update.Events ?? new List<EventEnvelope>()).Select(e => e.Type));
                case OpponentConnectionMessage opponent:
                    return $"OpponentConnection: {(opponent.Connected ? "back" : $"away, {opponent.ReconnectTimeLeftMs}ms left")}";
                case ErrorMessage error: return $"Error {error.Code}";
                default: return MessageTypes.NameOf(message.GetType());
            }
        }
    }
}
