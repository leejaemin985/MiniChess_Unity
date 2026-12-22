using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 입구를 먼저 그린 뒤 실이 도착할 때 출구를 열고, 닫을 때도 입구부터 거둔다.
    ///   1. 솔기(seamTime): 창이 아주 가는 폭(seamWidth)으로 위에서 아래로 그어진다. 가늘어서 전체가 경계 발광으로 빛줄기처럼 보인다.
    ///   2. 벌어짐(openTime): 솔기가 좌우로 벌어져 타원이 된다(살짝 넘쳤다 돌아옴, overshoot). 실 테두리는 벌어진 폭을 따라가며 감긴다(wind 0 → 1).
    ///   3. 번쩍임(flashTime): 다 열린 순간 창 경계와 테두리 번짐이 세게 빛났다가 줄어든다.
    /// 창은 렌더러별 프로퍼티(PortalView 셰이더의 _SeamLength, _OpenWidth, _EdgeGlow)로, 테두리는 PortalRim 의 radiusX, wind 와
    /// 렌더러별 프로퍼티(MagicThread 셰이더의 _GlowIntensity)로 움직인다. 끝나면 다 열린 모습으로 두고 손을 뗀다. Play 를 부르면 처음부터 다시 연다.
    /// 닫힘(Close)은 열림을 거꾸로 돌린다: 번짐이 차오르고 → 타원이 솔기로 오므라들며 테두리가 풀리고 → 솔기가 아래에서 위로 걷힌다.
    /// 다 닫히면 창과 테두리를 보이지 않게 두고 손을 뗀다.
    /// </summary>
    public sealed class PortalOpening : MonoBehaviour
    {
        private static readonly int SeamLengthId = Shader.PropertyToID("_SeamLength");
        private static readonly int OpenWidthId = Shader.PropertyToID("_OpenWidth");
        private static readonly int EdgeGlowId = Shader.PropertyToID("_EdgeGlow");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");

        [Tooltip("차원문 창(PortalView 셰이더).")]
        public Renderer[] views;
        [Tooltip("실 테두리.")]
        public PortalRim[] rims;
        [Tooltip("입구에서 출구까지 실이 뻗는 시간(초). 첫 번째 창과 테두리가 입구다.")]
        [Min(0f)] public float exitDelay;
        [Tooltip("솔기가 위에서 아래로 그어지는 시간(초).")]
        [Min(0.01f)] public float seamTime = 0.2f;
        [Tooltip("솔기가 타원으로 벌어지는 시간(초). 테두리도 이 동안 감긴다.")]
        [Min(0.01f)] public float openTime = 0.3f;
        [Tooltip("다 열린 뒤 번쩍임이 줄어드는 시간(초).")]
        [Min(0.01f)] public float flashTime = 0.25f;
        [Tooltip("솔기 폭(다 열린 가로 반지름 대비).")]
        [Range(0.01f, 0.3f)] public float seamWidth = 0.05f;
        [Tooltip("벌어질 때 넘쳤다 돌아오는 정도(0 = 없음).")]
        [Min(0f)] public float overshoot = 1.2f;
        [Tooltip("솔기가 그어지고 벌어지는 동안 창 경계 발광 세기.")]
        [Min(0f)] public float edgeGlow = 1f;
        [Tooltip("번쩍임 순간 창 경계 발광 세기.")]
        [Min(0f)] public float flashGlow = 3f;
        [Tooltip("번쩍임 순간 테두리 번짐 밝기 배율.")]
        [Min(1f)] public float rimFlash = 5f;

        private LineRenderer[] _rimLines;
        private float[] _rimRadiusX;
        private float[] _rimGlow;
        private MaterialPropertyBlock _block;
        private float _time;
        private bool _playing;
        private bool _closing;

        /// <summary>열림(닫힘) 전체 시간(초).</summary>
        public float Duration => exitDelay + seamTime + openTime + flashTime;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _rimLines = new LineRenderer[rims.Length];
            _rimRadiusX = new float[rims.Length];
            _rimGlow = new float[rims.Length];
            for (int i = 0; i < rims.Length; i++)
            {
                _rimLines[i] = rims[i].GetComponent<LineRenderer>();
                _rimRadiusX[i] = rims[i].radiusX;
                Material material = _rimLines[i].sharedMaterial;
                _rimGlow[i] = material != null && material.HasProperty(GlowIntensityId) ? material.GetFloat(GlowIntensityId) : 1f;
            }
        }

        /// <summary>처음(솔기 없음)부터 다시 연다. 지금 프레임에 바로 처음 모습을 적용한다.</summary>
        public void Play()
        {
            _time = 0f;
            _playing = true;
            _closing = false;
            Apply(0f);
        }

        /// <summary>열림을 거꾸로 돌려 닫는다. 열리는 중이면 그 자리에서 되돌아간다.</summary>
        public void Close()
        {
            if (!_playing)
                _time = Duration;
            _playing = true;
            _closing = true;
            Apply(_time);
        }

        private void Update()
        {
            if (!_playing)
                return;
            _time += _closing ? -Time.deltaTime : Time.deltaTime;
            if (_closing && _time <= 0f)
            {
                FinishClosed();
                return;
            }
            if (!_closing && _time >= Duration)
            {
                Finish();
                return;
            }
            Apply(_time);
        }

        private void OnDisable()
        {
            if (!_playing)
                return;
            if (_closing)
                FinishClosed();
            else
                Finish();
        }

        private void Apply(float time)
        {
            for (int i = 0; i < Mathf.Max(views.Length, rims.Length); i++)
            {
                bool delayed = _closing ? i == 0 : i != 0;
                ApplyGate(i, Mathf.Max(0f, time - (delayed ? exitDelay : 0f)));
            }
        }

        private void ApplyGate(int index, float time)
        {
            float seam = Ease.OutQuad(Mathf.Clamp01(time / seamTime));
            float openT = Mathf.Clamp01((time - seamTime) / openTime);
            float open = Mathf.LerpUnclamped(seamWidth, 1f, EaseOutBack(openT, overshoot));
            float flashT = Mathf.Clamp01((time - seamTime - openTime) / flashTime);
            bool flashing = time >= seamTime + openTime;
            float fade = (1f - flashT) * (1f - flashT);
            if (index < views.Length)
                SetView(views[index], seam, open, flashing ? flashGlow * fade : edgeGlow);
            if (index < rims.Length)
                SetRim(index, open, Ease.OutQuad(openT), flashing ? 1f + (rimFlash - 1f) * fade : 1f);
        }

        /// <summary>다 열린 모습으로 두고 테두리의 렌더러별 프로퍼티를 뗀다.</summary>
        private void Finish()
        {
            _playing = false;
            foreach (Renderer view in views)
                SetView(view, 1f, 1f, 0f);
            for (int i = 0; i < rims.Length; i++)
            {
                rims[i].radiusX = _rimRadiusX[i];
                rims[i].wind = 1f;
                _rimLines[i].SetPropertyBlock(null);
            }
        }

        /// <summary>
        /// 다 닫힌 모습(솔기 없음, 테두리 안 감김)으로 두고 테두리의 렌더러별 프로퍼티를 뗀다.
        /// 테두리 가로 반지름은 원래대로 돌려 둔다(감기지 않아 보이지 않고, 테두리 크기를 읽는 쪽이 원래 크기를 보게).
        /// </summary>
        private void FinishClosed()
        {
            _playing = false;
            _closing = false;
            Apply(0f);
            for (int i = 0; i < rims.Length; i++)
            {
                rims[i].radiusX = _rimRadiusX[i];
                _rimLines[i].SetPropertyBlock(null);
            }
        }

        private void SetView(Renderer view, float seam, float open, float glow)
        {
            view.GetPropertyBlock(_block);
            _block.SetFloat(SeamLengthId, seam);
            _block.SetFloat(OpenWidthId, open);
            _block.SetFloat(EdgeGlowId, glow);
            view.SetPropertyBlock(_block);
        }

        private void SetRim(int i, float open, float wind, float glowScale)
        {
            rims[i].radiusX = _rimRadiusX[i] * open;
            rims[i].wind = wind;
            _rimLines[i].GetPropertyBlock(_block);
            _block.SetFloat(GlowIntensityId, _rimGlow[i] * glowScale);
            _rimLines[i].SetPropertyBlock(_block);
        }

        /// <summary>끝에서 s 만큼 넘쳤다가 1 로 돌아오는 감속 곡선.</summary>
        private static float EaseOutBack(float t, float s)
        {
            float u = t - 1f;
            return 1f + (s + 1f) * u * u * u + s * u * u;
        }
    }
}
