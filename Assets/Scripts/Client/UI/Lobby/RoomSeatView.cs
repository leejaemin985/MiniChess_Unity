using MiniChess.Protocol;
using TMPro;
using UnityEngine;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 로비 대기방의 자리 하나: 초상화 원(아직 비워 둔다), 방장 왕관(첫 자리), 이름(닉네임#태그), 상태(방장 표시, 준비).
    /// 빈 자리는 흐리게 보인다.
    /// </summary>
    public class RoomSeatView : MonoBehaviour
    {
        [SerializeField] private GameObject crown;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI stateText;
        [SerializeField] private CanvasGroup group;

        public void Show(RoomStateMessage room, int seat)
        {
            bool filled = room.Members != null && seat < room.Members.Count;
            crown.SetActive(filled && seat == 0);
            nameText.text = LobbyText.SeatName(room, seat);
            stateText.text = LobbyText.SeatState(room, seat);
            group.alpha = filled ? 1f : 0.55f;
        }
    }
}
