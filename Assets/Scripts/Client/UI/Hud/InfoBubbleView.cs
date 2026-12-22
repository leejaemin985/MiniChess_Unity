using System;
using MiniChess.Client.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 하단 HUD 위에 고정해 사거리와 함께 읽는 설명 카드. 마우스 오버 설명은 입력을 통과시킨다.
    /// 고정한 카드는 다음 탭을 닫기에만 쓴다. 뒤쪽 칸이나 확정 버튼으로 탭이 넘어가지 않는다.
    /// </summary>
    public class InfoBubbleView : MonoBehaviour, IPointerClickHandler, ISubmitHandler, ICancelHandler
    {
        private Image _backdrop;
        private RectTransform _anchor;
        private RectTransform _card;
        private CanvasGroup _reveal;
        private Image _icon;
        private TMP_Text _heading;
        private TMP_Text _body;
        private TMP_Text _reason;
        private TMP_Text _close;
        private float _opened;
        private Action _onClose;

        public bool IsPinned => _onClose != null;

        public static InfoBubbleView Create(Transform parent)
        {
            Image backdrop = UiFactory.CreatePanel(parent, "Info Bubble", Color.clear);
            UiFactory.Stretch(backdrop.rectTransform);
            var view = backdrop.gameObject.AddComponent<InfoBubbleView>();
            view._backdrop = backdrop;
            view.Build();
            view.Hide();
            return view;
        }

        public void Show(RectTransform anchor, string heading, string body, Sprite icon, Color tint,
            string reason = null, Action onClose = null)
        {
            if (!gameObject.activeSelf)
                _opened = Time.unscaledTime;
            _anchor = anchor;
            _onClose = onClose;
            _backdrop.raycastTarget = IsPinned;
            _close.gameObject.SetActive(IsPinned);
            _heading.text = heading;
            _body.text = body;
            _reason.text = reason;
            _reason.gameObject.SetActive(!string.IsNullOrEmpty(reason));
            _icon.sprite = icon;
            _icon.color = tint;
            _icon.gameObject.SetActive(icon != null);
            float left = icon != null ? 164f : 30f;
            Inset(_heading, left, 10f, IsPinned ? 120f : 28f, 52f);
            Inset(_body, left, 62f, 28f, 88f);
            Inset(_reason, left, 150f, 28f, 40f);

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            PlaceCard();
            if (IsPinned && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void Hide()
        {
            Action onClose = _onClose;
            _onClose = null;
            gameObject.SetActive(false);
            onClose?.Invoke();
        }

        public void OnPointerClick(PointerEventData eventData) => Hide();
        public void OnSubmit(BaseEventData eventData) => Hide();
        public void OnCancel(BaseEventData eventData) => Hide();

        private void LateUpdate()
        {
            if (!_anchor.gameObject.activeInHierarchy || (IsPinned && Input.GetKeyDown(KeyCode.Escape)))
                Hide();
            else
                PlaceCard();
        }

        private void PlaceCard()
        {
            float t = Ease.OutCubic(Mathf.Clamp01((Time.unscaledTime - _opened) / 0.14f));
            _reveal.alpha = t;
            _card.sizeDelta = new Vector2(Mathf.Min(1008f, _anchor.rect.width - 48f),
                _reason.gameObject.activeSelf ? 202f : 168f);
            _card.position = _anchor.TransformPoint(_anchor.rect.center.x, _anchor.rect.yMax + 16f * t, 0f);
        }

        private void Build()
        {
            var fill = UiFactory.CreatePanel(transform, "Details", new Color32(28, 23, 43, 249));
            fill.raycastTarget = false;
            fill.gameObject.AddComponent<RoundedFrame>().Thickness = 0f;
            _card = fill.rectTransform;
            _card.pivot = new Vector2(0.5f, 0f);
            _reveal = fill.gameObject.AddComponent<CanvasGroup>();
            var border = UiFactory.CreatePanel(_card, "Rim", new Color32(248, 207, 132, 184));
            UiFactory.Stretch(border.rectTransform);
            border.raycastTarget = false;
            border.gameObject.AddComponent<RoundedFrame>().Thickness = 2f;

            _icon = UiFactory.CreatePanel(_card, "Art", Color.white);
            _icon.raycastTarget = false;
            _icon.preserveAspect = true;
            UiFactory.Place(_icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(120f, 120f));

            _heading = Label("Title", 38f, new Color32(248, 207, 132, 255));
            _heading.fontStyle = FontStyles.Bold;
            _body = Label("Description", 32f, new Color32(250, 246, 255, 255));
            _body.enableWordWrapping = true;
            _reason = Label("Unavailable", 28f, new Color32(255, 169, 144, 255));
            _close = UiFactory.CreateText(_card, "Close", 28f, TextAlignmentOptions.Center);
            _close.color = new Color32(208, 193, 235, 255);
            UiFactory.Place(_close.rectTransform, Vector2.one, new Vector2(-12f, -8f), new Vector2(100f, 56f));
            _close.text = "닫기";
        }

        private TMP_Text Label(string name, float size, Color color)
        {
            var label = UiFactory.CreateText(_card, name, size, TextAlignmentOptions.Left);
            label.color = color;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = 24f;
            return label;
        }

        private static void Inset(TMP_Text text, float left, float top, float right, float height)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
