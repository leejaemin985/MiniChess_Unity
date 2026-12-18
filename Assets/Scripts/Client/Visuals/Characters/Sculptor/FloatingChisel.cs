using System;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 조각가 기본 공격의 끌: 공격 프레임 releaseFrame 에 끌이 손을 떠나 arriveFrame 까지 floatPoint 자리로 날아가 허공에 떠 있고,
    /// hitFrame 에 망치에 맞아 날 쪽(bladeAxis)으로 살짝 밀렸다 돌아온 뒤, returnStartFrame 부터 returnFrame 까지 손으로 돌아온다.
    /// 몸체 루트 아래 동반 오브젝트(CharacterVisual.companions)로 붙인다. 끌은 몸체의 반대손 무기(CharacterHandRig 가 쥔 주 무기가 아닌 CharacterWeapon)다.
    ///   - 공격 프레임 = Animator 가 attackState 상태일 때 진행도 × attackFrames(30fps). 공격 상태에서 나가는 전환 중에도 이어서 센다.
    ///   - 공격 클립이 returnFrame 보다 짧아, 공격 상태가 끝났을 때 끌이 떠 있었으면 남은 프레임을 시간(30fps)으로 이어 세어 손까지 돌아온다.
    ///   - floatPoint 는 끌 루트가 떠 있을 위치/회전이다. 몸체 아래라 몸 방향을 따라 돈다.
    ///     망치 면이 hitFrame 에 지나는 자리에 끌 머리가 오고, 날이 망치가 내려오는 방향을 향하게 둔다.
    ///   - 끌은 손 소켓 아래 그대로 두고, Animator 가 손을 움직인 뒤(LateUpdate) 월드 위치/회전만 덮어쓴다. 손에 있을 때는 쥔 자세로 되돌린다.
    /// 맞는 순간(hitFrame 을 지날 때) Struck 을 알린다(공간 균열 ChiselCrack 등).
    /// </summary>
    public sealed class FloatingChisel : MonoBehaviour
    {
        private const float FramesPerSecond = 30f;

        [Tooltip("끌 루트가 떠 있을 위치/회전. 몸체 아래라 몸 방향을 따라 돈다.")]
        [SerializeField] private Transform floatPoint;
        [SerializeField] private string attackState = "Attack";
        [Tooltip("공격 클립 전체 프레임 수(30fps).")]
        [SerializeField, Min(1)] private int attackFrames = 40;
        [Tooltip("끌이 손을 떠나는 공격 프레임.")]
        [SerializeField] private float releaseFrame = 6.666667f;
        [Tooltip("끌이 floatPoint 에 닿는 공격 프레임.")]
        [SerializeField] private float arriveFrame = 11.111112f;
        [Tooltip("망치가 끌 머리를 치는 공격 프레임.")]
        [SerializeField] private float hitFrame = 30f;
        [Tooltip("끌이 손으로 돌아가기 시작하는 공격 프레임.")]
        [SerializeField] private float returnStartFrame = 35.555557f;
        [Tooltip("끌이 손에 돌아오는 공격 프레임. 공격 클립보다 길면 공격 상태가 끝난 뒤 시간으로 이어서 센다.")]
        [SerializeField] private float returnFrame = 55.555557f;

        [Header("Hit")]
        [Tooltip("끌 루트 기준 머리 → 날 방향. 맞으면 이 방향으로 밀린다.")]
        [SerializeField] private Vector3 bladeAxis = new Vector3(-0.017975206f, -0.9997829f, 0.01053239f);
        [Tooltip("맞았을 때 날 쪽으로 밀리는 거리.")]
        [SerializeField, Min(0f)] private float knockDistance = 0.04f;
        [Tooltip("밀렸다 제자리로 돌아오는 데 걸리는 프레임 수.")]
        [SerializeField, Min(0.1f)] private float knockFrames = 4f;

        private Animator _animator;
        private Transform _chisel;
        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private float _frame = -1f;

        /// <summary>망치가 끌 머리를 친 순간(공격 프레임이 hitFrame 을 지날 때).</summary>
        public event Action Struck;

        /// <summary>끌 루트가 떠 있을 자리.</summary>
        public Transform FloatPoint => floatPoint;

        /// <summary>끌 루트 기준 머리 → 날 방향.</summary>
        public Vector3 BladeAxis => bladeAxis;

        /// <summary>끌을 쥔 캐릭터(Animator 오브젝트, 없으면 이 오브젝트). 정면의 기준.</summary>
        public Transform Body => _animator != null ? _animator.transform : transform;

        private void Awake()
        {
            Transform body = transform.parent != null ? transform.parent : transform;
            var rig = body.GetComponentInChildren<CharacterHandRig>(true);
            _animator = rig != null ? rig.GetComponent<Animator>() : body.GetComponentInChildren<Animator>(true);
            foreach (CharacterWeapon weapon in body.GetComponentsInChildren<CharacterWeapon>(true))
            {
                if (rig == null || weapon != rig.Weapon)
                {
                    _chisel = weapon.transform;
                    break;
                }
            }
        }

        private void Start()
        {
            // 몸체 생성 메뉴가 끌을 손 소켓에 붙여 둔 쥔 자세.
            if (_chisel == null)
                return;
            _restLocalPosition = _chisel.localPosition;
            _restLocalRotation = _chisel.localRotation;
        }

        private void LateUpdate()
        {
            float lastFrame = _frame;
            _frame = NextFrame();
            if (lastFrame >= 0f && lastFrame < hitFrame && _frame >= hitFrame)
                Struck?.Invoke();

            if (_chisel == null || floatPoint == null)
                return;

            _chisel.localPosition = _restLocalPosition;
            _chisel.localRotation = _restLocalRotation;
            if (_frame < releaseFrame || _frame >= returnFrame)
                return;

            Vector3 heldPosition = _chisel.position;
            Quaternion heldRotation = _chisel.rotation;
            Quaternion floatRotation = floatPoint.rotation;
            Vector3 floatPosition = floatPoint.position + floatRotation * bladeAxis.normalized * Knock(_frame);

            // 손에 쥔 자세와 떠 있는 자세 사이 비율(0 = 손, 1 = 허공)
            float weight;
            if (_frame < arriveFrame)
                weight = EaseOut(Mathf.InverseLerp(releaseFrame, arriveFrame, _frame));
            else if (_frame < returnStartFrame)
                weight = 1f;
            else
                weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(returnStartFrame, returnFrame, _frame));

            _chisel.SetPositionAndRotation(Vector3.Lerp(heldPosition, floatPosition, weight), Quaternion.Slerp(heldRotation, floatRotation, weight));
        }

        /// <summary>
        /// 이번 프레임의 공격 프레임. 공격 상태면 그 진행도로 세고, 공격 상태가 끝났어도 끌이 떠 있던 중이면(releaseFrame ~ returnFrame)
        /// 시간으로 이어서 센다. 그 밖에는 -1.
        /// </summary>
        private float NextFrame()
        {
            if (TryGetAttackFrame(out float frame))
                return frame;
            if (_frame >= releaseFrame && _frame < returnFrame)
                return _frame + Time.deltaTime * FramesPerSecond;
            return -1f;
        }

        /// <summary>Animator 가 공격 상태(attackState)면 지금 공격 프레임(30fps 기준). 나가는 전환 중에는 클립 길이를 넘어 이어진다.</summary>
        private bool TryGetAttackFrame(out float frame)
        {
            frame = 0f;
            if (_animator == null || _animator.runtimeAnimatorController == null)
                return false;
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName(attackState))
                return false;
            frame = state.normalizedTime * attackFrames;
            return true;
        }

        /// <summary>망치에 맞은 뒤 날 쪽으로 밀린 거리: 처음 1/4 동안 확 밀리고 나머지 동안 부드럽게 돌아온다.</summary>
        private float Knock(float frame)
        {
            float s = (frame - hitFrame) / knockFrames;
            if (s < 0f || s >= 1f)
                return 0f;
            return knockDistance * (s < 0.25f ? EaseOut(s / 0.25f) : 1f - Mathf.SmoothStep(0f, 1f, (s - 0.25f) / 0.75f));
        }

        private static float EaseOut(float x)
        {
            x = Mathf.Clamp01(x);
            return Ease.OutQuad(x);
        }

#if UNITY_EDITOR
        /// <summary>씬 뷰에 끌이 떠 있을 자리와 날 방향을 그린다.</summary>
        private void OnDrawGizmos()
        {
            if (floatPoint == null)
                return;
            Gizmos.color = new Color(1f, 0.75f, 0.3f);
            Gizmos.DrawWireSphere(floatPoint.position, 0.02f);
            Gizmos.DrawLine(floatPoint.position, floatPoint.position + floatPoint.rotation * bladeAxis.normalized * 0.15f);
            UnityEditor.Handles.Label(floatPoint.position + Vector3.up * 0.05f, $"ChiselPoint  hit f{hitFrame:0.#}");
        }
#endif
    }
}
