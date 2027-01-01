using System;
using System.Collections;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 전투 정보 창, 실패 이유/점령 알림 토스트, 경기 자원을 받는 동안의 로딩 화면(LoadingView), 로컬 경기 설정 창(LocalSettingsPanelView). 위 정보 바와 턴 종료 버튼(TopBar), 전투 메뉴와 기권 확인 창(BattleMenu), 결과 화면(ResultScreen), 아래 유닛 패널(UnitInfoPanel), 배치 패널(PlacementPanel), 배치 전 캐릭터 선택 화면(CharacterSelect), 시작 화면 로비(LobbyScreen: 방 목록, 대기방)는 프리팹으로 띄운다.
    /// GameSession 이벤트를 받아 상태를 다시 그리고, 버튼 입력은 GameSession 에 요청한다.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        /// <summary>위 정보 바(TopBar 프리팹의 Bar)와 하단 HUD(UnitInfoPanel, PlacementPanel 프리팹의 Bottom, 둘이 같다) 높이. 보드 카메라가 그 사이에 보드를 맞춘다.</summary>
        private const float TopBarHeight = 150f;
        private const float BottomHudHeight = 527f;

        /// <summary>전투 정보 창의 위쪽 끝. 위 정보 바의 버튼 바로 아래.</summary>
        private const float BattleInfoTop = 112f;

        /// <summary>토스트의 캔버스 정렬 순서. 로비 프리팹(5)보다 위, 로컬 경기 설정 창(100)보다 아래.</summary>
        private const int ToastSortingOrder = 50;

        [SerializeField] private float toastDuration = 1.5f;

        private GameSession _session;
        private Func<Team, Color> _teamColor;

        private Canvas _canvas;
        private BoardCameraRig _cameraRig;
        private CanvasGroup _toastGroup;
        private TextMeshProUGUI _toastText;
        private LocalSettingsPanelView _localSettings;
        private Coroutine _toastRoutine;
        /// <summary>점령을 알린 경기(GameSession.MatchId). 온라인은 상태마다 GameState 객체가 새로 만들어지므로 번호로 비교한다.</summary>
        private int _captureAnnouncedFor = -1;

        public void Initialize(GameSession session, Func<Team, Color> teamColor)
        {
            Unbind();

            _session = session;
            _teamColor = teamColor;

            if (_canvas == null)
                Build();

            _session.StateChanged += Refresh;
            _session.StatusChanged += Refresh;
            _session.ActionFailed += ShowToast;

            if (_session.State != null)
                Refresh();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        /// <summary>화면 크기가 바뀌어도(창 크기, 회전) 보드가 HUD 사이에 들어오도록 카메라에 가림 비율을 알린다.</summary>
        private void LateUpdate()
        {
            if (_cameraRig == null)
                _cameraRig = FindObjectOfType<BoardCameraRig>();
            if (_cameraRig == null || _canvas == null || Screen.height <= 0)
                return;

            float scale = _canvas.scaleFactor / Screen.height;
            _cameraRig.SetScreenInsets(TopBarHeight * scale, BottomHudHeight * scale);
        }

        private void Unbind()
        {
            if (_session == null)
                return;

            _session.StateChanged -= Refresh;
            _session.StatusChanged -= Refresh;
            _session.ActionFailed -= ShowToast;
        }

        #region Refresh

        private void Refresh()
        {
            GameState state = _session.State;
            // null 이면 온라인 상대를 기다리는 중.
            if (state != null)
                AnnounceCapture(state);
        }

        /// <summary>점령이 완료되면 한 번 토스트로 알린다(진행도는 TopBar 가 보여준다).</summary>
        private void AnnounceCapture(GameState state)
        {
            CaptureState capture = state.Capture;
            if (!capture.CapturedBy.HasValue || _captureAnnouncedFor == _session.MatchId)
                return;

            _captureAnnouncedFor = _session.MatchId;
            ShowToast($"{TeamLabel(capture.CapturedBy.Value)} CAPTURED  -  {CaptureText.Reward(capture.Reward)}");
        }

        /// <summary>"PLAYER 1", 봇 팀이면 "PLAYER 2 (BOT)".</summary>
        private string TeamLabel(Team team)
        {
            string label = TeamText.Name(team);
            return _session.IsBot(team) ? $"{label} (BOT)" : label;
        }

        #endregion

        #region Toast

        private void ShowToast(string message)
        {
            if (_toastRoutine != null)
                StopCoroutine(_toastRoutine);

            _toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            _toastText.text = message;
            _toastGroup.alpha = 1f;

            yield return new WaitForSeconds(toastDuration);

            const float fadeTime = 0.3f;
            for (float t = 0f; t < fadeTime; t += Time.deltaTime)
            {
                _toastGroup.alpha = 1f - t / fadeTime;
                yield return null;
            }

            _toastGroup.alpha = 0f;
            _toastRoutine = null;
        }

        #endregion

        #region Build

        private void Build()
        {
            UiFactory.EnsureEventSystem();
            Canvas canvas = UiFactory.CreateCanvas(transform, "HudCanvas");
            _canvas = canvas;
            Transform root = canvas.transform;

            // 전투 정보 창은 전투 메뉴에서 연다. 상태 설명은 로비 자원에서 읽는다.
            BattleInfoView battleInfo = BattleInfoView.Create(root, _session, _teamColor,
                _session.Content.Lobby.Statuses, new Vector2(-24f, -BattleInfoTop));

            TopBarView topBar = CreatePrefabPanel<TopBarView>(TopBarView.ResourcePath);
            topBar?.Bind(_session);
            BindBattleMenu(topBar, battleInfo);
            CreatePrefabPanel<UnitInfoPanel>(UnitInfoPanel.ResourcePath)?.Bind(_session, _teamColor);
            CreatePrefabPanel<PlacementPanelView>(PlacementPanelView.ResourcePath)?.Bind(_session);
            CreatePrefabPanel<CharacterSelectView>(CharacterSelectView.ResourcePath)?.Bind(_session);
            CreatePrefabPanel<VersusView>(VersusView.ResourcePath)?.Bind(_session);
            BuildToast(root);
            LoadingView.Create(transform, _session);
            _localSettings = LocalSettingsPanelView.Create(transform, _session);
            CreatePrefabPanel<ResultView>(ResultView.ResourcePath)?.Bind(_session);
            CreatePrefabPanel<LobbyScreenView>(LobbyScreenView.ResourcePath)?.Bind(_session, _localSettings.Open);
        }

        /// <summary>상단 바의 메뉴 버튼으로 전투 메뉴를 열고, 고른 항목을 잇는다. 설정의 실제 기능은 아직 없어 안내만 띄운다.</summary>
        private void BindBattleMenu(TopBarView topBar, BattleInfoView battleInfo)
        {
            BattleMenuView menu = CreatePrefabPanel<BattleMenuView>(BattleMenuView.ResourcePath);
            if (menu == null || topBar == null)
                return;

            menu.Bind(_session);
            topBar.MenuClicked += () => menu.Open(topBar.MenuButtonRight);
            menu.OpenChanged += topBar.SetMenuOpen;
            menu.InfoSelected += battleInfo.Open;
            menu.SettingsSelected += () => ShowToast(BattleMenuText.SettingsNotReady);
            menu.SurrenderConfirmed += () => _session.TrySurrender();
        }

        /// <summary>Resources 의 패널 프리팹을 띄운다. 프리팹은 자체 캔버스라 HUD 캔버스 밖(Hud 오브젝트 아래)에 둔다. 없으면 null.</summary>
        private T CreatePrefabPanel<T>(string resourcePath) where T : Component
        {
            var prefab = Resources.Load<T>(resourcePath);
            if (prefab == null)
            {
                Debug.LogError($"[HudView] 패널 프리팹(Resources/{resourcePath})이 없음");
                return null;
            }

            return Instantiate(prefab, transform);
        }

        private void BuildToast(Transform root)
        {
            Image background = UiFactory.CreatePanel(root, "Toast", new Color(0f, 0f, 0f, 0.7f));
            background.raycastTarget = false;
            UiFactory.Place(background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 240f), new Vector2(700f, 70f));

            // 화면을 다 덮는 로비(프리팹 캔버스) 위에도 보이게 따로 정렬한다(로컬 경기 설정 창보다는 아래).
            var canvas = background.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = ToastSortingOrder;

            _toastGroup = background.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;

            _toastText = UiFactory.CreateText(background.transform, "Text", 34f, TextAlignmentOptions.Center);
            UiFactory.Stretch(_toastText.rectTransform);
        }

        #endregion
    }
}
