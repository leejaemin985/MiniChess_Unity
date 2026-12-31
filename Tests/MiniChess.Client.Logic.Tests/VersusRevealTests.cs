using MiniChess.Client.UI;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>대진 화면을 보일 때: 두 팀 편성이 공개된 배치 단계에 경기마다 한 번.</summary>
    public class VersusRevealTests
    {
        private readonly VersusReveal _reveal = new VersusReveal();
        private readonly GameController _game = OnlineMatch.Create(seed: 1);

        private void SelectLineup(Team team) =>
            Assert.True(_game.SelectLineup(OnlineMatch.RandomLineup(_game, team, new SeededRandomSource(1))).Success);

        private void Place(Team team) =>
            Assert.True(_game.PlaceUnits(OnlineMatch.RandomPlacement(_game, team, new SeededRandomSource(1))).Success);

        [Fact]
        public void Shows_OnlyAfterBothLineups_UntilTheBattleStarts()
        {
            Assert.False(_reveal.ShouldShow(null, 1, true));
            SelectLineup(Team.Player1);
            Assert.False(_reveal.ShouldShow(_game.State, 1, true));
            SelectLineup(Team.Player2);
            Assert.True(_reveal.ShouldShow(_game.State, 1, true));

            // 상대가 먼저 배치해도 보던 화면은 닫히지 않는다.
            Place(Team.Player2);
            Assert.True(_reveal.ShouldShow(_game.State, 1, true));
            Place(Team.Player1);
            Assert.Equal(GamePhase.Battle, _game.State.Phase);
            Assert.False(_reveal.ShouldShow(_game.State, 1, true));
        }

        [Fact]
        public void Dismissed_StaysClosedForThatMatchOnly_AndBotMatchesNeverShow()
        {
            SelectLineup(Team.Player1);
            SelectLineup(Team.Player2);
            Assert.False(_reveal.ShouldShow(_game.State, 1, false));

            _reveal.Dismiss(1);
            Assert.False(_reveal.ShouldShow(_game.State, 1, true));
            Assert.True(_reveal.ShouldShow(_game.State, 2, true));
        }
    }
}
