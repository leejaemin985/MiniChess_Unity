using UnityEngine;

namespace MiniChess.Client.Visuals
{
    // 지나간 길: 바늘귀가 움직인 길을 쌓아 두고 실이 그 길을 따라 늘어지게 한다.
    public partial class MagicThread
    {
        /// <summary>지나간 길을 지금 실 모양으로 시작한다(실 끝 → 바늘귀 순서). 바늘귀가 움직이면 그 뒤에 이어 붙는다.</summary>
        private void SeedTrail()
        {
            _trail.Clear();
            if (_nodes == null)
                return;
            for (int i = _nodes.Length - 1; i >= 0; i--)
                _trail.Add(_nodes[i]);
        }

        /// <summary>바늘귀 자리를 지나간 길 끝에 붙이고(거의 안 움직였으면 건너뛴다), 실 길이보다 먼 옛 자리는 버린다.</summary>
        private void RecordTrail()
        {
            Vector3 anchor = startAnchor.position;
            float minStep = _spacing * 0.1f;
            if (_trail.Count == 0 || (anchor - _trail[_trail.Count - 1]).sqrMagnitude > minStep * minStep)
                _trail.Add(anchor);

            float walked = 0f;
            for (int k = _trail.Count - 1; k > 0; k--)
            {
                walked += Vector3.Distance(_trail[k], _trail[k - 1]);
                if (walked > length + _spacing)
                {
                    _trail.RemoveRange(0, k - 1);
                    break;
                }
            }
        }

        /// <summary>
        /// 점 i 를 바늘귀에서 지나간 길을 거슬러 _spacing × i 만큼 간 자리로 끌어당긴다(뱀처럼 앞이 지나간 길을 뒤가 밟는다).
        /// 그 자리로 바로 옮기지 않고 trailPull 만큼만 다가간다(lerp). 끝으로 갈수록 trailFreedom 만큼 더 적게 다가간다.
        /// 지나간 길이 모자라면 가장 옛 자리로 끌어당긴다.
        /// </summary>
        private void ApplyTrail()
        {
            float strength = trailPull * _trailWeight;
            if (strength <= 0f || _trail.Count == 0)
                return;

            int last = endAnchor != null ? nodeCount - 1 : nodeCount;
            Vector3 from = startAnchor.position; // 지금 거슬러 가는 구간의 바늘귀 쪽 끝
            float fromDistance = 0f;             // 바늘귀에서 from 까지 지나간 길 거리
            int k = _trail.Count - 1;            // 구간의 옛 쪽 끝 = _trail[k]
            for (int i = 1; i < last; i++)
            {
                float want = _spacing * i;
                Vector3 target = from;
                while (k >= 0)
                {
                    Vector3 to = _trail[k];
                    float step = Vector3.Distance(from, to);
                    if (fromDistance + step >= want)
                    {
                        target = step > 1e-6f ? Vector3.Lerp(from, to, (want - fromDistance) / step) : to;
                        break;
                    }
                    fromDistance += step;
                    from = to;
                    target = to;
                    k--;
                }
                float t = i / (float)(nodeCount - 1);
                _nodes[i] = Vector3.Lerp(_nodes[i], target, strength * (1f - trailFreedom * t));
            }
        }
    }
}
