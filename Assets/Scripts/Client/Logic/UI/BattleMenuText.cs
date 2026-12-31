using MiniChess.Core.State;

namespace MiniChess.Client.UI
{
    /// <summary>전투 메뉴(BattleMenuView)와 기권 확인 창의 문구, 그리고 기권 항목을 누를 수 있는 때.</summary>
    public static class BattleMenuText
    {
        public const string Info = "전투 정보";
        public const string Settings = "설정";
        public const string Surrender = "기권";

        public const string SurrenderQuestion = "정말 기권하시겠습니까?";
        public const string SurrenderBody = "현재 경기가 즉시 종료되며 패배로 처리됩니다.";
        public const string KeepPlaying = "계속하기";

        public const string SettingsNotReady = "설정은 준비 중이에요";

        /// <summary>전투 중이고 이 화면이 조작하는 팀이 있을 때만 기권할 수 있다(상대 턴에도 된다).</summary>
        public static bool CanSurrender(GameState state, bool hasLocalTeam)
        {
            return state != null && state.Phase == GamePhase.Battle && !state.IsGameOver && hasLocalTeam;
        }

        /// <summary>메뉴를 열어 둘 수 있는 때: 배치와 전투. 경기가 끝나거나 편성 화면이 나오면 닫는다.</summary>
        public static bool CanStayOpen(GameState state)
        {
            return state != null && !state.IsGameOver && (state.Phase == GamePhase.Setup || state.Phase == GamePhase.Battle);
        }
    }
}
