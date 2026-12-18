using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// 둥근 사각형(채움) 또는 둥근 테두리 그림을 코드로 만든다. 9-slice 테두리가 들어 있어 크기가 바뀌어도 둥글기/두께가 유지된다.
    /// UI 는 RoundedFrame(Image), 월드 공간은 SpriteRenderer(drawMode Sliced)가 쓴다. 같은 모양끼리 그림을 공유한다.
    /// </summary>
    public static class RoundedSprite
    {
        /// <summary>그림 1 픽셀 = UI 1 단위가 되도록 캔버스 기준(100)과 맞춘다.</summary>
        private const float PixelsPerUnit = 100f;

        private static readonly Dictionary<(int Radius, int Thickness), Sprite> Cache = new Dictionary<(int, int), Sprite>();

        /// <summary>
        /// 둥근 모양 그림. SpriteRenderer 에 쓸 때는 drawMode 를 Sliced 로 두고 size 로 크기를 정한다.
        /// 그림 1 픽셀 = 0.01 월드 단위이므로, 월드 크기 0.3 인 판에 radius 6 이면 UI 의 30 픽셀 판에 radius 6 과 같은 비율이 된다.
        /// </summary>
        /// <param name="radius">모서리 반지름(픽셀).</param>
        /// <param name="thickness">0 이면 채움, 0 보다 크면 그 두께(픽셀)의 테두리만.</param>
        public static Sprite GetShape(float radius, float thickness)
        {
            return Get(Mathf.Max(1, Mathf.RoundToInt(radius)), Mathf.RoundToInt(Mathf.Max(0f, thickness) * 4f));
        }

        /// <param name="r">모서리 반지름(픽셀).</param>
        /// <param name="thicknessQuarter">테두리 두께 × 4(0 이면 채움). 0.25 픽셀 단위로 공유한다.</param>
        public static Sprite Get(int r, int thicknessQuarter)
        {
            if (Cache.TryGetValue((r, thicknessQuarter), out Sprite cached) && cached != null)
                return cached;

            // 모서리(r + 1) 양쪽 + 늘어나는 가운데 1 픽셀.
            int border = r + 1;
            int size = border * 2 + 1;
            float half = size * 0.5f;
            float thicknessPixels = thicknessQuarter / 4f;

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"RoundedSprite r{r} t{thicknessPixels}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float d = RoundedRectDistance(p, new Vector2(half, half), r);

                    // 바깥선 안쪽만, 두께가 있으면 바깥선에서 thickness 이내만(1 픽셀 부드럽게).
                    float alpha = Mathf.Clamp01(0.5f - d);
                    if (thicknessPixels > 0f)
                        alpha *= Mathf.Clamp01(0.5f + d + thicknessPixels);

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;

            Cache[(r, thicknessQuarter)] = sprite;
            return sprite;
        }

        /// <summary>중심 기준 p 에서 반크기 halfSize, 모서리 반지름 r 인 둥근 사각형까지의 부호 거리(안쪽이 음수).</summary>
        private static float RoundedRectDistance(Vector2 p, Vector2 halfSize, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize + new Vector2(r, r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }
    }
}
