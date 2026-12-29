using MiniChess.Bot.Rules;
using MiniChess.Core.State;

namespace MiniChess.Bot.Eval.Terms
{
    /// <summary>내 다음 턴까지 아군이 받을 것으로 예상되는 손해(규칙 봇의 위치 판단과 같은 식). 피로도와 불굴도 여기서 본다.</summary>
    internal sealed class ExposureTerm : IEvalTerm
    {
        public string Name => "Exposure";

        public double Evaluate(BoardAnalysis a)
        {
            double value = 0;
            foreach (Unit unit in a.Allies)
                value -= a.ExposureLoss(unit, unit.Position.Value);
            return value;
        }
    }
}
