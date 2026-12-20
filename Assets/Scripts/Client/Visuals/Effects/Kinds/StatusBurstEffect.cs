using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 상태가 걸리거나 풀린 순간 그 유닛 자리에서 한 번 재생하는 파티클 이펙트(봉인: FX_SealApply 연기 링과 돌가루, FX_SealBreak 대리석 조각).
    /// 타이밍은 파티클의 시작 지연으로 몸체 굳기/깨지기 연출에 맞춘다.
    /// riser 를 지정하면 그 아래 파티클을 걸린 유닛 몸체의 굳기 경계(IPetrifyHeight)와 같은 높이로 올린다(봉인 → 몸을 두른 연기 링이 경계를 따라 올라감).
    ///   - 놓일 때 riser 를 유닛 자리로 옮기고 그 파티클을 처음부터 다시 시작한다. 거리 방출(rateOverDistance)이 직전 자리(지난번 끝자리나 풀 자리)에서
    ///     순간이동한 거리만큼 한꺼번에 뿜지 않게 한다.
    ///   - 굳기가 끝나면(RiserWaitTime 안에 시작하지 않아도) riser 의 방출을 멈춘다. 남은 입자는 저절로 사라진다.
    /// </summary>
    public sealed class StatusBurstEffect : CastEffect
    {
        /// <summary>놓인 뒤 굳기가 시작되기를 기다리는 최대 시간(초). 상태 이펙트와 몸체 머티리얼은 같은 갱신에서 시작하지만 순서는 정해져 있지 않다.</summary>
        private const float RiserWaitTime = 0.5f;

        [Tooltip("걸린 유닛 몸체의 굳기 경계를 따라 올릴 파티클 묶음(봉인 → AuraRing). 비우면 모두 제자리에서 재생한다.")]
        [SerializeField] private Transform riser;

        private IPetrifyHeight _body;
        private bool _rising;
        private bool _followed;
        private float _waited;

        protected override void OnPlaced(Transform caster)
        {
            if (riser == null)
                return;

            _body = caster != null ? caster.GetComponentInChildren<IPetrifyHeight>() : null;
            _rising = true;
            _followed = false;
            _waited = 0f;
            riser.localPosition = Vector3.zero;
            if (TryGetHeight(out float height))
                SetRiserHeight(height);

            foreach (ParticleSystem particle in riser.GetComponentsInChildren<ParticleSystem>())
            {
                particle.Simulate(0f, false, true);
                particle.Play(false);
            }
        }

        protected override void OnReleased()
        {
            _rising = false;
        }

        protected override void Update()
        {
            base.Update();
            if (!_rising)
                return;

            if (TryGetHeight(out float height))
            {
                _followed = true;
                SetRiserHeight(height);
                return;
            }

            _waited += Time.deltaTime;
            if (_followed || _waited >= RiserWaitTime)
                StopRiser();
        }

        /// <summary>걸린 유닛 몸체가 굳는 중이면 경계 높이. 몸체가 없거나 지워졌으면 false.</summary>
        private bool TryGetHeight(out float height)
        {
            height = 0f;
            return _body is Object body && body != null && _body.TryGetPetrifyHeight(out height);
        }

        private void SetRiserHeight(float height)
        {
            Vector3 position = riser.position;
            position.y = height;
            riser.position = position;
        }

        private void StopRiser()
        {
            _rising = false;
            foreach (ParticleSystem particle in riser.GetComponentsInChildren<ParticleSystem>())
                particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
