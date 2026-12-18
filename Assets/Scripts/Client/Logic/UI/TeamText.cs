using MiniChess.Core.Common;

namespace MiniChess.Client.UI
{
    /// <summary>화면에 보일 팀 이름. 이 화면이 한 팀만 조작하면(봇 상대, 온라인) "내"/"상대", 아니면(한 화면 교대, 봇끼리) "PLAYER n".</summary>
    public static class TeamText
    {
        public static string Name(Team team) => team == Team.Player1 ? "PLAYER 1" : "PLAYER 2";

        /// <summary>"내"/"상대" 또는 "PLAYER n"("내 턴", "상대 배치" 처럼 뒤에 말을 붙여 쓴다).</summary>
        /// <param name="soleLocalTeam">이 화면이 조작하는 팀이 하나뿐이면 그 팀(MatchSession.SoleLocalTeam), 아니면 null.</param>
        public static string Whose(Team team, Team? soleLocalTeam)
        {
            if (!soleLocalTeam.HasValue)
                return Name(team);
            return team == soleLocalTeam.Value ? "내" : "상대";
        }
    }
}
