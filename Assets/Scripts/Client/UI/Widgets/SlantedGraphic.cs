using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 기울어진 둥근 사각형("/" 방향)을 그리는 UI. 그림을 채우거나(카드) 색만 채운다(배너, 빗금, 옅어지는 선).
    /// 영역(RectTransform)은 기울어진 모양 전체를 감싸는 크기다.
    /// 재질은 셰이더 MiniChess/UI/SlantedShape 를 쓰는 것(M_UI_Slanted)이어야 하고, 모양 값은 정점에 실어 보내므로 재질 하나를 모두 같이 쓴다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    [DisallowMultipleComponent]
    public class SlantedGraphic : MaskableGraphic
    {
        [Tooltip("채울 그림. 비우면 색만 채운다. 보일 영역은 코드(SetTexture)로 정한다.")]
        [SerializeField] private Texture texture;
        [Tooltip("위 끝이 아래 끝보다 오른쪽으로 밀린 거리(UI 픽셀). 0 이면 곧은 사각형.")]
        [SerializeField] private float slant = 24f;
        [Tooltip("모서리 반지름(UI 픽셀).")]
        [SerializeField, Min(0f)] private float radius;
        [Tooltip("오른쪽 끝의 채움 색. 왼쪽 끝은 Color 이고 그 사이를 잇는다.")]
        [SerializeField] private Color endColor = Color.white;
        [Tooltip("끄면 End Color 를 쓰지 않고 Color 로만 채운다.")]
        [SerializeField] private bool useEndColor;
        [Tooltip("아래쪽을 어둡게 덮을 높이(0~1, 전체 높이 대비). 글자를 올릴 자리.")]
        [SerializeField, Range(0f, 1f)] private float bottomShade;

        [Header("Border")]
        [Tooltip("테두리 두께(UI 픽셀). 0 이면 없다.")]
        [SerializeField, Min(0f)] private float borderWidth;
        [SerializeField] private Color borderTop = Color.white;
        [SerializeField] private Color borderBottom = Color.white;

        private Rect _uv = new Rect(0f, 0f, 1f, 1f);

        public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;

        /// <summary>채울 그림과 그 안에서 보일 영역(0~1). null 이면 색만 채운다.</summary>
        public void SetTexture(Texture value, Rect uv)
        {
            texture = value;
            _uv = uv;
            SetVerticesDirty();
            SetMaterialDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            RequestShapeChannels();
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            RequestShapeChannels();
        }

        /// <summary>모양 값을 싣는 정점 칸을 캔버스가 넘기게 한다(기본은 넘기지 않는다).</summary>
        private void RequestShapeChannels()
        {
            if (canvas != null)
            {
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1
                    | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f)
                return;

            AddCorner(mesh, rect, 0f, 0f);
            AddCorner(mesh, rect, 0f, 1f);
            AddCorner(mesh, rect, 1f, 1f);
            AddCorner(mesh, rect, 1f, 0f);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }

        private void AddCorner(VertexHelper mesh, Rect rect, float x, float y)
        {
            Vector2 half = rect.size * 0.5f;
            var fromCenter = new Vector2((x * 2f - 1f) * half.x, (y * 2f - 1f) * half.y);

            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = rect.center + fromCenter;
            Color fill = useEndColor && x > 0f ? endColor : color;
            // 정점 색의 투명도는 도형 전체(테두리 포함)에 걸리는 몫(CanvasGroup)으로 비워 두고, 채움 투명도는 따로 싣는다.
            vertex.color = new Color(fill.r, fill.g, fill.b, 1f);
            vertex.uv0 = new Vector4(_uv.x + _uv.width * x, _uv.y + _uv.height * y, fill.a);
            vertex.uv1 = new Vector4(fromCenter.x, fromCenter.y, half.x, half.y);
            vertex.uv2 = new Vector4(slant * 0.5f, radius, borderWidth, bottomShade);
            vertex.uv3 = ToShaderColor(y > 0f ? borderTop : borderBottom);
            mesh.AddVert(vertex);
        }

        /// <summary>정점 색과 달리 다른 정점 칸의 색은 캔버스가 색 공간을 바꿔 주지 않아 직접 바꾼다.</summary>
        private static Vector4 ToShaderColor(Color value) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? value.linear : value;
    }
}
