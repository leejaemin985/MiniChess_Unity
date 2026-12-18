using MiniChess.Client.UI;
using MiniChess.Core.Capture;
using MiniChess.Core.Presets;
using MiniChess.Core.Skills;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>대기방, 방 목록, 점령 알림 문구.</summary>
    public class ScreenTextTests
    {
        [Fact]
        public void Room_ListsEachSeat_MarksMe_AndSaysWhatHappensNext()
        {
            var room = new RoomStateMessage
            {
                RoomId = "ABC123",
                YourIndex = 1,
                Members = new List<RoomMember>
                {
                    new RoomMember { Nickname = "상대", PlayerId = "p1-0000000000", Ready = true, InRoom = true },
                    new RoomMember { Nickname = "나", PlayerId = "p2-0000000000", Ready = false, InRoom = true },
                },
            };

            string[] lines = LobbyText.Room(room).Split('\n');

            Assert.Equal("방 Id <b>ABC123</b>", lines[0]);
            Assert.Equal($"상대#{PlayerKeys.Tag("p1-0000000000")}  -  준비", lines[1]);
            Assert.Equal($"나#{PlayerKeys.Tag("p2-0000000000")} (나)  -  대기", lines[2]);
            Assert.Equal("둘 다 준비하면 경기를 시작합니다", lines[3]);
        }

        [Fact]
        public void Room_ShowsEmptySeats_AwayMembers_AndTheServerQueue()
        {
            var room = new RoomStateMessage
            {
                RoomId = "ABC123",
                Members = new List<RoomMember> { new RoomMember { Nickname = "나", PlayerId = "p1", InRoom = false } },
            };

            string[] lines = LobbyText.Room(room).Split('\n');
            Assert.EndsWith("돌아오는 중", lines[1]);
            Assert.Equal("(빈 자리)", lines[2]);
            Assert.Equal("상대가 들어오면 둘 다 준비해 시작합니다", lines[3]);

            room.SessionQueuePosition = 3;
            Assert.Equal("서버 자리를 기다리는 중 (3번째)", LobbyText.Room(room).Split('\n').Last());
        }

        [Theory]
        [InlineData(false, true, "입장 가능")]
        [InlineData(false, false, "가득 참")]
        [InlineData(true, false, "경기 중")]
        public void RoomRow_ShowsIdMembersAndState(bool playing, bool canEnter, string state)
        {
            var room = new RoomSummary { RoomId = "ABC123", MemberCount = 1, Capacity = 2, Playing = playing, CanEnter = canEnter };

            Assert.Equal($"ABC123    1/2    {state}", LobbyText.RoomRow(room));
        }

        [Fact]
        public void SkillName_IsTheDefinitionName_OrTheIdWithoutTheCharacterPrefix()
        {
            Assert.Equal("SMASH", SkillText.Name("WARRIOR", "WARRIOR_SMASH", null));
            Assert.Equal("OTHER_SMASH", SkillText.Name("WARRIOR", "OTHER_SMASH", null));

            SkillDefinition named = PrototypeTestPreset.CreateSkills().All.First(skill => !string.IsNullOrEmpty(skill.Name));
            Assert.Equal(named.Name, SkillText.Name("ANY", named.Id, named));
        }

        [Fact]
        public void CaptureReward_DescribesEachKind()
        {
            Assert.Equal("NO REWARD", CaptureText.Reward(null));
            Assert.Equal("SHIELD +3 (ALL UNITS)", CaptureText.Reward(new ShieldReward(3)));
            Assert.Equal("SHIELD 3 (ALL UNITS, REFILL EVERY TURN)", CaptureText.Reward(new ShieldReward(3, regenerate: true)));
        }
    }
}
