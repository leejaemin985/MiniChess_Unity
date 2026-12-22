using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Protocol;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 로비(방 목록, 대기방) 화면의 문구와 방 목록 거르기.
    /// 서버에 방 제목과 방장 닉네임이 아직 없어 방 제목은 방 Id 로 만들고, 목록 줄의 둘째 줄에는 방 상태를 쓴다.
    /// </summary>
    public static class LobbyText
    {
        /// <summary>대기방의 자리 수(서버의 Room.Capacity, 경기 하나의 좌석 수).</summary>
        public const int RoomSeats = 2;

        /// <summary>방 제목(방 목록 줄, 대기방 위쪽).</summary>
        public static string RoomTitle(string roomId) => $"방 {roomId}";

        /// <summary>방 목록 줄의 인원(예: 1/2).</summary>
        public static string RoomCount(RoomSummary room) => $"{room.MemberCount}/{room.Capacity}";

        /// <summary>방 목록 줄의 상태(제목 아래).</summary>
        public static string RoomState(RoomSummary room) => room.Playing ? "경기 중" : room.CanEnter ? "입장 가능" : "가득 참";

        /// <summary>
        /// 검색어(방 Id 의 일부, 대소문자와 앞뒤 공백 무시)와 입장 가능만 보기로 거른 방 목록. 순서는 서버가 준 그대로다.
        /// 검색어가 비어 있으면 거르지 않는다.
        /// </summary>
        public static List<RoomSummary> Filter(IEnumerable<RoomSummary> rooms, string query, bool enterableOnly)
        {
            string key = RoomIds.Normalize(query) ?? string.Empty;
            return rooms
                .Where(room => room.RoomId != null && room.RoomId.Contains(key))
                .Where(room => !enterableOnly || room.CanEnter)
                .ToList();
        }

        /// <summary>방 목록 자리에 띄울 안내. 보일 방이 있으면 빈 문자열.</summary>
        /// <param name="total">받은 방 수.</param>
        /// <param name="shown">거른 뒤 보이는 방 수.</param>
        public static string ListStatus(bool loading, bool failed, int total, int shown)
        {
            if (loading)
                return "불러오는 중...";
            if (failed)
                return "목록을 받지 못했습니다";
            if (total == 0)
                return "열린 방이 없습니다";
            return shown == 0 ? "조건에 맞는 방이 없습니다" : string.Empty;
        }

        /// <summary>대기방 위쪽의 인원(예: 1/2). 경기 뒤 돌아오기를 기다리는 자리도 센다.</summary>
        public static string MemberCount(RoomStateMessage room) => $"{room.Members?.Count ?? 0}/{RoomSeats}";

        /// <summary>대기방의 경기 방식(예: 1:1 대전 • 4인 분대).</summary>
        public static string MatchSummary(int unitsPerTeam) => $"1:1 대전 • {unitsPerTeam}인 분대";

        /// <summary>대기방 자리의 이름: 닉네임 뒤에 작게 #태그, 내 자리면 (나). 빈 자리면 "빈 자리".</summary>
        public static string SeatName(RoomStateMessage room, int seat)
        {
            RoomMember member = Member(room, seat);
            if (member == null)
                return "빈 자리";

            string me = seat == room.YourIndex ? " (나)" : string.Empty;
            return $"{member.Nickname}<size=65%>#{PlayerIds.Tag(member.PlayerId)}{me}</size>";
        }

        /// <summary>대기방 자리의 상태: 첫 자리(경기의 Player1)는 방장 표시를 붙인다. 빈 자리면 상대를 기다린다는 문구.</summary>
        public static string SeatState(RoomStateMessage room, int seat)
        {
            RoomMember member = Member(room, seat);
            if (member == null)
                return "상대를 기다리는 중";

            string state = !member.InRoom ? "돌아오는 중" : member.Ready ? "● 준비 완료" : "○ 준비 중";
            return seat == 0 ? $"방장 · {state}" : state;
        }

        /// <summary>대기방 아래 안내: 서버 자리 대기 순번, 상대 기다림, 누구의 준비를 기다리는지.</summary>
        public static string RoomStatus(RoomStateMessage room)
        {
            if (room.SessionQueuePosition > 0)
                return $"서버 자리를 기다리고 있어요 ({room.SessionQueuePosition}번째)";

            RoomMember me = Member(room, room.YourIndex);
            RoomMember other = Member(room, 1 - room.YourIndex);
            if (me == null || other == null)
                return "상대를 기다리고 있어요";
            if (!other.InRoom)
                return "상대가 돌아오기를 기다리고 있어요";
            if (me.Ready && other.Ready)
                return "곧 경기를 시작해요";
            if (me.Ready)
                return "상대의 준비를 기다리고 있어요";
            return other.Ready ? "준비하면 경기를 시작해요" : "둘 다 준비하면 경기를 시작해요";
        }

        /// <summary>로그인 직후 진행 중인 경기 알림 창의 제목.</summary>
        public const string MatchInProgressTitle = "진행 중인 경기가 있습니다";

        /// <summary>진행 중인 경기 알림 창의 본문: 다시 들어갈 수 있는 남은 시간(초, 올림). 다 됐으면 시간이 지났다는 안내.</summary>
        public static string MatchInProgressBody(float secondsLeft)
        {
            int seconds = (int)Math.Ceiling(secondsLeft);
            return seconds > 0 ? $"{seconds}초 안에 들어가지 않으면 패배합니다" : "들어갈 수 있는 시간이 지났습니다";
        }

        private static RoomMember Member(RoomStateMessage room, int seat)
        {
            List<RoomMember> members = room.Members;
            return members != null && seat >= 0 && seat < members.Count ? members[seat] : null;
        }
    }
}
