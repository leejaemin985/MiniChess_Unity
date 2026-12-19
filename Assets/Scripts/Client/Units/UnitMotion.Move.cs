using System.Collections.Generic;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 이동 연출(BeginMove/BeginDashMove): 칸을 차례로 지나 옮기고, 대시 이동은 구간마다 그 방향으로 몸을 틀고 대시 자세를 켠다.
    // 이동 중에 Sync 가 정한 자리(_targetPosition)는 연출이 끝날 때 맞춘다.
    public partial class UnitMotion
    {
        /// <summary>이동 연출 경로(지금 자리 → 거치는 칸들). 비어 있으면 이동 중이 아니다(Sync 가 바로 옮긴다).</summary>
        private readonly List<Vector3> _movePath = new List<Vector3>();
        private float _moveStart;
        private float _moveDuration;
        /// <summary>경로 전체에 감속을 거는지(돌진). 아니면 일정한 속도로 칸을 지난다.</summary>
        private bool _moveEaseOut;
        /// <summary>대시 이동인지(BeginDashMove: 구간마다 그 방향으로 틀고 대시 자세)와 마지막으로 튼 구간(-1 = 아직).</summary>
        private bool _moveDash;
        private int _moveSegment;

        /// <summary>
        /// 지금 자리에서 cells(거치는 칸들의 월드 위치, 마지막이 도착 칸)를 차례로 지나 duration 초 동안 옮긴다. 상태 반영(UnitView.Sync) 전에 호출한다.
        /// easeOut 이면 경로 전체에 감속을 건다(돌진, 밀려남), 아니면 일정한 속도로 지난다(일반 이동).
        /// delay 초 동안은 제자리에 있다가 출발한다(밀려남을 타격 시점에 맞출 때).
        /// 끝나면 그동안 Sync 가 정한 자리에, Sync 가 없었으면 경로 끝(마지막 칸)에 둔다. 이 연출 없이 Sync 하면 바로 옮겨진다(워프 등).
        /// </summary>
        public void BeginMove(IReadOnlyList<Vector3> cells, float duration, bool easeOut, float delay = 0f)
        {
            if (!gameObject.activeInHierarchy || duration <= 0f || cells == null || cells.Count == 0)
                return;

            StopMove();
            _targetSyncedDuringMove = false;
            _movePath.Add(transform.localPosition);
            _movePath.AddRange(cells);
            _moveStart = Time.time + delay;
            _moveDuration = duration;
            _moveEaseOut = easeOut;
        }

        /// <summary>
        /// BeginMove 처럼 옮기되(지연 없음), 경로 구간마다 그 방향으로 몸을 틀고(TurnTime 감속) 가는 동안 대시 자세(UnitBody.BeginDash)를 poseIn 속도로 켠다.
        /// 도착하거나 이동이 끊기면 대시 자세를 poseOut 속도로 풀고, 몸 방향은 마지막 구간 방향을 유지한다(일반 이동, 돌진).
        /// </summary>
        public void BeginDashMove(IReadOnlyList<Vector3> cells, float duration, bool easeOut, float poseIn, float poseOut)
        {
            BeginMove(cells, duration, easeOut);
            if (_movePath.Count < 2)
                return;

            _moveDash = true;
            _moveSegment = -1;
            _body.BeginDash(poseIn, poseOut);
        }

        /// <summary>진행 중인 이동 연출을 멈추고(경로 비움) 대시 자세를 푼다. 자리는 그대로 둔다.</summary>
        private void StopMove()
        {
            _movePath.Clear();
            if (_moveDash)
                _body.EndDash();
            _moveDash = false;
        }

        /// <summary>
        /// 진행 중인 이동 연출(BeginMove)이 point(BeginMove 에 넘긴 칸 위치)에 닿기까지 남은 시간(초). 이미 지났으면 0.
        /// 이동 중이 아니거나 경로에 없는 칸이면 null. 칸마다 같은 시간을 나눠 쓰고 감속(easeOut)도 BeginMove 와 같게 계산한다.
        /// </summary>
        public float? GetArrivalDelay(Vector3 point)
        {
            if (_portal || _portalWalk || _movePath.Count < 2)
                return null;

            for (int i = 1; i < _movePath.Count; i++)
            {
                if ((_movePath[i] - point).sqrMagnitude > 1e-4f)
                    continue;

                float progress = i / (float)(_movePath.Count - 1);
                float t = _moveEaseOut ? Ease.InverseOutQuad(progress) : progress;
                return Mathf.Max(0f, _moveStart + t * _moveDuration - Time.time);
            }

            return null;
        }

        /// <summary>이동 연출 진행(Update 가 관문 이동 중이 아닐 때 부른다): 경로 구간마다 같은 시간을 나눠 지나고, 끝나면 Sync 가 정한 자리나 경로 끝에 둔다.</summary>
        private void UpdateMove()
        {
            if (_movePath.Count == 0)
                return;

            float t = Mathf.Clamp01((Time.time - _moveStart) / _moveDuration);
            if (_moveEaseOut)
                t = Ease.OutQuad(t);

            if (t >= 1f || Mathf.Approximately(_moveDuration, 0f))
            {
                // 이동 중에 상태 반영(Sync)이 왔으면 그 자리(이동 중 재동기화로 바뀌었을 수 있다), 아니면 경로 끝(= 도착 칸)에 둔다.
                // Sync 가 도착과 같은 프레임이거나 조금 늦어도 출발 칸으로 튀지 않게 한다.
                transform.localPosition = _targetSyncedDuringMove ? _targetPosition : _movePath[_movePath.Count - 1];
                StopMove();
                return;
            }

            // 경로 구간마다 같은 시간을 나눠 쓴다(칸 하나 = 구간 하나).
            float scaled = t * (_movePath.Count - 1);
            int segment = Mathf.Min((int)scaled, _movePath.Count - 2);
            if (_moveDash && segment != _moveSegment)
            {
                // 새 구간에 들어서면 그 구간 방향으로 튼다(경로는 부모 기준 위치).
                _moveSegment = segment;
                Vector3 step = _movePath[segment + 1] - _movePath[segment];
                if (transform.parent != null)
                    step = transform.parent.TransformDirection(step);
                TurnToDirection(transform.InverseTransformDirection(step));
            }
            transform.localPosition = Vector3.Lerp(_movePath[segment], _movePath[segment + 1], scaled - segment);
        }
    }
}
