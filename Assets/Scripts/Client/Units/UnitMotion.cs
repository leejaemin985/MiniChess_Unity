using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 유닛 하나의 움직임. 유닛 뷰(UnitView)와 같은 오브젝트에 붙어 그 자리(transform)와 몸체(UnitBody)의 방향을 움직인다.
    /// UnitView 가 만들고, 바깥(UnitsView, 연출, 이펙트)은 UnitView 를 거쳐 부른다.
    /// 상태 반영(UnitView.Sync)이 정한 자리는 SyncPosition 으로 받아, 이동이나 관문 연출 중이면 연출이 끝날 때 맞추고 아니면 바로 옮긴다.
    /// 부분 파일: 칸을 차례로 지나기와 대시 이동은 UnitMotion.Move, 관문 이동(가라앉았다 솟기, 실 관문 걷기)은 UnitMotion.Portal, 몸 돌리기는 UnitMotion.Turn.
    /// </summary>
    public partial class UnitMotion : MonoBehaviour
    {
        private UnitBody _body;
        /// <summary>몸체 말고 유닛에 붙는 표시. 실 관문을 걸어서 지나는 동안 숨긴다.</summary>
        private UnitOverhead _overhead;
        /// <summary>Sync 가 정한 자리. 이동 연출 중에 Sync 가 왔으면 연출이 끝날 때 여기에 맞춘다(_targetSyncedDuringMove).</summary>
        private Vector3 _targetPosition;
        /// <summary>
        /// 지금 이동 연출을 시작한 뒤에 Sync 가 자리를 정했는지. 아니면 _targetPosition 은 연출 전 자리일 수 있어
        /// (덫에 걸리는 이동은 덫 칸에 닿을 때까지 Sync 를 미룬다) 연출이 끝나면 경로 끝에 둔다.
        /// </summary>
        private bool _targetSyncedDuringMove;

        /// <summary>실 관문을 지나는 동안 출발 쪽에 남는 몸체 사본(지나는 중이 아니면 null). 색과 동작을 몸체와 같이 맞춘다.</summary>
        public UnitBody PortalCopy => _portalCopy;

        /// <param name="facingYaw">몸체가 처음 바라볼 방향(도, 0 = +z). 모델 프리팹은 +z 를 앞으로 만든다.</param>
        public static UnitMotion Create(GameObject root, UnitBody body, UnitOverhead overhead, float facingYaw)
        {
            var motion = root.AddComponent<UnitMotion>();
            motion._body = body;
            motion._overhead = overhead;
            motion._bodyBaseRotation = body.transform.localRotation;
            motion.ApplyYaw(facingYaw);
            return motion;
        }

        /// <summary>Sync 가 정한 자리(부모 기준). 이동 연출 중이면 끝날 때 맞추고, 관문 연출 중이면 끝날 때 여기로 옮기고, 아니면 바로 옮긴다.</summary>
        public void SyncPosition(Vector3 target)
        {
            _targetPosition = target;
            if (_movePath.Count > 0)
                _targetSyncedDuringMove = true;
            else if (!_portal && !_portalWalk)
                transform.localPosition = target;
        }

        /// <summary>진행 중인 이동과 관문 연출을 모두 끝낸다(보드에서 빠진 유닛을 숨기기 전에). 자리는 그대로 둔다.</summary>
        public void Stop()
        {
            StopMove();
            EndPortal();
            EndPortalWalk();
        }

        private void Update()
        {
            UpdateTurn();

            if (_portalWalk)
            {
                UpdatePortalWalk();
                return;
            }

            if (_portal)
            {
                UpdatePortal();
                return;
            }

            UpdateMove();
        }
    }
}
