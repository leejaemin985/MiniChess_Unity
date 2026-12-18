using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Protocol;
using MiniChess.Protocol.Requests;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 실패 이유마다 화면 문구가 있는지. 코어에 실패 이유를 더하고 문구를 빠뜨리면(enum 이름이 그대로 보이면) 여기서 실패한다.
    /// 규칙 실패 enum 목록은 프로토콜(RequestFailures.RuleReasonTypes)에서 읽는다.
    /// </summary>
    public class FailReasonTextTests
    {
        public static IEnumerable<object[]> RuleReasons() =>
            RequestFailures.RuleReasonTypes.SelectMany(type => Enum.GetNames(type)
                .Where(name => name != "None")
                .Select(name => new object[] { type.Name, name }));

        [Theory]
        [MemberData(nameof(RuleReasons))]
        public void EveryRuleReason_HasText(string typeName, string reasonName)
        {
            Type type = RequestFailures.RuleReasonTypes.Single(candidate => candidate.Name == typeName);
            var describe = typeof(FailReasonText).GetMethod(nameof(FailReasonText.Describe), new[] { type });
            Assert.NotNull(describe);

            var text = (string)describe.Invoke(null, new object[] { Enum.Parse(type, reasonName) });

            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.NotEqual(reasonName, text);
        }

        [Theory]
        [InlineData(RequestFailures.InvalidRequest)]
        [InlineData(RequestFailures.StaleTurn)]
        [InlineData(RequestFailures.NotReady)]
        [InlineData(RequestFailures.GameOver)]
        public void EveryRequestCheck_HasText(string code)
        {
            Assert.NotEqual(code, FailReasonText.Describe(new MoveMessage(), code));
        }

        [Fact]
        public void CommandResult_IsReadAsTheCommandsOwnReasonEnum()
        {
            Assert.Equal(FailReasonText.Describe(MoveFailReason.PathBlocked), FailReasonText.Describe(new MoveMessage(), nameof(MoveFailReason.PathBlocked)));
            Assert.Equal(FailReasonText.Describe(AttackFailReason.OutOfRange), FailReasonText.Describe(new AttackObstacleMessage(), nameof(AttackFailReason.OutOfRange)));
            Assert.Equal(FailReasonText.Describe(SkillFailReason.NotEnoughAp), FailReasonText.Describe(new UseSkillMessage(), nameof(SkillFailReason.NotEnoughAp)));
            Assert.Equal("NoSuchReason", FailReasonText.Describe(new MoveMessage(), "NoSuchReason"));
        }
    }
}
