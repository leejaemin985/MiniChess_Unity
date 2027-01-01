using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 배치 패널의 원형 얼굴 버튼 하나. 평소에는 은색 고리와 오른쪽 아래 역할 배지, 고르면 빛나는 금색 고리와 가운데 아래 체크 배지를 보인다.
    /// 고리와 배지 그림에 색이 들어 있어 평소 묶음(normal)과 고른 묶음(selected)을 통째로 바꿔 보인다.
    /// </summary>
    public class PlacementTokenView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image face;
        [SerializeField] private GameObject normal;
        [SerializeField] private GameObject selected;
        [SerializeField] private Image roleImage;

        public Button Button => button;

        public void Set(Sprite faceSprite, Sprite roleIcon)
        {
            face.sprite = faceSprite;
            face.enabled = faceSprite != null;
            roleImage.sprite = roleIcon;
            roleImage.enabled = roleIcon != null;
        }

        public void SetSelected(bool isSelected)
        {
            normal.SetActive(!isSelected);
            selected.SetActive(isSelected);
        }
    }
}
