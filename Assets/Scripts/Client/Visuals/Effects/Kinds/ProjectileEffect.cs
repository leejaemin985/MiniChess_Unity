using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 시전자 → 대상으로 날아가 명중하는 투사체 이펙트의 기반(장거리 조준 등). 끝나면 스스로 풀로 돌아간다.
    /// projectile(하위 파티클 포함)이 일정 속도로 날아가고, 도착하면 방출을 멈추고 impact 를 대상 자리에서 재생한다. endOnArrive 의 입자는 도착할 때 수명을 끝낸다.
    /// LaunchDelay 가 있으면 Place 뒤 그만큼 기다렸다가 발사한다(그동안 모델은 숨긴다, 조준 연출 등).
    /// projectile 의 +Z 가 날아가는 방향이 되게 만든다. impact 는 +Z 가 시전자 쪽을 향한다.
    /// 날아가는 동안만 쓰는 부품(꼬리 tracer, 빛 glow, 도는 부분 spinner)은 넣은 것만 쓴다. 부품으로 되는 투사체는 이 컴포넌트를 그대로 붙이고,
    /// 따로 하는 일(조준, 기 모으기 등)이 있을 때만 파생 클래스를 만든다.
    /// </summary>
    public class ProjectileEffect : EffectBase
    {
        /// <summary>도는 부분(spinner)의 축.</summary>
        public enum SpinAxis
        {
            /// <summary>월드 위쪽 축으로 수평으로 돈다(볼라).</summary>
            Up,
            /// <summary>날아가는 방향의 오른쪽 축으로 앞뒤로 뒤집힌다(약병).</summary>
            Side,
        }

        [Tooltip("날아가는 부분(머리/꼬리 파티클). 꼬리처럼 남는 파티클은 World 시뮬레이션으로 둔다.")]
        [SerializeField] private Transform projectile;
        [Tooltip("명중 연출의 루트(하위 파티클 포함). 도착할 때 재생한다.")]
        [SerializeField] private ParticleSystem impact;
        [Tooltip("날아가는 모델의 렌더러(볼라 추/밧줄 등). 도착하면 숨기고, 다시 꺼낼 때 보인다. 파티클만 쓰면 비워 둔다.")]
        [SerializeField] private Renderer[] hideOnArrive = new Renderer[0];
        [Tooltip("도착하면 입자의 수명을 바로 끝낼 파티클. 하위 이미터로 꼬리를 그리는 보이지 않는 입자처럼, 남겨 두면 도착한 뒤에도 움직이며 꼬리를 더 그리는 것을 넣는다. 이미 그려진 꼬리(하위 이미터의 입자)는 남아 서서히 사라진다.")]
        [SerializeField] private ParticleSystem[] endOnArrive = new ParticleSystem[0];

        [Tooltip("날아가는 속도(월드 단위/초).")]
        [SerializeField, Min(0.1f)] private float speed = 18f;
        [Tooltip("0 보다 크면 거리와 상관없이 이 시간(초)에 도착한다(speed 무시). 이 스킬로 밀려나는 유닛은 도착할 때 출발한다.")]
        [SerializeField, Min(0f)] private float travelTime;
        [Tooltip("시전자 칸 윗면에서 발사 지점까지 높이.")]
        [SerializeField] private float launchHeight = 0.6f;
        [Tooltip("발사 지점을 대상 쪽(수평)으로 내미는 거리. 몸 앞에 든 총구 등에서 쏠 때 쓴다.")]
        [SerializeField, Min(0f)] private float launchForward;
        [Tooltip("발사 지점을 옆으로 옮기는 거리(대상 쪽을 볼 때 오른쪽이 +). 오른손에 든 것을 던질 때 쓴다.")]
        [SerializeField] private float launchSide;
        [Tooltip("대상 칸 윗면에서 명중 지점까지 높이.")]
        [SerializeField] private float hitHeight = 0.5f;
        [Tooltip("명중 지점을 대상에서 시전자 쪽으로 당기는 거리. 대상 몸통(캡슐) 안에서 터지지 않게 한다.")]
        [SerializeField, Min(0f)] private float hitPullback = 0.35f;
        [Tooltip("포물선 꼭대기 높이(직선 대비). 0 이면 직선으로 날아간다. 포물선이면 projectile 의 +Z 가 궤적 접선을 따라간다.")]
        [SerializeField, Min(0f)] private float arcHeight;
        [Tooltip("0 보다 크면 포물선 높이를 수평 거리에 비례시킨다(높이 = 거리 × 이 값, arcHeight 무시). 거리와 상관없이 같은 각도로 던진다.")]
        [SerializeField, Min(0f)] private float arcPerDistance;

        [Tooltip("날아가는 동안 끄는 꼬리(빛줄기 등). projectile 아래에 둔다. 발사 때 지난 궤적을 지우고 방출을 켜며, 도착하면 방출만 멈춰 남은 꼬리가 흐려지게 둔다. 비우면 없음.")]
        [SerializeField] private TrailRenderer tracer;
        [Tooltip("날아가는 동안만 켜는 빛(탄을 따라가는 빛 등). 비우면 없음.")]
        [SerializeField] private Light glow;
        [Tooltip("날아가는 동안 도는 부분(볼라의 추와 밧줄, 약병 등). projectile 아래에 둔다. 발사 때 처음 각도로 돌아간다. 비우면 돌지 않는다.")]
        [SerializeField] private Transform spinner;
        [Tooltip("도는 속도(도/초).")]
        [SerializeField] private float spinSpeed = 900f;
        [Tooltip("도는 축. Up: 월드 위쪽 축으로 수평으로 돈다(볼라). Side: 날아가는 방향의 오른쪽 축으로 앞뒤로 뒤집힌다(약병).")]
        [SerializeField] private SpinAxis spinAxis = SpinAxis.Up;

        private static ParticleSystem.Particle[] _endBuffer;

        private ParticleSystem[] _projectileParticles;
        private Quaternion? _spinnerRest;
        private float _arc;
        private Vector3 _from;
        private Vector3 _to;
        private float _duration;
        private float _launchDelay;
        private float _elapsed;
        private bool _flying;
        private bool _launched;

        protected override bool ReleaseWhenFinished => true;

        protected override bool PlayParticlesOnSpawn => false;

        protected override bool IsFinished => !_flying && !IsAnyParticleAlive();

        /// <summary>날아가는 부분.</summary>
        protected Transform Projectile => projectile;

        /// <summary>명중 연출의 루트. 없으면 null.</summary>
        protected ParticleSystem Impact => impact;

        /// <summary>발사 지점(월드).</summary>
        protected Vector3 LaunchPoint => _from;

        /// <summary>명중 지점(월드, hitPullback 적용 후).</summary>
        protected Vector3 HitPoint => _to;

        /// <summary>대상 칸 윗면 중심(월드, Place 에 넘긴 값).</summary>
        protected Vector3 TargetCell { get; private set; }

        /// <summary>
        /// Place 뒤 발사까지 기다리는 시간(초). 0 이면 바로 발사한다. 0 보다 크면 스킬 모션과 함께 먼저 재생하는 조준형 투사체다(SkillEffectsView.HasAimedProjectile).
        /// LaunchesOnCasterHit 이면 시전자 클립의 Hit 시간을 받았을 때 그것을 대신 쓴다.
        /// </summary>
        public virtual float LaunchDelay => 0f;

        /// <summary>
        /// 발사 대기를 시전자 동작 클립의 Hit 이벤트(손을 놓는 순간)로 정하는지. 켜면 Place 에 넘긴 시전자 Hit 시간을 쓰고,
        /// 넘기지 않았으면(클립에 이벤트가 없음) LaunchDelay 를 쓴다. 이펙트 쪽 프레임 값을 클립과 따로 맞추지 않게 한다.
        /// </summary>
        protected virtual bool LaunchesOnCasterHit => false;

        /// <summary>Place 뒤 지난 시간(초).</summary>
        protected float Elapsed => _elapsed;

        /// <summary>대상이 이 스킬로 밀려(당겨져) 도착한 칸 윗면 중심(월드). 밀리지 않았거나 모르면 null.</summary>
        protected Vector3? PushedTo { get; private set; }

        /// <summary>대상이 밀려 도착한 칸을 알려 준다(Place 다음에 호출). 밀린 자리에 연출을 이어 붙이는 이펙트가 쓴다.</summary>
        public void SetPushedTo(Vector3? cellTop)
        {
            PushedTo = cellTop;
        }

        /// <summary>시전자 뷰(UnitView). 모르면 null.</summary>
        protected Transform Caster { get; private set; }

        /// <summary>시전자 뷰를 알려 준다(Place 다음에 호출). 시전자 손/무기에서 이어지는 연출(사슬 속박 등)이 발사 때부터 쓴다.</summary>
        public void SetCaster(Transform caster)
        {
            Caster = caster;
        }

        /// <summary>0 보다 크면 거리와 상관없이 이 시간(초)에 도착한다. 기본은 인스펙터의 travelTime, 타임라인으로 도착 시점이 정해진 이펙트가 바꾼다.</summary>
        protected virtual float TravelTime => travelTime;

        private ParticleSystem[] ProjectileParticles =>
            _projectileParticles ?? (_projectileParticles = projectile.GetComponentsInChildren<ParticleSystem>(true));

        /// <summary>from → to 로 Place 했을 때 날아가는 시간(초). 프리팹에서 불러 발사 전에 도착 시점을 계산할 때 쓴다.</summary>
        public float GetFlightTime(Vector3 from, Vector3 to)
        {
            (Vector3 launch, Vector3 hit) = GetFlightPoints(from, to);
            return TravelTime > 0f ? TravelTime : (hit - launch).magnitude / speed;
        }

        /// <summary>도착(impact 재생)부터 타격 결과(상태 반영, 피해 숫자)를 보일 때까지의 시간(초). 명중 연출 도중에 결과를 보이는 이펙트(정화 연소 등)가 바꾼다.</summary>
        protected virtual float ResultDelay => 0f;

        /// <summary>from → to 로 Place 했을 때 타격 결과를 보일 때까지 걸리는 시간(초, 발사 전 대기 + 날아가는 시간 + 결과 지연).</summary>
        /// <param name="casterHitTime">시전자 동작 클립의 Hit 시간(초, Place 와 같은 값). 없으면 null.</param>
        public float GetArrivalTime(Vector3 from, Vector3 to, float? casterHitTime = null) =>
            GetLaunchDelay(casterHitTime) + GetFlightTime(from, to) + ResultDelay;

        private float GetLaunchDelay(float? casterHitTime) =>
            LaunchesOnCasterHit && casterHitTime.HasValue ? casterHitTime.Value : LaunchDelay;

        /// <param name="from">시전자 칸 윗면 중심(월드).</param>
        /// <param name="to">대상 칸 윗면 중심(월드).</param>
        /// <param name="casterHitTime">시전자 동작 클립의 Hit 시간(초, 모션 시작 기준). 조준형 투사체를 모션과 함께 꺼낼 때 넘긴다. 없으면 null.</param>
        public void Place(Vector3 from, Vector3 to, float? casterHitTime = null)
        {
            TargetCell = to;
            (_from, _to) = GetFlightPoints(from, to);
            Vector3 direction = _to - _from;
            _arc = arcPerDistance > 0f ? new Vector3(direction.x, 0f, direction.z).magnitude * arcPerDistance : arcHeight;

            Quaternion facing = direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;

            transform.SetPositionAndRotation(_from, Quaternion.identity);
            projectile.SetPositionAndRotation(_from, facing);
            if (impact != null)
                impact.transform.SetPositionAndRotation(_to, facing * Quaternion.Euler(0f, 180f, 0f));

            _duration = GetFlightTime(from, to);
            _launchDelay = GetLaunchDelay(casterHitTime);
            PushedTo = null;
            Caster = null;
            _elapsed = 0f;
            _flying = true;
            _launched = false;
            if (_launchDelay > 0f)
            {
                SetModelVisible(false);
                StopFlightParts();
                // 발사 전 대기 동안 이전 궤적의 꼬리가 남아 보이지 않게 한다.
                if (tracer != null)
                    tracer.Clear();
                OnAimStarted();
            }
            else
            {
                Launch();
            }
        }

        private void Launch()
        {
            _launched = true;
            projectile.position = _from;
            SetModelVisible(true);
            foreach (ParticleSystem particle in ProjectileParticles)
                particle.Play(false);
            StartFlightParts();
            OnLaunched();
        }

        protected override void OnReleased()
        {
            _flying = false;
            StopFlightParts();
        }

        protected override void Update()
        {
            if (_flying)
            {
                _elapsed += Time.deltaTime;
                if (!_launched)
                {
                    if (_elapsed < _launchDelay)
                    {
                        base.Update();
                        return;
                    }
                    Launch();
                }

                float flight = _elapsed - _launchDelay;
                float t = _duration > 0f ? Mathf.Clamp01(flight / _duration) : 1f;
                projectile.position = PointAt(t);
                if (_arc > 0f)
                {
                    // 궤적 접선(미분: 직선 성분 + 4h(1-2t) 위쪽)으로 머리를 돌린다.
                    Vector3 tangent = (_to - _from) + Vector3.up * (4f * _arc * (1f - 2f * t));
                    if (tangent.sqrMagnitude > 0.0001f)
                        projectile.rotation = Quaternion.LookRotation(tangent);
                }
                Spin();
                if (t >= 1f)
                    Arrive();
            }

            base.Update();
        }

        /// <summary>발사 지점과 명중 지점(hitPullback 적용 후).</summary>
        private (Vector3 Launch, Vector3 Hit) GetFlightPoints(Vector3 from, Vector3 to)
        {
            Vector3 launch = from + Vector3.up * launchHeight;
            Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
            if (flat.sqrMagnitude > 0.0001f)
            {
                Vector3 forward = flat.normalized;
                launch += forward * launchForward + Vector3.Cross(Vector3.up, forward) * launchSide;
            }
            Vector3 hit = to + Vector3.up * hitHeight;
            Vector3 direction = hit - launch;
            if (direction.magnitude > hitPullback)
                hit -= direction.normalized * hitPullback;
            return (launch, hit);
        }

        private Vector3 PointAt(float t) =>
            Vector3.Lerp(_from, _to, t) + Vector3.up * (4f * _arc * t * (1f - t));

        private void SetModelVisible(bool visible)
        {
            foreach (Renderer model in hideOnArrive)
            {
                if (model != null)
                    model.enabled = visible;
            }
        }

        private void Arrive()
        {
            _flying = false;
            SetModelVisible(false);
            foreach (ParticleSystem particle in ProjectileParticles)
                particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (ParticleSystem particle in endOnArrive)
            {
                if (particle != null)
                    EndLifetimes(particle);
            }
            StopFlightParts();
            if (impact != null)
                impact.Play(true);
            OnArrived();
        }

        /// <summary>
        /// 입자의 남은 수명을 0 으로 만들어 다음 갱신에 죽게 한다. Clear 는 하위 이미터가 이미 낸 입자(그려진 꼬리)까지 지워서 쓰지 않는다.
        /// </summary>
        private static void EndLifetimes(ParticleSystem system)
        {
            int count = system.particleCount;
            if (count == 0)
                return;

            if (_endBuffer == null || _endBuffer.Length < count)
                _endBuffer = new ParticleSystem.Particle[count];
            count = system.GetParticles(_endBuffer, count);
            for (int i = 0; i < count; i++)
                _endBuffer[i].remainingLifetime = 0f;
            system.SetParticles(_endBuffer, count);
        }

        /// <summary>발사 때 날아가는 동안의 부품을 켠다: 꼬리는 지난 궤적을 지우고 방출, 빛은 켜고, 도는 부분은 처음 각도로.</summary>
        private void StartFlightParts()
        {
            if (tracer != null)
            {
                // 풀에서 다시 꺼낼 때 이전 도착 지점에서 이어 그려지지 않게 한다.
                tracer.Clear();
                tracer.emitting = true;
            }
            if (glow != null)
                glow.enabled = true;
            if (spinner != null)
            {
                _spinnerRest ??= spinner.localRotation;
                spinner.localRotation = _spinnerRest.Value;
            }
        }

        /// <summary>꼬리는 방출만 멈춰 남은 꼬리가 흐려지게 두고, 빛은 끈다.</summary>
        private void StopFlightParts()
        {
            if (tracer != null)
                tracer.emitting = false;
            if (glow != null)
                glow.enabled = false;
        }

        private void Spin()
        {
            if (spinner == null)
                return;

            Vector3 axis = spinAxis == SpinAxis.Up ? Vector3.up : projectile.right;
            spinner.Rotate(axis, spinSpeed * Time.deltaTime, Space.World);
        }

        /// <summary>LaunchDelay 가 있을 때 Place 끝에 호출된다(발사 전 대기 시작, 조준 연출 등).</summary>
        protected virtual void OnAimStarted() { }

        /// <summary>발사 직후에 호출된다(LaunchDelay 가 없으면 Place 끝).</summary>
        protected virtual void OnLaunched() { }

        /// <summary>명중 지점에 도착해 impact 를 재생한 뒤 호출된다.</summary>
        protected virtual void OnArrived() { }
    }
}
