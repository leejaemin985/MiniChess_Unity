using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MiniChess.Bot.Eval;
using MiniChess.Bot.Rules;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;

namespace MiniChess.Bot.Search
{
    /// <summary>
    /// 수 읽기 봇. 턴을 시작할 때 경기를 복사(GameController.Fork, 자기 팀 시점이라 숨겨진 정보는 모른다)해
    /// 행동 순서를 실제로 실행해 보고, 턴을 끝낸 판(깊이 2 면 상대 응수 뒤의 판)의 점수(Evaluator)가 가장 좋은 순서를 고른다.
    ///   - 후보: 규칙 봇 점수(ActionScorer)가 높은 행동 CandidatesPerStep 개.
    ///   - 넓이: 단계마다 판 점수가 높은 순서 BeamWidth 개만 이어서 읽는다(빔 탐색). 스펠을 쓴 순서는 하나를 따로 남긴다.
    ///   - 깊이: 1 = 이번 턴, 2 = + 상대 응수, 3 = + 그 뒤 내 다음 턴(SearchSettings.Depth).
    /// 고른 순서를 한 행동씩 내며, 다음 행동을 지금 할 수 없으면(예상과 다른 결과) 그 자리에서 다시 읽는다.
    /// 상태는 이 봇 객체와 복사한 경기만 쓰므로, 실제 경기가 바뀌지 않는 동안이면 다른 스레드에서 불러도 된다.
    /// </summary>
    public class SearchBot : BotPlayer
    {
        private readonly Random _random;
        private readonly StallTracker _stall = new StallTracker();
        private readonly List<BotAction> _plan = new List<BotAction>();
        private readonly Evaluator _evaluator = Evaluator.CreateDefault();
        private int _planTurn = -1;

        public SearchSettings Settings { get; }
        public BotWeights Weights { get; }

        /// <summary>편성할 캐릭터 Id. 비우면 역할(전투 2, 수호 1, 제어 1)에 맞춰 무작위로 고른다.</summary>
        public IReadOnlyList<string> Lineup { get; set; }

        /// <summary>고를 스펠 Id. 비우면 무작위로 고른다.</summary>
        public string SpellId { get; set; }

        /// <summary>마지막으로 읽은 결과: 고른 순서의 판 점수와 실행해 본 판 수. 디버그/로그용.</summary>
        public double LastPlanScore { get; private set; }
        public int LastNodesSearched { get; private set; }
        public double LastSearchMilliseconds { get; private set; }

        public SearchBot(int seed, SearchSettings settings = null, BotWeights weights = null)
        {
            _random = new Random(seed);
            Settings = settings ?? new SearchSettings();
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
            _stall.Update(game, team);

            if (_planTurn != game.State.TurnNumber)
            {
                _planTurn = game.State.TurnNumber;
                Replan(game, team);
            }
            else if (_plan.Count > 0 && !IsAvailable(game, team, _plan[0]))
            {
                Replan(game, team);
            }

            if (_plan.Count == 0)
                return null;

            BotAction next = _plan[0];
            _plan.RemoveAt(0);
            return next;
        }

        private static bool IsAvailable(GameController game, Team team, BotAction action)
        {
            return BotActionGenerator.Generate(game, team).Any(candidate => candidate.SameAs(action));
        }

        private void Replan(GameController game, Team team)
        {
            _plan.Clear();
            _plan.AddRange(Search(game, team));
        }

        /// <summary>읽은 행동 순서 하나(복사한 경기에서 그 순서까지 실행한 판).</summary>
        private class Line
        {
            public GameController Game;
            public List<BotAction> Actions;
            public double Score;

            /// <summary>이번 턴에 스펠을 쓴 순서인지.</summary>
            public bool CastSpell;
        }

        private IReadOnlyList<BotAction> Search(GameController game, Team team)
        {
            bool stalled = _stall.IsStalled(Weights);
            _nodes = 0;
            _deadline = Stopwatch.StartNew();

            // 신중함(위협도 감점 배수)은 탐색을 시작한 판의 형세로 고정한다. 읽은 판마다 다시 정하면
            // 공격으로 형세가 뒤집힌 판만 감점이 커져, 앞서게 만드는 수가 손해로 보인다.
            GameController start = game.Fork(team);
            _caution = new BoardAnalysis(start, team, Weights, stalled).Caution;

            List<Line> finished = BeamSearch(start, team, stalled);
            Line best = finished[0];
            LastPlanScore = best.Score;

            // 깊이 2 이상: 상위 순서마다 상대 응수(깊이 3 이면 그 뒤 내 다음 턴까지)를 실행해 본 점수로 다시 고른다.
            // 시간이 다 되면 거기까지 본 것 중에서 고른다(하나도 못 봤으면 깊이 1 결과).
            if (Settings.Depth >= 2)
            {
                double bestReply = double.NegativeInfinity;
                foreach (Line line in finished.Take(Settings.ReplyCandidates))
                {
                    if (bestReply > double.NegativeInfinity && TimeUp)
                        break;

                    double score = ScoreAfterReply(line.Game, team, stalled);
                    if (score > bestReply)
                    {
                        bestReply = score;
                        best = line;
                    }
                }

                LastPlanScore = bestReply;
            }

            LastNodesSearched = _nodes;
            LastSearchMilliseconds = _deadline.Elapsed.TotalMilliseconds;
            return best.Actions;
        }

        private int _nodes;
        private Stopwatch _deadline;

        /// <summary>이번 탐색에서 쓰는 신중함(탐색을 시작한 판의 값).</summary>
        private double _caution;

        /// <summary>시간이 다 되었거나 판단이 취소되었다. 그때까지 읽은 것 중에서 고른다.</summary>
        private bool TimeUp => Cancellation.IsCancellationRequested
            || (Settings.TimeLimitMs > 0 && _deadline.ElapsedMilliseconds >= Settings.TimeLimitMs);

