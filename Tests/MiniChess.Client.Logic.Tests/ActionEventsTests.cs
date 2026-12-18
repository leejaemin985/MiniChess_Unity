using MiniChess.Client.Presentation;
using MiniChess.Client.Units;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Effects;
using MiniChess.Core.Events;
using MiniChess.Core.Movement;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>연출이 행동의 이벤트 목록에서 읽는 것: 유닛별 이동 경로와 방식, 덫에 걸린 이동, 덫 소모, 호위가 대신 받은 피해의 원래 피해.</summary>
    public class ActionEventsTests
    {
        private static readonly Position Trap = new Position(2, 2);

        [Fact]
        public void MovePaths_CollectCellsPerUnitInFirstMoveOrder_AndPickTheStyle()
        {
            var events = new List<GameEvent>
            {
                Moved(7, 0, 0, 0, 1, MoveKind.Knockback),
                Moved(1, 3, 3, 3, 4, MoveKind.Dash),
                Moved(1, 3, 4, 3, 5, MoveKind.Dash),
                Moved(2, 5, 5, 5, 6, MoveKind.Path),
                Moved(7, 0, 1, 0, 2, MoveKind.Knockback),
                Moved(3, 1, 1, 1, 2, MoveKind.Dash),
                Moved(3, 1, 2, 1, 3, MoveKind.Path),
                Moved(4, 6, 6, 0, 0, MoveKind.Warp),
                Moved(5, 4, 4, 4, 5, MoveKind.Path),
                Moved(5, 4, 5, 6, 6, MoveKind.Swap),
            };

            List<MovePath> paths = MovePath.Collect(events);

            // 워프/위치 교환이 섞인 유닛(4, 5)은 바로 옮기므로 빠진다.
            Assert.Equal(new[] { 7, 1, 2, 3 }, paths.Select(p => p.UnitId));
            Assert.Equal(new[] { new Position(0, 1), new Position(0, 2) }, paths[0].Cells);
            Assert.Equal(UnitMoveStyle.Knockback, paths[0].Style);
            Assert.Equal(UnitMoveStyle.Dash, paths[1].Style);
            Assert.Equal(UnitMoveStyle.Walk, paths[2].Style);
            Assert.Equal(UnitMoveStyle.Walk, paths[3].Style); // 돌진만으로 이동하지 않았으면 걷기
        }

        [Fact]
        public void TrappedMove_IsAPlainMoveIntoAnOwnedTrap_Only()
        {
            var trappedWalk = new List<GameEvent> { Moved(1, 2, 1, 2, 2, MoveKind.Path), Triggered(Team.Player2) };
            Assert.True(ActionEvents.IsTrappedMove(trappedWalk));

            // 주인 없는 칸 효과(장판)는 덫이 아니다.
            Assert.False(ActionEvents.IsTrappedMove(new List<GameEvent> { Moved(1, 2, 1, 2, 2, MoveKind.Path), Triggered(null) }));

            // 다른 행동이 섞이면 그 행동의 타격 시점을 쓴다.
            var pushedIntoTrap = new List<GameEvent> { new UnitAttackedEvent(3, 1), Moved(1, 2, 1, 2, 2, MoveKind.Knockback), Triggered(Team.Player2) };
            Assert.False(ActionEvents.IsTrappedMove(pushedIntoTrap));
        }

        [Fact]
        public void TrapIsConsumed_OnlyWhenTheSameCellAndLayerIsRemovedAsConsumed()
        {
            CellEffectTriggeredEvent triggered = Triggered(Team.Player2);
            var removedElsewhere = new CellEffectRemovedEvent(new Position(0, 0), CellEffectLayer.Trap, "TRAP", Team.Player2, CellEffectRemoveReason.Consumed);
            var expired = new CellEffectRemovedEvent(Trap, CellEffectLayer.Trap, "TRAP", Team.Player2, CellEffectRemoveReason.Expired);
            var consumed = new CellEffectRemovedEvent(Trap, CellEffectLayer.Trap, "TRAP", Team.Player2, CellEffectRemoveReason.Consumed);

            Assert.False(ActionEvents.IsConsumed(new List<GameEvent> { triggered, removedElsewhere, expired }, triggered));
            Assert.True(ActionEvents.IsConsumed(new List<GameEvent> { triggered, consumed }, triggered));
        }

        [Fact]
        public void GuardedDamage_IsTheNextDirectDamageFromTheSameSource()
        {
            var redirected = Damaged(3, 9, DamageType.Redirected);
            var otherSource = Damaged(4, 1, DamageType.Direct);
            var dot = Damaged(3, 1, DamageType.DoT);
            var original = Damaged(3, 1, DamageType.Direct);
            var events = new List<GameEvent> { original, redirected, otherSource, dot, original };

            Assert.Same(original, ActionEvents.FindGuardedDamage(events, 1));
            Assert.Null(ActionEvents.FindGuardedDamage(events, 4));
            Assert.Null(ActionEvents.FindGuardedDamage(new List<GameEvent> { redirected }, 0));
        }

        private static UnitMovedEvent Moved(int unitId, int fromX, int fromY, int toX, int toY, MoveKind kind) =>
            new UnitMovedEvent(unitId, new Position(fromX, fromY), new Position(toX, toY), kind, unitId, kind == MoveKind.Path || kind == MoveKind.Dash);

        private static CellEffectTriggeredEvent Triggered(Team? owner) => new CellEffectTriggeredEvent(Trap, CellEffectLayer.Trap, "TRAP", owner, 1);

        private static UnitDamagedEvent Damaged(int sourceId, int targetId, DamageType type) =>
            new UnitDamagedEvent(sourceId, targetId, type, 4, 4, 10, 0);
    }
}
