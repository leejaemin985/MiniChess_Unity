using System;
using System.Linq;
using MiniChess.Client.UI;
using MiniChess.Core.Common;
using MiniChess.Core.Data;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>배치 단계의 안내 문구와 역할 이름.</summary>
    public class PlacementTextTests
    {
        [Theory]
        [InlineData(Team.Player1, true, Team.Player1, "아군 4명을 배치하세요")]
        [InlineData(Team.Player2, true, null, "PLAYER 2: 4명을 배치하세요")]
        [InlineData(Team.Player2, false, Team.Player1, "상대가 배치하는 중입니다")]
        [InlineData(Team.Player1, false, null, "PLAYER 1 배치 중입니다")]
        [InlineData(null, false, Team.Player1, "상대의 배치를 기다리는 중입니다")]
        public void Guide_TellsWhoseMoveItIs(Team? placing, bool isLocal, Team? soleLocal, string expected)
        {
            Assert.Equal(expected, PlacementText.Guide(placing, isLocal, soleLocal, 4));
        }

        [Fact]
        public void EveryRole_HasAKoreanName()
        {
            foreach (CharacterRole role in Enum.GetValues(typeof(CharacterRole)).Cast<CharacterRole>())
                Assert.NotEqual(role.ToString(), RoleText.Name(role));
        }
    }
}
