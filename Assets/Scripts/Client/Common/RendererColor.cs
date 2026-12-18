using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>렌더러의 기본 색(URP 셰이더의 _BaseColor)을 MaterialPropertyBlock 으로 바꾼다. 머티리얼을 복제하지 않는다.</summary>
    public static class RendererColor
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>renderer 의 지금 블록 값에 색만 바꿔 넣는다. block 은 부르는 쪽이 들고 있는 것을 다시 쓴다(매번 만들지 않게).</summary>
        public static void SetBaseColor(Renderer renderer, MaterialPropertyBlock block, Color color)
        {
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
        }
    }
}
