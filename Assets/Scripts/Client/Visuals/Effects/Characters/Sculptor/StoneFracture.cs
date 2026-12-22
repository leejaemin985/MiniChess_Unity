using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    // 시전자의 발밑에서 갈라진 선이 가시까지 진행해 가시가 대상에 닿는 때(hitTime) 닿는다. 실제로 밀린 거리 끝에서만 돌의 단면이 퍼진다.
    internal sealed class StoneFracture
    {
        private readonly SkillStroke _crack;
        private readonly SkillStroke[] _ridges = new SkillStroke[2];
        private readonly SkillStroke[] _facets = new SkillStroke[6];
        private Vector3 _origin, _target, _landing, _right;
        private bool _hasCaster;
        private bool _moved;
        private float _hitTime, _travelTime;
        private static readonly Vector3 Ground = Vector3.up * 0.055f;
        private static readonly Color Amber = new Color(1f, 0.55f, 0.18f);
        private static readonly Color Ivory = new Color(1f, 0.82f, 0.47f);

        public StoneFracture(Transform parent, Material material)
        {
            _crack = new SkillStroke(parent, material, "Fault", 13, 0.095f, Amber);
            for (int i = 0; i < _ridges.Length; i++)
                _ridges[i] = new SkillStroke(parent, material, "Stone edge", 11, 0.077f, Ivory);
            for (int i = 0; i < _facets.Length; i++)
                _facets[i] = new SkillStroke(parent, material, "Facet", 5, 0.095f, i % 2 == 0 ? Ivory : Amber);
        }

        public void Begin(Transform root, Vector3? caster, int cells, float spacing, float hitTime, float travelTime)
        {
            _hasCaster = caster.HasValue;
            _target = root.position + Ground;
            _origin = caster ?? root.position;
            _origin.y = _target.y;
            _landing = _target + root.forward * (spacing * cells);
            _right = root.right;
            _moved = cells > 0;
            _hitTime = hitTime;
            _travelTime = travelTime;
            Hide();
        }

        public void Update(float time)
        {
            float hitAge = time - _hitTime;
            if (_hasCaster && hitAge < 0.12f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, _target - _origin).normalized;
                Trace(_crack, _origin, _target, side, Mathf.Clamp01(time / _hitTime),
                    1f - Mathf.Clamp01(hitAge / 0.12f));
            }
            else
                _crack.Draw(0f);

            float arrival = hitAge - _travelTime;
            if (_moved)
            {
                float tMove = Mathf.Clamp01(hitAge / Mathf.Max(_travelTime, 0.001f));
                float u = 1f - (1f - tMove) * (1f - tMove);
                float glow = Mathf.Clamp01(u * 4f) * (1f - Mathf.Clamp01(arrival / 0.20f));
                for (int i = 0; i < _ridges.Length; i++)
                {
                    Vector3 side = i == 0 ? _right : -_right;
                    Trace(_ridges[i], _target + side * 0.09f, _landing + side * 0.21f, side, u, glow, i * 1.8f);
                }
            }

            float t = Mathf.Clamp01(arrival / 0.27f);
            float radius = Mathf.Lerp(0.13f, _moved ? 0.54f : 0.36f, 1f - (1f - t) * (1f - t));
            for (int i = 0; i < _facets.Length; i++)
            {
                SkillStroke line = _facets[i];
                if (t > 0 && t < 1)
                    SetFacet(line.Points, i, radius, t);
                line.Draw(t > 0 ? (1f - t * t) : 0);
            }
        }

        private void SetFacet(Vector3[] points, int index, float radius, float t)
        {
            Vector3 normal = Quaternion.AngleAxis(index * 60f, Vector3.up) * _right;
            Vector3 side = Vector3.Cross(normal, Vector3.up);
            float size = radius * (index % 2 == 0 ? 1f : 0.88f);
            Vector3 center = _landing + normal * size;
            Vector3 tip = center + normal * 0.09f + Vector3.up * (0.16f * Mathf.Sin(Mathf.PI * t));
            points[0] = center - side * size * 0.43f;
            points[1] = center - side * size * 0.14f;
            points[2] = tip;
            points[3] = center + side * size * 0.09f;
            points[4] = center + side * size * 0.4f;
        }

        // 고정된 꺾임을 따라 끝점만 전진시켜 프레임마다 균열이 떨리지 않게 한다.
        private static void Trace(SkillStroke line, Vector3 from, Vector3 to, Vector3 side, float head, float light, float phase = 0f)
        {
            if (light > 0f)
            {
                int last = line.Points.Length - 1;
                for (int i = 0; i <= last; i++)
                {
                    float u = Mathf.Min(i / (float)last, head);
                    float offset = Mathf.Sin(4.1f * u * last + phase) * Mathf.Sin(Mathf.PI * u);
                    line.Points[i] = Vector3.Lerp(from, to, u) + side * (offset * 0.125f);
                }
            }
            line.Draw(light);
        }

        public void Hide()
        {
            _crack.Draw(0f);
            foreach (SkillStroke line in _ridges)
                line.Draw(0f);
            foreach (SkillStroke line in _facets)
                line.Draw(0f);
        }
    }
}
