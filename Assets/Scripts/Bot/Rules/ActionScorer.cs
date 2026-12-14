using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Actions;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Effects;
using MiniChess.Core.Effects.Zones;
using MiniChess.Core.Skills;
using MiniChess.Core.Skills.Effects;
using MiniChess.Core.Skills.Targeting;
using MiniChess.Core.Snapshots;
using MiniChess.Core.State;
using MiniChess.Core.Statuses;
using MiniChess.Core.Statuses.Library;
using MiniChess.Core.Turns;

namespace MiniChess.Bot.Rules
{
    /// <summary>
    /// 행동 후보 하나의 점수(예상 이득 - AP 비용). 시뮬레이션 없이 판 분석과 스킬 정의(효과 부품)만으로 추정한다.
    /// 점수 단위는 대략 "상대에게 준 HP 피해 1" 이다.
    /// </summary>
    internal class ActionScorer
    {
        private readonly BoardAnalysis _a;
        private readonly BotWeights _w;
        private readonly Dictionary<int, List<SkillInfo>> _usableSkills = new Dictionary<int, List<SkillInfo>>();

        // 지금 점수를 매기는 행동이 옮기는 유닛(Relocation). 옮기는 유닛의 피로도는 옮긴 뒤 AP 로 따로 본다.
        private readonly HashSet<int> _relocated = new HashSet<int>();

        public ActionScorer(BoardAnalysis analysis)
        {
            _a = analysis;
            _w = analysis.Weights;
        }

        public double Score(BotAction action)
        {
            _relocated.Clear();
            switch (action.Kind)
            {
                case BotActionKind.Move:
                    return ScoreMove(action) - FatigueApPressure(MoveCost(action));
                case BotActionKind.Attack:
                    return ScoreAttack(action) - FatigueApPressure(_a.AttackCost);
                case BotActionKind.AttackObstacle:
                    return _w.Obstacle - ApPenalty(_a.AttackCost, _a.Ap) - FatigueApPressure(_a.AttackCost);
                case BotActionKind.UseSkill:
                    return ScoreSkill(action) - FatigueApPressure(_a.FindSkill(action.SkillId)?.ApCost ?? 0);
                default:
                    return 0;
            }
        }

        private int MoveCost(BotAction action)
        {
            Unit unit = _a.State.FindUnit(action.UnitId);
            return Math.Max(1, _a.State.Board.GetStraightPath(unit.Position.Value, action.Cell).Count) * _a.MoveCostPerCell(unit);
        }

        /// <summary>이동한 자리에서 이번 턴에 바로 공격할 수 있어 고른 이동인지(이동 후 공격으로 이어 가야 하는지).</summary>
        public bool IsOffensiveMove(BotAction action)
        {
            if (action.Kind != BotActionKind.Move)
                return false;

            Unit unit = _a.State.FindUnit(action.UnitId);
            int cost = Math.Max(1, _a.State.Board.GetStraightPath(unit.Position.Value, action.Cell).Count) * _a.MoveCostPerCell(unit);
            return BoardAnalysis.CanStillFight(unit) && BestOffenseFrom(unit, action.Cell, _a.Ap - cost) > 0;
        }

        #region AP

        /// <summary>
        /// AP 를 cost 만큼 쓰는 비용. 다음 턴 회복으로 최대치를 넘겨 버려질 몫은 거의 공짜로 본다.
        /// </summary>
        private double ApPenalty(int cost, int apNow)
        {
            ApRuleData rule = _a.State.Rules.Ap;
            int max = _a.State.GetPlayer(_a.Team).Ap.Max;
            int wasted = rule.CarryOver ? Math.Max(0, apNow + rule.TurnRecoveryAp - max) : apNow;
            int free = Math.Min(cost, wasted);
            return free * _w.WastedApCost + (cost - free) * _w.ApCost;
        }

        #endregion

        #region Position

