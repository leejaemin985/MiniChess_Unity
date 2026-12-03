using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 박격포 포격 발사(FX_MortarLaunch). 스킬 사용(설치 동작 시작)과 함께 꺼내지지만 바로 쏘지 않고,
    /// 시전자가 설치 동작(Install) 밖에 fireDelay 초 머무르면 쏜다. 설치하며 쓰면 설치 동작이 끝난 뒤, 이미 설치된 채 쓰면 바로 센다.
    ///   - 쏘는 순간 이펙트를 설치물(시전자 몸체의 포구 MortarMuzzle 의 부모) 자리/방향에 맞추고 하위 파티클(바닥 연기, 포구 섬광)을 처음부터 재생한다.
    ///   - 포탄(shell, 하위 파티클과 궤적)을 포구에서 포신 방향으로 shellSpeed 로 날리고, shellDistance 만큼 가면 방출과 궤적을 멈춘다.
    ///   - 포구가 없으면 꺼낸 자리(시전자 칸)에서 프리팹에 둔 포탄 자리로 쏜다. 설치 자세(InstallStance)가 없거나 maxWait 초가 지나도록 설치 동작이 끝나지 않으면 그때 쏜다.
    /// </summary>
    public sealed class MortarLaunchEffect : CastEffect
    {
        private static readonly int InstallStateId = Animator.StringToHash(nameof(UnitAnimState.Install));

        [Tooltip("설치 동작이 끝난 뒤(이미 설치된 채 쓰면 꺼낸 뒤) 쏘기까지(초).")]
        [SerializeField, Min(0f)] private float fireDelay = 0.3f;
        [Tooltip("설치 동작이 끝나기를 기다리는 최대 시간(초). 지나면 바로 쏜다.")]
        [SerializeField, Min(0f)] private float maxWait = 4f;

        [Header("포탄")]
        [Tooltip("쏘아 올리는 포탄(하위 파티클과 궤적). 프리팹에서는 설치물 기준 포구 자리에 두고, +Z 가 날아가는 방향.")]
        [SerializeField] private Transform shell;
        [Tooltip("포탄 속도(월드 단위/초).")]
        [SerializeField, Min(0.1f)] private float shellSpeed = 30f;
        [Tooltip("포탄이 날아가다 사라지는 거리(화면 밖).")]
        [SerializeField, Min(0f)] private float shellDistance = 8f;

        private ParticleSystem[] _shellParticles;
        private TrailRenderer[] _shellTrails;
        private Vector3 _shellLocalPosition;
        private Quaternion _shellLocalRotation;
        private MortarMuzzle _muzzle;
        private Animator _animator;
        private float _waited;
        private float _ready;
        private bool _fired;
        private float _shellTravel = -1f;

        protected override bool PlayParticlesOnSpawn => false;

        protected override bool IsFinished => _fired && _shellTravel < 0f && !IsAnyParticleAlive();

        private void Awake()
        {
            if (shell == null)
                return;

            _shellParticles = shell.GetComponentsInChildren<ParticleSystem>(true);
            _shellTrails = shell.GetComponentsInChildren<TrailRenderer>(true);
            _shellLocalPosition = shell.localPosition;
            _shellLocalRotation = shell.localRotation;
        }

        protected override void OnSpawned()
        {
            _muzzle = null;
            _animator = null;
            _waited = 0f;
            _ready = 0f;
            _fired = false;
            _shellTravel = -1f;
            SetTrailsEmitting(false);
        }

        protected override void OnPlaced(Transform caster)
        {
            if (caster == null)
                return;

            _muzzle = caster.GetComponentInChildren<MortarMuzzle>(true);
            InstallStance stance = caster.GetComponentInChildren<InstallStance>(true);
            _animator = stance != null ? stance.GetComponent<Animator>() : null;
        }

        protected override void OnReleased()
        {
            _shellTravel = -1f;
            SetTrailsEmitting(false);
        }

        protected override void Update()
        {
            if (IsInUse && !IsReleasing)
            {
                if (!_fired)
                    WaitToFire();
                else if (_shellTravel >= 0f)
                    FlyShell();
            }

            base.Update();
        }

        /// <summary>시전자가 설치 동작 밖에 fireDelay 초 머무르면(설치 동작에 들어가면 다시 센다) 쏜다.</summary>
        private void WaitToFire()
        {
            _waited += Time.deltaTime;
            _ready = IsInstalling() ? 0f : _ready + Time.deltaTime;

            if (_ready >= fireDelay || _waited >= maxWait)
                Fire();
        }

        /// <summary>시전자가 설치 동작 중이거나 그리로 넘어가는 중인지.</summary>
        private bool IsInstalling()
        {
            if (_animator == null || !_animator.isActiveAndEnabled)
                return false;

            return _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == InstallStateId
                || (_animator.IsInTransition(0) && _animator.GetNextAnimatorStateInfo(0).shortNameHash == InstallStateId);
        }

        private void Fire()
        {
            _fired = true;
            Transform deployed = _muzzle != null ? _muzzle.Deployed : null;
            if (deployed != null)
                transform.SetPositionAndRotation(deployed.position, deployed.rotation);

            if (shell != null)
            {
                // 끈 채로 옮겨야 거리 비례 방출과 궤적이 이전 자리부터 포구까지 선을 긋지 않는다.
                shell.gameObject.SetActive(false);
                if (_muzzle != null)
                    shell.SetPositionAndRotation(_muzzle.transform.position, _muzzle.transform.rotation);
                else
                    shell.SetLocalPositionAndRotation(_shellLocalPosition, _shellLocalRotation);
                shell.gameObject.SetActive(true);
                foreach (TrailRenderer trail in _shellTrails)
                    trail.Clear();
                SetTrailsEmitting(true);
                _shellTravel = 0f;
            }

            foreach (ParticleSystem particle in Particles)
            {
                particle.Clear(false);
                particle.Play(false);
            }
        }

        private void FlyShell()
        {
            float step = shellSpeed * Time.deltaTime;
            shell.position += shell.forward * step;
            _shellTravel += step;
            if (_shellTravel < shellDistance)
                return;

            _shellTravel = -1f;
            foreach (ParticleSystem particle in _shellParticles)
                particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            SetTrailsEmitting(false);
        }

        private void SetTrailsEmitting(bool emitting)
        {
            if (_shellTrails == null)
                return;

            foreach (TrailRenderer trail in _shellTrails)
                trail.emitting = emitting;
        }
    }
}
