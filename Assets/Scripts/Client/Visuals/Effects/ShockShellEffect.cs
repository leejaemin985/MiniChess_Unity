using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 충격탄(FX_ShockShell). 조준 자세로 들어 올린 권총 총구에서 푸른 탄(projectile)이 꼬리를 끌며 수평으로 날아가고,
    /// 맞는 순간 맞은 면에서 시전자 쪽으로 불꽃이 퍼지며 원형 충격파(impact)가 뒤 배경을 일그러뜨린다.
    /// 도착 시간(travelTime)은 밀려남 출발 지연(UnitsView.knockbackDelay)과 맞춘다.
    /// </summary>
    public sealed class ShockShellEffect : ProjectileEffect
    {
        [Tooltip("탄을 따라가는 빛. 날아가는 동안만 켠다. 비우면 빛 없음.")]
        [SerializeField] private Light glow;

        protected override void OnLaunched()
        {
            if (glow != null)
                glow.enabled = true;
        }

        protected override void OnArrived()
        {
            if (glow != null)
                glow.enabled = false;
        }

        protected override void OnReleased()
        {
            base.OnReleased();
            if (glow != null)
                glow.enabled = false;
        }
    }
}
