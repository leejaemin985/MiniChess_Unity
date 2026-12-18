using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>연출에 쓰는 곡선. 진행률(0 ~ 1)을 받아 0 ~ 1 을 돌려준다. 같은 곡선을 파일마다 다시 쓰지 않는다.</summary>
    public static class Ease
    {
        /// <summary>감속(이차): 빠르게 시작해 천천히 멈춘다. 1 - (1 - t)².</summary>
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);

        /// <summary>OutQuad 의 역: 감속해 진행률 progress 에 닿는 시간 비율.</summary>
        public static float InverseOutQuad(float progress) => 1f - Mathf.Sqrt(1f - progress);

        /// <summary>감속(삼차): OutQuad 보다 더 빨리 다가가 더 오래 멈춘다. 1 - (1 - t)³.</summary>
        public static float OutCubic(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
    }
}
