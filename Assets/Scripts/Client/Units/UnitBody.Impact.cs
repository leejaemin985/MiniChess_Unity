using UnityEngine;

namespace MiniChess.Client.Units
{
    public partial class UnitBody
    {
        private static readonly int ImpactColorId = Shader.PropertyToID("_ImpactColor");

        // 무기 디졸브와 관문 통과 등 다른 연출의 값을 보존한다.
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

        /// <summary>몸체 사본의 전용 Blink 복제본만 조정한다. 순간이동이 쓰는 원래 색과 떨림 설정은 유지한다.</summary>
        internal void FadeAfterimage(float lifetime)
        {
            BlinkOut(lifetime);
            foreach (Material clone in _blinkClones)
            {
                clone.SetVector("_BlinkEdgeColor", new Vector4(3.8f, 1.9f, 0.65f, 1f));
                clone.SetFloat("_BlinkJitter", 2f);
                clone.SetFloat("_BlinkStripeWidth", 3f);
            }
            SetImpactGlow(new Vector4(1.9f, 0.8f, 0.25f, 0f));
        }
    }
}
