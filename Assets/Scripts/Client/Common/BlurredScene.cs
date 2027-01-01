using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// 카메라가 보는 장면을 한 번 찍어 흐린 그림으로 만든다(화면을 덮는 창의 배경). UI 캔버스는 찍히지 않는다.
    /// 작게 줄였다가 다시 키우는 것을 되풀이해 흐리므로 셰이더가 필요 없고, 찍을 때만 비용이 든다. 다 쓰면 Release 한다.
    /// </summary>
    public sealed class BlurredScene
    {
        /// <summary>찍는 그림의 높이(픽셀), 절반으로 줄이는 횟수, 줄였다 키우기를 되풀이하는 횟수. 되풀이하면 각진 자국이 풀린다.</summary>
        private const int Height = 480;
        private const int Steps = 2;
        private const int Passes = 3;

        private RenderTexture _texture;

        /// <summary>지금 장면의 흐린 그림. 카메라가 없으면 null. 다시 찍으면 이전 그림은 버린다.</summary>
        public Texture Capture(Camera camera)
        {
            Release();
            if (camera == null)
                return null;

            int width = Mathf.Max(1, Mathf.RoundToInt(Height * camera.aspect));
            _texture = new RenderTexture(width, Height, 24) { name = "BlurredScene", wrapMode = TextureWrapMode.Clamp };

            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = _texture;
            camera.Render();
            camera.targetTexture = previous;

            for (int i = 0; i < Passes; i++)
                Blur(_texture);
            return _texture;
        }

        public void Release()
        {
            if (_texture == null)
                return;

            _texture.Release();
            Object.Destroy(_texture);
            _texture = null;
        }

        private static void Blur(RenderTexture texture)
        {
            var chain = new RenderTexture[Steps + 1];
            chain[0] = texture;
            for (int i = 1; i <= Steps; i++)
            {
                chain[i] = RenderTexture.GetTemporary(texture.width >> i, texture.height >> i, 0, texture.format);
                chain[i].filterMode = FilterMode.Bilinear;
                chain[i].wrapMode = TextureWrapMode.Clamp;
                Graphics.Blit(chain[i - 1], chain[i]);
            }

            for (int i = Steps; i > 0; i--)
            {
                Graphics.Blit(chain[i], chain[i - 1]);
                RenderTexture.ReleaseTemporary(chain[i]);
            }
        }
    }
}
