using UnityEngine;

namespace MiniChess.Client.Visuals
{
    // 공격 궤적: path 아래 WhipPoint 들을 Catmull-Rom 곡선으로 이은 길과 씬 뷰 표시.
    public partial class MagicThread
    {
        /// <summary>path 바로 아래의 WhipPoint 를 하이어라키 순서대로 모은다(꺼진 점 제외). 모은 수를 돌려준다.</summary>
        private int CollectPath()
        {
            _points.Clear();
            if (path == null)
                return 0;
            foreach (Transform child in path)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent(out WhipPoint point))
                    _points.Add(point);
            }
            return _points.Count;
        }

        /// <summary>
        /// 프레임에 해당하는 궤적 위치(닫힌 곡선). 점의 프레임은 하이어라키 순서대로 커지고, 마지막 점 다음은 loopFrames 뒤의 첫 점이다.
        /// 점 사이는 Catmull-Rom 곡선으로 이어 방향이 꺾이지 않게 한다. CollectPath 를 먼저 부른다.
        /// </summary>
        private Vector3 EvaluatePath(float frame)
        {
            int n = _points.Count;
            frame = Mathf.Repeat(frame, loopFrames);
            int k = n - 1;
            for (int i = 0; i < n; i++)
            {
                if (frame < _points[i].Frame)
                {
                    k = i - 1;
                    break;
                }
            }

            if (k < 0)
            {
                k = n - 1;
                frame += loopFrames;
            }

            float from = _points[k].Frame;
            float to = k + 1 < n ? _points[k + 1].Frame : _points[0].Frame + loopFrames;
            float span = to - from;
            float t = span > 1e-4f ? Mathf.Clamp01((frame - from) / span) : 0f;
            return CatmullRom(PathPoint(k - 1), PathPoint(k), PathPoint(k + 1), PathPoint(k + 2), t);
        }

        private Vector3 PathPoint(int index)
        {
            int n = _points.Count;
            return _points[((index % n) + n) % n].transform.position;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

#if UNITY_EDITOR
        /// <summary>씬 뷰에 궤적 점과 잇는 곡선, 점마다 프레임을 그린다.</summary>
        private void OnDrawGizmos()
        {
            if (CollectPath() == 0)
                return;
            Gizmos.color = new Color(0.3f, 0.7f, 1f);
            for (int i = 0; i < _points.Count; i++)
            {
                Vector3 p = _points[i].transform.position;
                Gizmos.DrawWireSphere(p, 0.03f);
                UnityEditor.Handles.Label(p + Vector3.up * 0.05f, $"{_points[i].name}  f{_points[i].Frame:0.#}");
            }
            if (_points.Count >= 2)
            {
                const int Steps = 64;
                Vector3 prev = EvaluatePath(0f);
                for (int s = 1; s <= Steps; s++)
                {
                    Vector3 p = EvaluatePath(loopFrames * s / Steps);
                    Gizmos.DrawLine(prev, p);
                    prev = p;
                }
            }
        }
#endif
    }
}
