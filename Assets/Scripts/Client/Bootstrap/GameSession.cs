using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Bot;
using MiniChess.Client.Board;
using MiniChess.Client.Channels;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Network;
using MiniChess.Client.Players;
using MiniChess.Client.Presentation;
using MiniChess.Client.UI;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Events;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;
using MiniChess.Protocol;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 한 경기의 진입점. 뷰를 만들어 서로 잇고, 경기 진행 쪽(IMatchChannel)의 결과를 연출(BattlePresenter)에 넘긴다.
    /// 클라이언트는 Game.State 를 읽어 그리기만 하고, 변경은 이 클래스의 Try* 를 거쳐 명령 메시지(Protocol)로만 한다.
    /// 표시용 조회는 Game 의 Get* 를 직접 쓴다. 뷰 참조가 비어 있으면 자식 오브젝트로 직접 만든다.
    ///   로컬: LocalMatchHost 가 명령을 실제 경기(Authority, 서버 역할)에 바로 실행한다. 요청 팀은 현재 턴의 팀(한 화면 교대 플레이) 또는 봇 팀이다.
    ///         사람 한 팀 vs 봇이면 온라인과 같은 경로로 사람 팀 시점 스냅샷과 걸러진 이벤트만 화면에 쓴다(숨김 규칙은 GameProjection 한 곳).
    ///   온라인: OnlineMatchClient 가 명령을 서버에 보내기만 한다. 서버가 상태가 바뀔 때마다 보내는 내 팀 시점의 스냅샷으로 경기를 새로 만들어
    ///          (GameController.Restore) 화면과 조회에 쓴다. 상대에게 숨겨진 정보(상대 덫, 포격 조준 칸)는 스냅샷에 없으므로 이 클라이언트도 알 수 없다.
    /// 어느 쪽이든 결과(시점 경기 + 이벤트)는 BattlePresenter 가 연출하고, 타격 시점에 화면을 새 시점 경기로 바꾼다(ApplyView).
    /// </summary>
    public class GameSession : MonoBehaviour, ISelectionHost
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
        [Tooltip("접속 패널에 입력한 \"IP:포트\" 로 이 주소의 호스트/포트를 바꿔 쓴다(경로 /ws 유지). 포트를 생략하면 이 주소의 포트.")]
        [SerializeField] private string serverUrl = "ws://localhost:5055/ws";
        [Tooltip("서버와 주고받는 메시지를 콘솔에 남긴다.")]
        [SerializeField] private bool logNetwork = true;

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
        [SerializeField, CoreCharacterId] private List<string> player1Lineup = new List<string>();
        [SerializeField, CoreCharacterId] private List<string> player2Lineup = new List<string>();

        [Header("Visuals (비우면 Resources/CharacterVisualCatalog 를 불러옴)")]
        [SerializeField] private CharacterVisualCatalog characterVisuals;
        [Tooltip("장판 종류별 이펙트 프리팹. 비우면 Resources/FieldEffectCatalog 를 불러온다.")]
        [SerializeField] private FieldEffectCatalog fieldEffects;
        [Tooltip("스킬별 범위 이펙트(일자 베기 등) 프리팹. 비우면 Resources/SkillEffectCatalog 를 불러온다.")]
        [SerializeField] private SkillEffectCatalog skillEffects;

        [Header("Options (비우면 Resources/GameOptions 를 불러오고, 그것도 없으면 코드 기본값)")]
        [SerializeField] private GameOptions gameOptions;

        [Header("Map (판/섬/석조물/하늘/조명을 담은 맵 씬. 비우면 MapLoader 의 기본 맵)")]
        [SerializeField] private string mapScene;
        [SerializeField] private MapLoader mapLoader;

        [Header("View")]
        [SerializeField] private BoardView boardView;
        [SerializeField] private FieldEffectsView fieldEffectsView;
        [SerializeField] private TokensView tokensView;
        [SerializeField] private SkillEffectsView skillEffectsView;
        [SerializeField] private StatusEffectsView statusEffectsView;
        [SerializeField] private UnitsView unitsView;
        [SerializeField] private AttackEffectsView attackEffectsView;
        [SerializeField] private DamageNumbersView damageNumbersView;
        [SerializeField] private BattlePresenter presenter;
        [SerializeField] private BoardCameraRig cameraRig;
        [SerializeField] private BoardCameraInput cameraInput;
        [SerializeField] private BoardInput boardInput;
        [SerializeField] private SelectionController selection;
        [SerializeField] private PlacementController placement;
        [SerializeField] private PlacementPreviewView placementPreview;
        [SerializeField] private HudView hud;
        [SerializeField] private BotDriver botDriver;

        /// <summary>이펙트 풀 오브젝트의 최상단 부모(씬 루트).</summary>
        private EffectPoolSystem _effectPools;

        /// <summary>유닛별 이펙트 풀 묶음(장판/평타가 함께 쓴다). 새 경기마다 비운다.</summary>
        private EffectCasterRegistry _effectCasters;

        /// <summary>온라인 경기의 서버 창구. 경기 방식과 상관없이 하나를 계속 쓴다(접속할 때마다 연결만 새로 만든다).</summary>
        private OnlineMatchClient _online;

        /// <summary>방 목록 조회(HTTP). 로비 연결과 따로 돈다.</summary>
        private readonly RoomListClient _roomList = new RoomListClient();

        /// <summary>대기방에 들어가는 방식(접속 패널에서 고른 것).</summary>
        private MatchMode _matchMode;

        /// <summary>
        /// 접속 패널에 입력한 주소로 만든 로비 주소.
        /// serverUrl 은 주소를 만드는 기준이라 바꾸지 않는다(바꾸면 다음 "IP:포트" 입력이 앞서 입력한 전체 주소의 스킴과 경로를 물려받는다).
        /// </summary>
        private string _lobbyUrl;

        /// <summary>접속 패널에서 입력한 닉네임(Nicknames.Normalize 한 값).</summary>
        private string _nickname;

        /// <summary>방 입장(MatchMode.JoinRoom)으로 들어갈 방 Id.</summary>
        private string _roomIdToJoin;

        /// <summary>앱이 백그라운드로 간 시각(UTC). 돌아왔을 때 멈춰 있던 시간을 잰다(Unity 시간은 멈춘 동안 흐르지 않을 수 있다).</summary>
        private DateTime _pausedAt;

        /// <summary>로컬 경기의 진행 쪽(실제 경기). 온라인이거나 아직 로컬 경기를 만들지 않았으면 null.</summary>
        private LocalMatchHost _local;

        /// <summary>
        /// 로컬 경기의 실제 경기(판정 전용, 서버 역할). 명령은 여기에 실행한다. 온라인이면 null(판정은 서버).
        /// 화면과 사람의 조회는 Game(시점 경기)을 쓴다.
        /// </summary>
        public GameController Authority => _local?.Authority;

        /// <summary>맵 씬이 올라오기를 기다리는 경기(맵을 불러오는 중에 경기가 시작된 경우). 없으면 null.</summary>
        private GameController _pendingBegin;

        /// <summary>
        /// 이 화면의 시점 경기(표시와 조회 전용). 경기를 만들지 못했거나 온라인 상대를 기다리는 중이면 null.
        ///   온라인: 서버가 보낸 내 팀 시점 스냅샷으로 만든 경기.
        ///   로컬(사람 한 팀 vs 봇): 실제 경기(Authority)의 사람 팀 시점 스냅샷으로 만든 경기(온라인과 같은 숨김 규칙, GameProjection).
        ///   로컬(한 화면 교대, 봇끼리): 숨길 상대가 없으므로 실제 경기 그대로.
        /// </summary>
        public GameController Game { get; private set; }

        /// <summary>읽기 전용 경기 상태(Game.State).</summary>
        public GameState State => Game?.State;
        public BoardCoordinates Coordinates { get; private set; }
        /// <summary>전투 단계의 선택(선택 유닛, 후보, 스킬 지정). Start 전에는 null.</summary>
        public BattleSelection Selection => selection.Model;
        public PlacementController Placement => placement;
        /// <summary>캐릭터 얼굴 등 시각 데이터. 없으면 null.</summary>
        public CharacterVisualCatalog CharacterVisuals => characterVisuals;

        public float BotActionDelay => botActionDelay;
        public int BotSeed => botSeed;

        public BotDifficulty GetBotDifficulty(Team team)
        {
            return team == Team.Player1 ? player1BotDifficulty : player2BotDifficulty;
        }

        #region Local Match Settings

        // 인게임 설정 창(LocalSettingsPanelView)이 Inspector 값을 바꾼다. 저장하지 않으므로 앱을 다시 켜면 Inspector 값으로 돌아간다.
        // 설정 창은 경기가 없을 때(시작 화면, 경기 종료)만 열리고, 바꾼 값은 다음 로컬 경기 시작(StartLocal/StartNewGame)부터 쓰인다.

        public PlayerControl GetControl(Team team)
        {
            return team == Team.Player1 ? player1Control : player2Control;
        }

        public void SetControl(Team team, PlayerControl control)
        {
            if (team == Team.Player1)
                player1Control = control;
            else
                player2Control = control;
        }

        public void SetBotDifficulty(Team team, BotDifficulty difficulty)
        {
            if (team == Team.Player1)
                player1BotDifficulty = difficulty;
            else
                player2BotDifficulty = difficulty;
        }

        /// <summary>Test Mode: 사람 팀의 이동/기본 공격/스킬이 AP 를 쓰지 않는다.</summary>
        public bool TestFreeAp
        {
            get => testFreeAp;
            set => testFreeAp = value;
        }

        /// <summary>Test Mode: 사람 팀의 기본 공격/스킬 턴당 1회 제한과 행동 종료를 무시한다.</summary>
        public bool TestUnlimitedActions
        {
            get => testUnlimitedActions;
            set => testUnlimitedActions = value;
        }

        /// <summary>Test Mode: 사람 팀의 장판 동시 설치 수 한도를 무시한다.</summary>
        public bool TestUnlimitedZones
        {
            get => testUnlimitedZones;
            set => testUnlimitedZones = value;
        }

        #endregion

        /// <summary>난이도가 Custom 일 때 쓰는 팀의 탐색 설정.</summary>
        public BotSearchConfig GetBotSearch(Team team)
        {
            return team == Team.Player1 ? player1BotSearch : player2BotSearch;
        }

        /// <summary>서버에 접속해 대전하는 중인지.</summary>
        public bool IsOnline => online;

        /// <summary>시작 화면에서 경기 방식(온라인/로컬)을 골랐는지. 고르기 전에는 경기를 만들지 않는다.</summary>
        public bool IsModeChosen { get; private set; }

        /// <summary>서버 연결이 있는지(접속 시도 중 포함).</summary>
        public bool HasConnection => _online != null && _online.HasConnection;

        /// <summary>온라인에서 이 클라이언트의 팀. 로컬이거나 아직 경기가 정해지지 않았으면 null.</summary>
        public Team? LocalTeam => _online?.LocalTeam;

        /// <summary>
        /// 경기가 끝났는지. 온라인은 서버에서 받은 기준이라, 마지막 행동 연출이 끝나 화면(State)에 반영되기 전에 먼저 끝난 것으로 바뀐다.
        /// 연결 상태 판단(경기가 끝나 닫혔는지)에 쓴다. 화면 표시는 State.IsGameOver 를 쓴다.
        /// </summary>
        public bool IsMatchOver => online ? _online != null && _online.IsMatchOver : State != null && State.IsGameOver;

        /// <summary>
        /// 온라인에서 서버에 연결되어 있고 보여 줄 경기가 없는지(대기방에 들어가는 중, 대기방, 배정된 경기에 들어가는 중).
        /// 경기가 끝난 뒤에는 결과 화면을 닫아야(ShowRoom) 이 상태가 된다.
        /// </summary>
        public bool IsInLobby => online && HasConnection && Game == null;

        /// <summary>들어가 있는 대기방의 마지막 상태. 대기방에 있지 않으면 null.</summary>
        public RoomStateMessage Room => online ? _online?.Room : null;

        /// <summary>경기가 배정되어 경기에 들어가는 중인지(아직 경기 화면이 없다).</summary>
        public bool IsEnteringGame => online && _online != null && _online.IsInGame && Game == null;

        /// <summary>온라인 경기에서 그 팀의 플레이어(닉네임, PlayerId). 로컬이거나 경기가 시작되기 전이면 null.</summary>
        public MatchPlayer PlayerOf(Team team) => online ? _online?.PlayerOf(team) : null;

        /// <summary>대기방에 들어간 방식(마지막으로 고른 것).</summary>
        public MatchMode OnlineMatchMode => _matchMode;

        /// <summary>서버를 기다리는 중인지(보낸 명령의 결과, 또는 끊긴 연결의 재접속). 기다리는 동안은 새 입력을 받지 않는다.</summary>
        public bool IsAwaitingServer => _online != null && (_online.IsAwaitingResult || _online.IsReconnecting);

        /// <summary>행동 연출(공격 모션 → 타격)을 재생하는 중인지. 그동안 화면은 이전 상태를 보여 주므로 새 입력을 받지 않는다.</summary>
        public bool IsPresenting => presenter != null && presenter.IsPresenting;

        /// <summary>새 입력을 받지 않는 중인지(서버 결과 대기 또는 행동 연출 중).</summary>
        public bool IsBusy => IsAwaitingServer || IsPresenting;

        /// <summary>
        /// 지금 경기의 번호. 새 경기(로컬 새 경기, 온라인 경기 시작, 재접속 대기)마다 바뀐다.
        /// 온라인은 상태가 바뀔 때마다 Game 객체를 새로 만드므로(스냅샷 복원), "같은 경기인지"는 객체가 아니라 이 번호로 판단한다.
        /// </summary>
        public int MatchId { get; private set; }

        /// <summary>
        /// 현재 턴(배치 단계면 배치)의 남은 시간(초, 온라인 전용). 시간이 다 되면 서버가 턴을 끝낸다(배치 단계면 무작위 배치). 제한이 없으면 null.
        /// </summary>
        public float? TurnTimeLeft => _online?.TurnTimeLeft;

        /// <summary>팀을 봇이 조작하는지. 온라인에서는 봇을 쓰지 않는다.</summary>
        public bool IsBot(Team team)
        {
            return !online && (team == Team.Player1 ? player1Control : player2Control) == PlayerControl.Bot;
        }

        /// <summary>이 화면의 사람이 조작하는 팀인지(로컬: 봇이 아닌 팀, 온라인: 내 팀).</summary>
        public bool IsLocallyControlled(Team team)
        {
            return online ? LocalTeam == team : !IsBot(team);
        }

        /// <summary>
        /// 보이는 경기가 바뀌었다: 새 경기, 결과 반영(뷰 동기화 후, 연출이 끝나는 때이기도 하다), 경기 화면 닫기. State 와 MatchId 를 다시 읽는다.
        /// 선택과 배치처럼 경기 상태로 정한 것을 다시 맞추는 쪽은 이것만 받는다.
        /// </summary>
        public event Action StateChanged;

        /// <summary>
        /// 경기 상태 말고 화면이 보여 줄 진행 상태가 바뀌었다: 경기 방식 선택, 서버 연결과 대기방, 서버 결과 대기(IsAwaitingServer), 연출 시작(IsPresenting).
        /// 버튼을 누를 수 있는지나 접속 화면처럼 이 상태를 보이는 쪽이 StateChanged 와 함께 받는다.
        /// </summary>
        public event Action StatusChanged;

        /// <summary>행동이 거부되었을 때 화면에 띄울 이유와 함께 호출된다.</summary>
        public event Action<string> ActionFailed;

        private void Awake()
        {
            _online = new OnlineMatchClient(() => logNetwork, UnityClientLog.Instance, () => Time.realtimeSinceStartup, () => new ServerConnection());
            _online.Changed += () => StatusChanged?.Invoke();
            _online.Notice += ReportFailure;
            _online.MatchStarted += OnOnlineMatchStarted;
            _online.Closed += OnOnlineClosed;
            _online.Updated += OnMatchUpdated;
            _online.Rejected += OnCommandRejected;

            if (characterVisuals == null) characterVisuals = Resources.Load<CharacterVisualCatalog>(CharacterVisualCatalog.ResourcePath);
            if (gameOptions == null) gameOptions = Resources.Load<GameOptions>(GameOptions.ResourcePath);
            if (gameOptions == null) gameOptions = ScriptableObject.CreateInstance<GameOptions>();
            if (fieldEffects == null) fieldEffects = Resources.Load<FieldEffectCatalog>(FieldEffectCatalog.ResourcePath);
            if (skillEffects == null) skillEffects = Resources.Load<SkillEffectCatalog>(SkillEffectCatalog.ResourcePath);
            if (mapLoader == null) mapLoader = CreateChild<MapLoader>("MapLoader");
            if (boardView == null) boardView = CreateChild<BoardView>("BoardView");
            if (fieldEffectsView == null) fieldEffectsView = CreateChild<FieldEffectsView>("FieldEffectsView");
            if (tokensView == null) tokensView = CreateChild<TokensView>("TokensView");
            if (skillEffectsView == null) skillEffectsView = CreateChild<SkillEffectsView>("SkillEffectsView");
            if (statusEffectsView == null) statusEffectsView = CreateChild<StatusEffectsView>("StatusEffectsView");
            if (unitsView == null) unitsView = CreateChild<UnitsView>("UnitsView");
            if (attackEffectsView == null) attackEffectsView = CreateChild<AttackEffectsView>("AttackEffectsView");
            if (damageNumbersView == null) damageNumbersView = CreateChild<DamageNumbersView>("DamageNumbersView");
            if (presenter == null) presenter = CreateChild<BattlePresenter>("BattlePresenter");
            if (cameraRig == null) cameraRig = CreateChild<BoardCameraRig>("CameraRig");
            if (cameraInput == null) cameraInput = CreateChild<BoardCameraInput>("CameraInput");
            if (boardInput == null) boardInput = CreateChild<BoardInput>("BoardInput");
            if (selection == null) selection = CreateChild<SelectionController>("Selection");
            if (placement == null) placement = CreateChild<PlacementController>("Placement");
            if (placementPreview == null) placementPreview = CreateChild<PlacementPreviewView>("PlacementPreview");
            if (hud == null) hud = CreateChild<HudView>("Hud");
            if (botDriver == null) botDriver = CreateChild<BotDriver>("BotDriver");
        }

        private void Start()
        {
            // 둘 다 보드 하이라이트를 쓰므로, 상태 변경 시 선택(지우기) → 배치(다시 그리기) 순으로 처리되도록 이 순서로 초기화한다.
            selection.Initialize(this, boardInput, boardView);
            placement.Initialize(this, boardInput, boardView);
            placementPreview.Initialize(
                placement, () => Coordinates, unitsView.GetTeamColor, id => Game?.State.Characters.Find(id)?.Name ?? id,
                id => characterVisuals?.Find(id)?.BodyPrefab, GetViewYaw);
            hud.Initialize(this, unitsView.GetTeamColor);
            botDriver.Initialize(this);
            _effectPools = EffectPoolSystem.Create();
            _effectCasters = new EffectCasterRegistry(_effectPools);
            fieldEffectsView.Initialize(_effectCasters, fieldEffects);
            attackEffectsView.Initialize(_effectCasters, unitsView);
            damageNumbersView.Initialize(unitsView);
            skillEffectsView.Initialize(_effectCasters, skillEffects, unitsView);
            statusEffectsView.Initialize(_effectCasters, unitsView);
            presenter.Initialize(
                unitsView, boardView, fieldEffectsView, skillEffectsView, statusEffectsView, attackEffectsView, damageNumbersView,
                characterVisuals, () => State);
            presenter.PresentingStarted += () => StatusChanged?.Invoke();
            boardView.HasFieldVisual = fieldEffectsView.HasVisual;

            // 맵 씬은 시작 화면에서부터 미리 불러 둔다(배경으로 보이고, 경기 시작을 기다리게 하지 않게).
            StartCoroutine(mapLoader.Load(mapScene, OnMapLoaded));

            // 경기는 시작 화면의 접속 패널에서 방식을 고르면 시작한다(StartOnline / StartLocal).
            StatusChanged?.Invoke();
        }

        /// <summary>맵 씬을 불러온 뒤: 맵을 기다리던 경기가 있으면 이제 시작한다.</summary>
        private void OnMapLoaded(MapSceneSettings map)
        {
            if (map == null)
            {
                ReportFailure("맵을 불러오지 못했습니다");
                return;
            }

            GameController pending = _pendingBegin;
            _pendingBegin = null;
            if (pending != null)
                BeginGame(pending);
        }

        /// <summary>
        /// 입력한 서버 주소로 접속해 온라인 경기를 시작한다. "IP:포트"(예: 192.168.100.23:5055) 또는 "IP"(포트는 serverUrl 의 것).
        /// 경로(/ws)와 스킴은 serverUrl 을 따른다. "ws://" / "wss://" 로 시작하는 전체 주소(예: 터널 주소)는 그대로 쓴다.
        /// mode: 빠른 입장, 방 만들기, 방 입장(roomId 의 방). nickname: 이번 접속에서 쓸 이름(Nicknames 규칙).
        /// </summary>
        public void StartOnline(string address, string nickname, MatchMode mode, string roomId = null)
        {
            if (!OnlineMatchClient.TryResolveServerUrl(serverUrl, address, out string url))
            {
                ReportFailure($"주소 형식이 잘못되었습니다: {address} (예: 192.168.100.23:5055)");
                return;
            }

            nickname = Nicknames.Normalize(nickname);
            if (!Nicknames.IsValid(nickname))
            {
                ReportFailure(OnlineMatchClient.NicknameRule);
                return;
            }

            _lobbyUrl = url;
            _nickname = nickname;
            _matchMode = mode;
            _roomIdToJoin = roomId;
            online = true;
            IsModeChosen = true;
            StartNewGame();
        }

        /// <summary>
        /// 입력한 서버 주소(StartOnline 과 같은 형식)의 방 목록을 받아 done 에 넘긴다. 실패하면 이유를 안내하고 null 을 넘긴다.
        /// 앞서 받던 목록은 버린다(그 done 은 불리지 않는다). 고른 방에는 StartOnline 의 방 입장으로 들어간다.
        /// </summary>
        public void FetchRoomList(string address, Action<RoomListResponse> done)
        {
            if (!OnlineMatchClient.TryResolveServerUrl(serverUrl, address, out string url))
            {
                ReportFailure($"주소 형식이 잘못되었습니다: {address} (예: 192.168.100.23:5055)");
                done(null);
                return;
            }

            _roomList.Fetch(url, (list, error) =>
            {
                if (error != null)
                    ReportFailure(error);
                done(list);
            });
        }

        /// <summary>받던 방 목록을 그만둔다(그 done 은 불리지 않는다).</summary>
        public void CancelRoomList()
        {
            _roomList.Cancel();
        }

        /// <summary>대기방에서 나가(또는 들어가기를 그만두고) 접속 화면으로 돌아간다. 연결을 끊으면 서버가 그 자리를 비운다.</summary>
        public void CancelOnline()
        {
            _online.Reset();
            StatusChanged?.Invoke();
        }

        /// <summary>대기방에서 준비하거나 준비를 푼다. 두 사람이 모두 준비하면 서버가 경기를 시작한다.</summary>
        public void SetReady(bool ready)
        {
            _online.SetReady(ready);
        }

        /// <summary>
        /// 끝난 온라인 경기의 결과 화면을 닫고 대기방 화면으로 간다. 대기방 연결은 경기가 끝날 때 이미 다시 이었다(OnlineMatchClient).
        /// 방으로 돌아가지 못했으면 접속 화면이 보인다.
        /// </summary>
        public void ShowRoom()
        {
            ClearMatchView();
            StateChanged?.Invoke();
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
            _online?.Tick();

            // 죽은 유닛의 이펙트 풀은 남은 이펙트(장판 등)가 모두 사라진 뒤 지운다.
            if (State != null)
                _effectCasters?.DisposeIdle(unitId => !(State.FindUnit(unitId)?.IsAlive ?? false));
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
                _online?.OnResumed((float)(DateTime.UtcNow - _pausedAt).TotalSeconds);
        }

        private void OnDestroy()
        {
            _online?.Dispose();
            _roomList.Dispose();
            if (_effectPools != null)
                Destroy(_effectPools.gameObject);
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

            LocalMatchHost host;
            try
            {
                host = LocalMatchHost.Create(CreateLocalSettings(), UnityClientLog.Instance);
            }
            catch (Exception e) when (e is GameConfigException || e is InvalidOperationException)
            {
                // 설정 누락(GameConfigException) 또는 배치 규칙 위반(같은 캐릭터 중복 등, InvalidOperationException)
                Debug.LogError($"[GameSession] 경기를 만들 수 없음: {e.Message}");
                return;
            }

            SetLocal(host);
            BeginGame(host.CreateView());
        }

        /// <summary>로컬 경기 설정: 인스펙터(인게임 설정 창이 바꾼 값 포함)의 Quick Start, 조작, 테스트 모드.</summary>
        private LocalMatchSettings CreateLocalSettings()
        {
            return new LocalMatchSettings
            {
                QuickStart = quickStart,
                Player1Lineup = player1Lineup,
                Player2Lineup = player2Lineup,
                Player1IsBot = IsBot(Team.Player1),
                Player2IsBot = IsBot(Team.Player2),
                TestFreeAp = testFreeAp,
                TestUnlimitedActions = testUnlimitedActions,
                TestUnlimitedZones = testUnlimitedZones,
            };
        }

        /// <summary>로컬 경기의 진행 쪽을 바꾼다(이전 것의 결과 알림은 끊는다). null 이면 로컬 경기 없음(온라인).</summary>
        private void SetLocal(LocalMatchHost host)
        {
            if (_local != null)
            {
                _local.Updated -= OnMatchUpdated;
                _local.Rejected -= OnCommandRejected;
            }

            _local = host;
            if (_local != null)
            {
                _local.Updated += OnMatchUpdated;
                _local.Rejected += OnCommandRejected;
            }
        }

        /// <summary>
        /// 경기 화면을 연다. 판은 맵 씬의 칸을 쓰므로 맵이 아직 올라오지 않았으면 기다렸다가(OnMapLoaded) 시작한다.
        /// 맵 씬이 코어 보드와 맞지 않으면(칸/벽 위치 등) 보이는 판과 판정이 어긋나므로 시작하지 않는다.
        /// </summary>
        private void BeginGame(GameController game)
        {
            if (mapLoader.Current == null)
            {
                _pendingBegin = game;
                return;
            }

            if (!mapLoader.TryPrepare(game.State.Board, out BoardCoordinates coordinates))
            {
                ReportFailure("맵이 경기 판과 맞지 않아 시작할 수 없습니다");
                return;
            }

            // 이전 경기의 유닛을 계속 붙잡고 있지 않도록 먼저 해제한다. 이전 경기의 남은 연출도 버린다.
            Selection.Deselect();
            presenter.Clear();

            MatchId++;
            Game = game;
            Coordinates = coordinates;

            boardView.Build(State.Board, Coordinates, mapLoader.Current);
            boardView.SyncEffects(State.Board);
            boardView.SyncStrikes(State);
            _effectCasters.Clear();
            fieldEffectsView.Build(Coordinates);
            fieldEffectsView.Sync(State);
            tokensView.Build(Coordinates);
            tokensView.Sync(State);
            // 몸체는 자기 시작 구역에서 상대 쪽(보드 중심 방향)을 본다 = 그 팀 화면의 카메라 방향.
            unitsView.Build(State, Coordinates, characterVisuals, GetViewYaw);
            attackEffectsView.Build(Coordinates);
            skillEffectsView.Build(Coordinates);
            presenter.Build(Coordinates);
            CameraSettings cameraSettings = gameOptions.Camera;
            cameraRig.Frame(Coordinates, cameraSettings, cameraSettings.FaceLocalTeam ? GetViewYaw(ViewTeam) : 0f);
            cameraInput.Initialize(cameraRig, cameraSettings, boardInput);
            boardInput.Initialize(cameraRig.Camera, Coordinates, unitsView);

            StateChanged?.Invoke();
        }

        /// <summary>
        /// 화면을 어느 팀 진영 쪽에서 볼지. 온라인은 내 팀, 로컬은 사람이 조작하는 팀이 하나뿐일 때 그 팀.
        /// 한 화면 교대(둘 다 사람)나 봇끼리는 Player1 쪽에서 본다.
        /// </summary>
        private Team ViewTeam
        {
            get
            {
                if (online)
                    return LocalTeam ?? Team.Player1;

                bool player1Human = !IsBot(Team.Player1);
                bool player2Human = !IsBot(Team.Player2);
                return player2Human && !player1Human ? Team.Player2 : Team.Player1;
            }
        }

        /// <summary>
        /// team 의 시작 구역 쪽에서 보드 중심을 바라보는 카메라 yaw(도, 90 단위). 내 진영이 화면 아래쪽에 오게 한다.
        /// 시작 구역이 없거나 보드 중심에 있으면 Player1 0, Player2 180.
        /// </summary>
        private float GetViewYaw(Team team)
        {
            float fallback = team == Team.Player1 ? 0f : 180f;

            IReadOnlyList<Position> spawns = Game.GetPlacementCells(team);
            if (spawns == null || spawns.Count == 0)
                return fallback;

            Vector3 spawnCenter = Vector3.zero;
            foreach (Position position in spawns)
                spawnCenter += Coordinates.ToWorld(position);
            spawnCenter /= spawns.Count;

            // 카메라는 시작 구역 쪽에 서서 보드 중심을 본다 → 바라보는 방향은 (중심 - 시작 구역).
            Vector3 forward = Coordinates.Center - spawnCenter;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return fallback;

            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            return Mathf.Round(yaw / 90f) * 90f;
        }

        /// <summary>행동과 무관한 안내(예: 스킬 지정 불가)를 거부 메시지와 같은 경로로 띄운다.</summary>
        public void ReportFailure(string message)
        {
            ActionFailed?.Invoke(message);
        }

        /// <summary>
        /// 지금 배치할 팀. 로컬은 선공 팀부터 한 팀씩, 온라인은 내 팀(아직 배치하지 않았을 때)만. 배치할 팀이 없으면 null.
        /// 봇 팀일 수 있으므로 사람 입력에 쓸 때는 IsLocallyControlled 로 거른다.
        /// </summary>
        public Team? GetPlacingTeam(GameState state)
        {
            if (state == null || state.Phase != GamePhase.Setup)
                return null;

            if (online)
                return LocalTeam.HasValue && !state.GetPlayer(LocalTeam.Value).HasPlaced ? LocalTeam : null;

            return PlacementController.GetNextPlacingTeam(state);
        }

        #region Actions

        /// <summary>한 팀의 배치를 확정한다. 두 팀이 모두 확정하면 코어가 Battle 을 시작한다.</summary>
        public bool TryPlaceUnits(Team team, IReadOnlyList<UnitPlacement> placements)
        {
            return Submit(team, new PlaceUnitsMessage
            {
                Placements = placements.Select(p => new PlacementEntry { CharacterId = p.CharacterId, Position = p.Position }).ToList(),
            });
        }

        public bool TryMove(Unit unit, Position destination)
        {
            return Submit(ActingTeam, new MoveMessage { UnitId = unit.Id, Destination = destination });
        }

        public bool TryAttack(Unit attacker, Unit target)
        {
            return Submit(ActingTeam, new AttackMessage { UnitId = attacker.Id, TargetUnitId = target.Id });
        }

        /// <summary>기본 공격으로 장애물을 친다.</summary>
        public bool TryAttackObstacle(Unit attacker, Position target)
        {
            return Submit(ActingTeam, new AttackObstacleMessage { UnitId = attacker.Id, Target = target });
        }

        /// <summary>스킬을 사용한다. 지정 칸은 지정 순, rotation 은 회전하는 범위의 스킬에만 의미가 있다.</summary>
        public bool TryUseSkill(Unit caster, string skillId, IReadOnlyList<Position> targets, AreaRotation rotation = AreaRotation.R0)
        {
            return Submit(ActingTeam, new UseSkillMessage { UnitId = caster.Id, SkillId = skillId, Targets = targets.ToList(), Rotation = rotation });
        }

        public bool TryEndTurn()
        {
            return Submit(ActingTeam, new EndTurnMessage());
        }

        /// <summary>봇이 고른 행동을 사람 입력과 같은 경로(뷰 동기화 포함)로 요청한다. 요청 팀은 행동의 팀이다.</summary>
        public bool TryBotAction(BotAction action)
        {
            switch (action.Kind)
            {
                case BotActionKind.Move:
                    return Submit(action.Team, new MoveMessage { UnitId = action.UnitId, Destination = action.Cell });
                case BotActionKind.Attack:
                    return Submit(action.Team, new AttackMessage { UnitId = action.UnitId, TargetUnitId = action.TargetUnitId });
                case BotActionKind.AttackObstacle:
                    return Submit(action.Team, new AttackObstacleMessage { UnitId = action.UnitId, Target = action.Cell });
                case BotActionKind.UseSkill:
                    return Submit(action.Team, new UseSkillMessage
                    {
                        UnitId = action.UnitId, SkillId = action.SkillId, Targets = action.Targets.ToList(), Rotation = action.Rotation,
                    });
                case BotActionKind.EndTurn:
                    return Submit(action.Team, new EndTurnMessage());
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action.Kind, null);
            }
        }

        /// <summary>사람 입력의 요청 팀. 로컬은 현재 턴의 팀, 온라인은 내 팀(서버가 연결 기준으로 다시 정한다).</summary>
        private Team ActingTeam => online && LocalTeam.HasValue ? LocalTeam.Value : State.CurrentTeam;

        /// <summary>
        /// 명령을 지금 경기 방식의 진행 쪽으로 보낸다. 로컬은 바로 실행해 성공 여부를 돌려준다.
        /// 온라인은 서버로 보내고 true 를 돌려준다(결과는 나중에 온다: 실패는 토스트, 성공은 OnMatchUpdated 로 반영).
        /// </summary>
        private bool Submit(Team team, CommandMessage command)
        {
            if (Game == null)
                return false;

            command.TurnNumber = State.TurnNumber;
            IMatchChannel channel = online ? (IMatchChannel)_online : _local;
            return channel != null && channel.Submit(team, command);
        }

        /// <summary>
        /// 진행 쪽이 명령 결과(시점 경기 + 그 시점에서 보이는 이벤트)를 알렸다. 연출을 먼저 하고, 타격 시점에 화면을 새 시점 경기로 바꾼다.
        /// 연출이 먼저: 타격 이펙트 위치를 유닛 뷰에서 읽으므로, Rebind 가 죽은 유닛의 뷰를 지우기 전에 재생한다.
        /// 맵을 기다리는 중이면 화면은 아직 없으므로 기다리는 경기만 최신 상태로 바꾼다(연출할 화면이 없어 이벤트는 넘긴다).
        /// </summary>
        private void OnMatchUpdated(GameController view, IReadOnlyList<GameEvent> events)
        {
            if (Game == null)
            {
                if (_pendingBegin != null)
                    _pendingBegin = view;
                return;
            }

            presenter.Present(events, () => ApplyView(view));
        }

        /// <summary>
        /// 화면을 시점 경기로 맞춘다. 새로 만든 시점 경기(온라인, 로컬 숨김 경기)면 같은 Id 의 유닛 뷰를 새 유닛에 다시 잇고
        /// (새 상태에 없는 유닛의 뷰는 지운다), 실제 경기 그대로(로컬 교대/봇끼리)면 이미 바뀐 상태를 다시 그리기만 한다.
        /// </summary>
        private void ApplyView(GameController view)
        {
            if (view != Game)
            {
                Game = view;
                unitsView.Rebind(State);
            }

            unitsView.Sync();
            boardView.SyncEffects(State.Board);
            boardView.SyncStrikes(State);
            fieldEffectsView.Sync(State);
            tokensView.Sync(State);
            StateChanged?.Invoke();
        }

        /// <summary>명령이 거부되었다(로컬: 바로, 온라인: 결과가 왔을 때). 이유를 화면에 띄운다.</summary>
        private void OnCommandRejected(CommandMessage command, string reason)
        {
            ActionFailed?.Invoke(FailReasonText.Describe(command, reason));
        }

        #endregion

        #region Online

        /// <summary>서버에 접속해 고른 방식대로 대기방에 들어간다. 이전 경기 화면과 로컬 경기는 버린다.</summary>
        private void Connect()
        {
            _online.Reset();
            ClearMatchView();
            StateChanged?.Invoke();

            string roomId = _roomIdToJoin;
            _roomIdToJoin = null;
            if (_matchMode == MatchMode.JoinRoom && roomId == null)
                return;

            _online.Connect(_lobbyUrl ?? serverUrl, _matchMode, _nickname, roomId);
        }

        /// <summary>보이던 경기 화면(온라인 경기, 로컬 경기)과 기다리던 경기 시작을 버린다.</summary>
        private void ClearMatchView()
        {
            _pendingBegin = null;
            Selection.Deselect();
            // 남은 연출이 끝나며 이전 경기 화면을 다시 걸지 않게(ApplyView) 버린다.
            presenter.Clear();
            MatchId++;
            SetLocal(null);
            Game = null;
        }

        private void OnOnlineMatchStarted(GameController game, Team team)
        {
            BeginGame(game);
            string opponent = _online.PlayerOf(team == Team.Player1 ? Team.Player2 : Team.Player1)?.Nickname ?? "상대";
            ReportFailure($"경기 시작: {opponent} 님과 대전 ({(team == Team.Player1 ? "PLAYER 1" : "PLAYER 2")})");
        }

        /// <summary>서버 연결이 끊겼다. 경기가 끝나 닫힌 것이면 안내(message) 없이 화면만 갱신한다.</summary>
        private void OnOnlineClosed(string message)
        {
            if (message != null)
                ReportFailure(message);
            StatusChanged?.Invoke();
        }

        #endregion

        private T CreateChild<T>(string childName) where T : Component
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }
    }
}
