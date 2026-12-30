using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Spells;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 지정 중인 팀 스펠: 지금 고를 수 있는 칸과 고른 칸(지정 순). 유닛이 아니라 팀이 쓰므로 유닛 선택과 무관하다.
    /// 지정 없이 쓰는 스펠(방진)은 처음부터 다 고른 것으로 본다.
    /// </summary>
    internal sealed class PendingSpell
    {
        private readonly List<Position> _chosen = new List<Position>();
        private List<Position> _candidates;

        public PendingSpell(Team team, SpellInfo spell, IEnumerable<Position> firstCandidates)
        {
            Team = team;
            Definition = spell.Definition;
            ApCost = spell.ApCost;
            _candidates = firstCandidates.ToList();
        }

        public Team Team { get; }

        public SpellDefinition Definition { get; }

        /// <summary>실제로 내는 AP.</summary>
        public int ApCost { get; }

        public bool IsComplete => _chosen.Count == Definition.TargetCount;

        /// <summary>지금 고를 수 있는 칸. 다 골랐으면 마지막 단계의 칸(마지막 칸을 바꿀 수 있다).</summary>
        public IReadOnlyList<Position> Candidates => _candidates;

        /// <summary>고른 칸(지정 순).</summary>
        public IReadOnlyList<Position> Chosen => _chosen;

        /// <summary>
        /// 칸을 고른다. 이번 단계의 칸이면 고르고(다 고른 뒤면 마지막 칸만 바꾼다), 첫 단계의 칸이면 그 칸부터 다시 고른다.
        /// 고를 수 없는 칸이면 아무것도 바꾸지 않고 false.
        /// </summary>
        public bool TryChoose(GameController game, Position cell)
        {
            if (_candidates.Contains(cell))
            {
                if (IsComplete)
                    _chosen.RemoveAt(_chosen.Count - 1);
            }
            else if (game.GetSpellTargets(Team).Contains(cell))
                _chosen.Clear();
            else
                return false;

            _chosen.Add(cell);
            RefreshCandidates(game);
            return true;
        }

        /// <summary>마지막으로 고른 칸을 되돌린다. 고른 칸이 없으면 false.</summary>
        public bool TryUndo(GameController game)
        {
            if (_chosen.Count == 0)
                return false;

            _chosen.RemoveAt(_chosen.Count - 1);
            RefreshCandidates(game);
            return true;
        }

        private void RefreshCandidates(GameController game)
        {
            IEnumerable<Position> prior = IsComplete ? _chosen.Take(_chosen.Count - 1) : _chosen;
            _candidates = game.GetSpellTargets(Team, prior.ToList()).ToList();
        }
    }
}