        /// <summary>
        /// 유닛이 이 칸에 있을 때의 가치: 이번 턴에 바로 할 수 있는 공격 + 적과의 거리 + 위협도 + 칸 보너스(점령, 회복 장판) - 피로도(안전지대 밖).
        /// </summary>
        private double PositionValue(Unit unit, Position cell, int apAvailable, bool canFight, string spentSkillId = null)
        {
            double value = 0;

            if (canFight)
                value += _w.ImmediateOffense * BestOffenseFrom(unit, cell, apAvailable, spentSkillId);

            value -= _w.Approach * _a.StepsToEngage(cell, _a.PreferredRange(unit));

            double danger = _a.DangerAt(cell);
            int effectiveHp = BoardAnalysis.EffectiveHp(unit);
            value -= _a.Caution * _w.Danger * Math.Min(danger, effectiveHp);
            if (danger >= effectiveHp)
                value -= _a.Caution * _w.DeathRisk * _a.KillValue(unit);

            if (!unit.IsSummon && _a.CaptureOpen && _a.State.Capture.Tile == cell)
                value += _w.Capture * (1 + _a.State.Capture.GetProgress(_a.Team));

            if (_a.State.Board.GetCell(cell).GetEffect(CellEffectLayer.AreaEffect) is HealField heal && heal.Zone.OwnerTeam == _a.Team)
                value += Math.Min(heal.HealAmount, unit.Stats.MaxHp - unit.Stats.CurrentHp);

            // 피로도는 이번 턴 종료에 이 팀의 안전지대 밖 유닛만 맞는다.
            int fatigue = FatigueSystem.GetDamage(_a.State.Rules.Fatigue, _a.State.TurnNumber);
            if (fatigue > 0 && _a.State.CurrentTeam == _a.Team && !FatigueSystem.IsSafe(_a.State, cell))
                value -= FatigueLoss(unit, cell, apAvailable, Math.Min(fatigue, effectiveHp));

            return value;
        }

        /// <summary>
        /// 이번 턴 종료에 cell 에 있으면 받을 피로도(damage)의 감점. 남은 AP 로 이번 턴에 안전지대까지 갈 수 있으면, 받을 피해 대신
        /// 가는 데 쓸 AP 의 비용과 남은 이동 횟수만큼의 감점(FatigueMove)을 둔다(받을 피해보다 크지 않게).
        /// 이동 한 번은 한 직선이라 꺾어 가야 하는 길이 있는데, 이동할 때마다 남은 이동 횟수가 줄어 점수가 오르므로 첫 이동부터 고른다.
        /// </summary>
        private double FatigueLoss(Unit unit, Position cell, int apAvailable, int damage)
        {
            double full = _w.Fatigue * damage;
            (int Steps, int Moves)? path = _a.PathToSafeZone(cell);
            if (path == null || BoardAnalysis.IsRooted(unit) || BoardAnalysis.IsInstalled(unit))
                return full;

            int cost = path.Value.Steps * _a.MoveCostPerCell(unit);
            if (cost > apAvailable)
                return full;

            return Math.Min(full, ApPenalty(cost, apAvailable) + path.Value.Moves * _w.FatigueMove);
        }

        /// <summary>이번 턴 종료에 이 유닛이 받을 피로도. 피로도가 없거나, 상대 턴이거나, 이미 안전지대 안이면 0.</summary>
        private int FatigueDamage(Unit unit)
        {
            int fatigue = FatigueSystem.GetDamage(_a.State.Rules.Fatigue, _a.State.TurnNumber);
            if (fatigue <= 0 || _a.State.CurrentTeam != _a.Team || !unit.IsOnBoard || FatigueSystem.IsSafe(_a.State, unit.Position.Value))
                return 0;

            return Math.Min(fatigue, BoardAnalysis.EffectiveHp(unit));
        }

        /// <summary>
        /// AP 를 cost 만큼 쓰면, 이 행동으로 옮기지 않는 아군 중 이번 턴에 안전지대까지 갈 수 있던 유닛이 못 가게 되는 손해.
        /// AP 는 팀이 같이 쓰므로 다른 유닛의 행동도 본다.
        /// </summary>
        private double FatigueApPressure(int cost)
        {
            if (cost <= 0)
                return 0;

            double total = 0;
            foreach (Unit ally in _a.Allies)
            {
                int damage = FatigueDamage(ally);
                if (damage <= 0 || _relocated.Contains(ally.Id))
                    continue;

                Position at = ally.Position.Value;
                total += FatigueLoss(ally, at, _a.Ap - cost, damage) - FatigueLoss(ally, at, _a.Ap, damage);
            }

            return total;
        }

