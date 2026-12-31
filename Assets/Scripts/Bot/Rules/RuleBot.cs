using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills;

namespace MiniChess.Bot.Rules
{
    /// <summary>
    /// 규칙 기반 봇(탐색 깊이 0). 시뮬레이션 없이 매 행동마다 모든 후보의 점수(ActionScorer)를 매겨 가장 좋은 것을 고르고,
    /// 남은 후보가 모두 MinActionScore 이하면 턴을 끝낸다. AP 를 쓰지 않는 행동(분신 이동)이 이어져도 MaxActionsPerTurn 에서 턴이 끝난다.
    /// MistakeChance 를 주면 그 확률로 차선책을 골라 약해진다(쉬움 난이도).
    /// </summary>
    public class RuleBot : BotPlayer
    {
        private readonly Random _random;

        /// <summary>공격하려고 이동해 다음 행동을 이어서 해야 하는 유닛(0 이면 없음)과 그 턴 번호.</summary>
        private int _committedUnitId;
        private int _committedTurn = -1;

        private readonly StallTracker _stall = new StallTracker();

        public BotWeights Weights { get; }

        /// <summary>최선 대신 2~3 번째로 좋은 행동(점수가 MinActionScore 초과인 것)을 고를 확률. 0 이면 항상 최선.</summary>
        public double MistakeChance { get; set; }

        /// <summary>편성할 캐릭터 Id. 비우면 역할(전투 2, 수호 1, 제어 1)에 맞춰 무작위로 고른다.</summary>
        public IReadOnlyList<string> Lineup { get; set; }

        /// <summary>고를 스펠 Id. 비우면 무작위로 고른다.</summary>
        public string SpellId { get; set; }

        /// <summary>마지막 결정의 후보 점수(높은 순). 디버그/로그용.</summary>
        public IReadOnlyList<(BotAction Action, double Score)> LastScores { get; private set; } = Array.Empty<(BotAction, double)>();

        public RuleBot(int seed, BotWeights weights = null)
        {
            _random = new Random(seed);
            Weights = weights ?? new BotWeights();
        }

        public override IReadOnlyList<string> DecideLineup(GameController game, Team team)
        {
            return BotPlacement.PickByRole(game, _random, Lineup);
        }

        public override IReadOnlyList<UnitPlacement> DecidePlacement(GameController game, Team team)
        {
            return BotPlacement.PlaceByRole(game, team);
        }

        public override string DecideSpell(GameController game, Team team)
        {
            return BotPlacement.PickSpell(game, _random, SpellId);
        }

        protected override BotAction Choose(GameController game, Team team)
        {
            List<BotAction> candidates = BotActionGenerator.Generate(game, team);
            if (candidates.Count == 0)
                return null;

            _stall.Update(game, team);

            var scorer = new ActionScorer(new BoardAnalysis(game, team, Weights, IsStalled));
            LastScores = candidates
                .Select(action => (action, scorer.Score(action)))
                .OrderByDescending(pair => pair.Item2)
                .ToList();

            // 공격하려고 이동한 유닛이 있으면 다른 유닛이 AP 를 먼저 쓰지 않도록 그 유닛의 공격을 이어서 한다.
            int committed = _committedTurn == game.State.TurnNumber ? _committedUnitId : 0;
            _committedUnitId = 0;
            if (committed != 0)
            {
                foreach ((BotAction action, double score) in LastScores)
                {
                    if (action.UnitId == committed && IsDamaging(game, action) && score > Weights.MinActionScore)
                        return action;
                }
            }

            (BotAction best, double bestScore) = LastScores[0];
            if (bestScore <= Weights.MinActionScore)
                return null;

            if (MistakeChance > 0 && _random.NextDouble() < MistakeChance)
            {
                List<BotAction> worse = LastScores.Skip(1).Take(2).Where(pair => pair.Score > Weights.MinActionScore).Select(pair => pair.Action).ToList();
                if (worse.Count > 0)
                    best = worse[_random.Next(worse.Count)];
            }

            if (scorer.IsOffensiveMove(best))
            {
                _committedUnitId = best.UnitId;
                _committedTurn = game.State.TurnNumber;
            }

            return best;
        }

        /// <summary>교착 상태인지: 내 턴이 StallTurns 번 지나도록 적 체력(보호막 포함) 합이 줄지 않았다.</summary>
        public bool IsStalled => _stall.IsStalled(Weights);

        /// <summary>적에게 피해를 주는 행동(기본 공격 또는 피해 스킬)인지.</summary>
        private static bool IsDamaging(GameController game, BotAction action)
        {
            if (action.Kind == BotActionKind.Attack)
                return true;

            SkillDefinition skill = action.Kind == BotActionKind.UseSkill ? game.State.Skills.Find(action.SkillId) : null;
            return skill != null && SkillEstimates.EnemyDamage(skill) > 0;
        }
    }
}
