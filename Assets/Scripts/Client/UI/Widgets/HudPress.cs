using MiniChess.Client.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>전투 버튼의 안쪽 명암. 버튼 영역이나 레이아웃은 고정하고, 손을 뗀 뒤 여운만 짧게 남긴다.</summary>
    internal sealed class HudPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private HudAccent _light;
        private int? _pointer;
        private float _release;

        internal static void Attach(Button button)
        {
            var press = button.gameObject.AddComponent<HudPress>();
            press._light = HudAccent.Wash(button.transform, new Color(1f, 0.88f, 0.68f, 0.37f),
                new Color(1f, 0.96f, 0.88f, 0.12f));
            press._light.enabled = false;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || _pointer.HasValue || _light == null)
                return;

            _pointer = e.pointerId;
            _light.enabled = true;
            _light.canvasRenderer.SetAlpha(1f);
        }

        public void OnPointerExit(PointerEventData e) => OnPointerUp(e);

        public void OnPointerUp(PointerEventData e)
        {
            if (_pointer != e.pointerId)
                return;
            _pointer = null;
            _release = Time.unscaledTime;
        }

        private void Update()
        {
            if (!_light.enabled || _pointer.HasValue)
                return;
            float t = Mathf.Clamp01((Time.unscaledTime - _release) / 0.18f);
            _light.canvasRenderer.SetAlpha(1f - Ease.OutQuad(t));
            if (t >= 1f)
                _light.enabled = false;
        }

        private void OnDisable()
        {
            _pointer = null;
            if (_light != null)
                _light.enabled = false;
        }
    }
}
