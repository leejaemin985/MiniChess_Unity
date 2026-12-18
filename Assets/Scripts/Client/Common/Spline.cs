using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>점 목록을 매끄럽게 잇는 곡선(무기 궤적, 실, 바늘 길).</summary>
    public static class Spline
    {
        /// <summary>p1 → p2 구간의 Catmull-Rom 곡선 위 점(t = 0 이면 p1, 1 이면 p2). p0, p3 은 양쪽 이웃 점이다.</summary>
        public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}
