using MiniChess.Client.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 편성 및 전투 패널의 스킬 버튼 하나(프리팹 템플릿). 전투에서만 비용을 그림 위에 표시한다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    ///   - 그림(art): 스킬 그림을 그림 영역에 꽉 채워 그린다(넘치는 쪽은 자름). 그림이 없는 스킬은 숨긴다.
    ///   - 아이콘(icon): 그림 영역 가운데의 작은 기호(평타의 칼 등). 비면 숨긴다.
    /// </summary>
    public class SkillButtonView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [Tooltip("사용 가능/불가/지정 중 색을 칠할 배경.")]
        [SerializeField] private Image background;
        [Tooltip("지정 중이면 강조색으로 칠할 테두리. 비워도 된다.")]
        [SerializeField] private Image frame;
        [Tooltip("그림 영역을 꽉 채우는 스킬 그림. 비워도 된다.")]
        [SerializeField] private CoverImage art;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text costText;

        public Button Button => button;
        private Image _costBadge;

        // 비용을 그림 우측 위로 옮겨 카드 아래 한 줄은 이름만 사용한다.
        internal void PlaceCostOnArt()
        {
            if (art == null || _costBadge != null)
                return;

            _costBadge = UiFactory.CreatePanel(art.transform.parent, "CostBadge", new Color32(20, 14, 34, 228));
            _costBadge.raycastTarget = false;
            UiFactory.Place(_costBadge.rectTransform, Vector2.one, new Vector2(-4f, -4f), new Vector2(90f, 48f));
            costText.transform.SetParent(_costBadge.transform, false);
            UiFactory.Stretch(costText.rectTransform);
        }

        public void Set(string skillName, string cost, Sprite iconSprite, Color backgroundColor, Color frameColor)
        {
            nameText.text = skillName;
            costText.text = cost;
            costText.gameObject.SetActive(!string.IsNullOrEmpty(cost)); // 평타 버튼은 비용 글자 없이 아이콘 + 이름
            if (_costBadge != null)
                _costBadge.gameObject.SetActive(!string.IsNullOrEmpty(cost));
            background.color = backgroundColor;
            if (frame != null)
                frame.color = frameColor;

            if (icon != null)
            {
                icon.sprite = iconSprite;
                icon.gameObject.SetActive(iconSprite != null);
            }
        }

        /// <summary>스킬 그림. focus 는 보일 세로 위치(0 = 아래, 0.5 = 가운데, 1 = 위), tint 는 곱할 색(사용 불가면 어둡게). sprite 가 null 이면 숨긴다.</summary>
        public void SetArt(Sprite sprite, float focus, Color tint)
        {
            if (art == null)
                return;

            art.gameObject.SetActive(sprite != null);
            if (sprite != null)
                art.Set(sprite, focus, tint);
        }
    }
}