        /// <summary>
        /// 지금 턴을 끝내면 이 유닛이 더 받는 피로도 손해(받을 피해 - FatigueLoss). 점수는 이번 턴에 안전지대로 갈 수 있는 유닛이
        /// 나중에 간다고 보고 매기므로, 턴을 끝낼지 정할 때 따로 본다.
        /// </summary>
        public double FatigueStake(int unitId)
        {
            Unit unit = _a.State.FindUnit(unitId);
            int damage = unit == null ? 0 : FatigueDamage(unit);
            if (damage <= 0)
                return 0;

            return _w.Fatigue * damage - FatigueLoss(unit, unit.Position.Value, _a.Ap, damage);
        }

        /// <summary>안전지대 밖 유닛을 안전지대 쪽으로 옮기는 이동인지: 옮긴 칸이 안전지대이거나, 남은 이동 횟수가 줄고 옮긴 뒤 AP 로도 갈 수 있다.</summary>
        public bool IsFatigueRescue(BotAction action)
        {
            if (action.Kind != BotActionKind.Move || FatigueStake(action.UnitId) <= 0)
                return false;

            Unit unit = _a.State.FindUnit(action.UnitId);
            (int Steps, int Moves)? from = _a.PathToSafeZone(unit.Position.Value);
            (int Steps, int Moves)? to = _a.PathToSafeZone(action.Cell);
            if (from == null || to == null || to.Value.Moves >= from.Value.Moves)
                return false;

            return to.Value.Steps * _a.MoveCostPerCell(unit) <= _a.Ap - MoveCost(action);
        }

        /// <summary>
        /// 이 칸에서 이번 턴에 바로 할 수 있는 공격들(아직 쓰지 않은 기본 공격과 피해 스킬, 각각 한 번)의 점수 합.
        /// 남은 AP 안에서 가장 좋은 것부터 고르고, 같은 대상에게 먼저 준 피해는 다음 공격의 가치에 반영한다.
        /// spentSkillId 는 지금 쓰려는 스킬이라 이어서 쓸 수 없는 것으로 본다.
        /// </summary>
        private double BestOffenseFrom(Unit unit, Position cell, int ap, string spentSkillId = null)
        {
            var options = new List<(string Kind, Unit Enemy, double Damage, int Cost, bool Basic)>();

            if (!BoardAnalysis.IsInstalled(unit) && !unit.TurnState.BasicAttackUsed)
            {
                foreach (Unit enemy in _a.Enemies)
                {
                    if (RangeCalculator.GetDistance(cell, enemy.Position.Value) <= unit.Stats.AttackRange)
                        options.Add((null, enemy, BoardAnalysis.BasicAttackDamage(unit), _a.AttackCost, true));
                }
            }

            foreach (SkillInfo info in UsableSkills(unit))
            {
                SkillDefinition skill = info.Definition;
                double damage = SkillEstimates.EnemyDamage(skill);
                if (damage <= 0 || skill.Id == spentSkillId)
                    continue;

                int reach = SkillEstimates.Reach(skill);
                foreach (Unit enemy in _a.Enemies)
                {
                    if (RangeCalculator.GetDistance(cell, enemy.Position.Value) <= reach)
                        options.Add((skill.Id, enemy, damage, skill.ApCost ?? 0, false));
                }
            }

            var dealt = new Dictionary<int, double>();
            var spent = new HashSet<string>();
            bool basicSpent = false;
            double total = 0;

            while (true)
            {
                double bestValue = 0;
                int bestIndex = -1;
                for (int i = 0; i < options.Count; i++)
                {
                    var option = options[i];
                    if (option.Cost > ap || (option.Basic ? basicSpent : spent.Contains(option.Kind)))
                        continue;

                    dealt.TryGetValue(option.Enemy.Id, out double before);
                    double value = _a.DamageValue(unit, option.Enemy, option.Damage, DamageType.Direct, before)
                        + (option.Basic ? OnHitStatusValue(unit, option.Enemy) : 0)
                        - ApPenalty(option.Cost, ap);
                    if (value > bestValue)
                    {
                        bestValue = value;
                        bestIndex = i;
                    }
                }

                if (bestIndex < 0)
                    return total;

                var chosen = options[bestIndex];
                total += bestValue;
                ap -= chosen.Cost;
                dealt[chosen.Enemy.Id] = (dealt.TryGetValue(chosen.Enemy.Id, out double sum) ? sum : 0) + chosen.Damage;
                if (chosen.Basic)
                    basicSpent = true;
                else
                    spent.Add(chosen.Kind);
            }
        }

