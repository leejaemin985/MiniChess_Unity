using MiniChess.Bot.Rules;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;

namespace MiniChess.Bot.Eval.Terms
{
    /// <summary>스펠 준비 상태(아군 - 적). 쓰면 쿨타임만큼 점수가 내려가므로 이득이 작은 때에는 아낀다.</summary>
    internal sealed class SpellReadyTerm : IEvalTerm
    {
        public string Name => "SpellReady";

        public double Evaluate(BoardAnalysis a)
        {
            return a.Weights.SpellReady * (Readiness(a, a.Team) - Readiness(a, a.Enemy));
        }

        /// <summary>지금 쓸 수 있으면 1, 방금 썼으면 0. 스펠이 없는 팀이면 0.</summary>
        private static double Readiness(BoardAnalysis a, Team team)
        {
            SpellInfo spell = a.Game.GetSpell(team);
            int cooldown = a.State.Rules.Spell?.CooldownTurns ?? 0;
            if (spell == null)
                return 0;
            return cooldown <= 0 ? 1 : 1 - (double)spell.CooldownLeft / cooldown;
        }
    }
}
