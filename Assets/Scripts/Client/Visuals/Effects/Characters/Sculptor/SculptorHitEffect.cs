using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 조각가 기본 공격 명중(FX_SculptorHit). 정원사 명중(FX_GardenerHit)을 금과 같은 푸른색으로 바꾼 것: 선/반짝임 + 잎 파편,
    /// 그리고 금 색으로 빛나는 돌 조각(Rocks, 메쉬 파티클)이 위로 튀었다가 떨어지고(충돌 없음), 수명 끝에 텍스처 알파 모양대로 녹아 사라진다.
    /// 충격 고리는 끌 자리에서 터진다(ChiselCrack.strikeRing).
    /// 파티클은 허공에 뜬 끌 높이(aimHeight)의 자식에 둔다(끌 날 방향 직선 위에서 터진다). 카메라 쪽으로 당길 때도 그 높이를 기준으로 삼는다.
    /// </summary>
    public sealed class SculptorHitEffect : HitEffect
    {
        [Tooltip("끌이 떠 있는 높이(칸 윗면 기준, m). 파티클 자식의 높이와 맞춘다.")]
        [SerializeField] private float aimHeight = 0.78f;

        protected override float AimHeight => aimHeight;
    }
}
