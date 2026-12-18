using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    // 채찍: 공격 클립을 재생하는 동안 사슬을 궤적 점(WhipPoint)을 잇는 곡선 쪽으로 끌어당긴다.
    public partial class ChainWeapon
    {
        /// <summary>부모 Animator 가 whipState 를 재생 중이면 지금 공격 프레임(기준 클립 whipFrames 기준, 재생 속도와 무관).</summary>
        private bool TryGetAttackFrame(out float frame)
        {
            frame = 0f;
            if (_animator == null || !_animator.isActiveAndEnabled)
                return false;
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName(whipState))
                return false;
            frame = Mathf.Repeat(state.normalizedTime, 1f) * whipFrames;
            return true;
        }

        /// <summary>
        /// 점들을 채찍 모양(손에서 궤적 점 또는 각도 커브 방향으로 곧게 뻗은 선) 쪽으로 끌어당긴다.
        /// 끝으로 갈수록 whipTipLag 만큼 늦은 프레임의 방향을 써서 끝이 뒤늦게 휘어 따라온다.
        /// 위치를 직접 옮기므로 Verlet 속도로 남아, 섞는 비율이 줄면 그 관성으로 자연스럽게 풀린다.
        /// </summary>
        private void ApplyWhip(Vector3 anchor, float frame)
        {
            float weight = Mathf.Clamp01(whipWeight.Evaluate(frame)) * whipPull;
            if (weight <= 0f)
                return;

            Quaternion body = _animator.transform.rotation;
            List<WhipPoint> points = GetPathPoints();
            for (int i = 1; i < nodeCount; i++)
            {
                float lagged = frame - whipTipLag * (i / (float)(nodeCount - 1));
                Vector3 dir;
                if (points.Count >= 2)
                {
                    dir = EvaluatePath(points, lagged) - anchor;
                    if (dir.sqrMagnitude < 1e-6f)
                        continue;
                    dir.Normalize();
                }
                else
                {
                    dir = body * (Quaternion.Euler(-whipPitch.Evaluate(lagged), whipYaw.Evaluate(lagged), 0f) * Vector3.forward);
                }

                _nodes[i] = Vector3.Lerp(_nodes[i], anchor + dir * (linkSpacing * i), weight);
            }
        }

        /// <summary>whipPath 바로 아래의 켜진 WhipPoint 를 하이어라키 순서대로.</summary>
        private List<WhipPoint> GetPathPoints()
        {
            _pathPoints.Clear();
            if (whipPath == null)
                return _pathPoints;
            foreach (Transform child in whipPath)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent(out WhipPoint point))
                    _pathPoints.Add(point);
            }
            return _pathPoints;
        }

        /// <summary>프레임에 해당하는 궤적 위치. 점 사이는 Lerp, 처음/끝 밖은 첫/마지막 점에 머문다.</summary>
        private static Vector3 EvaluatePath(List<WhipPoint> points, float frame)
        {
            if (frame <= points[0].Frame)
                return points[0].transform.position;
            for (int i = 0; i < points.Count - 1; i++)
            {
                WhipPoint a = points[i], b = points[i + 1];
                if (frame <= b.Frame)
                {
                    float span = b.Frame - a.Frame;
                    return Vector3.Lerp(a.transform.position, b.transform.position, span > 1e-4f ? (frame - a.Frame) / span : 1f);
                }
            }
            return points[points.Count - 1].transform.position;
        }

#if UNITY_EDITOR
        /// <summary>씬 뷰에 궤적 점과 잇는 선, 점마다 프레임을 그린다.</summary>
        private void OnDrawGizmosSelected()
        {
            List<WhipPoint> points = GetPathPoints();
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i].transform.position;
                Gizmos.DrawWireSphere(p, 0.03f);
                if (i > 0)
                    Gizmos.DrawLine(points[i - 1].transform.position, p);
                UnityEditor.Handles.Label(p + Vector3.up * 0.05f, $"{points[i].name}  f{points[i].Frame:0.#}");
            }
        }
#endif
    }
}
