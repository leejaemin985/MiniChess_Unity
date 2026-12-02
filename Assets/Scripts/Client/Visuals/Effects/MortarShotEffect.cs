using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 박격포 기본 공격 충격 권총탄(FX_MortarShot). 총구에서 보라색 빛 덩어리가 짧은 꼬리(tracer 트레일)를 끌며 곧게 날아가고,
    /// 도착하면 방출과 빛을 끄고 보라 화염(impact)을 터뜨린다.
    /// 트레일은 발사 때 지난 궤적을 지우고 방출을 켜며, 도착하면 방출만 멈춰 남은 꼬리가 흐려지게 둔다.
    /// </summary>
    public sealed class MortarShotEffect : ProjectileEffect
    {
        [Tooltip("탄이 끄는 꼬리. projectile 아래에 둔다. 비우면 트레일 없음.")]
        [SerializeField] private TrailRenderer tracer;
        [Tooltip("탄을 따라가는 빛. 날아가는 동안만 켠다. 비우면 빛 없음.")]
        [SerializeField] private Light glow;

        protected override void OnLaunched()
        {
            if (glow != null)
                glow.enabled = true;
            if (tracer == null)
                return;

            // 풀에서 다시 꺼낼 때 이전 도착 지점에서 이어 그려지지 않게 한다.
            tracer.Clear();
            tracer.emitting = true;
        }

        protected override void OnArrived() => StopFlight();

        protected override void OnReleased()
        {
            base.OnReleased();
            StopFlight();
        }

        private void StopFlight()
        {
            if (glow != null)
                glow.enabled = false;
            if (tracer != null)
                tracer.emitting = false;
        }
    }
}
