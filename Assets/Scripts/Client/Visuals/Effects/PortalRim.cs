using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 실 관문 테두리: 실 한 가닥이 타원 둘레를 turns 바퀴 감아 실타래 같은 테두리를 만든다(재봉사 일러스트, 순간이동 아이콘).
    ///   - 타원은 이 오브젝트 자리가 중심이고, 오른쪽(right) 반지름 radiusX, 위(up) 반지름 radiusY 다(월드 단위, 부모 크기와 상관없음).
    ///   - 바퀴마다 반지름이 각도에 따라 조금씩 다르게 부풀고(spread), 앞뒤로도 조금 흔들려(depth) 가닥이 겹치고 엇갈린다.
    ///     흔들림은 시간(speed)에 따라 천천히 흘러 테두리가 일렁인다. 실 한 가닥이라 바퀴 사이가 끊기지 않고 이어진다.
    ///   - wind(0 ~ 1): 실이 감긴 정도. 처음부터 wind 만큼만 그린다(열릴 때 0 → 1 로 감기고, 닫힐 때 1 → 0 으로 풀리게 쓸 수 있다).
    /// 같은 오브젝트의 LineRenderer(재봉사 실 셰이더 MagicThread, 월드 좌표)에 점을 넘긴다. 텍스처 없음, 드로우콜 1개.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class PortalRim : MonoBehaviour
    {
        [Tooltip("타원 가로 반지름(m).")]
        [Min(0.01f)] public float radiusX = 0.39f;
        [Tooltip("타원 세로 반지름(m).")]
        [Min(0.01f)] public float radiusY = 0.56f;
        [Tooltip("감는 바퀴 수.")]
        [Min(1f)] public float turns = 16f;
        [Tooltip("한 바퀴를 나누는 점 수.")]
        [Range(8, 128)] public int pointsPerTurn = 32;
        [Tooltip("바퀴마다 반지름이 부풀고 줄어드는 정도(반지름 비율).")]
        [Range(0f, 0.3f)] public float spread = 0.06f;
        [Tooltip("앞뒤로 흔들리는 정도(m). 가닥이 겹쳐 엇갈려 보이게 한다.")]
        [Min(0f)] public float depth = 0.03f;
        [Tooltip("흔들림이 흐르는 속도(초당).")]
        public float speed = 0.6f;
        [Tooltip("실이 감긴 정도. 0 = 없음, 1 = 다 감김.")]
        [Range(0f, 1f)] public float wind = 1f;

        private LineRenderer _line;
        private Vector3[] _points;

        /// <summary>테두리가 가로로 가장 넓게 부푼 반지름(m, 선 굵기 제외). 관문을 칸 안에 세울 때 쓴다.</summary>
        public float MaxHalfWidth => radiusX * (1f + spread);

        private void OnEnable()
        {
            _line = GetComponent<LineRenderer>();
            _line.useWorldSpace = true;
        }

        private void LateUpdate()
        {
            int total = Mathf.Max(2, Mathf.CeilToInt(turns * pointsPerTurn) + 1);
            int count = Mathf.Clamp(Mathf.CeilToInt((total - 1) * wind) + 1, 0, total);
            if (_points == null || _points.Length != total)
                _points = new Vector3[total];
            if (count < 2)
            {
                _line.positionCount = 0;
                return;
            }

            Vector3 center = transform.position;
            Vector3 right = transform.right;
            Vector3 up = transform.up;
            Vector3 forward = transform.forward;
            float time = Time.time * speed;
            for (int k = 0; k < count; k++)
            {
                // turn: 지금까지 감은 바퀴(연속값). 바퀴마다 다른 위상으로 반지름과 앞뒤를 흔든다.
                float turn = k / (float)pointsPerTurn;
                float angle = turn * 2f * Mathf.PI;
                float swell = 0.6f * Mathf.Sin(angle * 2f + turn * 1.7f + time)
                            + 0.4f * Mathf.Sin(angle * 3f - turn * 2.3f + time * 1.3f);
                float radius = 1f + spread * swell;
                float offset = depth * Mathf.Sin(angle * 2f + turn * 2.1f + time * 0.7f);
                _points[k] = center
                           + right * (Mathf.Cos(angle) * radiusX * radius)
                           + up * (Mathf.Sin(angle) * radiusY * radius)
                           + forward * offset;
            }

            _line.positionCount = count;
            _line.SetPositions(_points);
        }
    }
}
