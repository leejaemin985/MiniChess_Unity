using MiniChess.Client.Bootstrap;
using MiniChess.Client.UI;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>경기 자원을 받는 동안의 판단(어느 캐릭터를, 언제까지)과 문구.</summary>
    public class LoadingTests
    {
        [Theory]
        [InlineData(-1f, "0%")]
        [InlineData(0.456f, "45%")]
        [InlineData(1f, "99%")]
        public void Percent_StaysBelowHundredUntilDone(float progress, string expected)
        {
            Assert.Equal(expected, LoadingText.Percent(progress));
        }

        [Fact]
        public void Characters_AreKnownWhenLineupsAreRevealed_AndBodiesAreNeededWhenTheBattleStarts()
        {
            GameController game = OnlineMatch.Create(seed: 1);
            Assert.Empty(MatchCharacters.Collect(game.State));
            Assert.Equal(game.GetCharacters().Select(character => character.Id), MatchCharacters.CollectInfo(game.State));
            Assert.False(MatchCharacters.NeedsBodies(game.State));

            foreach (Team team in new[] { Team.Player1, Team.Player2 })
                Assert.True(game.SelectLineup(OnlineMatch.RandomLineup(game, team, new SeededRandomSource(1))).Success);
            string[] picked = game.State.GetPlayer(Team.Player1).Lineup.Concat(game.State.GetPlayer(Team.Player2).Lineup).Distinct().ToArray();
            Assert.Equal(picked.OrderBy(id => id), MatchCharacters.Collect(game.State).OrderBy(id => id));
            Assert.Equal(MatchCharacters.Collect(game.State), MatchCharacters.CollectInfo(game.State));
            Assert.Equal(GamePhase.Setup, game.State.Phase);
            Assert.False(MatchCharacters.NeedsBodies(game.State));

            foreach (Team team in new[] { Team.Player1, Team.Player2 })
                Assert.True(game.PlaceUnits(OnlineMatch.RandomPlacement(game, team, new SeededRandomSource(1))).Success);
            Assert.True(MatchCharacters.NeedsBodies(game.State));
        }
    }
}