        /// <summary>
        /// start 에서 team 의 이번 턴 행동 순서를 빔 탐색으로 읽는다(깊이 1). 읽은 모든 순서(아무것도 안 하는 순서 포함)를
        /// 턴을 끝낸 판 점수가 높은 순으로 돌려준다. 시간이 다 되면 그때까지 읽은 것만.
        /// </summary>
        private List<Line> BeamSearch(GameController start, Team team, bool stalled)
        {
            var root = new Line { Game = start, Actions = new List<BotAction>() };
            root.Score = ScoreEndingTurn(root.Game, team, stalled);
            var finished = new List<Line> { root };
            var beam = new List<Line> { root };

            for (int step = 0; step < Settings.MaxActions && beam.Count > 0 && !TimeUp; step++)
            {
                var next = new List<Line>();
                foreach (Line line in beam)
                {
                    if (line.Game.State.IsGameOver || line.Game.State.CurrentTeam != team)
                        continue;

                    foreach (BotAction action in Candidates(line.Game, team, stalled))
                    {
                        GameController child = line.Game.Fork();
                        if (!action.Execute(child))
                            continue;

                        _nodes++;
                        var extended = new Line { Game = child, Actions = new List<BotAction>(line.Actions) { action },
                            CastSpell = line.CastSpell || action.Kind == BotActionKind.CastSpell };
                        extended.Score = ScoreEndingTurn(child, team, stalled);
                        next.Add(extended);
                    }
                }

                List<Line> ordered = next.OrderByDescending(line => line.Score).ToList();
                beam = ordered.Take(Settings.BeamWidth).ToList();

                // 집중 표식처럼 뒤따르는 행동에서 이득이 나는 스펠은 쓴 직후 점수가 낮다. 이어서 읽어 볼 순서를 하나 남긴다.
                if (!beam.Any(line => line.CastSpell))
                {
                    Line cast = ordered.FirstOrDefault(line => line.CastSpell);
                    if (cast != null)
                        beam.Add(cast);
                }

                finished.AddRange(beam);
            }

            return finished.OrderByDescending(line => line.Score).ToList();
        }

        /// <summary>
        /// 규칙 봇 점수가 높은 후보 CandidatesPerStep 개. 같은 유닛의 같은 스킬 변형(스펠도 같다)은 MaxVariantsPerSkill 개까지만.
        /// 스펠이 그 안에 들지 못하면 가장 좋은 지정 하나를 더 본다.
        /// </summary>
        private IEnumerable<BotAction> Candidates(GameController game, Team team, bool stalled)
        {
            var scorer = new ActionScorer(new BoardAnalysis(game, team, Weights, stalled, _caution));
            var variants = new Dictionary<(int UnitId, string SkillId), int>();

            List<BotAction> ordered = BotActionGenerator.Generate(game, team)
                .Select(action => (Action: action, Score: scorer.Score(action)))
                .Where(pair => pair.Score > Settings.MinCandidateScore)
                .OrderByDescending(pair => pair.Score)
                .Select(pair => pair.Action)
                .ToList();

            List<BotAction> taken = ordered
                .Where(action => VariantId(action) == null || TakeVariant(variants, (action.UnitId, VariantId(action))))
                .Take(Settings.CandidatesPerStep)
                .ToList();

            if (!taken.Any(action => action.Kind == BotActionKind.CastSpell))
                taken.AddRange(ordered.Where(action => action.Kind == BotActionKind.CastSpell).Take(1));
            return taken;
        }

        /// <summary>지정만 다른 변형이 여럿 나오는 행동의 이름(스킬, 스펠). 아니면 null.</summary>
        private static string VariantId(BotAction action)
        {
            return action.Kind == BotActionKind.CastSpell ? action.SpellId : action.SkillId;
        }

        private bool TakeVariant(Dictionary<(int UnitId, string SkillId), int> variants, (int UnitId, string SkillId) key)
        {
            variants.TryGetValue(key, out int taken);
            if (taken >= Settings.MaxVariantsPerSkill)
                return false;

            variants[key] = taken + 1;
            return true;
        }

        /// <summary>지금 턴을 끝냈을 때의 판 점수(턴 종료/상대 턴 시작 효과까지 실행해 본다).</summary>
        private double ScoreEndingTurn(GameController game, Team team, bool stalled)
        {
            GameController ended = EndTurn(game, team);
            return _evaluator.Evaluate(ended, team, Weights, stalled, _caution);
        }

        /// <summary>
        /// 턴을 끝낸 뒤 상대가 규칙 봇처럼 한 턴을 두었을 때의 판 점수.
        /// 깊이 3 이면 그 뒤 내 다음 턴을 깊이 1 로 읽어 가장 좋은 순서의 점수(턴을 끝낸 판)를 쓴다.
        /// </summary>
        private double ScoreAfterReply(GameController game, Team team, bool stalled)
        {
            _nodes++;
            GameController reply = EndTurn(game, team);
            if (!reply.State.IsGameOver)
                BotMatch.PlayTurn(reply, new RuleBot(_random.Next(), Weights));

            if (Settings.Depth >= 3 && !reply.State.IsGameOver && reply.State.CurrentTeam == team)
                return BeamSearch(reply, team, stalled)[0].Score;

            return _evaluator.Evaluate(reply, team, Weights, stalled, _caution);
        }

        private static GameController EndTurn(GameController game, Team team)
        {
            GameController copy = game.Fork();
            if (!copy.State.IsGameOver && copy.State.CurrentTeam == team)
                copy.EndTurn(new EndTurnRequest(team));
            return copy;
        }
    }
}
