using MiniChess.Client.Visuals.Effects;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniChess.Client.Units
{
    // 스폰 빛(PlaySpawn): 순간이동 노이즈와 같은 _BLINK 변형을 값만 바꿔 쓴다. 가장자리 폭을 몸 전체로 넓혀 흰 형체로 만들었다가,
    // 폭을 줄이며 세로줄로 걷어 원래 모습을 드러낸다. 그동안 외곽선도 같이 희고 두껍게 한다. 머티리얼 복제와 되돌리기는 UnitBody.Blink 와 같다.
    // _Blink 를 지원하지 않는 렌더러(활시위, 사슬 등)는 온몸이 빛으로 덮인 순간에 나타난다.
    public partial class UnitBody
    {
        /// <summary>온몸이 가장자리(흰 빛)가 되는 폭. 줄무늬 값(0~1)보다 훨씬 넓다.</summary>
        private const float FullEdge = 40f;

        /// <summary>걷히기 시작할 때의 가장자리 폭. 1 아래로 줄면서 세로줄이 드러난다.</summary>
        private const float RevealEdge = 2.5f;

        private static readonly int BlinkStripeWidthId = Shader.PropertyToID("_BlinkStripeWidth");
        private static readonly int BlinkSegmentId = Shader.PropertyToID("_BlinkSegment");
        private static readonly int BlinkRateId = Shader.PropertyToID("_BlinkRate");
        private static readonly int BlinkEdgeWidthId = Shader.PropertyToID("_BlinkEdgeWidth");
        private static readonly int BlinkEdgeColorId = Shader.PropertyToID("_BlinkEdgeColor");
        private static readonly int BlinkDarkenId = Shader.PropertyToID("_BlinkDarken");
        private static readonly int BlinkJitterId = Shader.PropertyToID("_BlinkJitter");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int OutlineAlbedoId = Shader.PropertyToID("_OutlineAlbedo");

        /// <summary>세로줄의 가장 가는 폭과 짧은 토막(1080p 픽셀). 이보다 작으면 줄이 아니라 잡티로 보인다.</summary>
        private const float MinStripePixels = 1.5f;
        private const float MinSegmentPixels = 8f;

        /// <summary>재생 중인 스폰 빛. 아니면 null.</summary>
        private SpawnLightStyle _spawn;
        private float _spawnTime;
        /// <summary>복제 머티리얼(_blinkClones)마다 원래 외곽선: 색, 굵기, 본래 색을 섞는 정도.</summary>
        private (Color Color, float Width, float Albedo)[] _spawnOutlines;

        /// <summary>렌더러마다 원래 그림자 설정. 빛나는 동안은 그림자를 드리우지 않는다.</summary>
        private ShadowCastingMode[] _spawnShadows;

        /// <summary>PlaySpawn 전까지 그리지 않는다. 동작과 흔들림은 그대로 이어진다.</summary>
        public void Hide()
        {
            foreach (Renderer target in _renderers)
                target.forceRenderingOff = true;
        }

        /// <summary>숨은 채로 시작해 style 대로 빛나며 나타난다. 끝나면 원래 머티리얼로 되돌린다.</summary>
        public void PlaySpawn(SpawnLightStyle style)
        {
            EndBlink();
            CreateBlinkMaterials();
            float seed = Random.Range(0f, 100f);
            _spawnOutlines = new (Color, float, float)[_blinkClones.Count];
            for (int i = 0; i < _blinkClones.Count; i++)
            {
                Material clone = _blinkClones[i];
                _spawnOutlines[i] = (clone.GetColor(OutlineColorId), clone.GetFloat(OutlineWidthId), clone.GetFloat(OutlineAlbedoId));
                clone.SetFloat(BlinkSeedId, seed);
                clone.SetFloat(BlinkRateId, 0f);
                clone.SetFloat(BlinkDarkenId, 0f);
                clone.SetFloat(BlinkJitterId, 0f);
            }

            _spawnShadows = System.Array.ConvertAll(_renderers, target => target.shadowCastingMode);
            _spawn = style;
            _spawnTime = 0f;
            ApplySpawn();
        }

        /// <summary>스폰 빛이 바꾼 그림자 설정을 되돌리고 그만둔다. 머티리얼과 숨김은 EndBlink 가 되돌린다.</summary>
        private void EndSpawn()
        {
            if (_spawn == null)
                return;

            _spawn = null;
            for (int i = 0; i < _renderers.Length; i++)
                _renderers[i].shadowCastingMode = _spawnShadows[i];
        }

        /// <summary>몸체 자리에서 1m 가 화면에서 차지하는 길이(1080p 픽셀). 셰이더의 줄무늬가 이 단위를 쓴다.</summary>
        private float PixelsPerMeter()
        {
            Camera view = Camera.main;
            if (view == null)
                return 100f;

            float height = view.orthographic
                ? view.orthographicSize * 2f
                : 2f * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(0.1f, view.WorldToViewportPoint(transform.position).z);
            return 1080f / height;
        }

        /// <summary>지금 동작의 자세를 바로 뼈에 반영한다(막 만든 몸체나 숨어 있던 몸체는 기본 자세일 수 있다). 보이지 않아도 계산한다.</summary>
        public void EvaluatePose()
        {
            if (_animator == null)
                return;

            AnimatorCullingMode culling = _animator.cullingMode;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.Update(0f);
            _animator.cullingMode = culling;
        }

        private void UpdateSpawn()
        {
            if (_spawn == null)
                return;

            _spawnTime += Time.deltaTime;
            if (_spawnTime >= _spawn.Duration)
                EndBlink();
            else
                ApplySpawn();
        }

        private void ApplySpawn()
        {
            bool shadows = _spawnTime >= _spawn.FillEnd + _spawn.holdTime;
            for (int i = 0; i < _renderers.Length; i++)
            {
                float showAt = UsesKeyword(_blinkMaterials[i], BlinkKeyword) ? _spawn.fillStart : _spawn.FillEnd;
                _renderers[i].forceRenderingOff = _spawnTime < showAt;
                _renderers[i].shadowCastingMode = shadows ? _spawnShadows[i] : ShadowCastingMode.Off;
            }

            float fill = Mathf.Clamp01((_spawnTime - _spawn.fillStart) / _spawn.fillTime);
            float settle = Mathf.Clamp01((_spawnTime - _spawn.fillStart) / (_spawn.fillTime + _spawn.holdTime));
            float reveal = Mathf.Clamp01((_spawnTime - _spawn.FillEnd - _spawn.holdTime) / _spawn.revealTime);

            float hidden = 1f - Mathf.SmoothStep(0f, 1f, fill);
            float edge = reveal <= 0f ? FullEdge : Mathf.Lerp(RevealEdge, 0f, Mathf.Sqrt(reveal));
            float white = 1f - Mathf.SmoothStep(0f, 1f, reveal);
            Color light = _spawn.lightColor * (Mathf.Lerp(_spawn.startIntensity, _spawn.endIntensity, settle) * Mathf.Lerp(0.5f, 1f, white));
            float pixels = PixelsPerMeter();
            float stripe = Mathf.Max(MinStripePixels, _spawn.stripeWidth * pixels);
            float segment = Mathf.Max(MinSegmentPixels, _spawn.stripeSegment * pixels);
            float swell = _spawn.swellWidth * Mathf.Lerp(1f, 0.6f, settle) * white;
            for (int i = 0; i < _blinkClones.Count; i++)
            {
                Material clone = _blinkClones[i];
                (Color color, float width, float albedo) = _spawnOutlines[i];
                // 셰이더의 문턱은 _Blink * (1 + 가장자리 폭)이라 거꾸로 나눠 넣는다.
                clone.SetFloat(BlinkId, hidden * 1.001f / (1f + edge));
                clone.SetFloat(BlinkEdgeWidthId, edge);
                clone.SetFloat(BlinkStripeWidthId, stripe);
                clone.SetFloat(BlinkSegmentId, segment);
                clone.SetColor(BlinkEdgeColorId, light);
                clone.SetColor(OutlineColorId, Color.Lerp(color, light, white));
                clone.SetFloat(OutlineWidthId, Mathf.Max(width, swell));
                clone.SetFloat(OutlineAlbedoId, Mathf.Lerp(albedo, 0f, white));
            }
        }
    }
}
