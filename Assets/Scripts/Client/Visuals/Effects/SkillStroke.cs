using UnityEngine;
using UnityEngine.Rendering;

namespace MiniChess.Client.Visuals.Effects
{
    // 프리팹과 수명이 같은 빛줄기. 재사용할 때 정점과 밝기만 갱신한다.
    internal sealed class SkillStroke
    {
        private readonly LineRenderer _line;
        private readonly Color _color;
        public readonly Vector3[] Points;

        public SkillStroke(Transform parent, Material material, string name, int count, float width, Color color)
        {
            var child = new GameObject(name) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent, false);
            _line = child.AddComponent<LineRenderer>();
            _line.sharedMaterial = material;
            _line.useWorldSpace = true;
            _line.alignment = LineAlignment.View;
            _line.shadowCastingMode = ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.lightProbeUsage = LightProbeUsage.Off;
            _line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.24f, 1f),
                new Keyframe(0.76f, 1f), new Keyframe(1f, 0.08f));
            _line.widthMultiplier = width;
            _line.positionCount = count;
            _line.enabled = false;
            _color = color;
            Points = new Vector3[count];
        }

        public void Draw(float intensity)
        {
            _line.enabled = intensity > 0.001f;
            if (!_line.enabled)
                return;

            Color tint = _color;
            tint.a *= Mathf.Clamp01(intensity);
            _line.startColor = _line.endColor = tint;
            _line.SetPositions(Points);
        }
    }
}
