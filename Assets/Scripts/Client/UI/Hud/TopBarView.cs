using System;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using MiniChess.Core.Turns;
using MiniChess.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 화면 위 정보 바(프리팹 Resources/UI/TopBar): 왼쪽에 라운드와 누구 턴인지, 그 아래 남은 턴 시간 게이지, 오른쪽에 메뉴 버튼과 턴 종료 버튼.
    /// 배치 단계에는 라운드 대신 게임 이름을, 제목 아래에 할 일 안내를, 턴 종료 대신 배치 완료 버튼을 보인다(ApplyPhaseLayout).
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// 팀 AP 는 여기 두지 않는다(내 팀 AP 는 하단 AP 게이지, 상대 AP 는 전투 정보 창).
    /// 시간 게이지는 제한 시간이 있을 때(온라인)만 보이고, 초 숫자는 마지막 lastSeconds 초에만 보인다.
    /// 서버는 남은 시간만 보내므로 턴이 바뀐 뒤 처음 받은 남은 시간을 그 턴의 전체 시간으로 삼는다(턴 도중 재접속하면 그때부터 가득 찬 게이지).
    /// 온라인이면 오른쪽 버튼 아래에 상대 닉네임을 보이고(코드로 만든다), 누르면 PlayerId 태그(닉네임#K7M2)를 보였다 숨긴다.
    /// 닉네임은 겹칠 수 있어, 보는 사람이 원할 때 태그로 같은 사람인지 알아보게 한다. 턴 표시도 상대를 닉네임으로 부른다("홍길동 턴").
    /// </summary>
    public class TopBarView : MonoBehaviour
    {
        public const string ResourcePath = "UI/TopBar";

        [SerializeField] private TMP_Text roundText;
        [SerializeField] private TMP_Text turnText;

        [Header("Turn Timer")]
        [Tooltip("시간 게이지 묶음(배경 포함). 제한 시간이 없으면 숨긴다.")]
        [SerializeField] private GameObject timeGauge;
        [Tooltip("남은 시간 비율만큼 가로로 채워지는 막대(앵커로 늘린다).")]
        [SerializeField] private Image timeFill;
        [Tooltip("남은 초. 마지막 lastSeconds 초에만 보인다.")]
        [SerializeField] private TMP_Text timeText;
        [SerializeField, Min(0)] private int lastSeconds = 5;
        [SerializeField] private Color timeColor = new Color(0.92f, 0.8f, 0.49f);
        [Tooltip("마지막 lastSeconds 초의 게이지/숫자 색.")]
        [SerializeField] private Color urgentColor = new Color(1f, 0.42f, 0.36f);

        [Tooltip("전투 메뉴(BattleMenuView: 전투 정보, 설정, 기권)를 여는 버튼.")]
        [SerializeField] private Button menuButton;
        [SerializeField] private Image menuBorder;
        [SerializeField] private Color menuBorderColor = new Color32(0x8E, 0x7F, 0x88, 0xFF);
        [Tooltip("메뉴가 열려 있는 동안의 메뉴 버튼 테두리 색.")]
        [SerializeField] private Color menuOpenBorderColor = new Color32(0xF0, 0xD0, 0x9A, 0xFF);
        [SerializeField] private Button endTurnButton;
        [Tooltip("누를 수 없으면 턴 종료 버튼 전체를 흐리게 한다.")]
        [SerializeField] private CanvasGroup endTurnGroup;

        [Header("Setup (배치 단계)")]
        [Tooltip("배치 단계에만 보이는 것: 깃발, 게임 이름, 제목, 안내 줄, 배치 완료 버튼.")]
        [SerializeField] private GameObject[] setupOnly = Array.Empty<GameObject>();
        [Tooltip("배치 단계에는 숨기는 것: 깃발, 라운드와 그 옆 선, 누구 턴인지, 턴 종료 버튼.")]
        [SerializeField] private GameObject[] hiddenInSetup = Array.Empty<GameObject>();
        [SerializeField] private TMP_Text setupTitleText;
        [SerializeField] private TMP_Text setupGuideText;
        [SerializeField] private Button placeButton;
        [Tooltip("아직 완료할 수 없으면 배치 완료 버튼 전체를 흐리게 한다.")]
        [SerializeField] private CanvasGroup placeGroup;
        [Tooltip("배치 단계의 메뉴 버튼 자리와 크기. 배치 완료 버튼이 턴 종료 버튼보다 커서 거기에 맞춘다.")]
        [SerializeField] private Vector2 setupMenuPosition = new Vector2(-307f, -26f);
        [SerializeField] private Vector2 setupMenuSize = new Vector2(81f, 77f);

        private GameSession _session;
        private RectTransform _menuRect;
        private Vector2 _menuPosition;
        private Vector2 _menuSize;

        /// <summary>상대 닉네임(온라인, 오른쪽 위). 누르면 태그를 보였다 숨긴다.</summary>
        private TextMeshProUGUI _opponentText;

        /// <summary>상대 태그를 보이는지와 그 기준 경기(새 경기면 다시 숨긴다).</summary>
        private bool _showOpponentTag;
        private int _opponentMatchId = -1;

        /// <summary>시간 게이지의 기준(지금 턴의 전체 시간, 초)과 그 턴. 턴이 바뀌면 다시 잡는다.</summary>
        private float _turnTotal;
        private (GamePhase Phase, int Turn, Team Team)? _timedTurn;

        /// <summary>지금 보이는 초 숫자(-1 = 숨김). 첫 SetSeconds 가 꼭 적용되도록(프리팹의 기본 글자를 숨긴다) 처음에는 어느 값과도 다르게 둔다.</summary>
        private int _shownSeconds = int.MinValue;

        /// <summary>메뉴 버튼을 눌렀다.</summary>
        public event Action MenuClicked;

        /// <summary>메뉴 버튼의 오른쪽 끝(화면 오른쪽 기준, 왼쪽이 음수). 메뉴 창을 그 아래에 맞춰 편다.</summary>
        public float MenuButtonRight => _menuRect.anchoredPosition.x;

        public void Bind(GameSession session)
        {
            _session = session;

            _menuRect = (RectTransform)menuButton.transform;
            _menuPosition = _menuRect.anchoredPosition;
            _menuSize = _menuRect.sizeDelta;
            setupTitleText.text = PlacementText.Title;

            KoreanFont.ApplyToDefaultTexts(gameObject);
            menuButton.onClick.AddListener(() => MenuClicked?.Invoke());
            SetMenuOpen(false);
            endTurnButton.onClick.AddListener(() => _session.TryEndTurn());
            placeButton.onClick.AddListener(() => _session.Placement.Confirm());
            BuildOpponentName();
            _session.Placement.Changed += RefreshSetup;
            _session.StateChanged += Refresh;
            _session.StatusChanged += Refresh;
            Refresh();
            RefreshTimer();
        }

        /// <summary>메뉴가 열려 있는 동안 메뉴 버튼의 테두리를 밝힌다.</summary>
        public void SetMenuOpen(bool open)
        {
            menuBorder.color = open ? menuOpenBorderColor : menuBorderColor;
        }

        private void OnDestroy()
        {
            if (_session == null)
                return;

            _session.Placement.Changed -= RefreshSetup;
            _session.StateChanged -= Refresh;
            _session.StatusChanged -= Refresh;
        }

        private void Update()
        {
            RefreshTimer();
        }

        /// <summary>오른쪽 위(턴 종료 버튼 아래)에 상대 닉네임 칸을 만든다. 누르면 태그를 보였다 숨긴다.</summary>
        private void BuildOpponentName()
        {
            _opponentText = UiFactory.CreateText(turnText.transform.parent, "OpponentName", 30f, TextAlignmentOptions.Right);
            _opponentText.enableAutoSizing = true;
            _opponentText.fontSizeMin = 18f;
            _opponentText.fontSizeMax = 30f;
            _opponentText.raycastTarget = true;
            UiFactory.Place(_opponentText.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -104f), new Vector2(360f, 44f));

            var button = _opponentText.gameObject.AddComponent<Button>();
            button.targetGraphic = _opponentText;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                _showOpponentTag = !_showOpponentTag;
                RefreshOpponent();
            });
            _opponentText.gameObject.SetActive(false);
        }

        /// <summary>상대 닉네임 칸: 온라인에서 상대를 알 때만 보인다. 새 경기면 태그를 다시 숨긴다.</summary>
        private void RefreshOpponent()
        {
            MatchPlayer opponent = OpponentPlayer();
            _opponentText.gameObject.SetActive(opponent != null);
            if (opponent == null)
                return;

            if (_opponentMatchId != _session.MatchId)
            {
                _opponentMatchId = _session.MatchId;
                _showOpponentTag = false;
            }

            _opponentText.text = _showOpponentTag
                ? $"VS {opponent.Nickname}<color=#B8B8B8>#{PlayerIds.Tag(opponent.PlayerId)}</color>"
                : $"VS {opponent.Nickname}";
        }

        /// <summary>온라인 경기의 상대 플레이어. 로컬이거나, 아직 모르거나, 보이는 경기가 없으면(대기방, 지난 경기의 상대일 수 있다) null.</summary>
        private MatchPlayer OpponentPlayer()
        {
            Team? mine = _session.LocalTeam;
            if (!_session.IsOnline || !mine.HasValue || _session.State == null)
                return null;

            return _session.PlayerOf(TurnSystem.GetOpponent(mine.Value));
        }

        private void Refresh()
        {
            RefreshOpponent();
            GameState state = _session.State;
            // 이 화면에서 조작하지 않는 팀(봇, 온라인 상대)의 턴이거나 서버 결과 대기/행동 연출 중에는 턴을 끝낼 수 없다.
            bool canEndTurn = state != null && state.Phase == GamePhase.Battle && _session.IsLocallyControlled(state.CurrentTeam) && !_session.IsBusy;
            endTurnButton.interactable = canEndTurn;
            endTurnGroup.alpha = canEndTurn ? 1f : 0.45f;
            ApplyPhaseLayout(state != null && state.Phase == GamePhase.Setup && !state.IsGameOver);
            if (state == null)
                return;

            if (state.IsGameOver)
            {
                roundText.text = $"{Round(state)} 라운드";
                turnText.text = "경기 종료";
                return;
            }

            if (state.Phase == GamePhase.Lineup)
            {
                roundText.text = "편성";
                turnText.text = "편성";
                return;
            }

            if (state.Phase == GamePhase.Setup)
            {
                RefreshSetup();
                return;
            }

            roundText.text = $"{Round(state)} 라운드";
            turnText.text = $"{WhoseName(state.CurrentTeam)} 턴";
        }

        /// <summary>배치 단계와 그 밖의 단계에서 보이는 것과 자리를 바꾼다.</summary>
        private void ApplyPhaseLayout(bool setup)
        {
            foreach (GameObject item in setupOnly)
                item.SetActive(setup);
            foreach (GameObject item in hiddenInSetup)
                item.SetActive(!setup);

            _menuRect.anchoredPosition = setup ? setupMenuPosition : _menuPosition;
            _menuRect.sizeDelta = setup ? setupMenuSize : _menuSize;
        }

        /// <summary>배치 안내와 배치 완료 버튼. 온라인은 각자 동시에 배치하므로, 내 배치를 마치면 상대를 기다린다.</summary>
        private void RefreshSetup()
        {
            GameState state = _session.State;
            if (state == null || state.Phase != GamePhase.Setup)
                return;

            Team? placing = _session.GetPlacingTeam(state);
            bool isLocal = placing.HasValue && _session.IsLocallyControlled(placing.Value);
            setupGuideText.text = PlacementText.Guide(placing, isLocal, _session.SoleLocalTeam, _session.Placement.RequiredCount);

            bool canConfirm = _session.Placement.CanConfirm && !_session.IsBusy;
            placeButton.interactable = canConfirm;
            placeGroup.alpha = canConfirm ? 1f : 0.45f;
        }

        /// <summary>게이지는 매 프레임, 숫자는 1초 줄 때마다 다시 쓴다.</summary>
        private void RefreshTimer()
        {
            GameState state = _session?.State;
            float? left = _session?.TurnTimeLeft;
            bool visible = left.HasValue && state != null && !state.IsGameOver;
            timeGauge.SetActive(visible);
            if (!visible)
            {
                _timedTurn = null;
                SetSeconds(-1);
                return;
            }

            var turn = (state.Phase, state.TurnNumber, state.CurrentTeam);
            if (_timedTurn != turn)
            {
                _timedTurn = turn;
                _turnTotal = left.Value;
            }
            _turnTotal = Mathf.Max(_turnTotal, left.Value);

            int seconds = Mathf.CeilToInt(left.Value);
            bool urgent = seconds <= lastSeconds;
            RectTransform fill = timeFill.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(_turnTotal > 0f ? Mathf.Clamp01(left.Value / _turnTotal) : 0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            timeFill.color = urgent ? urgentColor : timeColor;
            SetSeconds(urgent ? seconds : -1);
        }

        private void SetSeconds(int seconds)
        {
            if (seconds == _shownSeconds)
                return;

            _shownSeconds = seconds;
            timeText.gameObject.SetActive(seconds >= 0);
            timeText.text = seconds.ToString();
            timeText.color = urgentColor;
        }

        /// <summary>표시할 라운드(코어 TurnSystem.RoundOf). 배치 단계에 경기가 끝났으면(라운드 0) 1 라운드로 보인다.</summary>
        private static int Round(GameState state) => Math.Max(1, TurnSystem.RoundOf(state.TurnNumber));

        /// <summary>"내"/"상대" 또는 "PLAYER n"(뒤에 "턴" 을 붙인다). 온라인이면 상대는 닉네임으로 부른다.</summary>
        private string WhoseName(Team team)
        {
            MatchPlayer opponent = OpponentPlayer();
            return opponent != null && opponent.Team == team ? opponent.Nickname : TeamText.Whose(team, _session.SoleLocalTeam);
        }
    }
}
