using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>입구 위에서 출구 위로 뻗는 두 가닥의 실. 통과 시 한 번 빛이 지나가며 출구 쪽으로 회수된다.</summary>
    internal sealed class PortalThread
    {
        private readonly SkillStroke _primary;
        private readonly SkillStroke _secondary;
        private readonly SkillStroke _spark;
        private Vector3 _start;
        private Vector3 _end;
        private Vector3 _side;
        private float _bend;
        private float _duration;

        public PortalThread(Transform root, Material material)
        {
            _primary = new SkillStroke(root, material, "Silver thread", 32, 0.085f, new Color(0.42f, 0.88f, 1f));
            _secondary = new SkillStroke(root, material, "Twist", 32, 0.055f, new Color(0.68f, 0.51f, 1f));
            _spark = new SkillStroke(root, material, "Needle", 12, 0.18f, new Color(1f, 0.86f, 0.51f));
        }

        public void Begin(Vector3 entry, Vector3 exit, Vector3 side, float height, float delay)
        {
            _start = entry + Vector3.up * height;
            _end = exit + Vector3.up * height;
            _side = side;
            _bend = Mathf.Clamp(Vector3.Distance(_start, _end) * 0.19f, 0.065f, 0.46f);
            _duration = Mathf.Max(0.08f, delay);
            Hide();
        }

        public void Update(float time, float walkStart, float walkEnd)
        {
            float head = Mathf.Clamp01(time / _duration);
            float tail = Mathf.InverseLerp(walkEnd - 0.05f, walkEnd + 0.14f, time);
            if (head - tail < 0.001f)
            {
                Hide();
                return;
            }

            float transfer = Mathf.InverseLerp(walkStart, walkEnd, time);
            float light = head < 1f ? head : transfer;
            float pulse = Mathf.Sin(light * Mathf.PI);
            float brightness = 0.54f + 0.26f * pulse;
            Draw(_primary, tail, head, time, 1f, brightness);
            Draw(_secondary, tail, head, time, -1f, brightness * head * 0.76f);
            Draw(_spark, Mathf.Max(tail, light - 0.25f), Mathf.Min(head, light + 0.06f), time, 1f, pulse);
        }

        private void Draw(SkillStroke line, float tail, float head, float time, float sign, float strength)
        {
            for (int i = 0; i < line.Points.Length; i++)
            {
                float u = Mathf.Lerp(tail, head, i / (line.Points.Length - 1f));
                float arch = 4f * u * (1f - u);
                float angle = 2f * Mathf.PI * (u - time * 0.6f);
                Vector3 twist = _side * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
                line.Points[i] = Vector3.Lerp(_start, _end, u) + arch * _bend *
                    (Vector3.up * 0.66f + _side * 0.48f + sign * twist * 0.32f);
            }
            line.Draw(strength);
        }

        public void Hide()
        {
            _primary.Draw(0f);
            _secondary.Draw(0f);
            _spark.Draw(0f);
        }
    }
}
