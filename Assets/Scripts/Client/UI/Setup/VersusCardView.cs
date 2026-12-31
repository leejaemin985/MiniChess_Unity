using MiniChess.Client.Visuals;
using TMPro;
using UnityEngine;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 대진 화면의 캐릭터 카드 하나: 얼굴 위주로 자른 일러스트와 이름.
    /// 자를 자리는 캐릭터 표시 데이터의 얼굴 영역(FaceCenter, GetFaceRect)으로 정하므로 카드마다 얼굴 크기와 높이가 비슷하다.
    /// </summary>
    public class VersusCardView : MonoBehaviour
    {
        [SerializeField] private SlantedGraphic art;
        [SerializeField] private TMP_Text nameText;
        [Tooltip("카드 폭이 얼굴 폭의 몇 배인지. 클수록 몸이 더 보인다.")]
        [SerializeField, Min(1f)] private float widthInFaces = 1.9f;
        [Tooltip("얼굴 중심의 높이(카드 아래 0 ~ 위 1).")]
        [SerializeField, Range(0f, 1f)] private float faceHeight = 0.62f;

        public void Set(CharacterVisual visual, string displayName)
        {
            nameText.text = displayName;

            Sprite illustration = visual != null ? visual.Illustration : null;
            if (illustration == null)
                art.SetTexture(null, new Rect(0f, 0f, 1f, 1f));
            else
                art.SetTexture(illustration.texture, FaceWindow(visual, illustration.rect, illustration.texture));
        }

        /// <summary>카드 비율로 자를 영역(텍스처 0~1). 일러스트를 넘지 않게 줄이고 안쪽으로 민다.</summary>
        private Rect FaceWindow(CharacterVisual visual, Rect area, Texture texture)
        {
            Rect card = art.rectTransform.rect;
            float aspect = card.width / card.height;
            float width = Mathf.Min(visual.GetFaceRect().width * widthInFaces, area.width, area.height * aspect);
            float height = width / aspect;

            float x = visual.FaceCenter.x * area.width - width * 0.5f;
            float y = visual.FaceCenter.y * area.height - height * faceHeight;
            x = area.x + Mathf.Clamp(x, 0f, area.width - width);
            y = area.y + Mathf.Clamp(y, 0f, area.height - height);
            return new Rect(x / texture.width, y / texture.height, width / texture.width, height / texture.height);
        }
    }
}
