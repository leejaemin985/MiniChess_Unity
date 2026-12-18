using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 유닛의 몸체(캡슐 또는 캐릭터 모델 프리팹). 하위 렌더러를 모두 모아 색과 머티리얼을 한곳에서 다룬다.
    /// MeshRenderer 와 SkinnedMeshRenderer 는 둘 다 Renderer 라 몸체 종류와 상관없이 같은 방식으로 처리한다.
    /// 머티리얼 교체(상태 표현 등) 중에는 색을 칠하지 않는다(교체 머티리얼의 _BaseColor 가 팀 색으로 물들지 않게).
    /// 기본 머티리얼(SetBaseMaterial, 분신의 그림자 등)을 쓰면 원래 머티리얼 대신 그것이 기본 모습이 되고, 매 프레임 몸체 높이 범위(_BottomY/_TopY)를 넣어 준다.
    /// 그 몸체는 바닥에서 솟아오르며 형체를 갖출 수 있다(Appear, _FillHeight).
    /// 사본(CreateCopy): 같은 모델과 지금 모습(기본/교체 머티리얼, 색, 설치 자세, 애니메이션 상태, 대시 자세, 마법 실 모양)을 한 몸체를 하나 더 만든다(관문 반대쪽에 보일 몸).
    /// 몸체 아래 마법 실(MagicThread)도 렌더러라 평면 자르기와 사본에 같이 들어간다.
    /// 연출은 기능별 부분 파일에 있다: 굳기/깨지기(UnitBody.Transition), 순간이동 노이즈(UnitBody.Blink),
    /// 평면 자르기(UnitBody.PlaneClip, 실 관문 통과), 대시 자세(UnitBody.Dash).
    /// </summary>
    public partial class UnitBody : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillHeightId = Shader.PropertyToID("_FillHeight");
        private static readonly int BottomYId = Shader.PropertyToID("_BottomY");
        private static readonly int TopYId = Shader.PropertyToID("_TopY");
        private const float NoFill = 100000f;

        /// <summary>굳기 경계가 몸체 위아래 끝을 넘어서는 여유(월드).</summary>
        private const float FillMargin = 0.1f;

        private Renderer[] _renderers;
        private Material[][] _originals;
        /// <summary>리깅된 모델 몸체의 Animator. 캡슐이나 리깅 안 된 모델이면 null.</summary>
        private Animator _animator;
        /// <summary>설치 여부에 따라 자세를 바꾸는 부품(박격포 설치 → 권총 허리춤 등). 없으면 빈 배열.</summary>
        private InstallStance[] _stances;
        private MaterialPropertyBlock _block;
        /// <summary>색을 칠하는 몸체인지. 캡슐만 칠하고, 모델은 텍스처 색이 덮이지 않게 칠하지 않는다.</summary>
        private bool _tintable;
        private Color? _tint;
        private Material _override;

        private Material _baseMaterial;
        private MaterialPropertyBlock _baseBlock;
        private float _appearDelay;
        private float _appearDuration;
        private float _appearTime = -1f;

        /// <summary>사본을 같은 모습으로 만들기 위한 생성 값과 설치 자세.</summary>
        private GameObject _prefab;
        private float _height;
        private float _width;
        private float _scale;
        private bool _installed;

        /// <param name="prefab">캐릭터 모델 프리팹. null 이면 width × height 캡슐을 만든다.</param>
        /// <param name="scale">전체 크기 배율(소환물 축소 등).</param>
        public static UnitBody Create(Transform parent, GameObject prefab, float height, float width, float scale)
        {
            GameObject body;
            if (prefab != null)
            {
                body = Instantiate(prefab, parent, false);
                body.transform.localScale *= scale;
            }
            else
            {
                // 기본 캡슐은 높이 2, 지름 1.
                body = RuntimePrimitive.Create(PrimitiveType.Capsule);
                body.transform.SetParent(parent, false);
                body.transform.localPosition = Vector3.up * (height * 0.5f * scale);
                body.transform.localScale = new Vector3(width, height * 0.5f, width) * scale;
            }

            body.name = "Body";
            var unitBody = body.AddComponent<UnitBody>();
            unitBody._prefab = prefab;
            unitBody._height = height;
            unitBody._width = width;
            unitBody._scale = scale;
            unitBody.Collect(tintable: prefab == null);
            return unitBody;
        }

        /// <summary>
        /// 같은 모델로 몸체를 하나 더 만들어 지금 모습을 옮긴다: 기본 머티리얼(분신 그림자 등), 교체 머티리얼(봉인 등), 색, 설치 자세, 애니메이션 상태와 시간, 대시 자세 세기.
        /// 자리(부모 기준 위치)는 이 몸체와 같고, 회전은 지금 회전이다. 진행 중인 연출(굳기/깨지기, 순간이동 노이즈, 솟아오르기)은 옮기지 않는다.
        /// </summary>
        public UnitBody CreateCopy(Transform parent)
        {
            UnitBody copy = Create(parent, _prefab, _height, _width, _scale);
            copy.name = "Body (Copy)";
            copy.transform.localPosition = transform.localPosition;
            copy.transform.localRotation = transform.localRotation;
            if (_baseMaterial != null)
                copy.SetBaseMaterial(_baseMaterial);
            if (_override != null)
                copy.SetOverride(_override);
            if (_tint.HasValue)
                copy.SetTint(_tint.Value);
            copy.SyncInstalled(_installed);
            copy.CopyAnimation(_animator);
            copy.CopyThreads(this);
            copy._dashWeight = _dashWeight;
            copy._dashing = _dashing;
            copy._dashIn = _dashIn;
            copy._dashOut = _dashOut;
            copy.ApplyDashWeight();
            return copy;
        }

        /// <summary>몸체 아래 부품 중 맞는 자리를 받는 것(IAttackAim, 바늘 비행 등)에 기본 공격이 맞는 칸(윗면 중심, 월드)을 넘긴다.</summary>
        public void AimAttack(Vector3 target)
        {
            foreach (IAttackAim aim in GetComponentsInChildren<IAttackAim>())
                aim.AimAt(target);
        }

        /// <summary>
        /// 몸체를 순간이동시킨 뒤(관문 통과 등) 월드 좌표로 움직이는 부품(마법 실)을 offset 만큼 같이 옮긴다. 옮기지 않으면 실이 옛 자리에서 끌려온다.
        /// </summary>
        public void ShiftWorldState(Vector3 offset)
        {
            foreach (MagicThread thread in GetComponentsInChildren<MagicThread>())
                thread.Shift(offset);
        }

        /// <summary>source 몸체의 마법 실 상태를 같은 순서의 실에 그대로 가져온다(사본이 같은 자리에서 같은 모양으로 이어지게).</summary>
        private void CopyThreads(UnitBody source)
        {
            MagicThread[] mine = GetComponentsInChildren<MagicThread>();
            MagicThread[] theirs = source.GetComponentsInChildren<MagicThread>();
            for (int i = 0; i < mine.Length && i < theirs.Length; i++)
                mine[i].CopyFrom(theirs[i], Vector3.zero);
        }

        /// <summary>source 의 레이어별 지금 상태와 시간, 값 파라미터(트리거 제외)를 이 몸체의 Animator 에 옮긴다.</summary>
        private void CopyAnimation(Animator source)
        {
            if (source == null || _animator == null || source.runtimeAnimatorController == null || _animator.runtimeAnimatorController == null)
                return;

            foreach (AnimatorControllerParameter parameter in source.parameters)
            {
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Bool:
                        _animator.SetBool(parameter.nameHash, source.GetBool(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Float:
                        _animator.SetFloat(parameter.nameHash, source.GetFloat(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Int:
                        _animator.SetInteger(parameter.nameHash, source.GetInteger(parameter.nameHash));
                        break;
                }
            }

            for (int layer = 0; layer < source.layerCount && layer < _animator.layerCount; layer++)
            {
                AnimatorStateInfo state = source.GetCurrentAnimatorStateInfo(layer);
                _animator.Play(state.fullPathHash, layer, state.normalizedTime);
            }

            _animator.Update(0f);
        }

        /// <summary>동작 애니메이션을 재생한다(Animator 트리거). 애니메이션이 없는 몸체(캡슐, 리깅 안 된 모델)는 무시한다.</summary>
        public void PlayAction(UnitAction action)
        {
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger(UnitActions.TriggerId(action));
        }

        /// <summary>
        /// 동작 클립에서 eventName 애니메이션 이벤트(Hit 등)의 첫 시간(초, 동작 시작부터)을 찾는다.
        /// 동작 클립은 지금 컨트롤러(캐릭터별 오버라이드면 바꿔 낀 클립)의 슬롯 클립이다. 애니메이션이 없거나 이벤트가 없으면 null.
        /// </summary>
        public float? GetEventTime(UnitAction action, string eventName)
        {
            AnimationClip clip = FindActionClip(action);
            if (clip == null)
                return null;

            foreach (AnimationEvent animationEvent in clip.events)
            {
                if (animationEvent.functionName == eventName)
                    return animationEvent.time;
            }

            return null;
        }

        /// <summary>캐릭터가 동작 슬롯 클립을 바꿔 끼웠는지(오버라이드). 공용 자리 표시 클립 그대로면 false.</summary>
        public bool HasActionClip(UnitAction action)
        {
            AnimationClip clip = FindActionClip(action);
            return clip != null && clip.name != UnitActions.SlotClipName(action);
        }

        /// <summary>동작 클립 길이(초). 애니메이션이 없으면 0.</summary>
        public float GetActionLength(UnitAction action)
        {
            AnimationClip clip = FindActionClip(action);
            return clip != null ? clip.length : 0f;
        }

        private AnimationClip FindActionClip(UnitAction action)
        {
            RuntimeAnimatorController controller = _animator != null ? _animator.runtimeAnimatorController : null;
            if (controller == null)
                return null;

            string slot = UnitActions.SlotClipName(action);
            if (controller is AnimatorOverrideController overrides)
                return overrides[slot];

            foreach (AnimationClip clip in controller.animationClips)
            {
                if (clip.name == slot)
                    return clip;
            }

            return null;
        }

        /// <summary>박격포 설치 여부(Unit.IsInstalled)를 몸체 자세(InstallStance: 무기 보관 위치, 보조 대기)에 반영한다. 자세 설정이 없는 몸체는 무시.</summary>
        public void SyncInstalled(bool installed)
        {
            _installed = installed;
            foreach (InstallStance stance in _stances)
                stance.Sync(installed);
        }

        /// <summary>몸체 색(팀 색, 행동 완료 색). 모델 몸체이거나 머티리얼 교체 중이면 기억만 하고 칠하지 않는다.</summary>
        public void SetTint(Color color)
        {
            if (_tint == color)
                return;

            _tint = color;
            ApplyTint();
        }

        /// <summary>모든 렌더러의 모든 머티리얼 칸을 material 로 바꾼다. null 이면 원래 머티리얼로 되돌린다.</summary>
        public void SetOverride(Material material)
        {
            if (_override == material)
                return;

            EndBlink();
            _override = material;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (material == null)
                {
                    _renderers[i].sharedMaterials = _originals[i];
                    continue;
                }

                var replaced = new Material[_originals[i].Length];
                for (int slot = 0; slot < replaced.Length; slot++)
                    replaced[slot] = material;
                _renderers[i].sharedMaterials = replaced;
            }

            ApplyTint();
        }

        /// <summary>
        /// 원래 머티리얼 대신 material 을 기본 모습으로 쓴다(분신의 그림자 몸 등). 색은 칠하지 않고, 매 프레임 몸체 높이 범위를 머티리얼에 넣어 준다.
        /// 상태 교체(SetOverride)가 풀리면 이 머티리얼로 돌아온다.
        /// </summary>
        public void SetBaseMaterial(Material material)
        {
            EndBlink();
            _baseMaterial = material;
            _baseBlock = new MaterialPropertyBlock();
            _tintable = false;
            for (int i = 0; i < _originals.Length; i++)
            {
                var replaced = new Material[_originals[i].Length];
                for (int slot = 0; slot < replaced.Length; slot++)
                    replaced[slot] = material;
                _originals[i] = replaced;
                if (_override == null)
                    _renderers[i].sharedMaterials = replaced;
            }

            ApplyTint();
            UpdateBase();
        }

        /// <summary>기본 머티리얼 몸체가 delay 초 뒤 duration 초 동안 바닥에서 위로 솟아오르며 형체를 갖춘다(그 전에는 보이지 않음). 기본 머티리얼이 _FillHeight 를 지원해야 한다.</summary>
        public void Appear(float delay, float duration)
        {
            if (_baseMaterial == null || duration <= 0f)
                return;

            _appearDelay = delay;
            _appearDuration = duration;
            _appearTime = 0f;
            UpdateBase();
        }

        private void Update()
        {
            UpdateDash();
            UpdateBlink();
            UpdateBase();
            UpdatePlaneClip();
            UpdateTransition();
        }

        /// <summary>숨겨지면(사망 등) 연출을 끝낸다. 굳는 중이었으면 바로 굳힌다.</summary>
        private void OnDisable()
        {
            EndBlink();
            Material petrified = _transition == Transition.Petrify ? _overlaySource : null;
            EndTransition();
            if (petrified != null)
                SetOverride(petrified);
        }

        private void OnDestroy()
        {
            EndBlink();
            EndPlaneClip();
            if (_overlayMaterial != null)
                Destroy(_overlayMaterial);
        }

        /// <summary>기본 머티리얼 몸체에 높이 범위와 솟아오르는 경계를 넣는다.</summary>
        private void UpdateBase()
        {
            if (_baseMaterial == null)
                return;

            GetHeightRange(out float bottom, out float top);
            float fill = NoFill;
            if (_appearTime >= 0f)
            {
                _appearTime += Time.deltaTime;
                float t = Mathf.Clamp01((_appearTime - _appearDelay) / _appearDuration);
                float eased = 1f - (1f - t) * (1f - t);
                fill = Mathf.Lerp(bottom - FillMargin, top + FillMargin, eased);
                if (t >= 1f)
                    _appearTime = -1f;
            }

            foreach (Renderer target in _renderers)
            {
                target.GetPropertyBlock(_baseBlock);
                _baseBlock.SetFloat(BottomYId, bottom);
                _baseBlock.SetFloat(TopYId, top);
                _baseBlock.SetFloat(FillHeightId, fill);
                target.SetPropertyBlock(_baseBlock);
            }
        }

        private void GetHeightRange(out float bottom, out float top)
        {
            bottom = float.MaxValue;
            top = float.MinValue;
            foreach (Renderer target in _renderers)
            {
                Bounds bounds = target.bounds;
                bottom = Mathf.Min(bottom, bounds.min.y);
                top = Mathf.Max(top, bounds.max.y);
            }
        }

        private void Collect(bool tintable)
        {
            _tintable = tintable;
            _block = new MaterialPropertyBlock();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _animator = GetComponentInChildren<Animator>(true);
            _dashLayer = _animator != null && _animator.runtimeAnimatorController != null ? _animator.GetLayerIndex(DashLayerName) : -1;
            _stances = GetComponentsInChildren<InstallStance>(true);
            if (_animator != null && !_animator.TryGetComponent(out UnitAnimationEvents _))
                _animator.gameObject.AddComponent<UnitAnimationEvents>();
            _originals = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
                _originals[i] = _renderers[i].sharedMaterials;
        }

        private void ApplyTint()
        {
            bool tint = _tintable && _override == null && _tint.HasValue;
            foreach (Renderer target in _renderers)
            {
                if (!tint)
                {
                    target.SetPropertyBlock(null);
                    continue;
                }

                target.GetPropertyBlock(_block);
                _block.SetColor(ColorId, _tint.Value);
                target.SetPropertyBlock(_block);
            }
        }

        /// <summary>materials 중 keyword 를 켠 칸이 있는지(그 렌더러가 순간이동 노이즈, 평면 자르기를 셰이더로 하는지).</summary>
        private static bool UsesKeyword(Material[] materials, string keyword)
        {
            foreach (Material material in materials)
            {
                if (material != null && material.IsKeywordEnabled(keyword))
                    return true;
            }

            return false;
        }
    }
}
