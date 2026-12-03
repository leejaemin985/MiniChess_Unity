using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 박격포가 설치 중(Unit.IsInstalled)인 동안 몸체 자세를 바꾼다(Animator 와 같은 오브젝트 = 캐릭터 모델에 붙는다).
    ///   - 손에 쥔 무기를 보관 위치(허리춤 등, 뼈 아래 지점)로 옮기고, 해체하면 손 소켓으로 되돌린다. 두 지점 모두 무기 루트(손잡이 지점)가 그대로 겹친다.
    ///   - 설치물(박격포 등, 몸체 루트 아래에 꺼 둔 것)을 켜고, 캐릭터 모델을 몸체 루트 기준 지정 위치로 옮겨 지정 방향을 보게 한다. 해체하면 끄고 제자리로.
    ///   - Animator 의 AltIdle 을 켜서 대기 대신 보조 대기(캐릭터별 오버라이드, 예: 박격포 조작 자세)를 재생한다.
    ///   - 설치/해체 동작(UnitAction.Install/Uninstall, 전환 중이면 들어가는 상태)을 재생하는 동안은 그 클립 프레임에 맞춘다.
    ///     설치: 들어가는 순간 모델을 옮기고 무기를 보관한다. 설치물은 spawnFrame 에 dropHeight 위에서 나타나 landFrame 까지 내려앉는다(내리찍는 손과 함께).
    ///     해체: 설치물을 liftFrame 부터 들어 올려 vanishFrame 에 끄고 무기를 손으로 되돌린다. 모델은 동작이 끝나 대기로 넘어갈 때 제자리로.
    ///     동작 없이 설치 여부만 바뀌면(스냅샷 복원, 클립이 없는 몸체) 바로 바꾼다.
    /// 몸체 프리팹 생성 메뉴가 CharacterVisual 의 설정으로 붙이고, UnitBody 가 유닛 값이 바뀔 때마다 Sync 한다.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class InstallStance : MonoBehaviour
    {
        /// <summary>보조 대기로 바꾸는 Animator bool 파라미터.</summary>
        public const string AltIdleParameter = "AltIdle";
        private static readonly int AltIdleId = Animator.StringToHash(AltIdleParameter);
        private static readonly int InstallStateId = Animator.StringToHash(nameof(UnitAction.Install));
        private static readonly int UninstallStateId = Animator.StringToHash(nameof(UnitAction.Uninstall));

        [SerializeField] private Transform weapon;
        [SerializeField] private Transform hand;
        [SerializeField] private Transform stow;
        [SerializeField] private GameObject deployed;
        [SerializeField] private Vector3 restPosition;
        [SerializeField] private Quaternion restRotation = Quaternion.identity;
        [SerializeField] private Vector3 activePosition;
        [SerializeField] private Quaternion activeRotation = Quaternion.identity;

        [Tooltip("설치 동작에서 설치물이 나타나는 클립 프레임.")]
        [SerializeField, Min(0f)] private float spawnFrame = 12f;
        [Tooltip("설치 동작에서 설치물이 제자리에 내려앉는 클립 프레임(내리찍는 두 손이 가장 낮게 내려오는 프레임).")]
        [SerializeField, Min(0f)] private float landFrame = 20f;
        [Tooltip("해체 동작에서 설치물을 들어 올리기 시작하는 클립 프레임.")]
        [SerializeField, Min(0f)] private float liftFrame = 29f;
        [Tooltip("해체 동작에서 설치물이 사라지고 무기를 손에 쥐는 클립 프레임.")]
        [SerializeField, Min(0f)] private float vanishFrame = 37f;
        [Tooltip("설치물이 나타나는(사라지는) 순간 제자리에서 띄운 높이(설치물 부모 기준). 두 손이 내려오는 거리와 맞춘다.")]
        [SerializeField, Min(0f)] private float dropHeight = 0.62f;

        private readonly List<AnimatorClipInfo> _clips = new List<AnimatorClipInfo>();
        private Animator _animator;
        private Vector3 _deployedPosition;
        private bool? _installed;
        private bool? _placed;
        private bool? _stowed;

        /// <summary>에디터(프리팹 생성 메뉴)에서 연결한다. 모델의 지금 로컬 자리를 평소 자리로 기억한다.</summary>
        /// <param name="deployObject">설치 동안 켤 설치물(몸체 루트 아래, 꺼 둔 상태). 없으면 null.</param>
        /// <param name="bodyPosition">설치 동안 모델 자리(몸체 루트 기준).</param>
        /// <param name="bodyYaw">설치 동안 모델이 보는 방향(도, 0 = +z).</param>
        public void Setup(Transform weaponRoot, Transform handSocket, Transform stowPoint, GameObject deployObject, Vector3 bodyPosition, float bodyYaw)
        {
            weapon = weaponRoot;
            hand = handSocket;
            stow = stowPoint;
            deployed = deployObject;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            activePosition = bodyPosition;
            activeRotation = Quaternion.Euler(0f, bodyYaw, 0f) * restRotation;
        }

        /// <summary>설치 여부를 바꾼다. 바뀔 때만 파라미터를 바꾸고, 자세는 지금 동작에 맞춰 바로 맞춘 뒤 매 프레임 따라간다.</summary>
        public void Sync(bool installed)
        {
            if (_installed == installed)
                return;

            if (!_installed.HasValue)
            {
                _animator = GetComponent<Animator>();
                if (deployed != null)
                    _deployedPosition = deployed.transform.localPosition;
            }

            _installed = installed;
            if (HasParameter(_animator, AltIdleId))
                _animator.SetBool(AltIdleId, installed);
            Apply();
        }

        // Animator 가 이번 프레임 상태를 정한 뒤에 맞춘다(같은 프레임에 동작 트리거와 Sync 가 함께 와도 설치물이 먼저 보이지 않게).
        private void LateUpdate()
        {
            if (_installed.HasValue)
                Apply();
        }

        /// <summary>설치 여부와 지금 동작(설치/해체 중이면 그 프레임)으로 모델 자리, 무기 위치, 설치물을 맞춘다.</summary>
        private void Apply()
        {
            bool installed = _installed.Value;
            bool placed = installed;
            bool stowed = installed;
            bool shown = installed;
            float lift = 0f;
            if (_animator != null && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null)
            {
                CharacterWeapon.GetStateFrame(_animator, _clips, out int state, out float frame);
                if (state == InstallStateId)
                {
                    placed = true;
                    stowed = true;
                    shown = frame >= spawnFrame;
                    lift = 1f - SmoothStep(Mathf.InverseLerp(spawnFrame, landFrame, frame));
                }
                else if (state == UninstallStateId)
                {
                    placed = true;
                    stowed = frame < vanishFrame;
                    shown = stowed;
                    lift = SmoothStep(Mathf.InverseLerp(liftFrame, vanishFrame, frame));
                }
            }

            if (_placed != placed)
            {
                _placed = placed;
                transform.localPosition = placed ? activePosition : restPosition;
                transform.localRotation = placed ? activeRotation : restRotation;
            }

            if (_stowed != stowed)
            {
                _stowed = stowed;
                Transform target = stowed ? stow : hand;
                if (weapon != null && target != null)
                {
                    weapon.SetParent(target, false);
                    weapon.localPosition = Vector3.zero;
                    weapon.localRotation = Quaternion.identity;
                }
            }

            if (deployed != null)
            {
                if (deployed.activeSelf != shown)
                    deployed.SetActive(shown);
                deployed.transform.localPosition = _deployedPosition + Vector3.up * (dropHeight * lift);
            }
        }

        private static float SmoothStep(float t) => t * t * (3f - 2f * t);

        private static bool HasParameter(Animator animator, int id)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return false;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == id)
                    return true;
            }

            return false;
        }
    }
}
