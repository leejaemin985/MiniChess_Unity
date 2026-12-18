using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 재봉사 기본 공격 명중(FX_SeamstressHit). 바늘이 꽂히는 높이에서 번쩍임 + 퍼지는 링 + 별빛이 터진다. 연출은 모두 파티클이다.
    /// 파티클은 바늘 높이(aimHeight)의 자식에 둔다. 카메라 쪽으로 당길 때도 그 높이를 기준으로 삼아 화면에서 바늘 끝과 겹친다.
    /// </summary>
    public sealed class SeamstressHitEffect : HitEffect
    {
        [Tooltip("바늘이 꽂히는 높이(칸 윗면 기준, m). 파티클 자식의 높이와 맞춘다.")]
        [SerializeField] private float aimHeight = 0.66f;

        protected override float AimHeight => aimHeight;
    }
}
