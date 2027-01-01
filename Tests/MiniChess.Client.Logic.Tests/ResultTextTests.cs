using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>결과 화면의 결과(보는 사람 기준)와 끝난 이유 문구.</summary>
    public class ResultTextTests
    {
        [Theory]
        [InlineData(Team.Player2, MatchOutcome.Win, "상대가 기권했습니다")]
        [InlineData(Team.Player1, MatchOutcome.Lose, "기권하여 패배하였습니다")]
        [InlineData(null, MatchOutcome.Win, "PLAYER 2 승리")]
        public void Surrender_IsSeenFromTheViewersTeam(Team? viewer, MatchOutcome outcome, string message)
        {
            GameController game = InBattle();
            Assert.True(game.Surrender(new SurrenderRequest(Team.Player1)).Success);

            AssertResult(game.State, viewer, outcome, message);
        }

        [Theory]
        [InlineData(Team.Player2, MatchOutcome.Win, "상대의 연결이 끊겼습니다")]
        [InlineData(Team.Player1, MatchOutcome.Lose, "연결이 끊겨 패배하였습니다")]
        public void DisconnectInBattle_IsAWinForTheOther(Team? viewer, MatchOutcome outcome, string message)
        {
            GameController game = InBattle();
            game.EndByDisconnect(Team.Player1);

            AssertResult(game.State, viewer, outcome, message);
        }

        // 승자 없이 끝난 경기는 이유에 따라 무승부가 아니라 승패 없음으로 보인다.
        [Fact]
        public void EndsWithoutAResult_AreNoContest()
        {
            GameController left = OnlineMatch.Create(1);
            left.EndByDisconnect(Team.Player1);
            GameController aborted = InBattle();
            aborted.Abort();

            AssertResult(left.State, Team.Player2, MatchOutcome.NoContest, "전투 전에 연결이 끊겨 승패 없이 끝났습니다");
            AssertResult(aborted.State, Team.Player2, MatchOutcome.NoContest, "경기가 무효 처리되었습니다");
        }

        private static void AssertResult(GameState state, Team? viewer, MatchOutcome outcome, string message)
        {
            Assert.True(state.IsGameOver);
            Assert.Equal(outcome, ResultText.Outcome(state, viewer));
            Assert.Equal(message, ResultText.Message(state, viewer));
        }

        private static GameController InBattle()
        {
            GameController game = OnlineMatch.Create(1);
            var random = new SeededRandomSource(1);
            var teams = new[] { Team.Player1, Team.Player2 };
            Assert.All(teams, team => Assert.True(game.SelectLineup(OnlineMatch.RandomLineup(game, team, random)).Success));
            Assert.All(teams, team => Assert.True(game.PlaceUnits(OnlineMatch.RandomPlacement(game, team, random)).Success));
            return game;
        }
    }
}
