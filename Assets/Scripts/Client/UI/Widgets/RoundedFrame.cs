using MiniChess.Client.Common;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// Image 를 둥근 사각형(채움) 또는 둥근 테두리로 그린다. Image 가 있는 오브젝트에 붙이고 Image Color 로 색을 정한다.
    ///   Radius    : 모서리 반지름(UI 픽셀). Circle 을 켜면 짧은 변의 절반(정사각형이면 원).
    ///   Thickness : 0 이면 채움, 0 보다 크면 그 두께의 테두리만(가운데 비움).
    /// 모양 그림을 코드로 만들어 9-slice 로 늘려 그리므로 크기가 바뀌어도 둥글기/두께가 유지되고, 기본 UI 셰이더를 그대로 쓴다.
    /// 그림(RoundedSprite)은 Image.overrideSprite 로만 넣어 저장되지 않으며(Source Image 는 비워 둔다), 같은 모양끼리 공유한다.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    [DisallowMultipleComponent]
    public class RoundedFrame : MonoBehaviour
    {
        [Tooltip("켜면 반지름을 짧은 변의 절반으로(정사각형이면 원).")]
        [SerializeField] private bool circle;

        [Tooltip("모서리 반지름(UI 픽셀).")]
        [SerializeField, Min(0f)] private float radius = 6f;

        [Tooltip("0 이면 채움, 0 보다 크면 그 두께의 테두리만 남기고 가운데를 비운다(UI 픽셀).")]
        [SerializeField, Min(0f)] private float thickness = 1.5f;

        private Image _image;

        public float Radius
        {
            get => radius;
            set { radius = Mathf.Max(0f, value); Apply(); }
        }

        public float Thickness
        {
            get => thickness;
            set { thickness = Mathf.Max(0f, value); Apply(); }
        }

        private void OnEnable()
        {
            Apply();
        }

        private void OnDisable()
        {
            if (_image != null)
                _image.overrideSprite = null;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (circle)
                Apply();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            Apply();
        }
#endif

        private void Apply()
        {
            if (_image == null)
                _image = GetComponent<Image>();
            if (_image == null || !isActiveAndEnabled)
                return;

            Vector2 size = ((RectTransform)transform).rect.size;
            float r = circle ? Mathf.Min(size.x, size.y) * 0.5f : radius;

            _image.overrideSprite = RoundedSprite.Get(Mathf.Max(1, Mathf.RoundToInt(r)), Mathf.RoundToInt(thickness * 4f));
            _image.type = Image.Type.Sliced;
            _image.fillCenter = true;
            _image.pixelsPerUnitMultiplier = 1f;
        }
    }
}
