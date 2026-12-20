using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 머티리얼 교체 연출(PetrifyTo/ShatterFrom, 마법석 셰이더처럼 _FillHeight/_Crack/_Dissolve 를 가진 머티리얼만): 같은 메시를 겹쳐 그린 덧씌움 렌더러로
    // 원래 모습 위에 교체 머티리얼이 아래에서 위로 차오르거나(굳기), 교체를 먼저 걷어낸 뒤 덧씌움이 금 가며 조각나 사라진다(깨지기).
    // 굳는 동안 경계 높이를 IPetrifyHeight 로 알려 준다(걸림 이펙트가 경계를 따라 올라감).
    public partial class UnitBody : IPetrifyHeight
    {
        private static readonly int CrackId = Shader.PropertyToID("_Crack");
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int DepthOffsetId = Shader.PropertyToID("_DepthOffset");

        /// <summary>깨지기 연출에서 금이 번지는 구간(나머지는 조각나 사라짐).</summary>
        private const float CrackPortion = 0.55f;

        private enum Transition { None, Petrify, Shatter }

        private readonly List<Renderer> _overlays = new List<Renderer>();
        private readonly List<Renderer> _overlaySources = new List<Renderer>();
        private MaterialPropertyBlock _overlayBlock;
        private Material _overlaySource;
        private Material _overlayMaterial;
        private Transition _transition;
        private float _transitionTime;
        private float _transitionDuration;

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

        /// <summary>굳기/깨지기 진행(Update 가 부른다): 덧씌움에 차오르는 경계나 금/조각 정도를 넣고, 끝나면 덧씌움을 걷는다(굳기는 교체 머티리얼로 마무리).</summary>
        private void UpdateTransition()
        {
            if (_transition == Transition.None)
                return;

            _transitionTime += Time.deltaTime;
            float t = Mathf.Clamp01(_transitionTime / _transitionDuration);
            _overlayBlock.Clear();
            if (_transition == Transition.Petrify)
            {
                _overlayBlock.SetFloat(FillHeightId, PetrifyHeight(t));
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

        /// <summary>굳는 중(PetrifyTo)이면 지금 차오른 경계 높이(월드 y). 굳는 중이 아니면 false.</summary>
        public bool TryGetPetrifyHeight(out float height)
        {
            height = 0f;
            if (_transition != Transition.Petrify)
                return false;

            height = PetrifyHeight(Mathf.Clamp01(_transitionTime / _transitionDuration));
            return true;
        }

        /// <summary>굳기 진행도 t(0~1)일 때 차오른 경계 높이(월드 y): 몸체 아래 → 위, ease-out.</summary>
        private float PetrifyHeight(float t)
        {
            GetHeightRange(out float bottom, out float top);
            return Mathf.Lerp(bottom - FillMargin, top + FillMargin, Ease.OutQuad(t));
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

            for (int index = 0; index < _overlays.Count; index++)
            {
                Renderer overlay = _overlays[index];
                var materials = new Material[overlay.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = _overlayMaterial;
                overlay.sharedMaterials = materials;
                // 꺼 둔 렌더러(평타 때만 나타나는 무기 등)는 덧그리지 않는다.
                Renderer source = _overlaySources[index];
                overlay.gameObject.SetActive(source != null && source.enabled);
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
                _overlaySources.Add(source);
            }
        }
    }
}
