using MiniChess.Core.State;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 대진 화면(두 팀의 편성과 스펠)을 보일 때를 정한다. 편성이 공개되어 배치 단계가 시작되면 경기마다 한 번 보이고,
    /// 넘기거나(Dismiss) 배치 단계가 끝나면 닫는다. 이 화면이 조작하는 팀이 없으면(봇끼리) 보이지 않는다.
    /// </summary>
    public sealed class VersusReveal
    {
        private int _dismissedMatchId = -1;

        public bool ShouldShow(GameState state, int matchId, bool hasLocalTeam)
        {
            return state != null && state.Phase == GamePhase.Setup && hasLocalTeam && matchId != _dismissedMatchId;
        }

        /// <summary>이 경기의 대진 화면을 다 보았다.</summary>
        public void Dismiss(int matchId)
        {
            _dismissedMatchId = matchId;
        }
    }
}
