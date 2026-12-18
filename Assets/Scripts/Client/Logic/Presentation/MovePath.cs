using System.Collections.Generic;
using MiniChess.Client.Units;
using MiniChess.Core.Common;
using MiniChess.Core.Events;
using MiniChess.Core.Movement;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 한 행동에서 유닛 하나가 거친 칸과 그 이동의 연출 방식. 이동 이벤트는 칸마다 기록되므로 유닛마다 도착 칸을 차례로 모은다.
    /// Unity 를 모른다(코어 이벤트만 읽는다).
    /// </summary>
    public sealed class MovePath
    {
        private MovePath(int unitId)
        {
            UnitId = unitId;
        }

        public int UnitId { get; }

        /// <summary>거친 칸(도착 칸, 기록 순).</summary>
        public IReadOnlyList<Position> Cells => _cells;

        public UnitMoveStyle Style => _knockback ? UnitMoveStyle.Knockback : _dashOnly ? UnitMoveStyle.Dash : UnitMoveStyle.Walk;

        private readonly List<Position> _cells = new List<Position>();
        private bool _dashOnly = true;
        private bool _knockback;
        private bool _instant;

        /// <summary>
        /// 이번에 일어난 이동을 유닛마다 모은다(처음 움직인 순서). 순간이동 대신 거친 칸을 차례로 지나갈 이동만 남긴다(일반 이동, 돌진, 밀려남/당겨짐).
        /// 워프/위치 교환이 섞인 유닛은 원래 뜻대로 바로 옮기므로 빠진다. 돌진만으로 이동한 유닛은 Dash, 밀려남/당겨짐이 섞인 유닛은 Knockback.
        /// </summary>
        public static List<MovePath> Collect(IReadOnlyList<GameEvent> events)
        {
            var paths = new List<MovePath>();
            var byUnit = new Dictionary<int, MovePath>();
            foreach (GameEvent gameEvent in events)
            {
                if (!(gameEvent is UnitMovedEvent moved))
                    continue;

                if (!byUnit.TryGetValue(moved.UnitId, out MovePath path))
                {
                    path = new MovePath(moved.UnitId);
                    byUnit[moved.UnitId] = path;
                    paths.Add(path);
                }

                path._cells.Add(moved.To);
                path._dashOnly &= moved.Kind == MoveKind.Dash;
                path._knockback |= moved.Kind == MoveKind.Knockback;
                path._instant |= moved.Kind == MoveKind.Warp || moved.Kind == MoveKind.Swap;
            }

            paths.RemoveAll(path => path._instant);
            return paths;
        }
    }
}
