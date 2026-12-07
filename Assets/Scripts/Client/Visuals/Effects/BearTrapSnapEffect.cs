using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 속박 덫 발동(FX_BearTrapSnap). 밟은 유닛이 덫 칸에 닿을 때 재생된다.
    /// 열린 곰덫이 hopTime 동안 살짝 튀어 올랐다 내려오고, 그동안 턱이 snapTime 동안 가속하며 닫혀 튕긴다. 가장자리 발광은 번쩍였다가 기본 세기로 준다.
    /// hold 동안 닫힌 채 머문 뒤 vanishTime 동안 작아지며 사라지고 스스로 풀로 돌아간다.
    /// </summary>
    public sealed class BearTrapSnapEffect : TriggerEffect
    {
        [SerializeField] private BearTrapRig rig;
        [Tooltip("튀어 오르는 높이(덫 루트 단위).")]
        [SerializeField] private float hopHeight = 0.1f;
        [Tooltip("튀어 올랐다 내려오는 시간(초).")]
        [SerializeField, Min(0.01f)] private float hopTime = 0.22f;
        [Tooltip("턱이 다 닫히기까지 시간(초, 가속).")]
        [SerializeField, Min(0.01f)] private float snapTime = 0.08f;
        [Tooltip("닫힌 뒤 튕겨 열리는 각도(도).")]
        [SerializeField] private float bounceAngle = 8f;
        [SerializeField, Min(0.01f)] private float bounceTime = 0.14f;
        [Tooltip("닫힌 뒤 머무는 시간(초).")]
        [SerializeField, Min(0f)] private float hold = 0.9f;
        [Tooltip("작아지며 사라지는 시간(초).")]
        [SerializeField, Min(0.01f)] private float vanishTime = 0.25f;
        [Tooltip("가장자리 발광 기본 세기.")]
        [SerializeField] private float glowBase = 1f;
        [Tooltip("닫히는 순간 더하는 세기(glowFlashTime 동안 줄어든다).")]
        [SerializeField] private float glowFlash = 1f;
        [SerializeField, Min(0.01f)] private float glowFlashTime = 0.3f;

        private float _elapsed;
        private bool _playing;

        protected override bool IsFinished => !_playing && !IsAnyParticleAlive();

        protected override void OnPlaced()
        {
            _elapsed = 0f;
            _playing = true;
            Apply();
        }

        protected override void OnReleased()
        {
            _playing = false;
        }

        protected override void Update()
        {
            if (_playing)
            {
                _elapsed += Time.deltaTime;
                Apply();
            }

            base.Update();
        }

        private void Apply()
        {
            float t = _elapsed;
            float closeEnd = snapTime + bounceTime;
            float v = t < closeEnd + hold ? 0f : Mathf.Clamp01((t - closeEnd - hold) / vanishTime);
            if (v >= 1f)
            {
                _playing = false;
                rig.SetScale(0f);
                return;
            }

            float fade = 1f - v * v;
            rig.SetScale(fade);
            rig.SetHop(t < hopTime ? hopHeight * Mathf.Sin(Mathf.PI * t / hopTime) : 0f);

            float flash = Mathf.Clamp01(1f - t / glowFlashTime);
            rig.SetGlow((glowBase + glowFlash * flash * flash) * fade);

            float angle;
            if (t < snapTime)
            {
                float u = t / snapTime;
                angle = BearTrapRig.ClosedAngle * u * u;
            }
            else if (t < closeEnd)
                angle = BearTrapRig.ClosedAngle - bounceAngle * Mathf.Sin(Mathf.PI * (t - snapTime) / bounceTime);
            else
                angle = BearTrapRig.ClosedAngle;
            rig.SetJawAngle(angle);
        }
    }
}
