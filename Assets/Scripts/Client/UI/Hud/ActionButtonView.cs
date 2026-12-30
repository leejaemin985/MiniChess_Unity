using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 하단 패널의 공격·스킬 버튼 하나(프리팹 템플릿): 윗줄에 작은 그림과 이름, 아랫줄에 비용(◆ 3). 상세 설명은 마우스를 올리면 말풍선으로 본다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    ///   - 그림(art): 스킬 그림을 작은 칸에 꽉 채워 그린다(넘치는 쪽은 자름).
    ///   - 아이콘(icon): 그림 대신 쓰는 기호(공격의 칼 등). 그림도 아이콘도 없으면 칸을 숨긴다.
    /// </summary>
    public class ActionButtonView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [Tooltip("사용할 수 없으면 버튼 전체를 흐리게 한다.")]
        [SerializeField] private CanvasGroup group;
        [Tooltip("평소/지정 중 색을 칠할 배경.")]
        [SerializeField] private Image background;
        [SerializeField] private Image frame;
        [Tooltip("그림과 아이콘을 담는 칸.")]
        [SerializeField] private GameObject iconSlot;
        [SerializeField] private CoverImage art;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text costText;

        public Button Button => button;

        public void Set(string skillName, string cost, Color backgroundColor, Color frameColor, float alpha)
        {
            nameText.text = skillName;
            costText.text = cost;
            background.color = backgroundColor;
            frame.color = frameColor;
            group.alpha = alpha;
        }

        /// <summary>스킬 그림. focus 는 보일 세로 위치(0 = 아래, 0.5 = 가운데, 1 = 위). null 이면 칸을 숨긴다.</summary>
        public void SetArt(Sprite sprite, float focus)
        {
            iconSlot.SetActive(sprite != null);
            icon.gameObject.SetActive(false);
            art.gameObject.SetActive(sprite != null);
            if (sprite != null)
                art.Set(sprite, focus, Color.white);
        }

        /// <summary>그림 대신 쓰는 기호. null 이면 칸을 숨긴다.</summary>
        public void SetIcon(Sprite sprite)
        {
            iconSlot.SetActive(sprite != null);
            art.gameObject.SetActive(false);
            icon.gameObject.SetActive(sprite != null);
            icon.sprite = sprite;
        }
    }
}
