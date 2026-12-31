using MiniChess.Client.UI;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>전투 메뉴를 열어 둘 수 있는 때와 기권할 수 있는 때.</summary>
    public class BattleMenuTextTests
    {
        [Theory]
        [InlineData(GamePhase.Lineup, false, false)]
        [InlineData(GamePhase.Setup, true, false)]
        [InlineData(GamePhase.Battle, true, true)]
        [InlineData(GamePhase.Ended, false, false)]
        public void MenuAndSurrender_DependOnThePhase(GamePhase phase, bool canStayOpen, bool canSurrender)
        {
            GameState state = StateIn(phase);

            Assert.Equal(canStayOpen, BattleMenuText.CanStayOpen(state));
            Assert.Equal(canSurrender, BattleMenuText.CanSurrender(state, hasLocalTeam: true));
        }

        // 봇끼리의 경기처럼 이 화면이 조작하는 팀이 없으면 기권할 수 없다.
        [Fact]
        public void Surrender_NeedsALocalTeam()
        {
            Assert.False(BattleMenuText.CanSurrender(StateIn(GamePhase.Battle), hasLocalTeam: false));
        }

        [Fact]
        public void WithoutAMatch_NothingIsAvailable()
        {
            Assert.False(BattleMenuText.CanStayOpen(null));
            Assert.False(BattleMenuText.CanSurrender(null, hasLocalTeam: true));
        }

        private static GameState StateIn(GamePhase phase)
        {
            GameController game = OnlineMatch.Create(1);
            var random = new SeededRandomSource(1);
            var teams = new[] { Team.Player1, Team.Player2 };
            if (phase != GamePhase.Lineup)
                Assert.All(teams, team => Assert.True(game.SelectLineup(OnlineMatch.RandomLineup(game, team, random)).Success));
            if (phase == GamePhase.Battle || phase == GamePhase.Ended)
                Assert.All(teams, team => Assert.True(game.PlaceUnits(OnlineMatch.RandomPlacement(game, team, random)).Success));
            if (phase == GamePhase.Ended)
                game.EndByDisconnect(Team.Player1);

            Assert.Equal(phase, game.State.Phase);
            return game.State;
        }
    }
}
