using System;
using MiniChess.Client.Units;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 배치 중 칸에 놓인 캐릭터를 나타내는 동그란 얼굴: 바깥부터 그림자(고르면 빛), 팀 색 선, 흰 선, 얇은 어두운 선, 얼굴.
    /// 얼굴을 자르고 카메라를 보게 하는 일은 FaceBadge 가 한다. 화면에서 칸 가운데보다 조금 위에 겹쳐 보이게, 칸 중심에서 카메라 쪽으로 당겨 바닥에 묻히지 않게 띄운다.
    /// </summary>
    public class PlacementToken : MonoBehaviour
    {
        // 칸 한 변에 대한 비율.
        private const float FaceSize = 0.75f;
        private const float InnerRing = 0.02f;
        private const float OuterRing = 0.024f;

        /// <summary>흰 선 안쪽, 얼굴 위에 덧그리는 어두운 선의 폭. 마스크로 잘린 얼굴의 계단 같은 가장자리도 덮는다.</summary>
        private const float Keyline = 0.02f;

        /// <summary>화면에서 칸 가운데보다 위로 올리는 정도. 아래에 그림자가 보일 자리를 남긴다.</summary>
        private const float Lift = 0.045f;

        /// <summary>그림자와 빛 그림의 크기(토큰 지름의 배수). 이 밖으로는 번지지 않는다.</summary>
        private const float HaloScale = 1.45f;

        private const int Resolution = 256;

        private static readonly Color Player1Color = new Color(0.18f, 0.5f, 0.86f);
        private static readonly Color Player2Color = new Color(0.86f, 0.24f, 0.22f);
        private static readonly Color SelectedColor = new Color(0.15f, 0.54f, 0.92f);
        private static readonly Color ShadowColor = new Color(0.02f, 0.04f, 0.06f);
        private static readonly Color GlowColor = new Color(0.12f, 0.56f, 0.86f);
        private static readonly Color GlowRimColor = new Color(0.76f, 0.94f, 1f);
        private static readonly Color KeylineColor = new Color(0.09f, 0.06f, 0.1f);

        private static Sprite _shadowSprite;
        private static Sprite _glowSprite;
        private static Sprite _ringSprite;
        private static Sprite _edgeSprite;

        private Vector3 _cell;
        private Color _ringColor;
        private SpriteRenderer _ring;
        private SpriteRenderer _shadow;
        private SpriteRenderer _glow;

        /// <summary>토큰 지름(칸 한 변에 대한 비율).</summary>
        public const float Diameter = FaceSize + (InnerRing + OuterRing) * 2f;

        private float _radius;
        private float _lift;

        public static PlacementToken Create(Transform parent, string label, Sprite face, Team team, float cellSize)
        {
            var root = new GameObject($"Placement {label}");
            root.transform.SetParent(parent, false);
            var token = root.AddComponent<PlacementToken>();
            token._ringColor = team == Team.Player1 ? Player1Color : Player2Color;
            token._radius = Diameter * 0.5f * cellSize;
            token._lift = Lift * cellSize;

            // FaceBadge 의 정렬 그룹 안에서 그리는 순서: 그림자/빛 → 팀 색 선 → 흰 원(FaceBadge 테두리) → 얼굴 → 흰 선과 어두운 선.
            Transform badge = FaceBadge.Create(root.transform, face, Color.white, FaceSize * cellSize, InnerRing * cellSize).transform;
            token._shadow = CreateDisc(badge, "Shadow", ShadowSprite, Diameter * HaloScale * cellSize, -3);
            token._shadow.transform.localPosition += Vector3.down * (0.05f * cellSize);
            token._glow = CreateDisc(badge, "Glow", GlowSprite, Diameter * HaloScale * cellSize, -2);
            token._ring = CreateDisc(badge, "TeamRing", RingSprite, Diameter * cellSize, -1);
            CreateDisc(badge, "Edge", EdgeSprite, (FaceSize + InnerRing * 2f) * cellSize, 2);
            token.SetSelected(false);
            return token;
        }

        /// <summary>토큰을 놓을 칸의 중심(월드).</summary>
        public void SetCell(Vector3 cell)
        {
            _cell = cell;
            LateUpdate();
        }

        /// <summary>고른 캐릭터면 팀 색 선을 밝은 파랑으로 바꾸고 둘레에 빛을 번지게 한다.</summary>
        public void SetSelected(bool selected)
        {
            _ring.color = selected ? SelectedColor : _ringColor;
            _glow.enabled = selected;
            _shadow.enabled = !selected;
        }

        /// <summary>레이가 동그란 얼굴에 맞았는지. 맞으면 레이 위 거리.</summary>
        public bool TryPick(Ray ray, out float distance)
        {
            distance = Vector3.Dot(transform.position - ray.origin, ray.direction);
            return distance > 0f && (ray.GetPoint(distance) - transform.position).sqrMagnitude <= _radius * _radius;
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null)
                return;

            // 원의 아래 끝이 바닥 위에 오는 만큼 당긴다. 시선을 따라 당기므로 화면에서는 칸 가운데에 머문다.
            Vector3 toCell = (_cell - view.transform.position).normalized;
            float pull = _radius * Mathf.Abs(view.transform.up.y) / Mathf.Max(0.3f, -toCell.y);
            transform.position = _cell - toCell * (pull + 0.05f) + view.transform.up * _lift;
        }

        private static SpriteRenderer CreateDisc(Transform parent, string name, Sprite sprite, float size, int order)
        {
            var disc = new GameObject(name);
            disc.transform.SetParent(parent, false);
            disc.transform.localPosition = new Vector3(0f, 0f, 0.01f * (1 - order)); // 먼저 그리는 것일수록 뒤(카메라에서 먼 쪽)
            disc.transform.localScale = Vector3.one * size;

            var renderer = disc.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        // 아래 그림들은 1 유닛 정사각형이다. 점(-1~1, 끝이 ±1)마다 색을 정한다.

        /// <summary>토큰 둘레에서 바깥으로 옅어지는 그림자(안쪽은 꽉 찬다).</summary>
        private static Sprite ShadowSprite => GetSprite(ref _shadowSprite, "PlacementTokenShadow", point =>
        {
            float fade = 1f - Outside(point);
            return WithAlpha(ShadowColor, fade * fade * 0.45f);
        });

        /// <summary>토큰 둘레의 밝은 테(위쪽이 더 밝다)와 바깥으로 옅어지는 파란 빛.</summary>
        private static Sprite GlowSprite => GetSprite(ref _glowSprite, "PlacementTokenGlow", point =>
        {
            float radius = point.magnitude * HaloScale;
            float fade = 1f - Outside(point);
            float upward = Mathf.Clamp01(0.5f + 0.5f * point.normalized.y);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(radius - 1.01f) / 0.05f) * Mathf.Lerp(0.3f, 1f, upward);
            return WithAlpha(Color.Lerp(GlowColor, GlowRimColor, rim), Mathf.Max(rim, fade * fade * 0.7f));
        });

        /// <summary>팀 색을 곱할 원. 위아래가 밝고 옆이 어두워 둥근 테처럼 보인다.</summary>
        private static Sprite RingSprite => GetSprite(ref _ringSprite, "PlacementTokenRing", point =>
        {
            float light = Mathf.Lerp(0.72f, 1f, Mathf.Abs(point.normalized.y));
            return WithAlpha(new Color(light, light, light), Inside(point.magnitude, 1f));
        });

        /// <summary>얼굴 둘레의 흰 선과 그 안쪽의 어두운 선.</summary>
        private static Sprite EdgeSprite => GetSprite(ref _edgeSprite, "PlacementTokenEdge", point =>
        {
            const float outer = FaceSize + InnerRing * 2f;
            const float white = (FaceSize - 0.006f) / outer;
            const float dark = (FaceSize - Keyline * 2f) / outer;

            float radius = point.magnitude;
            float shade = Mathf.Lerp(0.86f, 1f, 0.5f + 0.5f * point.normalized.y);
            Color line = Color.Lerp(new Color(shade, shade, shade), KeylineColor, Inside(radius, white));
            float keyline = Mathf.Clamp01((radius - dark) / (white - dark)) * 0.9f;
            return WithAlpha(line, Mathf.Max(keyline, 1f - Inside(radius, white)) * Inside(radius, 1f));
        });

        /// <summary>토큰 가장자리(0)부터 그림 끝(1)까지의 거리 비율.</summary>
        private static float Outside(Vector2 point) => Mathf.Clamp01((point.magnitude * HaloScale - 1f) / (HaloScale - 1f));

        /// <summary>반지름 limit 안쪽이면 1, 밖이면 0(경계는 부드럽게).</summary>
        private static float Inside(float radius, float limit) => Mathf.Clamp01((limit - radius) * Resolution / 3f);

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        private static Sprite GetSprite(ref Sprite cache, string name, Func<Vector2, Color> color)
        {
            if (cache != null)
                return cache;

            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, true)
            {
                name = name,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[Resolution * Resolution];
            for (int y = 0; y < Resolution; y++)
            {
                for (int x = 0; x < Resolution; x++)
                    pixels[y * Resolution + x] = color(new Vector2(x + 0.5f, y + 0.5f) * (2f / Resolution) - Vector2.one);
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);

            cache = Sprite.Create(texture, new Rect(0f, 0f, Resolution, Resolution), new Vector2(0.5f, 0.5f), Resolution);
            cache.name = name;
            return cache;
        }
    }
}
