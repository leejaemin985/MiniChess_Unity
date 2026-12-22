using System.Collections.Generic;
using System.Globalization;
using MiniChess.Client.Common;
using MiniChess.Client.Units;
using MiniChess.Core.Combat;
using MiniChess.Core.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 피해와 회복 이벤트의 실제 수치만 표시한다. 피해 이벤트가 HP 0으로 끝나면 처치를 강조한다.
    /// 숫자는 전용 Screen Space Overlay 캔버스에 그려 3D 유닛/이펙트/월드 UI 에 가려지지 않고, 포스트 프로세싱(톤매핑)도 받지 않는다.
    /// 위치만 유닛 머리 위 월드 좌표를 화면 좌표로 바꿔 따라간다. 거리/높이 값은 캔버스 기준 해상도(UiFactory.ReferenceResolution) 단위다.
    /// </summary>
    public class DamageNumbersView : MonoBehaviour
    {
        // Code-owned colors: Unity must not restore old instance values after script reload.
        private static readonly Color damageColor = new Color32(0xFF, 0x9C, 0x70, 0xFF);
        private static readonly Color fatigueColor = new Color32(0xD7, 0xAC, 0xFF, 0xFF);
        private static readonly Color absorbedColor = new Color32(0x98, 0xEA, 0xFF, 0xFF);
        private static readonly Color healColor = new Color32(0x64, 0xFF, 0xC4, 0xFF);
        private static readonly Color defeatColor = new Color32(0xFF, 0xC0, 0x50, 0xFF);
        [SerializeField, Min(0.1f)] private float duration = 1.05f;
        [Tooltip("떠오르는 높이(캔버스 단위).")]
        [SerializeField, Min(0f)] private float riseHeight = 52f;
        [Tooltip("같은 유닛에 겹친 숫자 사이 간격(캔버스 단위).")]
        [SerializeField, Min(0f)] private float stackHeight = 50f;
        [Tooltip("글자 크기(캔버스 단위).")]
        [SerializeField, Min(1f)] private float screenFontSize = 46f;
        [Tooltip("숫자 외곽선 색.")]
        [SerializeField] private Color outlineColor = Color.black;
        [Tooltip("숫자 외곽선 두께(TMP SDF 단위, 0 이면 없음).")]
        [SerializeField, Range(0f, 1f)] private float outlineWidth = 0.2f;
        [Tooltip("HUD 캔버스보다 위에 그려 다른 UI 에도 묻히지 않게 한다.")]
        [SerializeField] private int canvasSortingOrder = 100;

        private enum Kind { Hit, Absorb, Heal, Defeat }

        private sealed class Popup
        {
            /// <summary>겹침(위로 쌓기)을 세는 대상 키. 유닛은 "u{Id}", 장애물은 "o{칸}".</summary>
            public string Key;

            /// <summary>따라갈 유닛. 장애물 숫자는 null(Anchor 고정).</summary>
            public UnitView Target;
            public Vector3 Anchor;
            public float StackOffset;
            public float Age;
            public Kind Style;
            public TextMeshProUGUI Text;
            public TextMeshProUGUI DefeatTag;
            public TextMeshProUGUI AbsorbTag;
        }

        private readonly List<Popup> _popups = new List<Popup>();
        private readonly Stack<TextMeshProUGUI> _pool = new Stack<TextMeshProUGUI>();
        private UnitsView _units;
        private Camera _camera;
        private Canvas _canvas;
        private Material _outlineMaterial;

        public void Initialize(UnitsView units)
        {
            _units = units;
        }

        /// <summary>확정 피해 이벤트가 들어올 때만 호출한다. 실제 HP 피해/보호막 흡수가 0 이면 표시하지 않는다.</summary>
        public void Play(UnitDamagedEvent damaged)
        {
            if (damaged == null || _units == null || !_units.TryGetView(damaged.TargetId, out UnitView view))
                return;

            string key = $"u{view.Unit.Id}";
            if (damaged.ShieldAbsorbed > 0 && damaged.AppliedAmount <= 0)
                Spawn(key, view, view.DamageNumberPosition, damaged.ShieldAbsorbed, absorbedColor, Kind.Absorb);
            if (damaged.AppliedAmount <= 0)
                return;
            bool defeated = damaged.HpAfter == 0;
            Spawn(key, view, view.DamageNumberPosition, damaged.AppliedAmount,
                defeated ? defeatColor : ColorOf(damaged.Type), defeated ? Kind.Defeat : Kind.Hit, damaged.ShieldAbsorbed);
        }

        public void Play(UnitHealedEvent healed)
        {
            if (healed == null || healed.AppliedAmount <= 0 || _units == null || !_units.TryGetView(healed.TargetId, out UnitView view))
                return;
            Spawn($"u{view.Unit.Id}", view, view.DamageNumberPosition, healed.AppliedAmount, healColor, Kind.Heal);
        }

        /// <summary>장애물 피해 숫자. anchor 는 장애물 체력 바 위(BoardView.GetObstacleDamageAnchor). 장애물이 부서져도 끝까지 남는다.</summary>
        public void Play(ObstacleDamagedEvent damaged, Vector3 anchor)
        {
            if (damaged != null && damaged.AppliedAmount > 0)
                Spawn($"o{damaged.Position}", null, anchor, damaged.AppliedAmount, ColorOf(damaged.Type), Kind.Hit);
        }

        private static Color ColorOf(DamageType type) => type == DamageType.Fatigue ? fatigueColor : damageColor;

        private void Spawn(string key, UnitView target, Vector3 anchor, int amount, Color color, Kind style, int absorbed = 0)
        {
            // 새 숫자는 항상 머리 바로 위에 놓고, 먼저 뜬 숫자를 위로 민다.
            // 먼저 뜬 숫자가 중간에 사라져도 남은 숫자의 위치가 겹치지 않는다.
            foreach (Popup popup in _popups)
            {
                if (popup.Key == key)
                    popup.StackOffset += style == Kind.Defeat ? stackHeight + screenFontSize : stackHeight;
            }

            // 유닛 뷰가 아닌 전용 캔버스 아래에 두어 사망/스냅샷 Rebind 후에도 숫자는 끝까지 남는다.
            string number = amount.ToString(CultureInfo.InvariantCulture);
            if (style == Kind.Heal)
                number = "+" + number;
            else if (style == Kind.Absorb)
                number = "<size=56%>실드</size> " + number;
            var entry = new Popup
            {
                Key = key,
                Target = target,
                Anchor = anchor,
                Style = style,
                Text = Label(number, color),
                DefeatTag = style == Kind.Defeat ? Label("처치", defeatColor) : null,
                AbsorbTag = absorbed > 0 ? Label($"<size=68%>실드</size> {absorbed}", absorbedColor) : null,
            };
            entry.Text.gameObject.name = $"{style} {key} {amount}";
            _popups.Add(entry);
            Place(entry, 0f);
        }

        private TextMeshProUGUI Label(string value, Color color)
        {
            TextMeshProUGUI text = Rent();
            text.text = value;
            Color top = Color.Lerp(color, Color.white, 0.64f);
            text.enableVertexGradient = true;
            text.colorGradient = new VertexGradient(top, top, color, color);
            return text;
        }

        private void LateUpdate()
        {
            if (_camera == null)
                _camera = Camera.main;

            float lifetime = Mathf.Max(0.1f, duration);
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                Popup popup = _popups[i];
                popup.Age += Time.unscaledDeltaTime;
                if (popup.Text == null || popup.Age >= lifetime)
                {
                    Return(popup);
                    _popups.RemoveAt(i);
                    continue;
                }

                if (popup.Target != null && popup.Target.gameObject.activeInHierarchy)
                    popup.Anchor = popup.Target.DamageNumberPosition;
                Place(popup, popup.Age / lifetime);
            }
        }

        private void Place(Popup popup, float progress)
        {
            TextMeshProUGUI text = popup.Text;
            Vector3 screen = _camera != null ? _camera.WorldToScreenPoint(popup.Anchor) : popup.Anchor;
            if (_camera != null && screen.z <= 0f)
            {
                // 카메라 뒤: 화면에 뒤집혀 나타나지 않게 숨긴다.
                text.alpha = 0f;
                if (popup.DefeatTag != null)
                    popup.DefeatTag.alpha = 0f;
                if (popup.AbsorbTag != null)
                    popup.AbsorbTag.alpha = 0f;
                return;
            }

            // Overlay 캔버스의 월드 좌표는 화면 픽셀이므로, 캔버스 단위 오프셋은 scaleFactor 를 곱해 픽셀로 바꾼다.
            float scale = _canvas != null ? _canvas.scaleFactor : 1f;
            float rise = popup.Style == Kind.Heal ? progress : Ease.OutQuad(progress);
            float travel = popup.AbsorbTag == null ? riseHeight : riseHeight * 0.44f;
            float offset = (screenFontSize * 0.68f + popup.StackOffset + travel * rise) * scale;
            text.rectTransform.position = new Vector3(screen.x, screen.y + offset, 0f);
            text.rectTransform.localScale = Vector3.one * PopScale(popup);
            text.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, progress));
            // 앞뒤 칸에 유닛이 붙어 있을 때도 윗줄 체력바를 가리지 않도록 흡수량을 피해 옆에 붙인다.
            if (popup.AbsorbTag != null)
            {
                float size = screenFontSize * scale;
                TextMeshProUGUI tag = popup.AbsorbTag;
                tag.rectTransform.position = text.rectTransform.position - Vector3.right * (size * 0.56f);
                tag.rectTransform.localScale = Vector3.one * 0.78f;
                tag.alpha = text.alpha;
                text.rectTransform.position += Vector3.right * (size * 0.95f);
            }
            if (popup.DefeatTag != null)
            {
                TextMeshProUGUI tag = popup.DefeatTag;
                tag.rectTransform.position = text.rectTransform.position + Vector3.up * (screenFontSize * scale);
                tag.rectTransform.localScale = Vector3.one * Mathf.SmoothStep(0.51f, 0.62f, popup.Age / 0.17f);
                tag.alpha = text.alpha;
            }
        }

        private static float PopScale(Popup popup)
        {
            switch (popup.Style)
            {
                case Kind.Defeat: return Mathf.SmoothStep(1.45f, 1.12f, popup.Age / 0.23f);
                case Kind.Heal: return Mathf.SmoothStep(0.76f, 1f, popup.Age / 0.18f);
                case Kind.Absorb: return Mathf.SmoothStep(1f, 0.88f, popup.Age / 0.14f);
                default: return Mathf.SmoothStep(1.24f, 1f, popup.Age / 0.16f);
            }
        }

        public void Clear()
        {
            foreach (Popup popup in _popups)
                Return(popup);
            _popups.Clear();
        }

        private TextMeshProUGUI Rent()
        {
            while (_pool.Count > 0)
            {
                TextMeshProUGUI pooled = _pool.Pop();
                if (pooled != null)
                {
                    pooled.gameObject.SetActive(true);
                    return pooled;
                }
            }

            EnsureCanvas();
            TextMeshProUGUI text = UiFactory.CreateText(_canvas.transform, "Damage", screenFontSize, TextAlignmentOptions.Center);
            text.fontStyle = FontStyles.Bold;
            text.rectTransform.sizeDelta = new Vector2(240f, 96f);
            // 외곽선은 공유 머티리얼 하나에 넣는다(텍스트마다 outlineWidth 를 주면 머티리얼이 복제되어 캔버스 배칭이 깨진다).
            if (_outlineMaterial == null)
            {
                _outlineMaterial = new Material(text.fontSharedMaterial) { name = "DamageNumber Outline" };
                ApplyOutline();
            }
            text.fontSharedMaterial = _outlineMaterial;
            return text;
        }

        /// <summary>외곽선 색/두께를 공유 머티리얼에 넣는다. 모든 숫자가 이 머티리얼을 쓰므로 한 번에 바뀐다.</summary>
        private void ApplyOutline()
        {
            if (_outlineMaterial == null)
                return;

            if (outlineWidth > 0f)
                _outlineMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
            else
                _outlineMaterial.DisableKeyword(ShaderUtilities.Keyword_Outline);
            _outlineMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            _outlineMaterial.SetColor(ShaderUtilities.ID_OutlineColor, outlineColor);
        }

        // 플레이 중 인스펙터에서 바꾸면 떠 있는 숫자에도 바로 반영한다.
        private void OnValidate()
        {
            ApplyOutline();
        }

        private void Return(Popup popup)
        {
            Return(popup.Text);
            Return(popup.DefeatTag);
            Return(popup.AbsorbTag);
        }

        private void Return(TextMeshProUGUI text)
        {
            if (text == null)
                return;
            text.gameObject.SetActive(false);
            _pool.Push(text);
        }

        private void EnsureCanvas()
        {
            if (_canvas != null)
                return;

            // 클릭을 받지 않으므로 GraphicRaycaster 없이 만든다.
            var go = new GameObject("DamageNumbersCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = canvasSortingOrder;
            UiFactory.ConfigureScaler(go.AddComponent<CanvasScaler>());
        }

        private void OnDestroy()
        {
            if (_outlineMaterial != null)
                Destroy(_outlineMaterial);
        }
    }
}
