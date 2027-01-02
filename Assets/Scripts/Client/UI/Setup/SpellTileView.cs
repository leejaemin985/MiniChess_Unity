using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 스펠 하나(프리팹 템플릿): 아이콘, 이름, 테두리, 고름 표시. 스펠 선택 창의 타일과 편성 옆 스펠 칸이 함께 쓴다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// </summary>
    public class SpellTileView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image icon;
        [Tooltip("스펠 이름. 비워도 된다.")]
        [SerializeField] private TMP_Text nameText;
        [Tooltip("스펠을 고르기 전 이름 자리에 보일 글자(편성 옆 스펠 칸).")]
        [SerializeField] private string emptyName;
        [SerializeField] private Image background;
        [SerializeField] private Image frame;
        [Tooltip("평소 테두리 그림(흰색, 9-slice).")]
        [SerializeField] private Sprite frameSprite;
        [Tooltip("고른 스펠의 굵은 테두리 그림(흰색, 9-slice).")]
        [SerializeField] private Sprite selectedFrameSprite;
        [Tooltip("고른 스펠에만 켜는 표시(모서리 체크, 편성 옆 스펠 칸은 빛번짐). 비워도 된다.")]
        [SerializeField] private GameObject selectedMark;

        [SerializeField] private Color backgroundColor = new Color32(0x18, 0x17, 0x1E, 0xFF);
        [SerializeField] private Color selectedBackgroundColor = new Color32(0x1B, 0x18, 0x28, 0xFF);
        [SerializeField] private Color frameColor = new Color32(0x9C, 0x99, 0xA0, 0xFF);
        [SerializeField] private Color selectedFrameColor = new Color32(0xC5, 0x7D, 0xF8, 0xFF);
        [Tooltip("골라야 하는데 비어 있는 스펠 칸의 테두리.")]
        [SerializeField] private Color requiredFrameColor = new Color32(0xF2, 0xC9, 0x6B, 0xFF);
        [SerializeField] private Color emptyIconColor = new Color(1f, 1f, 1f, 0.45f);

        public Button Button => button;

        public void Set(string spellName, Sprite sprite, Color iconColor, bool selected)
        {
            Draw(spellName, sprite, iconColor, selected, selected ? selectedFrameColor : frameColor);
        }

        /// <summary>고르기 전의 스펠 칸. required 면(나머지는 다 골랐음) 테두리를 강조한다.</summary>
        public void SetEmpty(Sprite sprite, bool required)
        {
            Draw(emptyName, sprite, emptyIconColor, false, required ? requiredFrameColor : frameColor);
        }

        private void Draw(string spellName, Sprite sprite, Color iconColor, bool selected, Color border)
        {
            if (nameText != null)
                nameText.text = spellName;
            icon.sprite = sprite;
            icon.color = iconColor;
            icon.enabled = sprite != null;
            background.color = selected ? selectedBackgroundColor : backgroundColor;
            frame.sprite = selected ? selectedFrameSprite : frameSprite;
            frame.color = border;
            if (selectedMark != null)
                selectedMark.SetActive(selected);
        }
    }
}
