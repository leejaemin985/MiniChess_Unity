using System;

namespace MiniChess.Client.UI
{
    /// <summary>경기 자원을 받는 동안의 화면 문구.</summary>
    public static class LoadingText
    {
        public const string Title = "전장을 준비하는 중";
        public const string Failed = "경기 자원을 받지 못했습니다\n네트워크 연결을 확인해 주세요";
        public const string Retry = "다시 시도";
        public const string Leave = "로비로 이동";

        /// <summary>진행률(0~1)을 "45%" 로. 끝나기 전에는 100% 로 올리지 않는다.</summary>
        public static string Percent(float progress)
        {
            int percent = (int)(Math.Min(Math.Max(progress, 0f), 1f) * 100f);
            return $"{Math.Min(percent, 99)}%";
        }
    }
}
