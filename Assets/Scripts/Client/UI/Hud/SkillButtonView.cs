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
        private Image _lock;
        private HudAccent _selected;
        private HudAccent _flare;

        // 비용을 그림 우측 위로 옮겨 카드 아래 한 줄은 이름만 사용한다.
        internal void PlaceCostOnArt()
        {
            if (art == null || _costBadge != null)
                return;

            Transform top = art.transform.parent;
            HudAccent.Wash(top, new Color32(15, 10, 31, 117), Color.clear);
            _costBadge = UiFactory.CreatePanel(top, "CostBadge", new Color32(17, 13, 32, 238));
            _costBadge.raycastTarget = false;
            _costBadge.gameObject.AddComponent<RoundedFrame>().Thickness = 0f;
            UiFactory.Place(_costBadge.rectTransform, Vector2.one, new Vector2(-6f, -6f), new Vector2(82f, 44f));
            costText.transform.SetParent(_costBadge.transform, false);
            UiFactory.Stretch(costText.rectTransform);
            _lock = UiFactory.CreatePanel(top, "Lock", _costBadge.color);
            _lock.raycastTarget = false;
            _lock.gameObject.AddComponent<RoundedFrame>().Thickness = 0f;
            UiFactory.Place(_lock.rectTransform, Vector2.up, new Vector2(6f, -6f), new Vector2(44f, 44f));
            HudAccent.Unavailable(_lock.transform).rectTransform.sizeDelta = new Vector2(-22f, -18f);
            var gold = new Color32(255, 223, 151, 255);
            _flare = HudAccent.Wash(top, new Color32(255, 193, 88, 107), Color.clear);
            _selected = HudAccent.Jewel(transform, new Vector2(0.5f, 0f), new Vector2(0f, 59f), 25f, gold);
            HudPress.Attach(button);
        }

        // 읽기 전용인 적의 스킬과 행동을 마친 아군의 스킬을 구별한다.
        internal void SetBattleState(bool usable, bool active)
        {
            if (_costBadge == null)
                return;
            bool locked = !usable && !active && button.interactable;
            _lock.gameObject.SetActive(locked);
            _selected.enabled = _flare.enabled = active;
            nameText.color = active ? new Color32(255, 222, 157, 255)
                : locked ? new Color32(184, 178, 201, 255) : Color.white;
            if (icon != null)
                icon.color = locked ? new Color32(158, 157, 181, 255) : Color.white;
            if (frame != null)
            {
                if (frame.TryGetComponent(out RoundedFrame edge))
                    edge.Thickness = active ? 4f : 1.5f;
                if (active)
                    frame.color = new Color32(255, 214, 133, 255);
            }
        }

        public void Set(string skillName, string cost, Sprite iconSprite, Color backgroundColor, Color frameColor)
        {
            nameText.text = skillName;
            costText.text = cost;
            costText.gameObject.SetActive(!string.IsNullOrEmpty(cost));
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