        private List<SkillInfo> UsableSkills(Unit unit)
        {
            if (!_usableSkills.TryGetValue(unit.Id, out List<SkillInfo> skills))
            {
                skills = _a.Game.GetSkills(unit.Id)
                    .Where(info => info.Usable == SkillFailReason.None && info.Definition != null)
                    .ToList();
                _usableSkills[unit.Id] = skills;
            }

            return skills;
        }

        /// <summary>칸으로 들어갈 때 밟는 적 덫의 손해(경로 포함). 봇에게 숨겨진 덫(상대가 설치한 덫, GameVisibility)은 모르는 것으로 본다.</summary>
        private double PathHazard(IEnumerable<Position> path)
        {
            double value = 0;
            foreach (Position position in path)
            {
                if (_a.State.Board.GetCell(position).GetEffect(CellEffectLayer.Trap) is RootTrap trap && trap.Zone.OwnerTeam != _a.Team
                    && !GameVisibility.IsHidden(trap, _a.Team))
                    value -= trap.Damage + _w.Root;
            }

            return value;
        }

        /// <summary>유닛을 from → to 로 옮겼을 때의 위치 가치 변화. spentSkillId 는 옮기면서 쓰는 유닛 자신의 스킬.</summary>
        private double Relocation(Unit unit, Position to, int apAfter, bool canFightAfter, string spentSkillId = null)
        {
            Position from = unit.Position.Value;
            _relocated.Add(unit.Id);
            return PositionValue(unit, to, apAfter, canFightAfter, spentSkillId)
                - PositionValue(unit, from, _a.Ap, BoardAnalysis.CanStillFight(unit));
        }

        #endregion

        #region Move / Attack

        private double ScoreMove(BotAction action)
        {
            Unit unit = _a.State.FindUnit(action.UnitId);
            Position from = unit.Position.Value;
            IReadOnlyList<Position> path = _a.State.Board.GetStraightPath(from, action.Cell);
            int cost = Math.Max(1, path.Count) * _a.MoveCostPerCell(unit);

            return Relocation(unit, action.Cell, _a.Ap - cost, BoardAnalysis.CanStillFight(unit))
                + PathHazard(path)
                - ApPenalty(cost, _a.Ap);
        }

        private double ScoreAttack(BotAction action)
        {
            Unit attacker = _a.State.FindUnit(action.UnitId);
            Unit target = _a.State.FindUnit(action.TargetUnitId);

            return _a.DamageValue(attacker, target, BoardAnalysis.BasicAttackDamage(attacker), DamageType.Direct)
                + OnHitStatusValue(attacker, target)
                - ApPenalty(_a.AttackCost, _a.Ap);
        }

        /// <summary>기본 공격 적중 시 거는 상태(분신 저주 표식, 점령 보상 화상 등)의 가치.</summary>
        private double OnHitStatusValue(Unit attacker, Unit target)
        {
            return attacker.BasicAttackStatuses
                .Concat(_a.State.GetPlayer(attacker.Team).BasicAttackStatuses)
                .Sum(status => StatusValue(status, attacker, target));
        }

        #endregion

        #region Skill

