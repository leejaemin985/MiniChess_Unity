using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 속박 덫 설치(FX_BearTrapInstall). 스킬 모션이 시작될 때 시전자 자리에 꺼내진다(시전 이펙트, 카탈로그 castOnMotionStart).
    /// 모션 시작에서 startFrame 뒤 시전자 몸 앞 forwardOffset 바닥에 닫힌 채 커지며 나타나고, 턱이 바깥으로 넘어가듯(처음 느리게, 바닥에 닿을 때 빠르게) 열려
    /// 바닥에서 살짝 튄 뒤 holdTime 만큼 있다가 작아지며 사라진다. 다 사라지면 스스로 풀로 돌아간다.
    ///   - 실제 덫은 이 덫이 사라지기 시작할 때 놓인 칸에 나타나 옮겨 가는 것처럼 보인다. 스킬 클립의 Hit 이벤트(상태 반영 시점)를 그 순간(HandOffTime)에 둔다.
    ///   - 상대에게도 보이지만 시전자 앞이라 덫을 놓은 칸은 드러나지 않는다(숨긴 스킬은 시전자가 돌지도 않는다).
    ///   - 방향: 턱이 시전자 왼쪽/오른쪽으로 열리게(손을 벌리는 방향) 경첩축(X)을 시전자 앞으로 둔다. 크기는 프리팹의 모델 크기(작게).
    ///   - 프레임은 스킬 클립 기준(30fps).
    /// </summary>
    public sealed class BearTrapInstallEffect : CastEffect
    {
        private const float FrameRate = 30f;

        [SerializeField] private BearTrapRig rig;
        [Tooltip("스킬 모션 시작부터 덫이 나타날 때까지의 프레임(30fps). Chemist_TrapInstall 은 20프레임에 앉으며 손을 벌린다.")]
        [SerializeField, Min(0f)] private float startFrame = 20f;
        [Tooltip("시전자 발밑에서 덫 가운데까지 앞쪽 거리.")]
        [SerializeField] private float forwardOffset = 0.175f;
        [Tooltip("닫힌 채 커지며 나타나는 시간(초).")]
        [SerializeField, Min(0f)] private float appearTime = 0.1f;
        [Tooltip("다 닫힘에서 다 열림까지 시간(초).")]
        [SerializeField, Min(0.01f)] private float openTime = 0.3f;
        [Tooltip("열려 바닥에 닿은 뒤 튕겨 들리는 각도(도).")]
        [SerializeField] private float landBounceAngle = 8f;
        [SerializeField, Min(0.01f)] private float landBounceTime = 0.14f;
        [Tooltip("다 열리고 튄 뒤 사라지기 전까지 두는 시간(초).")]
        [SerializeField, Min(0f)] private float holdTime = 0.4f;
        [Tooltip("작아지며 사라지는 시간(초).")]
        [SerializeField, Min(0.01f)] private float vanishTime = 0.2f;
        [Tooltip("가장자리 발광 기본 세기.")]
        [SerializeField] private float glowBase = 1f;
        [Tooltip("턱이 바닥에 닿는 순간 더하는 세기(glowFlashTime 동안 줄어든다).")]
        [SerializeField] private float glowFlash = 1f;
        [SerializeField, Min(0.01f)] private float glowFlashTime = 0.3f;

        private Transform _body;
        private float _elapsed;
        private bool _shown;
        private bool _done;

        /// <summary>모션 시작부터 덫이 사라지기 시작할 때까지(초). 스킬 클립의 Hit 이벤트를 여기에 맞춘다.</summary>
        public float HandOffTime => startFrame / FrameRate + openTime + landBounceTime + holdTime;

        protected override bool IsFinished => _done && !IsAnyParticleAlive();

        protected override void OnPlaced(Transform caster)
        {
            Animator animator = caster != null ? caster.GetComponentInChildren<Animator>() : null;
            _body = animator != null ? animator.transform : caster;
            _elapsed = 0f;
            _shown = false;
            _done = false;
            rig.SetScale(0f);
        }

        protected override void OnReleased()
        {
            _done = true;
            rig.SetScale(0f);
        }

        protected override void Update()
        {
            if (IsInUse && !IsReleasing && !_done)
            {
                _elapsed += Time.deltaTime;
                Apply(_elapsed - startFrame / FrameRate);
            }

            base.Update();
        }

        private void Apply(float t)
        {
            if (t < 0f)
                return;

            if (!_shown)
            {
                _shown = true;
                PlaceInFront();
            }

            float vanishStart = openTime + landBounceTime + holdTime;
            float v = t < vanishStart ? 0f : Mathf.Clamp01((t - vanishStart) / vanishTime);
            if (v >= 1f)
            {
                _done = true;
                rig.SetScale(0f);
                return;
            }

            float s = appearTime > 0f ? Mathf.Clamp01(t / appearTime) : 1f;
            float fade = 1f - v * v;
            rig.SetScale((1f - (1f - s) * (1f - s)) * fade);

            float flash = t < openTime ? 0f : Mathf.Clamp01(1f - (t - openTime) / glowFlashTime);
            rig.SetGlow((glowBase * s + glowFlash * flash * flash) * fade);

            float angle;
            if (t < openTime)
                angle = BearTrapRig.ClosedAngle * Mathf.Cos(0.5f * Mathf.PI * t / openTime);
            else if (t - openTime < landBounceTime)
                angle = landBounceAngle * Mathf.Sin(Mathf.PI * (t - openTime) / landBounceTime);
            else
                angle = 0f;
            rig.SetJawAngle(angle);
            rig.SetHop(0f);
        }

        /// <summary>시전자 몸이 지금 보는 방향의 앞 바닥에 놓는다(시전 방향으로 다 돈 뒤).</summary>
        private void PlaceInFront()
        {
            Vector3 forward = _body != null ? Vector3.ProjectOnPlane(_body.forward, Vector3.up) : Vector3.forward;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            transform.SetPositionAndRotation(transform.position + forward * forwardOffset, Quaternion.LookRotation(Vector3.Cross(forward, Vector3.up), Vector3.up));
        }
    }
}
