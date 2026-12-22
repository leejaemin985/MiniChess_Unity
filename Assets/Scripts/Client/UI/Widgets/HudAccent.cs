using MiniChess.Client.Common;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>전투 패널에 쓰는 그라데이션, 마름모 문양과 AP 결정. 캔버스 크기에 맞춰 그리며 터치를 받지 않는다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class HudAccent : MaskableGraphic
    {
        private enum Shape { Wash, Band, Jewel, Crystal, Cost, Unavailable }
        private Shape _shape;
        private Color _top;

        private static HudAccent Create(Transform parent, Shape shape, Color tint)
        {
            RectTransform rect = UiFactory.CreateRect(parent, shape.ToString());
            UiFactory.Stretch(rect);
            var accent = rect.gameObject.AddComponent<HudAccent>();
            accent.raycastTarget = false;
            accent._shape = shape;
            accent.color = tint;
            if (parent.TryGetComponent<LayoutGroup>(out _))
                rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return accent;
        }

        public static HudAccent Wash(Transform parent, Color bottom, Color top)
        {
            var image = Create(parent, Shape.Wash, bottom);
            image._top = top;
            return image;
        }

        // 양끝으로 갈수록 사라지는 띠. 얇게 배치하면 구분선이 된다.
        public static HudAccent Band(Transform parent, Color tint) => Create(parent, Shape.Band, tint);

        public static HudAccent Jewel(Transform parent, Vector2 anchor, Vector2 at, float size, Color tint)
        {
            var diamond = Create(parent, Shape.Jewel, tint);
            var rect = diamond.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = at;
            rect.sizeDelta = new Vector2(size, size);
            return diamond;
        }

        public static HudAccent Crystal(Transform parent, bool cost = false) =>
            Create(parent, cost ? Shape.Cost : Shape.Crystal, Color.white);

        public static HudAccent Unavailable(Transform parent) =>
            Create(parent, Shape.Unavailable, new Color32(226, 219, 241, 255));

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 0f || r.height <= 0f)
                return;

            switch (_shape)
            {
                case Shape.Wash:
                    Strip(mesh, r, 0, 1, color, color, _top, _top);
                    break;
                case Shape.Band:
                    Color edge = color;
                    edge.a = 0f;
                    Strip(mesh, r, 0f, 0.32f, edge, color, edge, color);
                    Strip(mesh, r, 0.32f, 0.68f, color, color, color, color);
                    Strip(mesh, r, 0.68f, 1f, color, edge, color, edge);
                    break;
                case Shape.Jewel:
                    Diamond(mesh, r.center, r.width / 2f, color);
                    Diamond(mesh, r.center, r.width * 0.3f, new Color32(30, 23, 47, 255));
                    Diamond(mesh, r.center, r.width * 0.16f, color);
                    break;
                case Shape.Crystal:
                case Shape.Cost:
                    Color light = Color.Lerp(color, Color.white, color.a * 0.28f);
                    float bevel = Mathf.Min(0.26f, r.height * 0.39f / r.width);
                    if (_shape == Shape.Crystal)
                        Strip(mesh, r, 0f, 1f - bevel, color, color, light, light, bevel);
                    else
                    {
                        float step = (1f - bevel) / 3f;
                        for (int i = 0; i < 3; i++)
                            Strip(mesh, r, step * i, step * (i + 0.64f), color, color, light, light, bevel);
                    }
                    break;
                case Shape.Unavailable:
                    DrawLock(mesh, r);
                    break;
            }
        }

        private static void Strip(VertexHelper mesh, Rect r, float start, float end, Color a, Color b,
            Color c, Color d, float skew = 0f)
        {
            float l = r.xMin + r.width * start;
            float h = r.xMin + r.width * end;
            float shift = r.width * skew;
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector2(l, r.yMin), a, Vector2.zero);
            mesh.AddVert(new Vector2(l + shift, r.yMax), c, Vector2.zero);
            mesh.AddVert(new Vector2(h + shift, r.yMax), d, Vector2.zero);
            mesh.AddVert(new Vector2(h, r.yMin), b, Vector2.zero);
            Quad(mesh, i);
        }

        private static void Diamond(VertexHelper mesh, Vector2 p, float radius, Color tint)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(p + Vector2.left * radius, tint, Vector2.zero);
            mesh.AddVert(p + Vector2.up * radius, tint, Vector2.zero);
            mesh.AddVert(p + Vector2.right * radius, tint, Vector2.zero);
            mesh.AddVert(p + Vector2.down * radius, tint, Vector2.zero);
            Quad(mesh, i);
        }

        private void DrawLock(VertexHelper mesh, Rect r)
        {
            float size = r.width;
            var body = new Rect(r.xMin, r.yMin, size, size * 0.64f);
            Strip(mesh, body, 0f, 1f, color, color, color, color);
            var key = new Rect(r.center.x - size * 0.07f, r.yMin + size * 0.18f, size * 0.14f, size * 0.29f);
            var dark = new Color32(29, 24, 44, 255);
            Strip(mesh, key, 0f, 1f, dark, dark, dark, dark);
            for (int j = 0; j <= 12; j++)
            {
                float t = j * Mathf.PI / 12f;
                Vector2 dir = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                Vector2 center = r.center + Vector2.up * size * 0.07f;
                mesh.AddVert(center + dir * (size * 0.37f), color, Vector2.zero);
                mesh.AddVert(center + dir * (size * 0.24f), color, Vector2.zero);
                if (j > 0)
                    Quad(mesh, mesh.currentVertCount - 4, true);
            }
        }

        private static void Quad(VertexHelper mesh, int i, bool strip = false)
        {
            mesh.AddTriangle(i, i + 1, i + 2);
            if (strip)
                mesh.AddTriangle(i + 1, i + 3, i + 2);
            else
                mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
