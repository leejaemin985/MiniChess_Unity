using UnityEngine;

namespace MiniChess.Client.Units
{
    // 피격 섬광: 캐릭터 셰이더(CharacterToon)의 _ImpactColor 만 바꾼다.
    public partial class UnitBody
    {
        private static readonly int ImpactColorId = Shader.PropertyToID("_ImpactColor");

        /// <summary>몸에 더할 피격 빛(선형 색, 0 이면 없음). 무기 디졸브와 관문 통과 등 다른 연출이 넣은 값은 그대로 둔다.</summary>
        internal void SetImpactGlow(Vector4 linearColor)
        {
            foreach (Renderer target in _renderers)
            {
                if (target == null || !(target is SkinnedMeshRenderer))
                    continue;

                target.GetPropertyBlock(_block);
                _block.SetVector(ImpactColorId, linearColor);
                target.SetPropertyBlock(_block);
            }
        }
    }
}
