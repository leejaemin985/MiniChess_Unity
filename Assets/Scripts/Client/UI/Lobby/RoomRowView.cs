using System;
using MiniChess.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 로비 방 목록의 한 줄(LobbyScreen 프리팹의 줄 틀을 복제해 쓴다).
    /// 접힌 줄은 방 제목, 상태, 입장 가능 점, 인원, 펼치기 화살표다. 펼치면 카드 바탕과 왼쪽 금색 띠가 생기고 맵 그림, 맵 이름, 입장하기 버튼이 보인다.
    /// 들어갈 수 없는 방(가득 참, 경기 중)은 흐리게 보이고 입장하기를 막는다.
    /// </summary>
    public class RoomRowView : MonoBehaviour
    {
        [SerializeField] private Button header;
        [SerializeField] private TextMeshProUGUI title;
        [SerializeField] private TextMeshProUGUI state;
        [SerializeField] private Image dot;
        [SerializeField] private TextMeshProUGUI count;
        [SerializeField] private RectTransform chevron;
        [Tooltip("들어갈 수 없는 방을 흐리게 할 묶음(줄 내용 전체).")]
        [SerializeField] private CanvasGroup content;
        [Tooltip("펼쳤을 때만 보이는 카드 바탕, 왼쪽 금색 띠, 맵 그림 묶음.")]
        [SerializeField] private GameObject cardBackground;
        [SerializeField] private GameObject accent;
        [SerializeField] private GameObject details;
        [SerializeField] private CoverImage map;
        [SerializeField] private Button enterButton;
        [SerializeField] private LayoutElement layout;
        [SerializeField] private float collapsedHeight = 150f;
        [SerializeField] private float expandedHeight = 580f;
        [Tooltip("입장 가능 점의 색(들어갈 수 있음, 없음).")]
        [SerializeField] private Color openDot = new Color(0.43f, 0.83f, 0.68f);
        [SerializeField] private Color closedDot = new Color(0.35f, 0.42f, 0.48f);

        /// <summary>보이고 있는 방의 Id.</summary>
        public string RoomId { get; private set; }

        public void Bind(Sprite mapSprite, Action<RoomRowView> toggled, Action<RoomRowView> entered)
        {
            map.Set(mapSprite, 0.5f, Color.white);
            header.onClick.AddListener(() => toggled(this));
            enterButton.onClick.AddListener(() => entered(this));
        }

        public void Show(RoomSummary room)
        {
            RoomId = room.RoomId;
            title.text = LobbyText.RoomTitle(room.RoomId);
            state.text = LobbyText.RoomState(room);
            count.text = LobbyText.RoomCount(room);
            dot.color = room.CanEnter ? openDot : closedDot;
            content.alpha = room.CanEnter ? 1f : 0.5f;
            enterButton.interactable = room.CanEnter;
        }

        public void SetExpanded(bool expanded)
        {
            cardBackground.SetActive(expanded);
            accent.SetActive(expanded);
            details.SetActive(expanded);
            chevron.localEulerAngles = new Vector3(0f, 0f, expanded ? 180f : 0f);
            layout.preferredHeight = expanded ? expandedHeight : collapsedHeight;
        }
    }
}
