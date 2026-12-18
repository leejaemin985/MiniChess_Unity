using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 정화(FX_Purify). 금빛 불티 투사체가 일렁임을 끌며 대상에게 날아가고, 닿으면 대상 몸에서 금빛 불이 확 타올라
    /// 검은 재(디버프)를 태워 날리고 곧바로 꺼진다. 연소 순서는 impact 하위 파티클의 버스트 시점과 시작 지연으로 맞춘다.
    /// 발사 대기로 모션과 함께 시작해 스킬 클립의 Hit 이벤트(손을 뻗는 순간)에 쏘고, 디버프 해제(배지, 봉인 파편 등)는 불에 타는 도중(cleanseDelay)에 보인다.
    /// </summary>
    public sealed class PurifyEffect : ProjectileEffect
    {
        private const float Fps = 30f;

        [Tooltip("스킬 클립에 Hit 이벤트가 없을 때만 쓰는 발사 프레임(모션 시작부터, 30fps). 있으면 Hit 시간에 쏜다.")]
        [SerializeField, Min(1f)] private float releaseFrame = 11f;
        [Tooltip("불이 붙고(도착) 디버프 해제를 보일 때까지의 시간(초). 연소가 가장 거셀 때(Fire/Ash 방출 최고점 약 0.3초)에 맞춘다.")]
        [SerializeField, Min(0f)] private float cleanseDelay = 0.3f;

        public override float LaunchDelay => releaseFrame / Fps;

        protected override bool LaunchesOnCasterHit => true;

        protected override float ResultDelay => cleanseDelay;

        protected override void OnLaunched()
        {
            // 연소는 몸을 감싸야 하므로 명중 지점(몸 높이, 시전자 쪽으로 당김) 대신 대상 칸 윗면 중심에 세운다.
            if (Impact != null)
                Impact.transform.SetPositionAndRotation(TargetCell, Quaternion.identity);
        }
    }
}
