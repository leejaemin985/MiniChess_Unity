using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// RawImage 에 스프라이트를 비율을 유지한 채 영역을 꽉 채워 그린다(넘치는 쪽은 잘라낸다). 스킬 버튼 위쪽 그림 등.
    ///   - 영역이 그림보다 가로로 길면 위아래를 자르고, 보일 세로 위치는 focus(0 = 아래, 0.5 = 가운데, 1 = 위)로 정한다.
    ///   - 영역이 그림보다 세로로 길면 좌우를 가운데 기준으로 자른다.
    /// 크기가 바뀌면(레이아웃) 다시 자른다. Sprite Atlas 에 넣는다면 회전/Tight 패킹은 끈다(textureRect 기준으로 자른다).
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [DisallowMultipleComponent]
    public class CoverImage : MonoBehaviour
    {
        private RawImage _image;
        private Sprite _sprite;
        private float _focus = 0.5f;

        /// <summary>그릴 스프라이트, 보일 세로 위치(0~1), 곱할 색. sprite 가 null 이면 비운다.</summary>
        public void Set(Sprite sprite, float focus, Color color)
        {
            _sprite = sprite;
            _focus = Mathf.Clamp01(focus);
            Target.color = color;
            Apply();
        }

        private RawImage Target => _image != null ? _image : (_image = GetComponent<RawImage>());

        private void OnRectTransformDimensionsChange()
        {
            Apply();
        }

        private void Apply()
        {
            if (_sprite == null)
            {
                Target.texture = null;
                return;
            }

            Texture texture = _sprite.texture;
            Rect source = _sprite.textureRect;
            var uv = new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height);

            Vector2 size = ((RectTransform)transform).rect.size;
            if (size.x > 0f && size.y > 0f && source.height > 0f)
            {
                float areaAspect = size.x / size.y;
                float spriteAspect = source.width / source.height;
                if (areaAspect > spriteAspect)
                {
                    float visible = spriteAspect / areaAspect;
                    uv.y += uv.height * (1f - visible) * _focus;
                    uv.height *= visible;
                }
                else
                {
                    float visible = areaAspect / spriteAspect;
                    uv.x += uv.width * (1f - visible) * 0.5f;
                    uv.width *= visible;
                }
            }

            Target.texture = texture;
            Target.uvRect = uv;
        }
    }
}
