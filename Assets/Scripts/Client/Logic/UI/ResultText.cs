using MiniChess.Core.Common;
using MiniChess.Core.Events;
using MiniChess.Core.State;

namespace MiniChess.Client.UI
{
    /// <summary>결과 화면의 큰 글자가 될 결과.</summary>
    public enum MatchOutcome
    {
        Win,
        Lose,
        Draw,

        /// <summary>승패 없음: 무효 처리, 전투 전 연결 끊김.</summary>
        NoContest,
    }

    /// <summary>
    /// 결과 화면(ResultView)의 문구와, 끝난 경기를 보는 사람 기준의 결과. 끝난 이유(기권, 연결 끊김)는 여기서만 알린다(토스트로 따로 띄우지 않는다).
    /// soleLocalTeam 은 이 화면이 조작하는 팀이 하나뿐이면 그 팀(MatchSession.SoleLocalTeam), 한 화면 교대나 봇끼리면 null 이다.
    /// </summary>
    public static class ResultText
    {
        public const string PlayAgain = "다시 하기";
        public const string ToLobby = "로비로 이동";

        /// <summary>연습(로비가 없다)에서 나가기. 로그인 화면으로 간다.</summary>
        public const string ToStart = "처음으로";

        /// <summary>보는 사람이 한 팀이 아니면 이긴 팀을 축하하는 화면으로 본다(Win).</summary>
        public static MatchOutcome Outcome(GameState state, Team? soleLocalTeam)
        {
            if (!state.Winner.HasValue)
                return state.EndReason == GameEndReason.Aborted || state.EndReason == GameEndReason.Disconnect
                    ? MatchOutcome.NoContest
                    : MatchOutcome.Draw;

            return !soleLocalTeam.HasValue || state.Winner == soleLocalTeam ? MatchOutcome.Win : MatchOutcome.Lose;
        }

        /// <summary>끝난 이유 한 줄.</summary>
        public static string Message(GameState state, Team? soleLocalTeam)
        {
            switch (Outcome(state, soleLocalTeam))
            {
                case MatchOutcome.Win:
                    return soleLocalTeam.HasValue ? WinMessage(state.EndReason) : $"{TeamText.Name(state.Winner.Value)} 승리";
                case MatchOutcome.Lose:
                    return LoseMessage(state.EndReason);
                case MatchOutcome.Draw:
                    return state.EndReason == GameEndReason.TurnLimit ? "턴 제한까지 승부가 나지 않았습니다" : "양 팀이 모두 전멸했습니다";
                default:
                    return state.EndReason == GameEndReason.Disconnect ? "전투 전에 연결이 끊겨 승패 없이 끝났습니다" : "경기가 무효 처리되었습니다";
            }
        }

        private static string WinMessage(GameEndReason? reason)
        {
            switch (reason)
            {
                case GameEndReason.TurnLimit: return "턴 제한 판정으로 승리하였습니다";
                case GameEndReason.Disconnect: return "상대의 연결이 끊겼습니다";
                case GameEndReason.Surrender: return "상대가 기권했습니다";
                default: return "상대를 전멸시켰습니다";
            }
        }

        private static string LoseMessage(GameEndReason? reason)
        {
            switch (reason)
            {
                case GameEndReason.TurnLimit: return "턴 제한 판정으로 패배하였습니다";
                case GameEndReason.Disconnect: return "연결이 끊겨 패배하였습니다";
                case GameEndReason.Surrender: return "기권하여 패배하였습니다";
                default: return "상대에게 패배하였습니다";
            }
        }
    }
}
