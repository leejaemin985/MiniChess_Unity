using MiniChess.Client.Presentation;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Events;
using MiniChess.Core.Movement;
using MiniChess.Core.Skills.Areas;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>스킬 사용 이벤트를 다음 스킬 사용 전까지 묶고, 연출이 쓰는 묶음(시전자 이동, 워프, 밀림, 직접 피해)을 고른다.</summary>
    public class SkillCastGroupTests
    {
        private const int Caster = 1;
        private const int Target = 5;

        [Fact]
        public void Split_GroupsEventsUntilTheNextSkillUse()
        {
            SkillUsedEvent dash = Used(Caster, "Dash");
            SkillUsedEvent swap = Used(2, "Swap");
            var events = new List<GameEvent>
            {
                new TurnStartedEvent(Team.Player1, 1),
                dash,
                Moved(Caster, 0, 0, 0, 1, MoveKind.Dash, Caster, voluntary: true),
                Moved(Caster, 0, 1, 0, 2, MoveKind.Dash, Caster, voluntary: true),
                Damaged(Caster, Target, DamageType.Direct),
                Damaged(Caster, 6, DamageType.DoT),
                Moved(Target, 0, 3, 0, 4, MoveKind.Knockback, Caster, voluntary: false),
                Moved(Target, 0, 4, 0, 5, MoveKind.Knockback, Caster, voluntary: false),
                swap,
                Moved(2, 3, 3, 5, 5, MoveKind.Swap, 2, voluntary: false),
                Moved(9, 5, 5, 3, 3, MoveKind.Swap, 2, voluntary: false),
                Damaged(2, 7, DamageType.Direct),
            };

            Dictionary<SkillUsedEvent, SkillCastGroup> groups = SkillCastGroup.Split(events);

            Assert.Equal(2, groups.Count);
            SkillCastGroup first = groups[dash];
            Assert.Equal(new Position(0, 1), first.FirstCasterMove.To);
            Assert.Equal(new Position(0, 2), first.LastCasterMove.To);
            Assert.Equal(Target, Assert.Single(first.DirectDamages).TargetId);
            Assert.Equal(new Position(0, 5), first.Pushes[new Position(0, 3)]);
            KeyValuePair<int, Position> pushed = Assert.Single(first.PushedUnits);
            Assert.Equal(Target, pushed.Key);
            Assert.Equal(new Position(0, 3), pushed.Value); // 밀리기 시작한 칸(이펙트가 닿는 자리)
            Assert.Empty(first.Warps);
            Assert.Null(first.CasterInstalled);

            SkillCastGroup second = groups[swap];
            Assert.Null(second.FirstCasterMove);
            Assert.Equal(2, second.Warps.Count);
            Assert.Equal(7, Assert.Single(second.DirectDamages).TargetId);
            Assert.Empty(second.Pushes);
            Assert.Empty(second.PushedUnits);
        }

        [Fact]
        public void Chain_OnlyGroupsObstaclesHitByTheCasterDuringThisCast()
        {
            var chain = Used(Caster, "Chain");
            var cell = new Position(4, 3);
            var obstacle = new ObstacleDamagedEvent(Caster, cell, DamageType.Direct, 6, 6, 2, 8);
            var events = new List<GameEvent>
            {
                chain, obstacle,
                new ObstacleDamagedEvent(Target, cell, DamageType.Direct, 6, 6, 2, 8),
                new ObstacleDamagedEvent(Caster, cell, DamageType.Fatigue, 1, 1, 1, 8),
                Used(Caster, "Next"), new ObstacleDamagedEvent(Caster, cell, DamageType.Direct, 2, 1, 0, 8),
            };
            Assert.Same(obstacle, Assert.Single(SkillCastGroup.Split(events)[chain].DirectObstacleDamages));
        }

        [Fact]
        public void Split_WithoutSkillUse_IsEmpty()
        {
            Assert.Empty(SkillCastGroup.Split(new List<GameEvent> { Moved(Caster, 0, 0, 0, 1, MoveKind.Path, Caster, voluntary: true) }));
        }

        [Fact]
        public void InstallChange_OfTheCaster_IsRecorded()
        {
            SkillUsedEvent install = Used(Caster, "Install");
            var events = new List<GameEvent> { install, new UnitInstallChangedEvent(Target, false), new UnitInstallChangedEvent(Caster, true) };

            Assert.True(SkillCastGroup.Split(events)[install].CasterInstalled);
        }

        private static SkillUsedEvent Used(int casterId, string skillId) =>
            new SkillUsedEvent(casterId, skillId, new[] { new Position(0, 0) }, AreaRotation.R0, new[] { new Position(0, 0) });

        private static UnitMovedEvent Moved(int unitId, int fromX, int fromY, int toX, int toY, MoveKind kind, int initiatorId, bool voluntary) =>
            new UnitMovedEvent(unitId, new Position(fromX, fromY), new Position(toX, toY), kind, initiatorId, voluntary);

        private static UnitDamagedEvent Damaged(int sourceId, int targetId, DamageType type) =>
            new UnitDamagedEvent(sourceId, targetId, type, 4, 4, 10, 0);
    }
}
