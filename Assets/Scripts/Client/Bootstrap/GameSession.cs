using System;
using System.Collections.Generic;
using MiniChess.Bot;
using MiniChess.Client.Channels;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Network;
using MiniChess.Client.Players;
using MiniChess.Client.UI;
using MiniChess.Client.Visuals;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;
using MiniChess.Protocol;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 한 경기의 진입점(Unity 쪽). 경기 화면(BattleScreen)과 조작(선택, 배치, HUD, 봇)을 만들어 잇고, 경기 진행(MatchSession)의 결과를 경기 화면의 연출에 넘긴다.
    /// 클라이언트는 Game.State 를 읽어 그리기만 하고, 변경은 이 클래스의 Try* 를 거쳐 명령 메시지(Protocol)로만 한다.
    /// 표시용 조회는 Game 의 Get* 를 직접 쓴다. 뷰 참조가 비어 있으면 자식 오브젝트로 직접 만든다.
    /// 게임 내용 자원(카탈로그, 전투 프리팹)은 GameContent 가 불러온다. 로비 자원은 UI 가 Content 로 읽고, 전투 자원은 경기 화면을 열 때 BattleScreen 에 넘긴다.
    /// 경기 방식별 진행(로컬: LocalMatchHost, 온라인: OnlineMatchClient), 명령 만들기, 보이는 경기와 경기 번호, 조작 팀, 대기방 상태는
    /// Unity 를 모르는 MatchSession 이 맡는다. 판과 유닛과 이펙트의 뷰, 맵, 연출, 카메라는 BattleScreen 이 맡는다.
    /// 여기서는 인스펙터 설정, 경기 화면을 열고 결과를 반영하는 때, 조작, 앱 생명주기를 잇는다.
    /// 상대에게 숨겨진 정보(상대 덫, 포격 조준 칸)는 시점 경기에 없으므로 이 클라이언트도 알 수 없다.
    /// 결과(시점 경기 + 이벤트)는 BattleScreen 의 BattlePresenter 가 연출하고, 타격 시점에 화면을 새 시점 경기로 바꾼다(ApplyView).
    /// 부분 파일: 로컬 경기 설정 접근자는 GameSession.LocalSettings, 온라인 접속과 대기방은 GameSession.Online,
    /// 경기 화면을 여는 때와 결과 반영(연출 → ApplyView)은 GameSession.MatchView, 맵과 전투 자원을 받고 기다리는 것은 GameSession.Content.
    /// </summary>
    public partial class GameSession : MonoBehaviour, ISelectionHost, IPlacementHost
    {
        [Header("Players")]
        [SerializeField] private PlayerControl player1Control = PlayerControl.Human;
        [SerializeField] private PlayerControl player2Control = PlayerControl.Bot;
        [Tooltip("봇 행동 사이 간격(초). 행동을 눈으로 따라갈 수 있게 한다.")]
        [SerializeField, Min(0f)] private float botActionDelay = 0.5f;
        [Tooltip("봇 무작위 시드. 0 이면 매 경기 다르게.")]
        [SerializeField] private int botSeed;
        [Tooltip("봇 난이도(수를 읽는 깊이). 쉬움 = 깊이 0(가끔 실수), 보통 = 이번 턴 행동 순서까지, 어려움 = 상대 응수까지, Custom = 아래 설정.")]
        [SerializeField] private BotDifficulty player1BotDifficulty = BotDifficulty.Normal;
        [SerializeField] private BotDifficulty player2BotDifficulty = BotDifficulty.Normal;
        [Tooltip("난이도가 Custom 일 때의 탐색 설정. 깊이별 연산량은 BotSearchConfig 주석 참고.")]
        [SerializeField] private BotSearchConfig player1BotSearch = new BotSearchConfig();
        [SerializeField] private BotSearchConfig player2BotSearch = new BotSearchConfig();

        [Header("Online (켜면 서버에 접속해 상대와 대전. 봇/Quick Start 는 쓰지 않는다)")]
        [Tooltip("시작 화면의 접속 패널에서 고른 방식으로 바뀐다(연결 = 켬, 로컬 플레이 = 끔).")]
        [SerializeField] private bool online;
        [Tooltip("서버와 주고받는 메시지를 콘솔에 남긴다.")]
        [SerializeField] private bool logNetwork = true;
        [Tooltip("로비의 뒤로 가기로 돌아갈 로그인 씬 이름(빌드 씬 목록에 있어야 한다).")]
        [SerializeField] private string loginScene = "Login";

        [Header("Test Mode (로컬 경기 전용, 사람이 조작하는 팀에만 적용. 온라인에서는 무시)")]
        [Tooltip("이동/기본 공격/스킬이 AP 를 쓰지 않는다.")]
        [SerializeField] private bool testFreeAp;
        [Tooltip("기본 공격과 스킬의 턴당 1회 제한, 행동 종료(행동이 끝나는 스킬)를 무시한다.")]
        [SerializeField] private bool testUnlimitedActions;
        [Tooltip("장판 스킬의 시전자당 동시 설치 수 한도를 무시한다.")]
        [SerializeField] private bool testUnlimitedZones;

        [Header("Quick Start (켜면 배치 단계를 건너뛰고 아래 라인업을 자동 배치)")]
        [SerializeField] private bool quickStart;

        [Header("Quick Start Lineup (비우면 프리셋 기본 구성)")]
        [Tooltip("코어 캐릭터 Id. 목록은 코어 PieceModules 에서 읽고, 검증(없는 Id, 빈 수치)도 코어 QuickBattleFactory 가 한다.")]
        [SerializeField, CoreId(CoreIdKind.Character)] private List<string> player1Lineup = new List<string>();
        [SerializeField, CoreId(CoreIdKind.Character)] private List<string> player2Lineup = new List<string>();

        [Header("Options (비우면 Resources/GameOptions 를 불러오고, 그것도 없으면 코드 기본값)")]
        [SerializeField] private GameOptions gameOptions;

        [Header("Map (판/섬/석조물/하늘/조명을 담은 맵 씬. 비우면 MapLoader 의 기본 맵)")]
        [SerializeField] private string mapScene;

        [Header("View")]
        [SerializeField] private BattleScreen screen;
        [SerializeField] private SelectionController selection;
        [SerializeField] private PlacementController placement;
        [SerializeField] private PlacementPreviewView placementPreview;
        [SerializeField] private HudView hud;
        [SerializeField] private BotDriver botDriver;

        /// <summary>경기 진행(진행 창구, 명령, 보이는 경기, 조작 팀, 대기방 상태). Awake 에서 만든다.</summary>
        private MatchSession _match;

        /// <summary>게임 내용 자원(로비, 전투). Awake 에서 로비 자원을 불러오고, 전투 자원은 경기가 정해지면 받는다.</summary>
        private GameContent _content;

        /// <summary>방 목록 조회(HTTP). 로비 연결과 따로 돈다.</summary>
        private readonly RoomListClient _roomList = new RoomListClient();

        /// <summary>계정 API 의 HTTP 요청(AccountClient 가 쓴다). 끝날 때 보내는 중인 요청을 그만둔다.</summary>
        private readonly UnityHttpTransport _http = new UnityHttpTransport();

        /// <summary>게시된 콘텐츠(켜진 캐릭터와 스펠, 써야 할 자원). Awake 에서 만들고, 방 목록을 받을 때 같은 서버에서 다시 받는다.</summary>
        private ContentClient _release;

        /// <summary>앱이 백그라운드로 간 시각(UTC). 돌아왔을 때 멈춰 있던 시간을 잰다(Unity 시간은 멈춘 동안 흐르지 않을 수 있다).</summary>
        private DateTime _pausedAt;

        /// <summary>로컬 경기의 실제 경기(판정 전용, 서버 역할). 온라인이면 null. MatchSession.Authority 참고.</summary>
        public GameController Authority => _match?.Authority;

        /// <summary>이 화면의 시점 경기(표시와 조회 전용). 경기 화면이 없으면 null. MatchSession.Game 참고.</summary>
        public GameController Game => _match?.Game;

        /// <summary>읽기 전용 경기 상태(Game.State).</summary>
        public GameState State => Game?.State;

        /// <summary>판 좌표(BattleScreen.Coordinates). 경기 화면을 열기 전에는 null.</summary>
        public BoardCoordinates Coordinates => screen != null ? screen.Coordinates : null;
        /// <summary>전투 단계의 선택(선택 유닛, 후보, 스킬 지정). Start 전에는 null.</summary>
        public BattleSelection Selection => selection.Model;
        /// <summary>배치 단계의 편성과 확정 전 배치. Start 전에는 null.</summary>
        public PlacementDraft Placement => placement.Model;
        /// <summary>게임 내용 자원. 캐릭터 선택과 HUD 는 Lobby 를 읽고, 경기 화면(BattleScreen)은 BeginGame 에서 Battle 을 넘겨받는다. Awake 전에는 null.</summary>
        public GameContent Content => _content;

        /// <summary>서버에 접속해 대전하는 중인지.</summary>
        public bool IsOnline => online;

        /// <summary>시작 화면에서 경기 방식(온라인/로컬)을 골랐는지. 고르기 전에는 경기를 만들지 않는다.</summary>
        public bool IsModeChosen { get; private set; }

        // 아래 경기 진행과 대기방 상태는 MatchSession 의 같은 이름 멤버에 설명이 있다.

        public bool HasConnection => _match != null && _match.HasConnection;

        public Team? LocalTeam => _match?.LocalTeam;

        /// <summary>이 화면이 조작하는 팀이 하나뿐이면 그 팀(온라인: 내 팀, 로컬: 봇을 상대하는 사람 팀). 아니면 null.</summary>
        public Team? SoleLocalTeam => _match?.SoleLocalTeam;

        /// <summary>경기가 끝났는지(온라인은 서버 기준이라 화면보다 먼저 바뀐다). 화면 표시는 State.IsGameOver 를 쓴다.</summary>
        public bool IsMatchOver => _match != null && _match.IsMatchOver;

        /// <summary>온라인에서 서버에 연결되어 있고 보여 줄 경기가 없는지. 경기가 끝난 뒤에는 결과 화면을 닫아야(ShowRoom) 이 상태가 된다.</summary>
        public bool IsInLobby => _match != null && _match.IsInLobby;

        public RoomStateMessage Room => _match?.Room;

        public bool IsEnteringGame => _match != null && _match.IsEnteringGame;

        public MatchPlayer PlayerOf(Team team) => _match?.PlayerOf(team);

        public MatchMode OnlineMatchMode => _match?.OnlineMatchMode ?? default;

        /// <summary>서버를 기다리는 중인지(보낸 명령의 결과, 또는 끊긴 연결의 재접속). 기다리는 동안은 새 입력을 받지 않는다.</summary>
        public bool IsAwaitingServer => _match != null && _match.IsAwaitingServer;

        /// <summary>행동 연출(공격 모션 → 타격)을 재생하거나 자원을 기다리는 중인지. 그동안 화면은 이전 상태를 보여 주므로 새 입력을 받지 않는다.</summary>
        public bool IsPresenting => IsPreparing || (screen != null && screen.IsPresenting);

        /// <summary>새 입력을 받지 않는 중인지(서버 결과 대기 또는 행동 연출 중).</summary>
        public bool IsBusy => IsAwaitingServer || IsPresenting;

        /// <summary>지금 경기의 번호. "같은 경기인지"는 Game 객체가 아니라 이 번호로 판단한다(온라인은 상태마다 Game 을 새로 만든다).</summary>
        public int MatchId => _match?.MatchId ?? 0;

        /// <summary>
        /// 현재 턴(전투 전이면 편성이나 배치 단계)의 남은 시간(초, 온라인 전용). 시간이 다 되면 서버가 턴을 끝낸다(전투 전이면 무작위 편성이나 배치). 제한이 없으면 null.
        /// </summary>
        public float? TurnTimeLeft => _match?.TurnTimeLeft;

        /// <summary>팀을 봇이 조작하는지. 온라인에서는 봇을 쓰지 않는다.</summary>
        public bool IsBot(Team team) => _match != null && _match.IsBot(team);

        /// <summary>이 화면의 사람이 조작하는 팀인지(로컬: 봇이 아닌 팀, 온라인: 내 팀).</summary>
        public bool IsLocallyControlled(Team team) => _match != null && _match.IsLocallyControlled(team);

        /// <summary>
        /// 보이는 경기가 바뀌었다: 새 경기, 결과 반영(뷰 동기화 후, 연출이 끝나는 때이기도 하다), 경기 화면 닫기. State 와 MatchId 를 다시 읽는다.
        /// 선택과 배치처럼 경기 상태로 정한 것을 다시 맞추는 쪽은 이것만 받는다.
        /// </summary>
        public event Action StateChanged;

        /// <summary>
        /// 경기 상태 말고 화면이 보여 줄 진행 상태가 바뀌었다: 경기 방식 선택, 서버 연결과 대기방, 서버 결과 대기(IsAwaitingServer), 연출 시작과 전투 시작 스폰의 끝(IsPresenting).
        /// 버튼을 누를 수 있는지나 접속 화면처럼 이 상태를 보이는 쪽이 StateChanged 와 함께 받는다.
        /// </summary>
        public event Action StatusChanged;

        /// <summary>행동이 거부되었을 때 화면에 띄울 이유와 함께 호출된다.</summary>
        public event Action<string> ActionFailed;

        private void Awake()
        {
            var account = new AccountClient(() => logNetwork, UnityClientLog.Instance, () => Time.realtimeSinceStartup, _http, new PlayerPrefsGuestKeys());
            // 로그인 씬에서 아이디/비밀번호로 로그인했으면 그것을 이어받는다. 없으면(에디터에서 경기 씬을 바로 실행) 로비에서 게스트로 로그인한다.
            if (LoginProfile.Session != null)
                account.Resume(LoginProfile.Session);
            var balances = new BalanceClient(_http, new PlayerPrefsContent(PlayerPrefsContent.BalanceKey), UnityClientLog.Instance);
            var client = new OnlineMatchClient(() => logNetwork, UnityClientLog.Instance, () => Time.realtimeSinceStartup, () => new ServerConnection(), account, balances);
            _match = new MatchSession(client, () => online, GetControl, UnityClientLog.Instance);
            _match.Updated += OnMatchUpdated;
            _match.Rejected += ReportFailure;
            _match.LoginFinished += OnLoginFinished;
            client.Changed += () => StatusChanged?.Invoke();
            client.Notice += ReportFailure;
            client.MatchStarted += OnOnlineMatchStarted;
            client.Closed += OnOnlineClosed;

            _release = new ContentClient(_http, new PlayerPrefsContent(PlayerPrefsContent.ReleaseKey), balances, UnityClientLog.Instance);
            _release.Received += OnReleaseReceived;
            _content = GameContent.Load();
            if (gameOptions == null) gameOptions = Resources.Load<GameOptions>(GameOptions.ResourcePath);
            if (gameOptions == null) gameOptions = ScriptableObject.CreateInstance<GameOptions>();
            if (screen == null) screen = CreateChild<BattleScreen>("BattleScreen");
            if (selection == null) selection = CreateChild<SelectionController>("Selection");
            if (placement == null) placement = CreateChild<PlacementController>("Placement");
            if (placementPreview == null) placementPreview = CreateChild<PlacementPreviewView>("PlacementPreview");
            if (hud == null) hud = CreateChild<HudView>("Hud");
            if (botDriver == null) botDriver = CreateChild<BotDriver>("BotDriver");
        }

        private void Start()
        {
            // 화면을 잇기 전에 정해야 로비가 보이지 않고 서버에 방 목록도 묻지 않는다.
            PreparePractice();

            // 둘 다 보드 하이라이트를 쓰므로, 상태 변경 시 선택(지우기) → 배치(다시 그리기) 순으로 처리되도록 이 순서로 초기화한다.
            selection.Initialize(this, screen.BoardInput, screen.BoardView, screen.UnitsView);
            placement.Initialize(this, screen.BoardInput, screen.BoardView, placementPreview);
            placementPreview.Initialize(
                placement.Model, () => Coordinates, id => _content.Lobby.Characters.FindFace(id));
            hud.Initialize(this, screen.UnitsView.GetTeamColor);
            botDriver.Initialize(this);
            screen.Initialize(() => Game);
            screen.PresentingStarted += () => StatusChanged?.Invoke();
            screen.PresentingEnded += () => StatusChanged?.Invoke();

            // 맵과 전투 자원은 기본 앱에 없고 경기가 정해지면 받는다(GameSession.Content).
            // 경기는 시작 화면의 접속 패널에서 방식을 고르면 시작한다(StartOnline / StartLocal).
            StartCoroutine(OpenContent());
            StatusChanged?.Invoke();
            RejoinIfAsked();
            if (LoginProfile.Practice)
                StartLocal();
        }

        /// <summary>서버 없이 이 화면에서 경기를 시작한다(봇/한 화면 교대).</summary>
        public void StartLocal()
        {
            online = false;
            IsModeChosen = true;
            StartNewGame();
        }

        private void Update()
        {
            _match?.Online.Tick();
        }

        /// <summary>앱이 백그라운드로 가거나 돌아왔다(모바일). 오래 멈춰 있었으면 온라인 연결을 같은 좌석으로 새로 잇는다.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                _pausedAt = DateTime.UtcNow;
                return;
            }

            if (_pausedAt != default)
                _match?.Online.OnResumed((float)(DateTime.UtcNow - _pausedAt).TotalSeconds);
        }

        private void OnDestroy()
        {
            _match?.Online.Dispose();
            _roomList.Dispose();
            _http.Dispose();
            _content?.Dispose();
        }

        /// <summary>
        /// 새 경기를 시작한다. 온라인이면 서버에 접속해 대기방에 들어간다(경기는 방에서 둘 다 준비하면 시작한다).
        /// 로컬은 배치 단계부터 시작하고, Quick Start 면 Inspector 라인업을 자동 배치해 바로 Battle 로 시작한다.
        /// </summary>
        public void StartNewGame()
        {
            if (online)
            {
                Connect();
                return;
            }

            LocalMatchSettings settings = CreateLocalSettings();
            GameController view = _match.StartLocal(settings);
            if (view == null)
                return;

            BalanceText.Use(settings.Content.Balance);
            BeginGame(view);
        }

        /// <summary>행동과 무관한 안내(예: 스킬 지정 불가)를 거부 메시지와 같은 경로로 띄운다.</summary>
        public void ReportFailure(string message)
        {
            ActionFailed?.Invoke(message);
        }

        /// <summary>지금 이 화면에서 편성을 고를 팀. MatchSession.GetPickingTeam 참고.</summary>
        public Team? GetPickingTeam(GameState state) => _match.GetPickingTeam(state);

        /// <summary>지금 배치할 팀(로컬은 선공 팀부터 한 팀씩, 온라인은 내 팀만). 봇 팀일 수 있다. MatchSession.GetPlacingTeam 참고.</summary>
        public Team? GetPlacingTeam(GameState state) => _match.GetPlacingTeam(state);

        #region Actions

        // 명령은 MatchSession 이 만들어 지금 경기 방식의 진행 쪽으로 보낸다. 로컬은 성공 여부, 온라인은 보냈는지를 돌려준다
        // (결과는 나중에 온다: 실패는 토스트, 성공은 OnMatchUpdated 로 반영).

        /// <summary>한 팀의 편성과 스펠을 확정한다. 두 팀이 모두 확정하면 코어가 편성을 공개하고 배치 단계로 넘어간다.</summary>
        public bool TrySelectLineup(Team team, IReadOnlyList<string> characterIds, string spellId) =>
            _match.TrySelectLineup(team, characterIds, spellId);

        /// <summary>한 팀의 배치를 확정한다. 두 팀이 모두 확정하면 코어가 Battle 을 시작한다.</summary>
        public bool TryPlaceUnits(Team team, IReadOnlyList<UnitPlacement> placements) => _match.TryPlaceUnits(team, placements);

        public bool TryMove(Unit unit, Position destination) => _match.TryMove(unit, destination);

        public bool TryAttack(Unit attacker, Unit target) => _match.TryAttack(attacker, target);

        /// <summary>기본 공격으로 장애물을 친다.</summary>
        public bool TryAttackObstacle(Unit attacker, Position target) => _match.TryAttackObstacle(attacker, target);

        /// <summary>스킬을 사용한다. 지정 칸은 지정 순, rotation 은 회전하는 범위의 스킬에만 의미가 있다.</summary>
        public bool TryUseSkill(Unit caster, string skillId, IReadOnlyList<Position> targets, AreaRotation rotation = AreaRotation.R0) =>
            _match.TryUseSkill(caster, skillId, targets, rotation);

        public bool TryCastSpell(IReadOnlyList<Position> targets) => _match.TryCastSpell(targets);

        public bool TryEndTurn() => _match.TryEndTurn();

        /// <summary>이 화면의 팀이 기권한다. 상대 턴이나 연출 중에도 할 수 있다.</summary>
        public bool TrySurrender() => _match.TrySurrender();

        /// <summary>봇이 고른 행동을 사람 입력과 같은 경로(뷰 동기화 포함)로 요청한다. 요청 팀은 행동의 팀이다.</summary>
        public bool TryBotAction(BotAction action) => _match.TrySubmitBotAction(action);

        #endregion

        private T CreateChild<T>(string childName) where T : Component
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }
    }
}
