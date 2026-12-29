using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Spells;
using MiniChess.Core.State;

namespace MiniChess.Bot.Rules
{
    // 스펠 점수: 스펠마다의 예상 이득에서 AP 비용과 쿨타임이 도는 손해(SpellReady)를 뺀다.
    // 새 스펠은 SpellValue 에 가치 계산을 추가한다(없으면 0 이라 봇이 쓰지 않는다).
    internal partial class ActionScorer
    {
        /// <summary>집중 표식을 건 뒤 이 칸 수까지는 걸어가서 치는 것으로 본다.</summary>
        private const int FocusApproachSteps = 3;

        private double ScoreSpell(BotAction action)
        {
            SpellInfo spell = _a.Game.GetSpell(_a.Team);
            if (spell == null || spell.Definition.Id != action.SpellId)
                return 0;

            return SpellValue(action, _a.Ap - spell.ApCost) - ApPenalty(spell.ApCost, _a.Ap) - _w.SpellReady;
        }

        private double SpellValue(BotAction action, int apAfter)
        {
            SpellRuleData rule = _a.State.Rules.Spell;
            Unit target = action.Targets.Count > 0 ? _a.State.Board.GetLivingUnit(action.Targets[0]) : null;

            switch (action.SpellId)
            {
                case SpellIds.Stun:
                    return StunSpellValue(target);
                case SpellIds.Endure:
                    return EndureSpellValue(target, rule.Endure.MinHp);
                case SpellIds.Recover:
                    return RecoverSpellValue(target, rule.Recover.Heal);
                case SpellIds.Teleport:
                    return Relocation(target, action.Targets[1], apAfter, BoardAnalysis.CanStillFight(target)) + PathHazard(new[] { action.Targets[1] });
                case SpellIds.FocusMark:
                    return FocusMarkSpellValue(target, rule.FocusMark.BonusDamage, apAfter);
                case SpellIds.Phalanx:
                    return _a.Allies.Where(ally => !ally.IsSummon).Sum(ally => ShieldValue(ally, SpellIds.Phalanx, rule.Phalanx.Shield));
                default:
                    return 0;
            }
        }

        /// <summary>
        /// 다음 상대 턴에 그 적이 빠져서 줄어드는 아군의 예상 손해. 상대는 남는 AP 를 다른 유닛에게 쓰므로 적이 여럿이면 작고 적게 남을수록 크다.
        /// </summary>
        private double StunSpellValue(Unit enemy)
        {
            return _a.Allies.Sum(ally =>
            {
                double without = _a.DangerWithout(ally.Position.Value, enemy);
                return _a.ExposureLoss(ally, ally.Position.Value) - _a.ExposureLoss(ally, without, ally.Stats.CurrentHp, BoardAnalysis.MinHp(ally));
            });
        }

        /// <summary>체력 하한이 생겨 줄어드는 예상 손해(피로도 포함). 이미 불굴이면 0.</summary>
        private double EndureSpellValue(Unit ally, int minHp)
        {
            Position cell = ally.Position.Value;
            return _a.ExposureLoss(ally, cell)
                - _a.ExposureLoss(ally, _a.DangerAt(cell), ally.Stats.CurrentHp, Math.Max(minHp, BoardAnalysis.MinHp(ally)));
        }

        /// <summary>실제로 차는 체력 + 그 체력으로 살아남는 가치 + 지워지는 상태.</summary>
        private double RecoverSpellValue(Unit ally, int heal)
        {
            Position cell = ally.Position.Value;
            int healedHp = Math.Min(ally.Stats.MaxHp, ally.Stats.CurrentHp + heal);
            return healedHp - ally.Stats.CurrentHp
                + _a.ExposureLoss(ally, cell) - _a.ExposureLoss(ally, _a.DangerAt(cell), healedHp, BoardAnalysis.MinHp(ally))
                + CleanseValue(ally);
        }

        /// <summary>
        /// 이번 턴에 남은 AP 로 이 적을 칠 수 있는 직접 공격들에 추가 피해가 붙어 늘어나는 가치(추가 피해로 처치가 되면 처치 가치까지).
        /// </summary>
        private double FocusMarkSpellValue(Unit enemy, int bonus, int apAfter)
        {
            if (BoardAnalysis.FocusBonus(enemy) > 0)
                return 0;

            var hits = new List<(Unit Attacker, double Damage, int Cost)>();
            foreach (Unit ally in _a.Allies.Where(BoardAnalysis.CanStillFight))
            {
                int distance = RangeCalculator.GetDistance(ally.Position.Value, enemy.Position.Value);
                int walk = BoardAnalysis.IsRooted(ally) || BoardAnalysis.IsInstalled(ally) ? 0 : FocusApproachSteps;

                void AddHit(double damage, int reach, int cost)
                {
                    int steps = Math.Max(0, distance - reach);
                    if (damage > 0 && steps <= walk)
                        hits.Add((ally, damage, cost + steps * _a.MoveCostPerCell(ally)));
                }

                if (!ally.TurnState.BasicAttackUsed && !BoardAnalysis.IsInstalled(ally))
                    AddHit(BoardAnalysis.BasicAttackDamage(ally), ally.Stats.AttackRange, _a.AttackCost);
                foreach (SkillInfo info in UsableSkills(ally))
                    AddHit(SkillEstimates.DirectDamage(info.Definition), SkillEstimates.Reach(info.Definition), _a.SkillCost(ally, info.Definition));
            }

            // 스펠에 쓸 AP 로 할 수 있던 공격을 잃는 것까지 비교한다.
            return _w.ImmediateOffense * (BestFocusFire(enemy, hits, bonus, apAfter) - BestFocusFire(enemy, hits, 0, _a.Ap));
        }

        /// <summary>한 적에게 AP 안에서 AP 당 피해가 큰 공격부터 모두 쏟을 때의 가치. bonus 는 한 대마다 더하는 피해.</summary>
        private double BestFocusFire(Unit enemy, List<(Unit Attacker, double Damage, int Cost)> hits, int bonus, int ap)
        {
            double total = 0;
            Unit attacker = null;
            foreach (var hit in hits.OrderByDescending(hit => (hit.Damage + bonus) / Math.Max(1, hit.Cost)))
            {
                if (hit.Cost > ap)
                    continue;
                ap -= hit.Cost;
                total += hit.Damage + bonus;
                attacker = hit.Attacker;
            }

            return attacker == null ? 0 : _a.TotalDamageValue(attacker, enemy, total, DamageType.Direct);
        }
    }
}
