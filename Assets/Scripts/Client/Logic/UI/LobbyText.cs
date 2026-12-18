using System.Collections.Generic;
using MiniChess.Protocol;

namespace MiniChess.Client.UI
{
    /// <summary>대기방과 방 목록 화면의 문구.</summary>
    public static class LobbyText
    {
        /// <summary>대기방의 자리 수(서버의 Room.Capacity, 경기 하나의 좌석 수).</summary>
        public const int RoomSeats = 2;

        /// <summary>
        /// 대기방 문구: 방 Id 와 자리마다 닉네임#태그(나), 준비 여부. 빈 자리와 경기 뒤 아직 돌아오지 않은 자리도 보인다.
        /// 서버의 경기 수가 다 차 기다리는 중이면 몇 번째인지 보인다(준비를 취소하면 대기열에서 빠진다).
        /// </summary>
        public static string Room(RoomStateMessage room)
        {
            var lines = new List<string> { $"방 Id <b>{room.RoomId}</b>" };
            List<RoomMember> members = room.Members ?? new List<RoomMember>();
            for (int i = 0; i < RoomSeats; i++)
            {
                if (i >= members.Count)
                {
                    lines.Add("(빈 자리)");
                    continue;
                }

                RoomMember member = members[i];
                string state = !member.InRoom ? "돌아오는 중" : member.Ready ? "준비" : "대기";
                lines.Add($"{member.Nickname}#{PlayerKeys.Tag(member.PlayerId)}{(i == room.YourIndex ? " (나)" : "")}  -  {state}");
            }

            lines.Add(room.SessionQueuePosition > 0 ? $"서버 자리를 기다리는 중 ({room.SessionQueuePosition}번째)"
                : members.Count < RoomSeats ? "상대가 들어오면 둘 다 준비해 시작합니다"
                : "둘 다 준비하면 경기를 시작합니다");
            return string.Join("\n", lines);
        }

        /// <summary>방 목록의 한 줄: 방 Id, 인원, 상태.</summary>
        public static string RoomRow(RoomSummary room)
        {
            string state = room.Playing ? "경기 중" : room.CanEnter ? "입장 가능" : "가득 참";
            return $"{room.RoomId}    {room.MemberCount}/{room.Capacity}    {state}";
        }
    }
}
