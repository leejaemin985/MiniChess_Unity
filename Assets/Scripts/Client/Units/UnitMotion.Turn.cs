using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 몸 돌리기: 시전 방향이나 이동 방향으로 짧은 쪽으로 감속하며 돈다.
    public partial class UnitMotion
    {
        /// <summary>몸체가 새 방향으로 도는 시간(초). 짧은 쪽으로 감속하며 돈다.</summary>
        private const float TurnTime = 0.15f;

        /// <summary>몸체 모델의 원래 회전(프리팹). 방향(yaw)은 그 위에 곱한다.</summary>
        private Quaternion _bodyBaseRotation;
        /// <summary>몸체가 보는 방향(도, 0 = +z)과 도는 중인 구간(시작 → 목표, 시작 시각).</summary>
        private float _yaw;
        private float _turnFrom;
        private float _turnTo;
        private float _turnStart;
        private bool _turning;

        /// <summary>
        /// 몸체를 worldPoint(대상 칸 중심 등) 쪽으로 돌린다(TurnTime 동안 짧은 쪽으로 감속). 돈 방향은 다음에 돌 때까지 유지한다.
        /// 거의 같은 자리(자기 칸)면 돌지 않는다.
        /// </summary>
        public void FaceTowards(Vector3 worldPoint)
        {
            TurnToDirection(transform.InverseTransformDirection(worldPoint - transform.position));
        }

        /// <summary>localDirection(이 오브젝트 기준, 수평 성분만 씀) 쪽으로 돌기 시작한다. 길이가 거의 0 이면 무시.</summary>
        private void TurnToDirection(Vector3 localDirection)
        {
            localDirection.y = 0f;
            if (localDirection.sqrMagnitude < 0.0001f)
                return;

            float target = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;
            _turnFrom = _yaw;
            _turnTo = _yaw + Mathf.DeltaAngle(_yaw, target);
            _turnStart = Time.time;
            _turning = true;
        }

        private void UpdateTurn()
        {
            if (!_turning)
                return;

            float t = Mathf.Clamp01((Time.time - _turnStart) / TurnTime);
            ApplyYaw(Mathf.Lerp(_turnFrom, _turnTo, Ease.OutQuad(t)));
            if (t >= 1f)
                _turning = false;
        }

        private void ApplyYaw(float yaw)
        {
            _yaw = yaw;
            _body.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * _bodyBaseRotation;
            if (_portalCopy != null)
                _portalCopy.transform.localRotation = _body.transform.localRotation;
        }
    }
}
