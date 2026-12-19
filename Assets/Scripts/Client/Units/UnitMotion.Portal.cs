using UnityEngine;

namespace MiniChess.Client.Units
{
    // 관문 이동: 출발 칸으로 가라앉았다 도착 칸에서 솟아오르기(BeginPortal, 워프 이펙트)와
    // 실 관문을 걸어서 지나기(BeginPortalWalk, 몸체 사본과 평면 자르기). 지나는 중에는 Sync 가 자리를 바로 옮기지 않는다.
    public partial class UnitMotion
    {
        /// <summary>관문 이동에서 가라앉는 깊이(몸 높이보다 조금 깊게)와 가장 작아지는 크기.</summary>
        private const float PortalDepth = 1.2f;
        private const float PortalMinScale = 0.35f;

        /// <summary>관문 이동 중인지(출발 칸으로 가라앉았다가 도착 칸에서 솟아오름). 이동 중이면 Sync 가 자리를 바로 옮기지 않는다.</summary>
        private bool _portal;
        private Vector3 _portalFrom;
        private Vector3 _portalTo;
        private float _portalStart;
        private float _portalSink;
        private float _portalRise;
        /// <summary>
        /// 실 관문을 걸어서 지나는 중인지(BeginPortalWalk). 이 뷰는 출구 뒤에서 도착 칸까지 걷고, 출발 쪽에는 몸체 사본(_portalCopy)이 입구로 걸어 들어간다.
        /// 지나는 중이면 Sync 가 자리를 바로 옮기지 않는다.
        /// </summary>
        private bool _portalWalk;
        private Vector3 _walkFrom;
        private Vector3 _walkDirection;
        private float _walkDistance;
        private float _walkSpeed;
        private float _walkStart;
        /// <summary>관문을 걷는 동안 쓰는 대시 자세 속도(들어감/빠짐)와 대시 자세를 켰는지(걷기 시작에 켠다).</summary>
        private float _walkPoseIn;
        private float _walkPoseOut;
        private bool _walkDashing;
        private UnitBody _portalCopy;

        /// <summary>
        /// 관문 이동: delay 초 뒤 sinkTime 동안 from 칸 아래로 작아지며 가라앉고, riseTime 동안 to 칸에서 커지며 솟아오른다(실 관문 등). 상태 반영(UnitView.Sync) 전에 호출한다.
        /// 위치는 BeginMove 와 같은 좌표(칸 윗면 중심). 끝나면 Sync 가 정한 자리에 맞춘다.
        /// </summary>
        public void BeginPortal(Vector3 from, Vector3 to, float delay, float sinkTime, float riseTime)
        {
            if (!gameObject.activeInHierarchy)
                return;

            StopMove();
            _portal = true;
            _portalFrom = from;
            _portalTo = to;
            _portalStart = Time.time + delay;
            _portalSink = Mathf.Max(0.01f, sinkTime);
            _portalRise = Mathf.Max(0.01f, riseTime);
            transform.localPosition = from;
        }

        private void UpdatePortal()
        {
            float elapsed = Time.time - _portalStart;
            if (elapsed >= _portalSink + _portalRise)
            {
                EndPortal();
                transform.localPosition = _targetPosition;
                return;
            }

            // under: 0 = 제자리, 1 = 바닥 아래로 다 들어감.
            bool rising = elapsed >= _portalSink;
            float t = rising ? 1f - (elapsed - _portalSink) / _portalRise : Mathf.Clamp01(elapsed / _portalSink);
            float under = t * t;
            transform.localPosition = (rising ? _portalTo : _portalFrom) + Vector3.down * (PortalDepth * under);
            transform.localScale = Vector3.one * Mathf.Lerp(1f, PortalMinScale, under);
        }

        private void EndPortal()
        {
            _portal = false;
            transform.localScale = Vector3.one;
        }

