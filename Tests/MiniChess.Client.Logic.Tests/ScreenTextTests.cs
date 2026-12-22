using MiniChess.Client.UI;
using MiniChess.Core.Capture;
using MiniChess.Core.Presets;
using MiniChess.Core.Skills;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>대기방, 방 목록(거르기 포함), 점령 알림 문구.</summary>
    public class ScreenTextTests
    {
        private static RoomStateMessage TwoSeatRoom(bool hostReady, bool guestReady, int yourIndex = 1)
        {
            return new RoomStateMessage
            {
                RoomId = "ABC123",
                YourIndex = yourIndex,
                Members = new List<RoomMember>
                {
                    new RoomMember { Nickname = "방장", PlayerId = "p1-0000000000", Ready = hostReady, InRoom = true },
                    new RoomMember { Nickname = "손님", PlayerId = "p2-0000000000", Ready = guestReady, InRoom = true },
                },
            };
        }

        [Fact]
        public void Seat_ShowsNicknameTagAndMe_HostMark_AndReadyState()
        {
            RoomStateMessage room = TwoSeatRoom(hostReady: true, guestReady: false);

            Assert.Equal($"방장<size=65%>#{PlayerIds.Tag("p1-0000000000")}</size>", LobbyText.SeatName(room, 0));
            Assert.Equal($"손님<size=65%>#{PlayerIds.Tag("p2-0000000000")} (나)</size>", LobbyText.SeatName(room, 1));
            Assert.Equal("방장 · ● 준비 완료", LobbyText.SeatState(room, 0));
            Assert.Equal("○ 준비 중", LobbyText.SeatState(room, 1));

            room.Members[1].InRoom = false;
            Assert.Equal("돌아오는 중", LobbyText.SeatState(room, 1));
        }

        [Fact]
        public void Seat_Empty_WaitsForTheOpponent()
        {
            var room = new RoomStateMessage { RoomId = "ABC123", Members = new List<RoomMember> { new RoomMember { Nickname = "나", PlayerId = "p1", InRoom = true } } };

            Assert.Equal("빈 자리", LobbyText.SeatName(room, 1));
            Assert.Equal("상대를 기다리는 중", LobbyText.SeatState(room, 1));
            Assert.Equal("상대를 기다리고 있어요", LobbyText.RoomStatus(room));
            Assert.Equal("1/2", LobbyText.MemberCount(room));
        }

        // 진행 중인 경기 알림: 남은 시간은 초 단위로 올려 보이고, 다 되면 시간이 지났다고 한다.
        [Theory]
        [InlineData(17.2f, "18초 안에 들어가지 않으면 패배합니다")]
        [InlineData(1f, "1초 안에 들어가지 않으면 패배합니다")]
        [InlineData(0f, "들어갈 수 있는 시간이 지났습니다")]
        public void MatchInProgress_CountsDownTheSecondsLeft(float secondsLeft, string expected)
        {
            Assert.Equal(expected, LobbyText.MatchInProgressBody(secondsLeft));
        }

        [Theory]
        [InlineData(false, false, "둘 다 준비하면 경기를 시작해요")]
        [InlineData(true, false, "준비하면 경기를 시작해요")]
        [InlineData(false, true, "상대의 준비를 기다리고 있어요")]
        [InlineData(true, true, "곧 경기를 시작해요")]
        public void RoomStatus_SaysWhoseReadyIsAwaited(bool hostReady, bool guestReady, string expected)
        {
            Assert.Equal(expected, LobbyText.RoomStatus(TwoSeatRoom(hostReady, guestReady)));
        }

        [Fact]
        public void RoomStatus_ShowsAwayOpponent_AndTheServerQueueFirst()
        {
            RoomStateMessage room = TwoSeatRoom(hostReady: false, guestReady: true);
            room.Members[0].InRoom = false;
            Assert.Equal("상대가 돌아오기를 기다리고 있어요", LobbyText.RoomStatus(room));

            room.SessionQueuePosition = 3;
            Assert.Equal("서버 자리를 기다리고 있어요 (3번째)", LobbyText.RoomStatus(room));
        }

        [Theory]
        [InlineData(false, true, "입장 가능")]
        [InlineData(false, false, "가득 참")]
        [InlineData(true, false, "경기 중")]
        public void RoomRow_ShowsTitleCountAndState(bool playing, bool canEnter, string state)
        {
            var room = new RoomSummary { RoomId = "ABC123", MemberCount = 1, Capacity = 2, Playing = playing, CanEnter = canEnter };

            Assert.Equal("방 ABC123", LobbyText.RoomTitle(room.RoomId));
            Assert.Equal("1/2", LobbyText.RoomCount(room));
            Assert.Equal(state, LobbyText.RoomState(room));
        }

        [Fact]
        public void Filter_MatchesPartOfTheRoomId_IgnoringCase_AndCanKeepOnlyEnterableRooms()
        {
            var rooms = new List<RoomSummary>
            {
                new RoomSummary { RoomId = "ABC123", CanEnter = true },
                new RoomSummary { RoomId = "XYZ789", CanEnter = true },
                new RoomSummary { RoomId = "ABD456", CanEnter = false },
            };

            Assert.Equal(new[] { "ABC123", "XYZ789", "ABD456" }, LobbyText.Filter(rooms, null, false).Select(room => room.RoomId));
            Assert.Equal(new[] { "ABC123", "ABD456" }, LobbyText.Filter(rooms, " ab ", false).Select(room => room.RoomId));
            Assert.Equal(new[] { "ABC123" }, LobbyText.Filter(rooms, "ab", true).Select(room => room.RoomId));
        }

        [Theory]
        [InlineData(true, false, 0, 0, "불러오는 중...")]
        [InlineData(false, true, 0, 0, "목록을 받지 못했습니다")]
        [InlineData(false, false, 0, 0, "열린 방이 없습니다")]
        [InlineData(false, false, 3, 0, "조건에 맞는 방이 없습니다")]
        [InlineData(false, false, 3, 2, "")]
        public void ListStatus_ExplainsAnEmptyList(bool loading, bool failed, int total, int shown, string expected)
        {
            Assert.Equal(expected, LobbyText.ListStatus(loading, failed, total, shown));
        }

        [Fact]
        public void MatchSummary_ShowsTheSquadSize()
        {
            Assert.Equal("1:1 대전 • 4인 분대", LobbyText.MatchSummary(4));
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
