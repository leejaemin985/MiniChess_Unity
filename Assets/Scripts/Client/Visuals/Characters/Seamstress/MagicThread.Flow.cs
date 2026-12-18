using UnityEngine;

namespace MiniChess.Client.Visuals
{
    // 흐름: 바늘(실 끝)이 지나간 위치와 방향을 기록해 두고, 실 점들이 그 기록을 늦게 따라가게 한다.
    public partial class MagicThread
    {
        /// <summary>
        /// 궤적이 있으면 점들을 손에서 궤적 방향으로 곧게 뻗은 선 쪽으로 끌어당긴다(ChainWeapon 의 채찍과 같은 방식).
        /// 지금 손 위치와 궤적 방향을 기록하고, 점 i 는 tipLag × (i 의 비율) 프레임 전 기록의 손 위치에서 그때 방향으로 뻗은 선 위 자리로 끌려간다.
        /// 기록은 월드 좌표라 그 뒤의 몸 이동/회전이 반영되지 않아, 끝으로 갈수록 몸 움직임에 뒤처진다. 끌어당기는 힘도 tipFreedom 만큼 줄인다.
        /// 위치를 직접 옮기므로 Verlet 속도로 남아 관성이 생긴다. 끌어당기는 힘에 흐느적거리기 세기(_flowWeight, SetTrailing 동안 0)를 곱한다.
        /// 다시 켜질 때 처음엔 약하게 시작하도록(SmoothStep) 곱해서, 바늘이 돌아온 뒤 실이 한 번에 휙 돌지 않게 한다.
        /// </summary>
        private void ApplyFlow(float dt)
        {
            if (CollectPath() < 2)
                return;

            Vector3 anchor = startAnchor.position;
            Vector3 dir = EvaluatePath(_frame) - anchor;
            if (dir.sqrMagnitude < 1e-6f)
                return;
            dir.Normalize();
            RecordFlow(anchor, dir, dt);

            float strength = pull * Mathf.SmoothStep(0f, 1f, _flowWeight);
            if (strength <= 0f)
                return;

            int last = endAnchor != null ? nodeCount - 1 : nodeCount;
            for (int i = 1; i < last; i++)
            {
                float t = i / (float)(nodeCount - 1);
                SampleFlow(tipLag * t, anchor, dir, out Vector3 pastAnchor, out Vector3 pastDir);
                Vector3 target = pastAnchor + pastDir * (_spacing * i);
                _nodes[i] = Vector3.Lerp(_nodes[i], target, strength * (1f - tipFreedom * t));
            }
        }

        /// <summary>
        /// 30fps 프레임마다 손 위치와 궤적 방향을 기록한다(tipLag 프레임 + 여유만큼만 남긴다).
        /// 바늘이 나는 동안(SetTrailing)은 기록을 비워, 날아간 길이 흐느적거림 목표로 남지 않게 한다. 다시 켜지면 그때부터 쌓는다.
        /// </summary>
        private void RecordFlow(Vector3 anchor, Vector3 dir, float dt)
        {
            int capacity = Mathf.CeilToInt(tipLag) + 2;
            if (_flowAnchors == null || _flowAnchors.Length != capacity)
            {
                _flowAnchors = new Vector3[capacity];
                _flowDirs = new Vector3[capacity];
                _flowCount = 0;
            }

            if (_trailing)
            {
                _flowCount = 0;
                _flowSinceSample = 0f;
                return;
            }

            if (_flowCount == 0)
            {
                PushFlow(anchor, dir);
                _flowSinceSample = 0f;
                return;
            }

            _flowSinceSample += dt * 30f;
            while (_flowSinceSample >= 1f)
            {
                _flowSinceSample -= 1f;
                PushFlow(anchor, dir);
            }
        }

        private void PushFlow(Vector3 anchor, Vector3 dir)
        {
            _flowHead = (_flowHead + 1) % _flowAnchors.Length;
            _flowAnchors[_flowHead] = anchor;
            _flowDirs[_flowHead] = dir;
            _flowCount = Mathf.Min(_flowCount + 1, _flowAnchors.Length);
        }

        /// <summary>
        /// lag 프레임(30fps) 전의 손 위치와 궤적 방향. 지금(나이 0)과 최신 기록 사이, 기록끼리는 선형으로 잇는다.
        /// 기록보다 오래된 때를 물으면 가장 옛 기록을 쓴다(기록이 막 쌓이기 시작했을 때).
        /// </summary>
        private void SampleFlow(float lag, Vector3 anchor, Vector3 dir, out Vector3 pastAnchor, out Vector3 pastDir)
        {
            pastAnchor = anchor;
            pastDir = dir;
            if (_flowCount == 0 || lag <= 0f)
                return;

            int length = _flowAnchors.Length;
            Vector3 fromAnchor, fromDir, toAnchor, toDir;
            float w;
            float age = lag - _flowSinceSample; // 최신 기록 기준 나이
            if (age <= 0f)
            {
                fromAnchor = anchor;
                fromDir = dir;
                toAnchor = _flowAnchors[_flowHead];
                toDir = _flowDirs[_flowHead];
                w = _flowSinceSample > 1e-4f ? lag / _flowSinceSample : 1f;
            }
            else
            {
                int j = (int)age;
                if (j >= _flowCount - 1)
                {
                    int oldest = (_flowHead - (_flowCount - 1) + length) % length;
                    pastAnchor = _flowAnchors[oldest];
                    pastDir = _flowDirs[oldest];
                    return;
                }
                int newer = (_flowHead - j + length) % length;
                int older = (newer - 1 + length) % length;
                fromAnchor = _flowAnchors[newer];
                fromDir = _flowDirs[newer];
                toAnchor = _flowAnchors[older];
                toDir = _flowDirs[older];
                w = age - j;
            }

            pastAnchor = Vector3.Lerp(fromAnchor, toAnchor, w);
            Vector3 blended = Vector3.Lerp(fromDir, toDir, w);
            pastDir = blended.sqrMagnitude > 1e-6f ? blended.normalized : fromDir;
        }
    }
}
