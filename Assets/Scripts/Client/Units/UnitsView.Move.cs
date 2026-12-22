using System.Collections.Generic;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 이동 연출: 거친 칸을 차례로 지나가기(걷기, 돌진, 밀려남), 도착 시간, 워프(가라앉았다 솟기), 실 관문 걷기.
    public partial class UnitsView
    {
        private readonly List<Vector3> _movePoints = new List<Vector3>();

        /// <summary>도착한 뒤 대시 자세가 거의(99%) 풀리기까지의 시간(초, dashPoseOut 으로 정해짐). 이 동안도 몸이 움직여 무기 끝이 빨라진다.</summary>
        private float DashSettleTime => Mathf.Log(100f) / dashPoseOut;

        /// <summary>일반 이동 속도(m/초, 칸 크기 / moveCellDuration). 실 관문을 걷는 속도도 이것을 기준으로 정한다(ThreadPortalEffect.BeginWalk).</summary>
        private float MoveSpeed => _coordinates.CellSize / Mathf.Max(0.01f, moveCellDuration);

        /// <summary>
        /// 유닛을 지금 자리에서 cells(거치는 칸, 마지막이 도착 칸)를 차례로 지나 옮긴다. Sync 전에 호출한다.
        /// 돌진은 칸 수와 상관없이 dashDuration 동안 감속하고, 밀려남/당겨짐은 스킬 이펙트가 닿는 시간(reachTime, 없으면 knockbackDelay) 뒤
        /// 칸마다 knockbackCellDuration 으로 감속하며 미끄러진다.
        /// 그 밖(일반 이동)은 칸마다 moveCellDuration 의 일정한 속도로 지난다.
        /// 일반 이동과 돌진은 가는 방향으로 몸을 틀고 대시 자세로 간다(dashPoseIn/dashPoseOut, 도착한 뒤 방향 유지). 밀려남/당겨짐은 몸 방향과 자세를 그대로 둔다.
        /// 몸 전체가 미끄러지면 무기 끝도 빨라져 무기 궤적(자동)이 생기므로, 어떤 이동이든 옮겨지는 동안과 대시 자세가 풀리는 동안(DashSettleTime)은 무기 궤적을 끈다.
        /// </summary>
        public void PlayMove(int unitId, IReadOnlyList<Position> cells, UnitMoveStyle style, float? reachTime = null)
        {
            if (_coordinates == null || cells == null || cells.Count == 0 || !TryGetView(unitId, out UnitView view))
                return;

            _movePoints.Clear();
            foreach (Position cell in cells)
                _movePoints.Add(_coordinates.ToWorld(cell));

            switch (style)
            {
                case UnitMoveStyle.Dash:
                    view.BeginDashMove(_movePoints, dashDuration, easeOut: true, dashPoseIn, dashPoseOut);
                    view.SuppressWeaponTrails(dashDuration + DashSettleTime);
                    break;
                case UnitMoveStyle.Knockback:
                    float knockback = knockbackCellDuration * cells.Count;
                    float delay = reachTime ?? knockbackDelay;
                    view.BeginMove(_movePoints, knockback, easeOut: true, delay);
                    view.SuppressWeaponTrails(delay + knockback);
                    break;
                default:
                    float walk = moveCellDuration * cells.Count;
                    view.BeginDashMove(_movePoints, walk, easeOut: false, dashPoseIn, dashPoseOut);
                    view.SuppressWeaponTrails(walk + DashSettleTime);
                    break;
            }
        }

        /// <summary>
        /// 유닛의 진행 중인 이동 연출(PlayMove)이 cell 에 닿기까지 남은 시간(초). 이미 지났으면 0.
        /// 이동 중이 아니거나, 뷰가 없거나, 경로에 없는 칸이면 null(덫 발동을 도착에 맞출 때 쓴다).
        /// </summary>
        public float? GetArrivalDelay(int unitId, Position cell)
        {
            if (_coordinates == null || !TryGetView(unitId, out UnitView view))
                return null;

            return view.GetArrivalDelay(_coordinates.ToWorld(cell));
        }

        /// <summary>
        /// 유닛을 워프 이펙트(effect)대로 from 칸에서 to 칸으로 옮긴다. Sync 전에 호출한다.
        /// 걸어서 지나는 워프(effect.BeginWalk 가 길을 돌려줌, 실 관문)면 입구로 걸어 들어가 출구에서 걸어 나오고,
        /// 아니면 출발 칸으로 가라앉았다가 도착 칸에서 솟아오른다(effect 의 SinkDelay, SinkTime, RiseTime).
        /// </summary>
        public float PlayWarp(int unitId, Position from, Position to, WarpEffect effect)
        {
            if (_coordinates == null || effect == null || !TryGetView(unitId, out UnitView view))
                return 0f;

            // 일반 이동 속도를 기준으로 문이 정한 속도와 일반 이동과 같은 대시 자세로 걷는다. 문은 그 속도로 걷기 끝과 닫는 시각을 다시 잡는다.
            if (effect.BeginWalk(MoveSpeed) is PortalWalk walk)
            {
                view.BeginPortalWalk(_coordinates.ToWorld(from), _coordinates.ToWorld(to), walk.Entry, walk.Exit,
                    walk.Delay, walk.Speed, walk.ClipGlowColor, walk.ClipGlowWidth, dashPoseIn, dashPoseOut);
                // 문 뒤로 옮겨지고(순간이동), 돌고 미끄러지는 동안 무기 끝이 빨라져 궤적이 생기므로 다 걸어 나와 대시 자세가 풀릴 때까지 끈다(이때 만든 몸체 사본까지).
                view.SuppressWeaponTrails(walk.Duration + DashSettleTime);
                return walk.Duration + effect.ClosingTime;
            }

            view.BeginPortal(_coordinates.ToWorld(from), _coordinates.ToWorld(to), effect.SinkDelay, effect.SinkTime, effect.RiseTime);
            return effect.SinkDelay + effect.SinkTime + effect.RiseTime;
        }
    }
}