        private double ScoreSkill(BotAction action)
        {
            Unit caster = _a.State.FindUnit(action.UnitId);
            SkillDefinition skill = _a.FindSkill(action.SkillId);
            if (caster == null || skill == null)
                return 0;

            int cost = skill.ApCost ?? 0;
            var context = new SkillGuess(caster, skill, action, _a.Game.GetSkillArea(caster.Id, skill.Id, action.Targets[0], action.Rotation), _a.Ap - cost);

            // 예약 포격이 적을 하나도 노리지 않으면 부수 효과(설치 보호막 등)만 보고 쓰지 않는다.
            if (skill.Effects.OfType<ScheduleStrikeEffect>().Any() && UnitsIn(context.Area, TargetFilter.Enemy, caster).Count == 0)
                return 0;

            double value = skill.Effects.Sum(effect => EffectValue(effect, context));
            return value - ApPenalty(cost, _a.Ap);
        }

        /// <summary>스킬 점수 계산에 쓰는 묶음.</summary>
        private class SkillGuess
        {
            public Unit Caster { get; }
            public SkillDefinition Skill { get; }
            public BotAction Action { get; }
            public IReadOnlyList<Position> Area { get; }
            public int ApAfter { get; }

            public SkillGuess(Unit caster, SkillDefinition skill, BotAction action, IReadOnlyList<Position> area, int apAfter)
            {
                Caster = caster;
                Skill = skill;
                Action = action;
                Area = area;
                ApAfter = apAfter;
            }
        }

        private List<Unit> UnitsIn(IEnumerable<Position> cells, TargetFilter filter, Unit caster)
        {
            return cells
                .Where(_a.State.Board.IsInBounds)
                .Select(_a.State.Board.GetLivingUnit)
                .Where(unit => unit != null && filter.Matches(caster, unit))
                .Distinct()
                .ToList();
        }

        private double EffectValue(SkillEffect effect, SkillGuess g)
        {
            Unit caster = g.Caster;
            Position target = g.Action.Targets[0];

            switch (effect)
            {
                case DamageEffect hit:
                    return UnitsIn(g.Area, hit.Filter, caster).Sum(unit => _a.DamageValue(caster, unit, hit.Amount ?? 0, hit.Type));

                case FrontStrikeEffect strike:
                {
                    (int dx, int dy) = caster.Position.Value.DirectionTo(target);
                    Position front = target.Offset(dx, dy);
                    if (!_a.State.Board.IsInBounds(front))
                        return 0;
                    Unit victim = _a.State.Board.GetLivingUnit(front);
                    return victim != null && victim.Team != caster.Team
                        ? _a.DamageValue(caster, victim, strike.Damage ?? 0, DamageType.Direct)
                        : 0;
                }

                case DashEffect _:
                    return Relocation(caster, target, g.ApAfter, BoardAnalysis.CanFightAfter(caster, g.Skill), g.Skill.Id)
                        + PathHazard(_a.State.Board.GetStraightPath(caster.Position.Value, target));

                case ChainStrikeEffect chain:
                {
                    IReadOnlyList<Position> cells = ChainStrikeTargeting.GetTargetCells(g.Action.Targets);
                    int damage = (cells.Count == 1 ? chain.SingleDamage : chain.MultiDamage) ?? 0;
                    double hits = UnitsIn(cells, TargetFilter.Enemy, caster).Sum(unit => _a.DamageValue(caster, unit, damage, DamageType.Direct));
                    Position landing = g.Action.Targets[g.Action.Targets.Count - 1];
                    return landing == caster.Position.Value
                        ? hits
                        : hits + Relocation(caster, landing, g.ApAfter, BoardAnalysis.CanFightAfter(caster, g.Skill), g.Skill.Id) + PathHazard(new[] { landing });
                }

                case ScheduleStrikeEffect scheduled:
                    return UnitsIn(g.Area, TargetFilter.Enemy, caster).Sum(enemy =>
                        _a.DamageValue(caster, enemy, scheduled.Damage ?? 0, DamageType.Area) * StrikeHitChance(enemy));

                case ApplyStatusEffect status:
                    return UnitsIn(g.Area, status.Filter, caster).Sum(unit => StatusValue(status.Status, caster, unit));

                case SetInstalledEffect install:
                {
                    // 이미 그 값이면 아무 일도 없다(보호막도 다시 받지 않는다).
                    if (caster.IsInstalled == install.Installed)
                        return 0;
                    var selfGuess = new SkillGuess(caster, g.Skill, g.Action, new[] { caster.Position.Value }, g.ApAfter);
                    double own = install.Installed ? 0 : UninstallValue(caster);
                    return own + install.OnChanged.Sum(nested => EffectValue(nested, selfGuess));
                }

                case ApplyShieldEffect shield:
                    return UnitsIn(g.Area, shield.Filter, caster).Sum(unit => ShieldValue(unit, shield.ShieldId, shield.Amount ?? 0));

                case RemoveShieldEffect removeShield:
                    return -UnitsIn(g.Area, removeShield.Filter, caster)
                        .Sum(unit => (unit.Stats.FindShield(removeShield.ShieldId)?.Amount ?? 0) * (_w.ShieldIdle + _w.Protection));

                // 밀린 뒤 이어지는 효과(기절 등)는 지금 칸 기준으로 어림한다.
                case KnockbackEffect knockback:
                    return UnitsIn(g.Area, knockback.Filter, caster).Count(unit => unit.Team != caster.Team) * _w.Knockback
                        + knockback.AfterPush.Sum(nested => EffectValue(nested, g));

                case PushInDirectionEffect push:
                    return PushValue(push, g);

                case CleanseEffect cleanse:
                    return UnitsIn(g.Area, cleanse.Filter, caster).Sum(unit => unit.Statuses
                        .Where(status => CleanseEffect.IsCleansable(unit, status))
                        .Sum(status => DebuffValue(status.Definition, unit, already: false)));

                case SummonEffect _:
                    return _w.Summon;

                case WarpUnitEffect _:
                    return WarpUnitValue(g, g.Action.Targets[0], g.Action.Targets[1]);

                case SwapWithCasterEffect _:
                    return SwapValue(g, caster.Position.Value, target);

                case PlaceZoneEffect zone:
                    return ZoneValue(zone, g);

                default:
                    return 0;
            }
        }

