using UnityEngine;

namespace MiniChess.Client.Units
{
    // 대시 자세(BeginDash/EndDash): 공용 컨트롤러(AC_Unit)의 Dash 레이어(몸통/머리/다리만 덮는 마스크) 세기를 목표(대시 중 1, 아니면 0)로 lerp 한다.
    // 팔은 Base 레이어를 그대로 따라 무기를 든 모습이 유지된다. Dash 레이어가 없는 컨트롤러(휴머노이드가 아닌 모델 등)면 아무것도 하지 않는다.
    public partial class UnitBody
    {
        private const string DashLayerName = "Dash";

        /// <summary>Dash 레이어 번호(없으면 -1), 지금 세기, 대시 중인지, 들어가고 빠지는 속도(1 - exp(-속도 × dt) 만큼 목표로 다가감).</summary>
        private int _dashLayer = -1;
        private float _dashWeight;
        private bool _dashing;
        private float _dashIn;
        private float _dashOut;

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
    }
}
