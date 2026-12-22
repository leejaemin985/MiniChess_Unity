using System;
using System.Collections;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.Events;
using MiniChess.Core.State;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 상태이상 설명 창, 실패 이유/점령 알림 토스트, 경기 종료 패널, 로컬 경기 설정 창(LocalSettingsPanelView). 위 정보 바(TopBar)와 아래 유닛 패널(UnitInfoPanel), 배치 전 캐릭터 선택 화면(CharacterSelect), 시작 화면 로비(LobbyScreen: 방 목록, 대기방)는 프리팹으로 띄운다.
    /// GameSession 이벤트를 받아 상태를 다시 그리고, 버튼 입력은 GameSession 에 요청한다.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        /// <summary>경기 종료 화면의 RESTART / 설정 버튼 배치.</summary>
        private const float GameOverButtonY = -80f;
        private const float GameOverButtonHeight = 100f;
        private const float GameOverButtonGap = 20f;
        private const float RestartWidth = 320f;
        private const float SettingsWidth = 200f;

        /// <summary>토스트의 캔버스 정렬 순서. 로비 프리팹(5)보다 위, 로컬 경기 설정 창(100)보다 아래.</summary>
        private const int ToastSortingOrder = 50;

        [SerializeField] private float toastDuration = 1.5f;

        private GameSession _session;
        private Func<Team, Color> _teamColor;

        private Canvas _canvas;
        private BoardCameraRig _cameraRig;
        private RectTransform _top;
        private RectTransform _bottom;
        private RectTransform _info;
        private CanvasGroup _toastGroup;
        private TextMeshProUGUI _toastText;
        private GameObject _gameOverPanel;
        private TextMeshProUGUI _gameOverText;
        private Button _restartButton;
        private Button _gameOverSettingsButton;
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
            if (_cameraRig == null || _canvas == null || Screen.height <= 0 || Screen.width <= 0)
                return;

            // 선택에 따라 카메라가 흔들리지 않도록 패널이 숨겨진 동안에도 같은 공간을 확보한다.
            Rect safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0)
                safe = new Rect(0, 0, Screen.width, Screen.height);
            var min = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            var max = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            Anchor(_info, min, max);
            Anchor(_top, new Vector2(min.x, max.y), max);
            Anchor(_bottom, min, new Vector2(max.x, min.y));
            float scale = _canvas.scaleFactor / Screen.height;
            _cameraRig.SetScreenInsets(1f - max.y + (_top == null ? 0f : _top.rect.height * scale),
                min.y + (_bottom == null ? 0f : _bottom.rect.height * scale));
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            if (rect == null || (rect.anchorMin == min && rect.anchorMax == max))
                return;
            rect.anchorMin = min;
            rect.anchorMax = max;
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
            if (state == null)
            {
                // 온라인 상대를 기다리는 중.
                _gameOverPanel.SetActive(false);
                return;
            }

            AnnounceCapture(state);

            _gameOverPanel.SetActive(state.IsGameOver);
            if (state.IsGameOver)
            {
                _gameOverText.text = state.Winner.HasValue ? $"{TeamLabel(state.Winner.Value)} WINS"
                    : state.EndReason == GameEndReason.Aborted ? "NO CONTEST" : "DRAW";
                LayoutGameOverButtons();
            }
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

            float y = _bottom != null && _bottom.gameObject.activeInHierarchy
                ? _bottom.rect.height + 22f + Screen.safeArea.yMin / _canvas.scaleFactor : 240f;
            ((RectTransform)_toastGroup.transform).anchoredPosition = new Vector2(0f, y);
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

            TopBarView topBar = CreatePrefabPanel<TopBarView>(TopBarView.ResourcePath);
            if (topBar != null)
            {
                _top = topBar.Bar;
                BattleInfoView battleInfo = BattleInfoView.Create(root, _session, _teamColor,
                    _session.Content.Lobby.Statuses, new Vector2(-24f, -_top.rect.height - 16f));
                _info = (RectTransform)battleInfo.transform;
                topBar.Bind(_session, _teamColor);
                topBar.InfoClicked += battleInfo.Toggle;
            }
            UnitInfoPanel unitInfo = CreatePrefabPanel<UnitInfoPanel>(UnitInfoPanel.ResourcePath);
            if (unitInfo != null)
            {
                _bottom = unitInfo.Bottom;
                unitInfo.Bind(_session, _teamColor);
            }
            PlacementPanelView.Create(root, _session, _session.Placement);
            CreatePrefabPanel<CharacterSelectView>(CharacterSelectView.ResourcePath)?.Bind(_session);
            BuildToast(root);
            _localSettings = LocalSettingsPanelView.Create(transform, _session);
            BuildGameOverPanel(root);
            CreatePrefabPanel<LobbyScreenView>(LobbyScreenView.ResourcePath)?.Bind(_session, _localSettings.Open);
        }

        /// <summary>어두운 바탕 + 옅은 둥근 테두리 버튼(위 정보 바의 버튼과 같은 모양).</summary>
        private static Button CreateFramedButton(Transform parent, string name, string label, float fontSize, UnityEngine.Events.UnityAction onClick)
        {
            Button button = UiFactory.CreateButton(parent, name, label, HudPalette.ButtonFill, onClick);
            button.targetGraphic.gameObject.AddComponent<RoundedFrame>().Thickness = 0f;
            button.GetComponentInChildren<TextMeshProUGUI>().fontSize = fontSize;

            Image border = UiFactory.CreatePanel(button.transform, "Border", HudPalette.ButtonBorder);
            border.raycastTarget = false;
            UiFactory.Stretch(border.rectTransform);
            border.gameObject.AddComponent<RoundedFrame>().Thickness = 2f;
            border.transform.SetAsFirstSibling();
            return button;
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

        private void BuildGameOverPanel(Transform root)
        {
            Image overlay = UiFactory.CreatePanel(root, "GameOver", new Color(0f, 0f, 0f, 0.6f));
            UiFactory.Stretch(overlay.rectTransform);
            _gameOverPanel = overlay.gameObject;

            _gameOverText = UiFactory.CreateText(overlay.transform, "Result", 96f, TextAlignmentOptions.Center);
            UiFactory.Place(_gameOverText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1000f, 140f));
            _gameOverText.enableAutoSizing = true;
            _gameOverText.fontSizeMax = 96f;
            _gameOverText.fontStyle = FontStyles.Bold;

            _restartButton = UiFactory.CreateButton(overlay.transform, "Restart", "RESTART", HudPalette.Confirm, OnRestartClicked);
            UiFactory.Place((RectTransform)_restartButton.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, GameOverButtonY), new Vector2(RestartWidth, GameOverButtonHeight));

            // 로컬 경기에서만 RESTART 오른쪽에 설정 버튼을 띄운다(LayoutGameOverButtons).
            _gameOverSettingsButton = CreateFramedButton(overlay.transform, "LocalSettings", "설정", 36f, _localSettings.Open);
            UiFactory.Place((RectTransform)_gameOverSettingsButton.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, GameOverButtonY), new Vector2(SettingsWidth, GameOverButtonHeight));

            _gameOverPanel.SetActive(false);
        }

        /// <summary>
        /// 로컬이면 RESTART 와 설정 버튼을 한 묶음으로 가운데 정렬하고, 온라인이면 설정 버튼 없이 같은 자리의 버튼을 대기방으로 돌아가는 버튼으로 쓴다.
        /// </summary>
        private void LayoutGameOverButtons()
        {
            bool local = !_session.IsOnline;
            _gameOverSettingsButton.gameObject.SetActive(local);
            TextMeshProUGUI label = _restartButton.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
                label.text = local ? "RESTART" : "대기방으로";

            float restartX = 0f;
            if (local)
            {
                float left = -(RestartWidth + GameOverButtonGap + SettingsWidth) * 0.5f;
                restartX = left + RestartWidth * 0.5f;
                ((RectTransform)_gameOverSettingsButton.transform).anchoredPosition =
                    new Vector2(left + RestartWidth + GameOverButtonGap + SettingsWidth * 0.5f, GameOverButtonY);
            }

            ((RectTransform)_restartButton.transform).anchoredPosition = new Vector2(restartX, GameOverButtonY);
        }

        #endregion

        /// <summary>로컬은 새 경기, 온라인은 결과 화면을 닫고 대기방으로 간다(방에서 다시 준비하면 다음 경기).</summary>
        private void OnRestartClicked()
        {
            if (_session.IsOnline)
                _session.ShowRoom();
            else
                _session.StartNewGame();
        }
    }
}