        private double StrikeHitChance(Unit enemy)
        {
            bool immobile = BoardAnalysis.IsRooted(enemy) || BoardAnalysis.IsInstalled(enemy) || BoardAnalysis.IsStunned(enemy);
            return immobile ? _w.StrikeHitChanceImmobile : _w.StrikeHitChance;
        }

        /// <summary>from 칸의 유닛을 destination 으로 옮겼을 때(실 관문)의 위치 가치 변화 + 도착 칸 위험.</summary>
        private double WarpUnitValue(SkillGuess g, Position from, Position destination)
        {
            Unit unit = _a.State.Board.GetLivingUnit(from);
            if (unit == null)
                return 0;

            bool self = unit == g.Caster;
            bool fights = self ? BoardAnalysis.CanFightAfter(g.Caster, g.Skill) : BoardAnalysis.CanStillFight(unit);
            return Relocation(unit, destination, g.ApAfter, fights, self ? g.Skill.Id : null) + PathHazard(new[] { destination });
        }

        /// <summary>
        /// 고른 방향으로 적 밀기(자리 교정): 예상 도착 칸까지 실제로 밀리는 칸 수에 비례한 기본 가치
        /// + 밀려 지나는 칸의 내 덫(발동하면 거기서 멈춘다) + 점령 칸에서 밀어내거나 올려놓는 가치.
        /// 방향·거리 변형마다 도착 칸이 달라 점수가 갈린다(같은 점수의 변형이 탐색 후보를 모두 차지하지 않게).
        /// </summary>
        private double PushValue(PushInDirectionEffect push, SkillGuess g)
        {
            Unit target = _a.State.Board.GetLivingUnit(g.Action.Targets[0]);
            if (target == null || target.Team == g.Caster.Team || g.Action.Targets.Count < 2)
                return 0;

            Position from = target.Position.Value;
            Position? landed = push.Predict(_a.State, g.Caster, g.Action.Targets);
            if (!landed.HasValue || landed.Value == from)
                return 0;

            IReadOnlyList<Position> path = _a.State.Board.GetStraightPath(from, landed.Value);
            double value = _w.Knockback * path.Count / Math.Max(1, push.Cells ?? 1);

            foreach (Position position in path)
            {
                if (_a.State.Board.GetCell(position).GetEffect(CellEffectLayer.Trap) is RootTrap trap && trap.Zone.OwnerTeam == _a.Team)
                {
                    value += trap.Damage + _w.Root;
                    break;
                }
            }

            if (_a.CaptureOpen)
            {
                Position tile = _a.State.Capture.Tile.Value;
                if (from == tile)
                    value += _w.Capture;
                else if (landed.Value == tile)
                    value -= _w.Capture;
            }

            return value;
        }

