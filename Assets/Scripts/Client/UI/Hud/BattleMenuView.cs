using System;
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
    /// 전투 메뉴(프리팹 Resources/UI/BattleMenu): 상단 바의 메뉴 버튼 아래로 펼쳐지는 창. 전투 정보, 설정, 기권.
    /// 창 바깥 전체를 덮는 투명한 바탕(backdrop)이 있어, 바깥이나 메뉴 버튼을 다시 누르면 닫히기만 하고 그 뒤의 보드나 버튼은 눌리지 않는다.
    /// 항목을 누르면 닫고 알린다. 기권은 확인 창(SurrenderPopupView)을 거쳐 SurrenderConfirmed 로 알린다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다. 다 펼친 높이는 content 의 높이다.
    /// </summary>
    public class BattleMenuView : MonoBehaviour
    {
        public const string ResourcePath = "UI/BattleMenu";

        [SerializeField] private Button backdrop;
        [Tooltip("펼쳐지는 창. 위쪽에 붙어 있고 높이만 늘어난다.")]
        [SerializeField] private RectTransform window;
        [SerializeField] private CanvasGroup windowGroup;
        [Tooltip("창 안의 항목 묶음. 창이 덜 펼쳐진 동안에는 아래가 잘려 보인다.")]
        [SerializeField] private RectTransform content;

        [Header("Items")]
        [SerializeField] private Button infoButton;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private Button settingsButton;
        [SerializeField] private TMP_Text settingsText;
        [SerializeField] private Button surrenderButton;
        [SerializeField] private TMP_Text surrenderText;
        [Tooltip("기권할 수 없을 때 항목 전체를 흐리게 한다.")]
        [SerializeField] private CanvasGroup surrenderGroup;
        [SerializeField, Range(0f, 1f)] private float disabledAlpha = 0.35f;

        [SerializeField] private SurrenderPopupView surrenderPopup;

        [Header("Motion")]
        [SerializeField, Min(0.01f)] private float openSeconds = 0.16f;
        [SerializeField, Min(0.01f)] private float closeSeconds = 0.1f;
        [Tooltip("펼치기 시작할 때의 창 높이.")]
        [SerializeField, Min(0f)] private float startHeight = 40f;

        private GameSession _session;
        private bool _open;
        /// <summary>펼친 정도(0 닫힘 ~ 1 다 펼침).</summary>
        private float _progress;

        /// <summary>메뉴가 열리거나 닫히기 시작했다.</summary>
        public event Action<bool> OpenChanged;

        public event Action InfoSelected;
        public event Action SettingsSelected;

        /// <summary>확인 창에서 기권을 눌렀다.</summary>
        public event Action SurrenderConfirmed;

        public void Bind(GameSession session)
        {
            _session = session;

            KoreanFont.ApplyToDefaultTexts(gameObject);
            infoText.text = BattleMenuText.Info;
            settingsText.text = BattleMenuText.Settings;
            surrenderText.text = BattleMenuText.Surrender;

            backdrop.onClick.AddListener(Close);
            infoButton.onClick.AddListener(() => Select(InfoSelected));
            settingsButton.onClick.AddListener(() => Select(SettingsSelected));
            surrenderButton.onClick.AddListener(() => Select(surrenderPopup.Show));
            surrenderPopup.Bind();
            surrenderPopup.Confirmed += () => SurrenderConfirmed?.Invoke();

            _session.StateChanged += Refresh;
            backdrop.gameObject.SetActive(false);
            Apply();
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session != null)
                _session.StateChanged -= Refresh;
        }

        /// <summary>메뉴를 연다. 배치와 전투 중이 아니면 열지 않는다.</summary>
        /// <param name="right">창의 오른쪽 끝(화면 오른쪽 기준, 왼쪽이 음수). 메뉴 버튼의 자리가 단계마다 달라 버튼에 맞춘다.</param>
        public void Open(float right)
        {
            if (_open || !BattleMenuText.CanStayOpen(_session.State))
                return;

            window.anchoredPosition = new Vector2(right, window.anchoredPosition.y);
            SetOpen(true);
        }

        public void Close()
        {
            if (_open)
                SetOpen(false);
        }

        private void SetOpen(bool open)
        {
            _open = open;
            backdrop.gameObject.SetActive(open);
            // 접히는 동안에는 항목을 누를 수 없다.
            windowGroup.blocksRaycasts = open;
            OpenChanged?.Invoke(open);
        }

        private void Select(Action then)
        {
            Close();
            then?.Invoke();
        }

        private void Refresh()
        {
            GameState state = _session.State;
            if (!BattleMenuText.CanStayOpen(state))
                Close();

            bool hasLocalTeam = state != null && (_session.IsLocallyControlled(Team.Player1) || _session.IsLocallyControlled(Team.Player2));
            bool canSurrender = BattleMenuText.CanSurrender(state, hasLocalTeam);
            surrenderButton.interactable = canSurrender;
            surrenderGroup.alpha = canSurrender ? 1f : disabledAlpha;
            if (!canSurrender)
                surrenderPopup.Hide();
        }

        private void Update()
        {
            float target = _open ? 1f : 0f;
            if (Mathf.Approximately(_progress, target))
                return;

            _progress = Mathf.MoveTowards(_progress, target, Time.unscaledDeltaTime / (_open ? openSeconds : closeSeconds));
            Apply();
        }

        /// <summary>펼친 정도를 창의 높이와 투명도에 옮긴다. 내용은 늘어나지 않고 아래가 드러난다.</summary>
        private void Apply()
        {
            window.gameObject.SetActive(_progress > 0f);
            float height = Mathf.Lerp(startHeight, content.rect.height, Ease.OutCubic(_progress));
            window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            windowGroup.alpha = Mathf.Clamp01(_progress * 3f);
        }
    }
}
