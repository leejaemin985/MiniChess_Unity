using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 유닛의 몸체(캡슐 또는 캐릭터 모델 프리팹). 하위 렌더러를 모두 모아 색과 머티리얼을 한곳에서 다룬다.
    /// MeshRenderer 와 SkinnedMeshRenderer 는 둘 다 Renderer 라 몸체 종류와 상관없이 같은 방식으로 처리한다.
    /// 머티리얼 교체(상태 표현 등) 중에는 색을 칠하지 않는다(교체 머티리얼의 _BaseColor 가 팀 색으로 물들지 않게).
    /// 교체를 연출할 수도 있다(굳기/깨지기, 마법석 셰이더처럼 _FillHeight/_Crack/_Dissolve 를 가진 머티리얼만): 같은 메시를 겹쳐 그린 덧씌움 렌더러로
    /// 원래 모습 위에 교체 머티리얼이 아래에서 위로 차오르거나(굳기), 교체를 먼저 걷어낸 뒤 덧씌움이 금 가며 조각나 사라진다(깨지기).
    /// 기본 머티리얼(SetBaseMaterial, 분신의 그림자 등)을 쓰면 원래 머티리얼 대신 그것이 기본 모습이 되고, 매 프레임 몸체 높이 범위(_BottomY/_TopY)를 넣어 준다.
    /// 그 몸체는 바닥에서 솟아오르며 형체를 갖출 수 있다(Appear, _FillHeight).
    /// 순간이동 노이즈(BlinkOut/BlinkIn): 캐릭터 툰 셰이더의 _BLINK 변형으로 세로 줄무늬가 번지며 사라지거나 나타난다.
    /// 재생하는 동안만 머티리얼을 복제해 키워드를 켜고, 다 나타나면 원래 머티리얼로 되돌린다(평소 변형에는 비용이 없다).
    /// _Blink 를 지원하지 않는 머티리얼의 렌더러는 절반쯤 사라졌을 때 통째로 숨긴다.
    /// 평면 자르기(BeginPlaneClip/EndPlaneClip, 실 관문 통과): 셰이더의 _PLANE_CLIP 변형으로 월드 평면 한쪽을 지우고 평면에 닿는 자리를 빛낸다.
    /// 순간이동 노이즈처럼 쓰는 동안만 머티리얼을 복제한다. _ClipPlane 을 지원하지 않는 렌더러는 중심이 지우는 쪽에 있으면 통째로 숨긴다.
    /// 사본(CreateCopy): 같은 모델과 지금 모습(기본/교체 머티리얼, 색, 설치 자세, 애니메이션 상태, 대시 자세, 마법 실 모양)을 한 몸체를 하나 더 만든다(관문 반대쪽에 보일 몸).
    /// 몸체 아래 마법 실(MagicThread)도 렌더러라 평면 자르기와 사본에 같이 들어간다.
    /// 대시 자세(BeginDash/EndDash): 공용 컨트롤러(AC_Unit)의 Dash 레이어(몸통/머리/다리만 덮는 마스크) 세기를 목표(대시 중 1, 아니면 0)로 lerp 한다.
    /// 팔은 Base 레이어를 그대로 따라 무기를 든 모습이 유지된다. Dash 레이어가 없는 컨트롤러(휴머노이드가 아닌 모델 등)면 아무것도 하지 않는다.
    /// </summary>
    public class UnitBody : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillHeightId = Shader.PropertyToID("_FillHeight");
        private static readonly int CrackId = Shader.PropertyToID("_Crack");
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int DepthOffsetId = Shader.PropertyToID("_DepthOffset");
        private static readonly int BottomYId = Shader.PropertyToID("_BottomY");
        private static readonly int TopYId = Shader.PropertyToID("_TopY");
        private static readonly int BlinkId = Shader.PropertyToID("_Blink");
        private static readonly int BlinkSeedId = Shader.PropertyToID("_BlinkSeed");
        private static readonly int ClipPlaneId = Shader.PropertyToID("_ClipPlane");
        private static readonly int ClipGlowColorId = Shader.PropertyToID("_ClipGlowColor");
        private static readonly int ClipGlowWidthId = Shader.PropertyToID("_ClipGlowWidth");
        private const string BlinkKeyword = "_BLINK";
        private const string PlaneClipKeyword = "_PLANE_CLIP";
        private const string DashLayerName = "Dash";
        private const float NoFill = 100000f;

        /// <summary>깨지기 연출에서 금이 번지는 구간(나머지는 조각나 사라짐).</summary>
        private const float CrackPortion = 0.55f;
        /// <summary>굳기 경계가 몸체 위아래 끝을 넘어서는 여유(월드).</summary>
        private const float FillMargin = 0.1f;

        private enum Transition { None, Petrify, Shatter }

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

        private readonly List<Renderer> _overlays = new List<Renderer>();
        private MaterialPropertyBlock _overlayBlock;
        private Material _overlaySource;
        private Material _overlayMaterial;
        private Transition _transition;
        private float _transitionTime;
        private float _transitionDuration;

        private Material _baseMaterial;
        private MaterialPropertyBlock _baseBlock;
        private float _appearDelay;
        private float _appearDuration;
        private float _appearTime = -1f;

        /// <summary>순간이동 노이즈 중인 렌더러별 복제 머티리얼(지원하지 않는 칸은 원래 머티리얼). 재생 중이 아니면 null.</summary>
        private Material[][] _blinkMaterials;
        private readonly List<Material> _blinkClones = new List<Material>();
        private float _blink;
        private float _blinkFrom;
        private float _blinkTo;
        private float _blinkTime;
        private float _blinkDuration;
        private bool _blinkPlaying;

        /// <summary>평면 자르기 중인 렌더러별 머티리얼(지원하지 않는 칸은 그대로)과 그 전 머티리얼. 자르는 중이 아니면 null.</summary>
        private Material[][] _clipMaterials;
        private Material[][] _clipRestore;
        private readonly List<Material> _clipClones = new List<Material>();
        private Vector3 _clipNormal;
        private Vector3 _clipPoint;

        /// <summary>Dash 레이어 번호(없으면 -1), 지금 세기, 대시 중인지, 들어가고 빠지는 속도(1 - exp(-속도 × dt) 만큼 목표로 다가감).</summary>
        private int _dashLayer = -1;
        private float _dashWeight;
        private bool _dashing;
        private float _dashIn;
        private float _dashOut;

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

        /// <summary>대시 자세로 들어간다(blendIn 속도). 끝낼 때(EndDash) 빠지는 속도는 blendOut 이다.</summary>
        public void BeginDash(float blendIn, float blendOut)
        {
            _dashing = true;
            _dashIn = blendIn;
            _dashOut = blendOut;
        }

        /// <summary>대시 자세에서 빠져나온다(BeginDash 때 받은 빠지는 속도). 대시 중이 아니면 무시.</summary>
        public void EndDash()
        {
            _dashing = false;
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

        /// <summary>
        /// 평면 자르기를 켠다: normal 쪽(지우는 쪽)으로 point 를 지나는 평면 너머를 지우고, 평면에 닿는 자리를 glowColor 로 glowWidth 폭만큼 빛낸다.
        /// 지금 머티리얼 중 _ClipPlane 을 지원하는 칸만 복제해 키워드를 켠다. 이미 켜져 있으면 평면만 바꾼다.
        /// </summary>
        public void BeginPlaneClip(Vector3 normal, Vector3 point, Color glowColor, float glowWidth)
        {
            if (_clipMaterials == null)
                CreateClipMaterials();

            _clipNormal = normal.normalized;
            _clipPoint = point;
            var plane = new Vector4(_clipNormal.x, _clipNormal.y, _clipNormal.z, -Vector3.Dot(_clipNormal, point));
            foreach (Material clone in _clipClones)
            {
                clone.SetVector(ClipPlaneId, plane);
                clone.SetColor(ClipGlowColorId, glowColor);
                clone.SetFloat(ClipGlowWidthId, glowWidth);
            }

            UpdatePlaneClip();
        }

        /// <summary>평면 자르기를 끄고 자르기 전 머티리얼로 되돌린 뒤 복제본을 지운다. 그 사이 다른 연출이 머티리얼을 바꿨으면 그것은 그대로 둔다.</summary>
        public void EndPlaneClip()
        {
            if (_clipMaterials == null)
                return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null)
                    continue;
                _renderers[i].enabled = true;
                if (SameMaterials(_renderers[i].sharedMaterials, _clipMaterials[i]))
                    _renderers[i].sharedMaterials = _clipRestore[i];
            }

            foreach (Material clone in _clipClones)
                Destroy(clone);
            _clipClones.Clear();
            _clipMaterials = null;
            _clipRestore = null;
        }

        /// <summary>지금 머티리얼 칸마다 _ClipPlane 을 지원하면 복제해 키워드를 켜고 바꿔 끼운다.</summary>
        private void CreateClipMaterials()
        {
            _clipMaterials = new Material[_renderers.Length][];
            _clipRestore = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
            {
                Material[] current = _renderers[i].sharedMaterials;
                var replaced = new Material[current.Length];
                for (int slot = 0; slot < current.Length; slot++)
                {
                    Material source = current[slot];
                    if (source == null || !source.HasProperty(ClipPlaneId))
                    {
                        replaced[slot] = source;
                        continue;
                    }

                    var clone = new Material(source) { name = source.name + " (Clip)" };
                    clone.EnableKeyword(PlaneClipKeyword);
                    _clipClones.Add(clone);
                    replaced[slot] = clone;
                }

                _clipRestore[i] = current;
                _clipMaterials[i] = replaced;
                _renderers[i].sharedMaterials = replaced;
            }
        }

        /// <summary>_ClipPlane 을 지원하지 않는 렌더러는 중심(경계 상자)이 지우는 쪽에 있으면 숨긴다.</summary>
        private void UpdatePlaneClip()
        {
            if (_clipMaterials == null)
                return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null || UsesKeyword(_clipMaterials[i], PlaneClipKeyword))
                    continue;
                _renderers[i].enabled = Vector3.Dot(_renderers[i].bounds.center - _clipPoint, _clipNormal) <= 0f;
            }
        }

        private static bool SameMaterials(Material[] a, Material[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }

            return true;
        }

        /// <summary>Dash 레이어 세기를 목표(대시 중 1, 아니면 0)로 다가간다. 목표에 닿으면 손대지 않는다.</summary>
        private void UpdateDash()
        {
            if (_dashLayer < 0)
                return;

            float target = _dashing ? 1f : 0f;
            if (_dashWeight == target)
                return;

            float speed = _dashing ? _dashIn : _dashOut;
            _dashWeight = Mathf.Lerp(_dashWeight, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
            if (Mathf.Abs(_dashWeight - target) < 0.001f)
                _dashWeight = target;
            ApplyDashWeight();
        }

        private void ApplyDashWeight()
        {
            if (_dashLayer >= 0)
                _animator.SetLayerWeight(_dashLayer, _dashWeight);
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

        /// <summary>원래 모습 위로 material 이 아래에서 위로 차올라 굳은 뒤 교체한다(duration 초). duration 이 0 이면 바로 교체한다.</summary>
        public void PetrifyTo(Material material, float duration)
        {
            if (material == null || duration <= 0f)
            {
                EndTransition();
                SetOverride(material);
                return;
            }

            SetOverride(null);
            BeginTransition(Transition.Petrify, material, duration);
        }

        /// <summary>교체(material)를 걷어내 원래 모습으로 되돌리고, 그 위에 덧씌운 material 이 금 가며 조각나 사라지게 한다(duration 초). duration 이 0 이면 바로 되돌린다.</summary>
        public void ShatterFrom(Material material, float duration)
        {
            EndTransition();
            SetOverride(null);
            if (material != null && duration > 0f)
                BeginTransition(Transition.Shatter, material, duration);
        }

        /// <summary>순간이동 노이즈로 duration 초 동안 사라진다. 끝난 뒤에도 BlinkIn 전까지 숨은 채로 있다.</summary>
        public void BlinkOut(float duration) => BeginBlink(1f, duration);

        /// <summary>순간이동 노이즈로 duration 초 동안 나타난다. 다 나타나면 원래 머티리얼로 되돌린다.</summary>
        public void BlinkIn(float duration) => BeginBlink(0f, duration);

        private void BeginBlink(float target, float duration)
        {
            if (_blinkMaterials == null)
            {
                if (target <= 0f)
                    return;
                CreateBlinkMaterials();
            }

            float seed = Random.Range(0f, 100f);
            foreach (Material clone in _blinkClones)
                clone.SetFloat(BlinkSeedId, seed);

            _blinkFrom = _blink;
            _blinkTo = target;
            _blinkTime = 0f;
            _blinkDuration = Mathf.Max(duration, 0.0001f);
            _blinkPlaying = true;
            UpdateBlink();
        }

        /// <summary>지금 머티리얼 칸마다 _Blink 를 지원하면 복제해 키워드를 켜고 바꿔 끼운다.</summary>
        private void CreateBlinkMaterials()
        {
            _blinkMaterials = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
            {
                Material[] current = _renderers[i].sharedMaterials;
                var replaced = new Material[current.Length];
                for (int slot = 0; slot < current.Length; slot++)
                {
                    Material source = current[slot];
                    if (source == null || !source.HasProperty(BlinkId))
                    {
                        replaced[slot] = source;
                        continue;
                    }

                    var clone = new Material(source) { name = source.name + " (Blink)" };
                    clone.EnableKeyword(BlinkKeyword);
                    _blinkClones.Add(clone);
                    replaced[slot] = clone;
                }

                _blinkMaterials[i] = replaced;
                _renderers[i].sharedMaterials = replaced;
            }
        }

        private void UpdateBlink()
        {
            if (!_blinkPlaying)
                return;

            _blinkTime += Time.deltaTime;
            float t = Mathf.Clamp01(_blinkTime / _blinkDuration);
            _blink = Mathf.Lerp(_blinkFrom, _blinkTo, Mathf.SmoothStep(0f, 1f, t));
            foreach (Material clone in _blinkClones)
                clone.SetFloat(BlinkId, _blink);

            // _Blink 를 지원하지 않는 렌더러는 절반쯤에서 통째로 숨긴다.
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (!UsesKeyword(_blinkMaterials[i], BlinkKeyword))
                    _renderers[i].enabled = _blink < 0.5f;
            }

            if (t < 1f)
                return;

            _blinkPlaying = false;
            if (_blink <= 0f)
                EndBlink();
        }

        private static bool UsesKeyword(Material[] materials, string keyword)
        {
            foreach (Material material in materials)
            {
                if (material != null && material.IsKeywordEnabled(keyword))
                    return true;
            }

            return false;
        }

        /// <summary>노이즈를 멈추고 노이즈 전 머티리얼(원래, 또는 교체 중이면 교체 머티리얼)로 되돌린 뒤 복제본을 지운다.</summary>
        private void EndBlink()
        {
            if (_blinkMaterials == null)
                return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].enabled = true;
                if (_override == null)
                {
                    _renderers[i].sharedMaterials = _originals[i];
                    continue;
                }

                var replaced = new Material[_originals[i].Length];
                for (int slot = 0; slot < replaced.Length; slot++)
                    replaced[slot] = _override;
                _renderers[i].sharedMaterials = replaced;
            }

            foreach (Material clone in _blinkClones)
                Destroy(clone);
            _blinkClones.Clear();
            _blinkMaterials = null;
            _blinkPlaying = false;
            _blink = 0f;
        }

        private void Update()
        {
            UpdateDash();
            UpdateBlink();
            UpdateBase();
            UpdatePlaneClip();
            if (_transition == Transition.None)
                return;

            _transitionTime += Time.deltaTime;
            float t = Mathf.Clamp01(_transitionTime / _transitionDuration);
            _overlayBlock.Clear();
            if (_transition == Transition.Petrify)
            {
                GetHeightRange(out float bottom, out float top);
                float eased = 1f - (1f - t) * (1f - t);
                _overlayBlock.SetFloat(FillHeightId, Mathf.Lerp(bottom - FillMargin, top + FillMargin, eased));
            }
            else
            {
                _overlayBlock.SetFloat(CrackId, Mathf.Clamp01(t / CrackPortion));
                _overlayBlock.SetFloat(DissolveId, Mathf.Clamp01((t - CrackPortion) / (1f - CrackPortion)));
            }

            foreach (Renderer overlay in _overlays)
                overlay.SetPropertyBlock(_overlayBlock);

            if (t < 1f)
                return;

            Material petrified = _transition == Transition.Petrify ? _overlaySource : null;
            EndTransition();
            if (petrified != null)
                SetOverride(petrified);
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

        private void BeginTransition(Transition transition, Material material, float duration)
        {
            if (_overlaySource != material)
            {
                _overlaySource = material;
                if (_overlayMaterial != null)
                    Destroy(_overlayMaterial);
                // 같은 메시를 겹쳐 그리므로 깊이를 살짝 앞당겨 원래 모습과 깜빡이지 않게 한다.
                _overlayMaterial = new Material(material) { name = material.name + " (Overlay)" };
                _overlayMaterial.SetFloat(DepthOffsetId, -1f);
            }

            if (_overlayBlock == null)
                CreateOverlays();

            foreach (Renderer overlay in _overlays)
            {
                var materials = new Material[overlay.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = _overlayMaterial;
                overlay.sharedMaterials = materials;
                overlay.gameObject.SetActive(true);
            }

            _transition = transition;
            _transitionTime = 0f;
            _transitionDuration = duration;
            Update();
        }

        private void EndTransition()
        {
            _transition = Transition.None;
            foreach (Renderer overlay in _overlays)
            {
                if (overlay != null)
                    overlay.gameObject.SetActive(false);
            }
        }

        /// <summary>몸체 렌더러마다 같은 메시를 그리는 덧씌움 렌더러를 만든다(스킨 메시는 같은 뼈를 따른다). 그림자는 원래 모습이 드리운다.</summary>
        private void CreateOverlays()
        {
            _overlayBlock = new MaterialPropertyBlock();
            foreach (Renderer source in _renderers)
            {
                Renderer overlay = null;
                if (source is SkinnedMeshRenderer skinned)
                {
                    var go = new GameObject(source.name + " (Overlay)");
                    go.transform.SetParent(source.transform.parent, false);
                    go.transform.localPosition = source.transform.localPosition;
                    go.transform.localRotation = source.transform.localRotation;
                    go.transform.localScale = source.transform.localScale;
                    var copy = go.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh = skinned.sharedMesh;
                    copy.bones = skinned.bones;
                    copy.rootBone = skinned.rootBone;
                    copy.localBounds = skinned.localBounds;
                    overlay = copy;
                }
                else if (source.TryGetComponent(out MeshFilter filter))
                {
                    var go = new GameObject(source.name + " (Overlay)");
                    go.transform.SetParent(source.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    overlay = go.AddComponent<MeshRenderer>();
                }

                if (overlay == null)
                    continue;

                overlay.sharedMaterials = source.sharedMaterials;
                overlay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlay.receiveShadows = source.receiveShadows;
                overlay.gameObject.SetActive(false);
                _overlays.Add(overlay);
            }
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
    }
}