        /// <summary>두 칸의 유닛 자리를 맞바꿨을 때 두 유닛의 위치 가치 변화 합.</summary>
        private double SwapValue(SkillGuess g, Position first, Position second)
        {
            Unit a = _a.State.Board.GetLivingUnit(first);
            Unit b = _a.State.Board.GetLivingUnit(second);
            if (a == null || b == null)
                return 0;

            bool casterFights = BoardAnalysis.CanFightAfter(g.Caster, g.Skill);
            bool aFights = a == g.Caster ? casterFights : BoardAnalysis.CanStillFight(a);
            bool bFights = b == g.Caster ? casterFights : BoardAnalysis.CanStillFight(b);

            return Relocation(a, second, g.ApAfter, aFights, a == g.Caster ? g.Skill.Id : null)
                + Relocation(b, first, g.ApAfter, bFights, b == g.Caster ? g.Skill.Id : null);
        }

        /// <summary>상태 부여 가치. 적에게는 제약/피해, 아군에게는 보호(호위), 그 밖에는 OtherStatus.</summary>
        private double StatusValue(StatusDefinition status, Unit caster, Unit target)
        {
            if (status.Behavior is SealedBehavior)
                return SealValue(target);

            if (target.Team != _a.Team)
                return DebuffValue(status, target, already: target.FindStatus(status.Id) != null);

            if (status.Behavior is GuardBehavior)
            {
                if (target == caster)
                    return 0;
                double danger = _a.DangerAt(target.Position.Value);
                return Math.Min(danger, BoardAnalysis.EffectiveHp(target)) * _a.Caution * _w.Protection;
            }

            // 자기 지정(TargetFilter.Self) 상태도 ApplyStatusEffect 로 들어온다(암살자 차징 등).
            return _w.OtherStatus;
        }

        /// <summary>
        /// 나쁜 상태 하나가 target 에게 걸려 있는 가치(적에게 걸 때의 이득, 아군에게서 정화로 지울 때의 이득).
        /// already 면 이미 같은 상태가 있어 새로 거는 이득이 적다.
        /// 기절은 다음 자기 턴의 행동을 통째로 막으므로 봉인과 같은 기준(위협)으로 본다.
        /// </summary>
        private double DebuffValue(StatusDefinition status, Unit target, bool already)
        {
            switch (status.Behavior)
            {
                case RootBehavior _:
                    return already ? _w.OtherStatus : _w.Root;
                case DistanceLimitBehavior _:
                    return already ? 0 : _w.DistanceLimit;
                case DamageOverTimeBehavior _:
                    return SkillEstimates.StatusDamage(status) * _w.DamageOverTime;
                case CurseMarkBehavior mark:
                    return mark.BonusDamage * _w.DamageOverTime;
                case StunnedBehavior _:
                    return already ? 0 : _a.Threat(target) * _a.Caution * _w.Protection;
                default:
                    return _w.OtherStatus;
            }
        }

