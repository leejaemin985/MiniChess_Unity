using System;
using MiniChess.Client.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 전투 HUD의 마우스 오버와 길게 누르기를 연결한다. 비활성 버튼도 설명을 볼 수 있다.
    /// 레이캐스트를 받을 그래픽이 없으면 투명 이미지를 붙인다.
    /// </summary>
    public class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        private const float HoldSeconds = 0.38f;
        private PointerEventData _press;
        private float _started;

        public event Action Entered;
        public event Action Exited;
        public event Action Held;
        public event Action Tapped;

        /// <summary>target 에 붙이고(이미 있으면 그것을) 돌려준다.</summary>
        public static HoverRelay Attach(GameObject target)
        {
            if (target.TryGetComponent(out HoverRelay existing))
                return existing;

            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic == null)
            {
                var image = target.AddComponent<Image>();
                image.color = Color.clear;
                graphic = image;
            }

            graphic.raycastTarget = true;
            return target.AddComponent<HoverRelay>();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            // 터치 시작은 마우스 오버와 달리 짧은 탭일 수 있다. 사거리는 길게 누른 뒤에만 그린다.
            if (eventData.pointerId < 0)
                Entered?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData == _press)
                CancelPress();
            if (eventData.pointerId < 0)
                Exited?.Invoke();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            if (_press != eventData)
                CancelPress();
            _press = eventData;
            _started = Time.unscaledTime;
            if (Input.touchCount > 1)
                CancelPress();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_press != eventData)
                return;

            // 마지막 프레임이 누르기 기준을 막 넘었거나 터치가 취소됐을 때도 클릭 전에 판정한다.
            if (eventData.pointerCurrentRaycast.gameObject == null)
                CancelPress();
            else
                CheckHold();
            _press = null;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Tapped?.Invoke();
        }

        private void LateUpdate()
        {
            if (_press != null)
                CheckHold();
        }

        private void CheckHold()
        {
            float limit = BoardInput.DragThreshold;
            if (!_press.eligibleForClick || _press.dragging || Input.touchCount > 1 ||
                (_press.position - _press.pressPosition).sqrMagnitude > limit * limit)
            {
                CancelPress();
                return;
            }

            if (Held != null && Time.unscaledTime - _started >= HoldSeconds)
            {
                CancelPress();
                Held.Invoke();
            }
        }

        // StandaloneInputModule은 같은 포인터의 Up 뒤 eligibleForClick을 보고 Button 클릭을 보낸다.
        internal void CancelPress()
        {
            if (_press != null)
                _press.eligibleForClick = false;
            _press = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                CancelPress();
        }

        private void OnDisable()
        {
            CancelPress();
            Exited?.Invoke();
        }
    }
}
