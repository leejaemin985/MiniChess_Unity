using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>무기를 쥐는 손.</summary>
    public enum WeaponHand
    {
        Right,
        Left,
    }

    /// <summary>
    /// 공용 Animator 컨트롤러(AC_Unit)의 상태. 이름이 상태 이름과 같다.
    /// 무기 프리팹(offHandReleases, trailWindows, hideWindows)에 번호로 저장되고 번호를 상태 해시 표의 순번으로 쓰므로, 새 상태는 맨 끝에 다음 번호로 추가한다.
    /// </summary>
    public enum UnitAnimState
    {
        Idle = 0,
        IdleAlt = 1,
        Attack = 2,
        Skill1 = 3,
        Skill2 = 4,
        Block = 5,
        Install = 6,
        Uninstall = 7,
    }

    /// <summary>
    /// 한 동작 안에서 반대손을 무기에서 떼는 구간. 프레임은 그 상태 클립의 프레임(애니메이션 창 번호, 클립 샘플레이트 기준. 상태에 들어간 순간 = 0).
    ///   from 에서 떼기 시작해 blend 프레임에 걸쳐 다 떼고, to 의 blend 프레임 앞부터 다시 쥐어 to 에 다 쥔다.
    ///   to 가 음수면 동작이 끝날 때까지 뗀 채로 둔다(동작 전체를 떼려면 from 0, to -1).
    /// </summary>
    [Serializable]
    public struct OffHandRelease
    {
        public UnitAnimState state;
        [Tooltip("떼기 시작하는 프레임.")]
        [Min(0)] public int from;
        [Tooltip("다시 다 쥐는 프레임. 음수면 동작 끝까지 뗀다.")]
        public int to;
        [Tooltip("떼고 쥐는 데 걸리는 프레임.")]
        [Min(0)] public int blend;

        /// <summary>frame 에서 반대손 IK 세기(1 = 쥠, 0 = 뗌).</summary>
        public float Evaluate(float frame)
        {
            if (frame < from)
                return 1f;

            float released = blend > 0 ? Mathf.Clamp01((frame - from) / blend) : 1f;
            if (to >= 0)
                released = Mathf.Min(released, blend > 0 ? Mathf.Clamp01((to - frame) / blend) : frame < to ? 1f : 0f);
            return 1f - released;
        }
    }

    /// <summary>
    /// 한 동작 안에서 무기 궤적(WeaponTrail)을 남기는 구간. 프레임은 OffHandRelease 와 같은 기준(그 상태 클립의 애니메이션 창 번호).
    ///   to 가 음수면 동작이 끝날 때까지 남긴다.
    /// </summary>
    [Serializable]
    public struct TrailWindow
    {
        public UnitAnimState state;
        [Tooltip("남기기 시작하는 프레임.")]
        [Min(0)] public int from;
        [Tooltip("그만 남기는 프레임. 음수면 동작 끝까지.")]
        public int to;

        public bool Contains(float frame) => frame >= from && (to < 0 || frame <= to);
    }

    /// <summary>
    /// 한 동작 안에서 무기를 숨기는 구간(던진 무기가 손을 떠나 있는 동안 등). 프레임은 OffHandRelease 와 같은 기준(그 상태 클립의 애니메이션 창 번호).
    ///   to 가 음수면 동작이 끝날 때까지 숨긴다(다음 동작으로 넘어가면 다시 보인다).
    /// </summary>
    [Serializable]
    public struct HideWindow
    {
        public UnitAnimState state;
        [Tooltip("숨기기 시작하는 프레임.")]
        [Min(0)] public int from;
        [Tooltip("다시 보이는 프레임. 음수면 동작 끝까지 숨긴다.")]
        public int to;

        public bool Contains(float frame) => frame >= from && (to < 0 || frame < to);
    }

    /// <summary>
    /// 평소 숨겨 둔 무기가 한 동작 안에서 보이는 구간(동작 때만 꺼내 쓰는 무기). 프레임은 OffHandRelease 와 같은 기준(그 상태 클립의 애니메이션 창 번호).
    ///   from 부터 fadeIn 프레임 동안 디졸브로 차오르며 나타나고(나타나기 시작할 때 번쩍였다가 flash 프레임 동안 원래대로), to 부터 fadeOut 프레임 동안 디졸브로 사라진다.
    ///   to 가 음수면 동작이 끝날 때까지 보인다. 동작이 먼저 끝나거나 끊기면 fadeOut 빠르기로 시간을 세어 이어서 사라진다.
    /// </summary>
    [Serializable]
    public struct ShowWindow
    {
        public UnitAnimState state;
        [Tooltip("나타나기 시작하는 프레임.")]
        [Min(0)] public int from;
        [Tooltip("사라지기 시작하는 프레임. 음수면 동작 끝까지 보인다.")]
        public int to;
        [Tooltip("디졸브로 다 나타나기까지 프레임 수. 0 이면 바로.")]
        [Min(0)] public int fadeIn;
        [Tooltip("디졸브로 다 사라지기까지 프레임 수. 0 이면 바로.")]
        [Min(0)] public int fadeOut;
        [Tooltip("나타나기 시작할 때 몸 전체가 발광 색으로 번쩍였다가 원래대로 돌아오기까지 프레임 수. 0 이면 번쩍이지 않는다.")]
        [Min(0)] public int flash;

        /// <summary>frame 에서 보이는 정도(0 = 숨김, 1 = 다 보임).</summary>
        public float Visibility(float frame)
        {
            if (frame < from)
                return 0f;
            float shown = fadeIn > 0 ? Mathf.Clamp01((frame - from) / fadeIn) : 1f;
            if (to < 0 || frame < to)
                return shown;
            float hidden = fadeOut > 0 ? Mathf.Clamp01((frame - to) / fadeOut) : 1f;
            return Mathf.Min(shown, 1f - hidden);
        }

        /// <summary>frame 에서 번쩍임(0~1): 나타나기 시작할 때 1, flash 프레임 동안 0 으로 준다.</summary>
        public float Flash(float frame) => flash > 0 && frame >= from ? 1f - Mathf.Clamp01((frame - from) / flash) : 0f;
    }

    /// <summary>
    /// 캐릭터가 손에 쥐는 무기(무기 프리팹 루트에 붙인다). CharacterHandRig 가 hand 쪽 손 소켓에 붙이고, 반대손은 offHandGrip 을 IK 로 잡는다.
    ///   - 루트 = 쥐는 손의 손잡이 지점(스케일 1). 무기마다 다른 크기/각도/위치는 자식 모델 노드에서만 맞춘다(포인트가 모델 스케일을 타지 않게).
    ///   - 손 지점 축(루트, offHandGrip 공통): +X = 손가락 방향(손목 → 손가락 끝), +Y = 손잡이를 따라 엄지 쪽(칼끝 방향), +Z = X × Y.
    ///     오른손/왼손 같은 규칙이라 양손으로 같은 손잡이를 쥐면 두 지점의 회전이 거의 같다.
    ///   - 반대손은 기본으로 내내 쥐고, offHandReleases 에 적은 동작 구간에서만 뗀다(시전하는 손을 뻗을 때 등).
    ///   - trailWindows 를 적으면 무기 안의 WeaponTrail(수동 모드)을 그 동작 구간에서만 켠다(때리는 순간만 궤적). 비우면 손대지 않는다(자동 모드 그대로).
    ///   - hideWindows 를 적으면 그 동작 구간에서 무기 렌더러를 끈다(던진 약병이 날아가는 동안 손을 비우는 등). 비우면 손대지 않는다.
    ///   - showWindows 를 적으면 평소 렌더러를 꺼 두고 그 동작 구간에서만 디졸브로 나타났다 사라진다(평타 때만 꺼내는 조각가 끌/망치).
    ///     머티리얼이 CharacterToon 디졸브(_DISSOLVE)를 켜 둬야 한다. 나타나고 사라지는 동안만 _Dissolve/_DissolveFlash 를 MaterialPropertyBlock 으로 매 프레임 넣고,
    ///     다 보이면 머티리얼 값(_Dissolve 0, 머티리얼의 상시 발광)으로 둔다(몸체 색 칠하기가 블록을 지워도 그대로 보이게).
    /// </summary>
    public class CharacterWeapon : MonoBehaviour
    {
        private const float GizmoSize = 0.05f;

        private static readonly int[] StateHashes = Array.ConvertAll(
            (UnitAnimState[])Enum.GetValues(typeof(UnitAnimState)), state => Animator.StringToHash(state.ToString()));

        [Tooltip("무기를 쥐는 손. 소켓은 이 손에 붙고, IK 는 반대손에 건다.")]
        [SerializeField] private WeaponHand hand = WeaponHand.Right;
        [Tooltip("반대손이 잡을 지점(위 축 규칙). 비우면 한손 무기(반대손 IK 없음).")]
        [SerializeField] private Transform offHandGrip;
        [Tooltip("반대손을 떼는 동작 구간. 목록에 없는 동작은 내내 양손으로 쥔다.")]
        [SerializeField] private OffHandRelease[] offHandReleases = Array.Empty<OffHandRelease>();
        [Tooltip("무기 궤적을 남기는 동작 구간. 적으면 무기 안의 WeaponTrail 을 이 구간에서만 켠다(WeaponTrail 은 수동 모드여야 한다). 비우면 궤적은 자동 모드 그대로.")]
        [SerializeField] private TrailWindow[] trailWindows = Array.Empty<TrailWindow>();
        [Tooltip("무기를 숨기는 동작 구간(렌더러를 끈다). 비우면 늘 보인다.")]
        [SerializeField] private HideWindow[] hideWindows = Array.Empty<HideWindow>();
        [Tooltip("평소 숨겨 두고 디졸브로 나타나 보이게 할 동작 구간. 적으면 이 구간 밖에서는 렌더러를 끈다(머티리얼이 CharacterToon 디졸브를 켜 둬야 한다). 비우면 늘 보인다.")]
        [SerializeField] private ShowWindow[] showWindows = Array.Empty<ShowWindow>();

        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int DissolveFlashId = Shader.PropertyToID("_DissolveFlash");

        private readonly List<AnimatorClipInfo> _clips = new List<AnimatorClipInfo>();
        private WeaponTrail[] _trails;
        private Renderer[] _renderers;
        private bool _hidden;
        private Animator _animator;
        private MaterialPropertyBlock _block;
        private float[] _baseFlash;
        private float _shown;
        private float _flash;
        private float _fadeOutSpeed = float.PositiveInfinity;

        public WeaponHand Hand => hand;
        public WeaponHand OffHand => Opposite(hand);
        public Transform OffHandGrip => offHandGrip;

        public static WeaponHand Opposite(WeaponHand side) => side == WeaponHand.Right ? WeaponHand.Left : WeaponHand.Right;

        /// <summary>Animator 상태(stateHash = shortNameHash)의 진행 frame(클립 프레임)에서 반대손 IK 세기(0~1). 그 상태의 떼는 구간 밖이면 1.</summary>
        public float GetOffHandWeight(int stateHash, float frame)
        {
            float weight = 1f;
            foreach (OffHandRelease release in offHandReleases)
            {
                if (stateHash == StateHashes[(int)release.state])
                    weight = Mathf.Min(weight, release.Evaluate(frame));
            }
            return weight;
        }

        /// <summary>Animator 상태(stateHash = shortNameHash)의 진행 frame(클립 프레임)이 궤적 구간 안인지.</summary>
        public bool IsTrailOn(int stateHash, float frame)
        {
            foreach (TrailWindow window in trailWindows)
            {
                if (stateHash == StateHashes[(int)window.state] && window.Contains(frame))
                    return true;
            }
            return false;
        }

        /// <summary>Animator 상태(stateHash = shortNameHash)의 진행 frame(클립 프레임)이 숨김 구간 안인지.</summary>
        public bool IsHidden(int stateHash, float frame)
        {
            foreach (HideWindow window in hideWindows)
            {
                if (stateHash == StateHashes[(int)window.state] && window.Contains(frame))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Animator 상태(stateHash)의 진행 frame(클립 프레임)에서 보이는 정도(0~1)와 번쩍임(flash, 0~1). 그 상태의 보이는 구간 밖이면 0.
        /// fadeOutSpeed 는 그 구간이 사라지는 빠르기(초당 보이는 정도, frameRate = 클립 프레임레이트). 구간이 없으면 0.
        /// </summary>
        public float GetShown(int stateHash, float frame, float frameRate, out float flash, out float fadeOutSpeed)
        {
            float shown = 0f;
            flash = 0f;
            fadeOutSpeed = 0f;
            foreach (ShowWindow window in showWindows)
            {
                if (stateHash != StateHashes[(int)window.state])
                    continue;
                float visibility = window.Visibility(frame);
                if (visibility <= shown)
                    continue;
                shown = visibility;
                flash = window.Flash(frame);
                fadeOutSpeed = window.fadeOut > 0 ? frameRate / window.fadeOut : float.PositiveInfinity;
            }
            return shown;
        }

        /// <summary>
        /// 지금 따라갈 상태(전환 중이면 들어가는 상태)와 그 상태의 진행 프레임(클립 프레임, 애니메이션 창 번호).
        /// 진행 프레임은 클립 길이로 구한다(상태 길이는 Animator 속도를 타서 멈추면 무한대가 된다). 반복 상태(대기)는 한 바퀴 안의 프레임이다.
        /// </summary>
        internal static void GetStateFrame(Animator animator, List<AnimatorClipInfo> clips, out int stateHash, out float frame)
        {
            bool next = animator.IsInTransition(0);
            AnimatorStateInfo state = next ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (next)
                animator.GetNextAnimatorClipInfo(0, clips);
            else
                animator.GetCurrentAnimatorClipInfo(0, clips);

            AnimationClip clip = clips.Count > 0 ? clips[0].clip : null;
            float progress = state.loop ? Mathf.Repeat(state.normalizedTime, 1f) : state.normalizedTime;
            stateHash = state.shortNameHash;
            frame = clip != null ? progress * clip.length * clip.frameRate : 0f;
        }

        private void Awake()
        {
            if (trailWindows.Length > 0)
                _trails = GetComponentsInChildren<WeaponTrail>(true);
            if (hideWindows.Length > 0 || showWindows.Length > 0)
                _renderers = GetComponentsInChildren<Renderer>(true);
            if (showWindows.Length > 0)
            {
                // 평소 숨김: 다 보일 때 돌아갈 상시 발광(머티리얼 값)을 기억하고 렌더러를 꺼 둔다.
                _block = new MaterialPropertyBlock();
                _baseFlash = new float[_renderers.Length];
                for (int i = 0; i < _renderers.Length; i++)
                {
                    Material material = _renderers[i].sharedMaterial;
                    _baseFlash[i] = material != null && material.HasProperty(DissolveFlashId) ? material.GetFloat(DissolveFlashId) : 0f;
                }
                _hidden = true;
                SetRenderersEnabled(false);
            }
        }

        // 궤적이 기록하기(LateUpdate) 전에 켜고 끈다. 무기는 몸체 손 소켓 아래에 붙으므로 Animator 는 부모에서 찾는다.
        private void Update()
        {
            bool hasTrails = _trails != null && _trails.Length > 0;
            bool hasRenderers = _renderers != null && _renderers.Length > 0;
            if (!hasTrails && !hasRenderers)
                return;
            if (_animator == null)
                _animator = GetComponentInParent<Animator>();

            bool on = false;
            bool hidden = false;
            float shown = 0f;
            float flash = 0f;
            float fadeOutSpeed = 0f;
            if (_animator != null && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null)
            {
                GetStateFrame(_animator, _clips, out int stateHash, out float frame);
                on = IsTrailOn(stateHash, frame);
                hidden = IsHidden(stateHash, frame);
                if (showWindows.Length > 0)
                {
                    float frameRate = _clips.Count > 0 && _clips[0].clip != null ? _clips[0].clip.frameRate : 30f;
                    shown = GetShown(stateHash, frame, frameRate, out flash, out fadeOutSpeed);
                }
            }

            if (hasTrails)
            {
                foreach (WeaponTrail trail in _trails)
                    trail.Emitting = on;
            }

            if (showWindows.Length > 0)
            {
                UpdateShown(hidden ? 0f : shown, flash, fadeOutSpeed);
                return;
            }

            // 바뀔 때만 건드린다(다른 연출이 렌더러를 끄고 켜는 것과 매 프레임 다투지 않게).
            if (hasRenderers && hidden != _hidden)
            {
                _hidden = hidden;
                SetRenderersEnabled(!hidden);
            }
        }

        /// <summary>
        /// 보이는 정도를 따라간다(showWindows). 구간 안에서는 프레임대로 따르고, 동작이 먼저 끝나거나 끊겨 갑자기 줄면 마지막 구간의 fadeOut 빠르기로 이어서 사라진다.
        /// 다 사라지면 렌더러를 끄고, 값이 바뀌는 동안(나타남/번쩍임/사라짐)만 디졸브와 발광을 블록에 넣는다. 다 보이면 마지막에 머티리얼 값과 같게 넣고 더 건드리지 않는다.
        /// </summary>
        private void UpdateShown(float target, float flash, float fadeOutSpeed)
        {
            if (fadeOutSpeed > 0f)
                _fadeOutSpeed = fadeOutSpeed;
            float shown = target >= _shown ? target : Mathf.Max(target, _shown - _fadeOutSpeed * Time.deltaTime);
            if (shown > target)
                flash = 0f;

            bool changed = shown != _shown || flash != _flash;
            _shown = shown;
            _flash = flash;

            bool hidden = shown <= 0f;
            if (hidden != _hidden)
            {
                _hidden = hidden;
                SetRenderersEnabled(!hidden);
            }
            if (hidden || !changed)
                return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (r == null)
                    continue;
                r.GetPropertyBlock(_block);
                _block.SetFloat(DissolveId, 1f - shown);
                _block.SetFloat(DissolveFlashId, Mathf.Max(_baseFlash[i], flash));
                r.SetPropertyBlock(_block);
            }
        }

        private void SetRenderersEnabled(bool enabled)
        {
            foreach (Renderer r in _renderers)
            {
                if (r != null)
                    r.enabled = enabled;
            }
        }

        private void OnDrawGizmos()
        {
            DrawGrip(transform, 1f);
            if (offHandGrip != null)
                DrawGrip(offHandGrip, 0.7f);
        }

        /// <summary>손 지점 축을 그린다: 빨강 = 손가락, 초록 = 엄지(칼끝) 쪽, 파랑 = Z.</summary>
        private static void DrawGrip(Transform grip, float scale)
        {
            Vector3 p = grip.position;
            float size = GizmoSize * scale;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(p, p + grip.right * size);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(p, p + grip.up * size);
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(p, p + grip.forward * size);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(p, size * 0.25f);
        }
    }
}