        /// <summary>
        /// 봉인 가치. 봉인된 유닛은 다음 자기 턴 끝까지 행동할 수 없고 피해도 받지 않는다.
        ///   적: 다음 상대 턴의 위협을 막는 만큼. 대신 이번 턴에 더는 칠 수 없으므로 처치보다는 낮게 둔다.
        ///   아군(자신 포함): 다음 상대 턴에 죽을 상황이면 살리는 가치, 아니면 자기 턴을 잃는 손해.
        /// </summary>
        private double SealValue(Unit target)
        {
            if (target.FindStatus(StatusLibrary.SealedId) != null)
                return 0;

            if (target.Team != _a.Team)
                return _a.Threat(target) * _a.Caution * _w.Protection;

            double lostTurn = _a.Threat(target);
            bool wouldDie = _a.DangerAt(target.Position.Value) >= BoardAnalysis.EffectiveHp(target);
            return wouldDie ? _a.KillValue(target) * _a.Caution - lostTurn : -lostTurn;
        }

        /// <summary>
        /// 박격포 해체의 가치. 착탄 대기 중인 포격이 없고, 지금 포격으로 맞힐 수 있는 적이 없을 때만 이득.
        /// </summary>
        private double UninstallValue(Unit caster)
        {
            if (_a.State.ScheduledStrikes.Any(strike => strike.Source == caster))
                return -_w.Uninstall;

            // 지금 AP 가 모자라 포격을 못 쓰는 것과 맞힐 적이 없는 것은 다르다. 사용 가능 여부와 무관하게 지정 후보 칸으로 본다.
            foreach (SkillDefinition skill in _a.SkillsOf(caster).Where(skill => skill.IsConfigured && skill.Effects.Any(effect => effect is ScheduleStrikeEffect)))
            {
                foreach (Position target in skill.Targeting.GetCandidates(_a.State, caster).Distinct())
                {
                    if (UnitsIn(_a.Game.GetSkillArea(caster.Id, skill.Id, target), TargetFilter.Enemy, caster).Count > 0)
                        return -_w.Uninstall;
                }
            }

            return _w.Uninstall;
        }

        /// <summary>보호막 가치: 위협받는 만큼은 크게, 나머지는 조금. 같은 Id 보호막이 이미 그 이상이면 0.</summary>
        private double ShieldValue(Unit unit, string shieldId, int amount)
        {
            int existing = unit.Stats.FindShield(shieldId)?.Amount ?? 0;
            int gained = Math.Max(0, amount - existing);
            if (gained == 0)
                return 0;

            double uncovered = Math.Max(0, _a.DangerAt(unit.Position.Value) - unit.Stats.Shield);
            return Math.Min(gained, uncovered) * _a.Caution * _w.Protection + gained * _w.ShieldIdle;
        }

        /// <summary>
        /// 장판/덫/장애물 설치 가치. 칸 효과 종류는 팩토리로 시험 생성해 확인한다(상태는 바뀌지 않는다).
        /// </summary>
        private double ZoneValue(PlaceZoneEffect zone, SkillGuess g)
        {
            int lifetime = zone.Lifetime ?? 1;
            int turns = Math.Min(lifetime, 2);
            var probe = new FieldZone(g.Skill.Id, g.Caster, lifetime, _a.State.TurnNumber);
            double value = 0;

            foreach (Position cell in g.Area.Where(_a.State.Board.IsInBounds))
            {
                Unit occupant = _a.State.Board.GetLivingUnit(cell);
                switch (zone.Factory(probe, cell))
                {
                    case DamageField damage:
                        if (occupant != null && occupant.Team != _a.Team)
                            value += _a.DamageValue(g.Caster, occupant, damage.DamageAmount * turns, DamageType.Area) * _w.DamageOverTime;
                        break;

                    case HealField heal:
                        if (occupant != null && occupant.Team == _a.Team)
                            value += Math.Min(heal.HealAmount * turns, occupant.Stats.MaxHp - occupant.Stats.CurrentHp);
                        break;

                    case RootTrap _:
                        if (_a.Enemies.Any(enemy => !enemy.IsSummon && RangeCalculator.GetDistance(enemy.Position.Value, cell) <= 2))
                            value += _w.Trap;
                        break;

                    case Obstacle _:
                        value += _w.Obstacle;
                        break;
                }
            }

            return value;
        }

        #endregion
    }
}
