using UnityEngine;

namespace MiniChess.Client.Units
{
    public partial class UnitView
    {
        private const float ImpactDuration = 0.21f;
        private const float FlashDuration = 0.115f;
        private const float InitialTilt = 0.55f;
        private static readonly Vector4 HitFlash = new Vector4(2.9f, 1.45f, 0.75f, 0f);
        private static readonly Vector4 ShieldFlash = new Vector4(0.55f, 1.9f, 2.6f, 0f);

        private Transform _recoil;
        private Quaternion _impactTilt;
        private Vector4 _impactGlow;
        private float _impactStart;
        private bool _reacting;

        /// <summary>발 위치와 머리 위 표시는 고정한다. 같은 유닛이 다시 맞으면 반동을 합산하지 않고 새 방향으로 교체한다.</summary>
        public void PlayImpact(Vector3 direction, bool absorbed)
        {
            if (!isActiveAndEnabled)
                return;

            Vector3 away = transform.InverseTransformDirection(direction);
            Vector3 axis = Vector3.Cross(Vector3.up, away);
            _impactTilt = axis.sqrMagnitude < 0.0001f || _bodyStatus != null
                ? Quaternion.identity
                : Quaternion.AngleAxis(absorbed ? 3f : 8f, axis.normalized);
            _impactGlow = absorbed ? ShieldFlash : HitFlash;
            _impactStart = Time.time;
            _reacting = true;
            // 같은 프레임에 유닛이 쓰러지더라도 사본에 피격 자세가 남는다.
            _recoil.localRotation = Quaternion.Slerp(Quaternion.identity, _impactTilt, InitialTilt);
        }

        private void LateUpdate()
        {
            if (!_reacting)
                return;

            float age = Time.time - _impactStart;
            if (age >= ImpactDuration)
            {
                EndImpact();
                return;
            }

            // 접촉한 첫 프레임부터 밀리고, 짧게 더 기운 뒤 원래 자세로 돌아온다.
            const float peak = 0.038f;
            float weight = age < peak
                ? Mathf.Lerp(InitialTilt, 1f, age / peak)
                : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(peak, ImpactDuration, age));
            _recoil.localRotation = Quaternion.Slerp(Quaternion.identity, _impactTilt, weight);
            float glow = Mathf.Clamp01(1f - age / FlashDuration);
            _body.SetImpactGlow(_impactGlow * (glow * glow));
        }

        private void EndImpact()
        {
            _reacting = false;
            _recoil.localRotation = Quaternion.identity;
            _body.SetImpactGlow(Vector4.zero);
        }

        private void OnDisable()
        {
            if (_reacting)
                EndImpact();
        }

        /// <summary>사망 처리 때 원본과 판정은 바로 사라진다. 몸체만 같은 자세로 잠시 남겨 밝은 줄무늬로 흩어진다.</summary>
        public void LeaveAfterimage(Transform parent)
        {
            if (!isActiveAndEnabled)
                return;

            const float lifetime = 0.28f;
            UnitBody echo = _body.CreateCopy(_recoil);
            echo.transform.SetParent(parent, true);
            Destroy(echo.gameObject, lifetime);
            echo.SetAnimationFrozen(true);
            echo.FadeAfterimage(lifetime);
        }
    }
}