        /// <summary>
        /// 실 관문을 걸어서 지난다(ThreadPortalEffect). from/to 는 출발/도착 칸 윗면 중심, entry/exit 는 입구/출구 문 중심(월드). 상태 반영(UnitView.Sync) 전에 호출한다.
        ///   - 이 뷰(실제 유닛)는 바로 출구 뒤(from + 입구 → 출구)로 옮겨 출구 뒤쪽이 지워진 채 서고, 출발 자리에는 같은 모습의 몸체 사본을 두어 입구 너머가 지워지게 한다.
        ///     사본은 이 뷰의 자식이라 이 뷰와 같이 움직인다(입구 → 출구만큼 떨어진 자리). 화면에서는 출발 자리의 유닛이 그대로 입구로 걸어 들어가고 출구에서 걸어 나온다.
        ///   - 몸체는 이동 방향으로 돌고 도착한 뒤에도 그 방향을 유지한다. 몸체 말고 붙는 표시(Decor)는 지나는 동안 숨긴다.
        ///   - delay 초 뒤 speed(m/초)로 걸어(일반 이동처럼 대시 자세, poseIn/poseOut, 사본도 같이) 도착 칸에 닿으면 사본을 지우고 자르기를 끄고 표시를 다시 보인다.
        /// 문에 닿는 몸 자리는 glowColor 로 glowWidth 폭만큼 빛난다.
        /// </summary>
        public void BeginPortalWalk(Vector3 from, Vector3 to, Vector3 entry, Vector3 exit, float delay, float speed, Color glowColor, float glowWidth, float poseIn, float poseOut)
        {
            if (!gameObject.activeInHierarchy)
                return;

            EndPortal();
            EndPortalWalk();
            StopMove();

            Vector3 direction = to - from;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
                return;
            direction.Normalize();

            Vector3 offset = exit - entry;
            _walkFrom = from + offset;
            _walkDirection = direction;
            _walkDistance = Mathf.Max(0f, Vector3.Dot(to - _walkFrom, direction));
            _walkSpeed = Mathf.Max(0.01f, speed);
            _walkStart = Time.time + delay;
            _walkPoseIn = poseIn;
            _walkPoseOut = poseOut;

            // 사본은 옮기기 전(출발 자리)에 만들어 실 모양까지 그대로 가져오고, 이 뷰가 출구 뒤로 옮겨진 뒤에도 출발 자리에 남게 되돌린다.
            // 이 뷰의 실은 월드 좌표라 함께 옮겨야 출발 자리에서 끌려오지 않는다.
            _portalCopy = _body.CreateCopy(transform);
            transform.localPosition = _walkFrom;
            _portalCopy.transform.localPosition = _body.transform.localPosition - transform.InverseTransformVector(offset);
            _body.ShiftWorldState(offset);
            _portalCopy.BeginPlaneClip(direction, entry, glowColor, glowWidth);
            _body.BeginPlaneClip(-direction, exit, glowColor, glowWidth);
            _overhead.SetVisible(false);
            TurnToDirection(transform.InverseTransformDirection(direction));
            _portalWalk = true;
        }

        private void UpdatePortalWalk()
        {
            if (!_walkDashing && Time.time >= _walkStart)
            {
                _walkDashing = true;
                _body.BeginDash(_walkPoseIn, _walkPoseOut);
                if (_portalCopy != null)
                    _portalCopy.BeginDash(_walkPoseIn, _walkPoseOut);
            }

            float walked = Mathf.Max(0f, Time.time - _walkStart) * _walkSpeed;
            if (walked >= _walkDistance)
            {
                EndPortalWalk();
                transform.localPosition = _targetPosition;
                return;
            }

            transform.localPosition = _walkFrom + _walkDirection * walked;
        }

        /// <summary>관문 지나기를 끝낸다: 사본을 지우고 자르기를 끄고 붙는 표시를 다시 보인다. 지나는 중이 아니면 아무것도 하지 않는다.</summary>
        private void EndPortalWalk()
        {
            if (!_portalWalk)
                return;

            _portalWalk = false;
            if (_walkDashing)
                _body.EndDash();
            _walkDashing = false;
            if (_portalCopy != null)
                Destroy(_portalCopy.gameObject);
            _portalCopy = null;
            _body.EndPlaneClip();
            _overhead.SetVisible(true);
        }
    }
}
