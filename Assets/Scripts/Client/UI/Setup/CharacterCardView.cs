using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 캐릭터 선택 화면의 캐릭터 카드 하나(프리팹 템플릿): 얼굴 그림, 이름 띠, 테두리, 편성 표시.
    /// 캐릭터 격자와 아래 편성 칸이 함께 쓴다(편성 칸은 이름 없이 얼굴과 빼기 버튼만, 비면 빈 칸 표시).
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// </summary>
    public class CharacterCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [Tooltip("카드를 꽉 채우는 얼굴 그림(얼굴 영역 스프라이트).")]
        [SerializeField] private CoverImage face;
        [Tooltip("이름 띠(이름 글자 포함). 비워도 된다(편성 칸).")]
        [SerializeField] private GameObject nameStrip;
        [SerializeField] private TMP_Text nameText;
        [Tooltip("보고 있는 캐릭터면 강조색으로 칠할 테두리.")]
        [SerializeField] private Image frame;
        [Tooltip("보고 있는 캐릭터면 켜는 굵은 테두리. 비워도 된다.")]
        [SerializeField] private GameObject glow;
        [Tooltip("편성에 넣은 캐릭터 표시. 비워도 된다.")]
        [SerializeField] private GameObject lineupBadge;
        [Tooltip("비어 있는 편성 칸 표시(옅은 테두리 등). 비워도 된다.")]
        [SerializeField] private GameObject emptyMark;
        [Tooltip("편성 칸 모서리의 빼기(X) 버튼. 비워도 된다(격자 카드).")]
        [SerializeField] private Button removeButton;

        [SerializeField] private Color frameColor = new Color(1f, 1f, 1f, 0.18f);
        [SerializeField] private Color focusedFrameColor = new Color32(0xF2, 0xC9, 0x6B, 0xFF);
        [Tooltip("편성에 쓸 수 없는 캐릭터(필수 수치가 비었음)의 얼굴 색.")]
        [SerializeField] private Color unavailableFaceColor = new Color(0.35f, 0.35f, 0.35f, 1f);

        public Button Button => button;

        /// <summary>편성에서 빼는 버튼. 격자 카드에는 없다(null).</summary>
        public Button RemoveButton => removeButton;

        /// <param name="faceSprite">얼굴 그림. null 이면 비운다.</param>
        /// <param name="displayName">이름 띠 글자. 이름 띠가 없는 카드(편성 칸)는 무시한다.</param>
        /// <param name="focused">지금 보고 있는 캐릭터(강조 테두리).</param>
        /// <param name="inLineup">편성에 넣은 캐릭터.</param>
        /// <param name="available">편성에 쓸 수 있는 캐릭터. 아니면 얼굴을 어둡게 한다.</param>
        /// <param name="removable">지금 편성에서 뺄 수 있다(빼기 버튼을 보인다).</param>
        public void Set(Sprite faceSprite, string displayName, bool focused, bool inLineup, bool available, bool removable = false)
        {
            face.gameObject.SetActive(faceSprite != null);
            if (faceSprite != null)
                face.Set(faceSprite, 0.5f, available ? Color.white : unavailableFaceColor);

            if (nameStrip != null)
                nameStrip.SetActive(true);
            if (nameText != null)
                nameText.text = displayName;

            frame.color = focused ? focusedFrameColor : frameColor;
            if (glow != null)
                glow.SetActive(focused);
            if (lineupBadge != null)
                lineupBadge.SetActive(inLineup);
            if (emptyMark != null)
                emptyMark.SetActive(false);
            if (removeButton != null)
                removeButton.gameObject.SetActive(removable);
            button.interactable = true;
        }

        /// <summary>비어 있는 편성 칸. 누를 수 없다.</summary>
        public void SetEmpty()
        {
            face.gameObject.SetActive(false);
            if (nameStrip != null)
                nameStrip.SetActive(false);
            frame.color = Color.clear;
            if (glow != null)
                glow.SetActive(false);
            if (lineupBadge != null)
                lineupBadge.SetActive(false);
            if (emptyMark != null)
                emptyMark.SetActive(true);
            if (removeButton != null)
                removeButton.gameObject.SetActive(false);
            button.interactable = false;
        }
    }
}
