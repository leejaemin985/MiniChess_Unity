using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// RawImage 에 스프라이트를 비율을 유지한 채 영역을 꽉 채워 그린다(넘치는 쪽은 잘라낸다). 스킬 버튼 위쪽 그림 등.
    ///   - 영역이 그림보다 가로로 길면 위아래를 자르고, 보일 세로 위치는 focus(0 = 아래, 0.5 = 가운데, 1 = 위)로 정한다.
    ///     SetAnchored 로 그리면 대신 그림의 한 높이(예: 얼굴)가 영역 위에서 정한 거리에 오게 자른다(그림 밖이 보이지 않는 한도 안에서).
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
        private bool _anchored;
        private float _anchorImageY;
        private float _anchorFromTop;

        /// <summary>그릴 스프라이트, 보일 세로 위치(0~1), 곱할 색. sprite 가 null 이면 비운다.</summary>
        public void Set(Sprite sprite, float focus, Color color)
        {
            _sprite = sprite;
            _focus = Mathf.Clamp01(focus);
            _anchored = false;
            Target.color = color;
            Apply();
        }

        /// <summary>
        /// 그림의 높이 imageY(0 = 아래, 1 = 위) 지점이 영역 위에서 fromTop(UI 단위)만큼 내려온 곳에 오도록 그린다(예: 일러스트의 얼굴 높이를 카드 줄 바로 아래에).
        /// 그림 위/아래 끝을 넘어야 맞출 수 있으면 끝에서 멈춘다. sprite 가 null 이면 비운다.
        /// </summary>
        public void SetAnchored(Sprite sprite, float imageY, float fromTop, Color color)
        {
            _sprite = sprite;
            _anchored = true;
            _anchorImageY = Mathf.Clamp01(imageY);
            _anchorFromTop = fromTop;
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
            // 씬을 떠날 때는 그림의 묶음이 먼저 풀려 스프라이트만 남을 수 있다.
            if (_sprite == null || _sprite.texture == null)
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
                    // 보일 창의 아래 끝(그림 높이 비율). 기준점 방식은 imageY 가 창 안 (1 - fromTop / 영역 높이) 에 오게 한다.
                    float bottom = _anchored
                        ? _anchorImageY - (1f - _anchorFromTop / size.y) * visible
                        : (1f - visible) * _focus;
                    uv.y += uv.height * Mathf.Clamp(bottom, 0f, 1f - visible);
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
