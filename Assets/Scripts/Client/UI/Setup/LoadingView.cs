using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 경기 자원(맵, 캐릭터)을 받는 동안 화면 전체를 덮고 진행률을 보인다(GameSession.IsPreparing). 로비와 배치 화면보다 위, 토스트보다 아래에 뜬다.
    /// 받지 못했으면 다시 시도와 로비로 이동 버튼을 보인다. 문구는 LoadingText.
    /// </summary>
    public class LoadingView : MonoBehaviour
    {
        private const int SortingOrder = 40;
        private const float BarWidth = 640f;
        private const float BarHeight = 12f;

        private static readonly Color Background = new Color32(0x12, 0x11, 0x18, 0xFF);

        private GameSession _session;
        private GameObject _screen;
        private GameObject _progress;
        private GameObject _failure;
        private RectTransform _fill;
        private TextMeshProUGUI _percent;

        /// <summary>지금까지 보인 진행률. 받을 것이 중간에 늘어도 막대가 뒤로 가지 않게 한다.</summary>
        private float _shown;

        public static LoadingView Create(Transform parent, GameSession session)
        {
            Canvas canvas = UiFactory.CreateCanvas(parent, "LoadingScreen");
            canvas.sortingOrder = SortingOrder;
            var view = canvas.gameObject.AddComponent<LoadingView>();
            view.Build(canvas.transform);
            view.Bind(session);
            return view;
        }

        private void Bind(GameSession session)
        {
            _session = session;
            _session.StateChanged += Refresh;
            _session.StatusChanged += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session == null)
                return;

            _session.StateChanged -= Refresh;
            _session.StatusChanged -= Refresh;
        }

        private void Update()
        {
            if (_screen.activeSelf && _progress.activeSelf)
                ShowProgress(Mathf.Max(_shown, _session.ContentProgress));
        }

        private void Refresh()
        {
            bool visible = _session.IsPreparing;
            if (visible && !_screen.activeSelf)
                ShowProgress(0f);

            _screen.SetActive(visible);
            _failure.SetActive(_session.HasContentFailed);
            _progress.SetActive(!_session.HasContentFailed);
        }

        private void ShowProgress(float progress)
        {
            _shown = progress;
            _fill.sizeDelta = new Vector2(BarWidth * progress, BarHeight);
            _percent.text = LoadingText.Percent(progress);
        }

        private void Build(Transform root)
        {
            Image background = UiFactory.CreatePanel(root, "Screen", Background);
            UiFactory.Stretch(background.rectTransform);
            _screen = background.gameObject;

            var center = new Vector2(0.5f, 0.5f);
            RectTransform progress = UiFactory.CreateRect(_screen.transform, "Progress");
            UiFactory.Stretch(progress);
            _progress = progress.gameObject;
            AddText(progress, "Title", LoadingText.Title, 44f, 70f);
            Image bar = UiFactory.CreatePanel(progress, "Bar", HudPalette.ApEmpty);
            UiFactory.Place(bar.rectTransform, center, Vector2.zero, new Vector2(BarWidth, BarHeight));
            Image fill = UiFactory.CreatePanel(bar.transform, "Fill", HudPalette.ApFilled);
            UiFactory.Place(fill.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, BarHeight));
            _fill = fill.rectTransform;
            _percent = AddText(progress, "Percent", string.Empty, 32f, -50f);

            RectTransform failure = UiFactory.CreateRect(_screen.transform, "Failure");
            UiFactory.Stretch(failure);
            _failure = failure.gameObject;
            AddText(failure, "Message", LoadingText.Failed, 38f, 90f);
            Button retry = UiFactory.CreateButton(failure, "Retry", LoadingText.Retry, HudPalette.Confirm, () => _session.RetryContent());
            UiFactory.Place((RectTransform)retry.transform, center, new Vector2(-170f, -70f), new Vector2(310f, 96f));
            Button leave = UiFactory.CreateButton(failure, "Leave", LoginProfile.Practice ? ResultText.ToStart : LoadingText.Leave, HudPalette.ButtonFill, () => _session.ReturnToLobby());
            UiFactory.Place((RectTransform)leave.transform, center, new Vector2(170f, -70f), new Vector2(310f, 96f));
        }

        private static TextMeshProUGUI AddText(Transform parent, string name, string value, float size, float y)
        {
            TextMeshProUGUI text = UiFactory.CreateText(parent, name, size, TextAlignmentOptions.Center);
            text.text = value;
            UiFactory.Place(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(960f, 120f));
            return text;
        }
    }
}
