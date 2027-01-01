using MiniChess.Core.Common;

namespace MiniChess.Client.UI
{
    /// <summary>배치 단계의 상단 바와 배치 패널 문구.</summary>
    public static class PlacementText
    {
        public const string Title = "배치 단계";

        /// <summary>제목 아래 안내 한 줄: 지금 누가 무엇을 할 차례인지.</summary>
        /// <param name="placingTeam">배치할 차례인 팀(MatchSession.GetPlacingTeam). 온라인에서 내 배치를 마쳤으면 null.</param>
        /// <param name="isLocal">placingTeam 을 이 화면이 조작하는지.</param>
        /// <param name="soleLocalTeam">이 화면이 조작하는 팀이 하나뿐이면 그 팀, 아니면 null.</param>
        public static string Guide(Team? placingTeam, bool isLocal, Team? soleLocalTeam, int unitsPerTeam)
        {
            if (!placingTeam.HasValue)
                return "상대의 배치를 기다리는 중입니다";

            string name = TeamText.Name(placingTeam.Value);
            if (!isLocal)
                return soleLocalTeam.HasValue ? "상대가 배치하는 중입니다" : $"{name} 배치 중입니다";

            return soleLocalTeam.HasValue ? $"아군 {unitsPerTeam}명을 배치하세요" : $"{name}: {unitsPerTeam}명을 배치하세요";
        }

        public static string Count(int placed, int unitsPerTeam) => $"배치 {placed} / {unitsPerTeam}";
    }
}
