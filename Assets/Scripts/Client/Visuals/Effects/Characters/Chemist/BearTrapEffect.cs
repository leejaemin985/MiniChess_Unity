using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 깔린 속박 덫(FX_BearTrap). 열린 곰덫이 appearTime 동안 커지며 나타나고(가장자리 발광이 밝았다가 기본 세기로 준다) 그대로 있다.
    /// 설치 때는 시전자 앞의 설치 덫(BearTrapInstallEffect)이 사라지기 시작하는 순간 나타나 옮겨 가는 것처럼 보인다.
    /// 설치한 팀에게만 보인다(숨김 규칙). 덫이 사라지면 바로 풀로 돌아가고, 발동하면 발동 이펙트(BearTrapSnapEffect)가 이어받는다.
    /// </summary>
    public sealed class BearTrapEffect : FieldEffect
    {
        [SerializeField] private BearTrapRig rig;
        [Tooltip("열린 채 커지며 나타나는 시간(초).")]
        [SerializeField, Min(0f)] private float appearTime = 0.2f;
        [Tooltip("가장자리 발광 기본 세기.")]
        [SerializeField] private float glowBase = 1f;
        [Tooltip("다 나타난 순간 더하는 세기(glowFlashTime 동안 줄어든다).")]
        [SerializeField] private float glowFlash = 1f;
        [SerializeField, Min(0.01f)] private float glowFlashTime = 0.3f;

        private float _elapsed;

        protected override void OnSpawned()
        {
            _elapsed = 0f;
            rig.SetJawAngle(0f);
            rig.SetHop(0f);
            Apply();
        }

        protected override void Update()
        {
            if (IsInUse && !IsReleasing && _elapsed < appearTime + glowFlashTime)
            {
                _elapsed += Time.deltaTime;
                Apply();
            }

            base.Update();
        }

        private void Apply()
        {
            float s = appearTime > 0f ? Mathf.Clamp01(_elapsed / appearTime) : 1f;
            rig.SetScale(Ease.OutQuad(s));

            // 나타나는 동안 밝아지고, 다 나타난 뒤 glowFlashTime 동안 기본 세기로 준다.
            float flash = _elapsed < appearTime ? s : Mathf.Clamp01(1f - (_elapsed - appearTime) / glowFlashTime);
            rig.SetGlow(glowBase * s + glowFlash * flash * flash);
        }
    }
}
