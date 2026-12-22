using MiniChess.Core.Presets;
using MiniChess.Protocol;
using UnityEngine;

namespace MiniChess.Client.UI
{
    // 대기방: 방 제목(방 Id)과 인원, 맵 그림과 경기 방식, 두 자리, 안내, 준비/준비 취소.
    // 들어가는 중이나 경기에 들어가는 중이면 그 문구만 보이고 자리와 준비 버튼을 숨긴다.
    // 서버 규칙대로 두 사람이 모두 준비하면 경기가 시작된다(방장이 시작하는 방식과 채팅은 서버에 아직 없다).
    public partial class LobbyScreenView
    {
        private void BindRoom()
        {
            roomMap.Set(mapSprite, 0.5f, Color.white);
            // 온라인 경기도 같은 프리셋 규칙을 쓴다(서버와 설정 해시가 같아야 붙는다).
            matchSummary.text = LobbyText.MatchSummary(PrototypeTestPreset.CreateRules().Match.UnitsPerTeam);
            readyButton.onClick.AddListener(OnReadyClicked);
        }

        private void RefreshRoom()
        {
            RoomStateMessage room = _session.Room;
            readyButton.gameObject.SetActive(room != null);
            foreach (RoomSeatView seat in seats)
                seat.gameObject.SetActive(room != null);

            if (room == null)
            {
                roomTitle.text = "대기방";
                roomCount.text = string.Empty;
                roomStatus.text = _session.IsEnteringGame ? "경기에 입장하는 중..."
                    : _session.OnlineMatchMode == MatchMode.CreateRoom ? "방을 만드는 중..."
                    : _session.OnlineMatchMode == MatchMode.Rejoin ? "진행 중인 경기에 다시 들어가는 중..."
                    : "방에 들어가는 중...";
                return;
            }

            roomTitle.text = LobbyText.RoomTitle(room.RoomId);
            roomCount.text = LobbyText.MemberCount(room);
            for (int i = 0; i < seats.Length; i++)
                seats[i].Show(room, i);
            roomStatus.text = LobbyText.RoomStatus(room);

            bool ready = IsReady(room);
            readyLabel.text = ready ? "준비 취소" : "준비";
            readyLabel.color = ready ? cancelLabelColor : readyLabelColor;
            readyFill.enabled = !ready;
        }

        private static bool IsReady(RoomStateMessage room)
        {
            return room.Members != null && room.YourIndex < room.Members.Count && room.Members[room.YourIndex].Ready;
        }

        private void OnReadyClicked()
        {
            RoomStateMessage room = _session.Room;
            if (room?.Members == null || room.YourIndex >= room.Members.Count)
                return;

            _session.SetReady(!IsReady(room));
        }
    }
}
