using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Board;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    // 팀 스펠 지정: 스펠 버튼, 대상 고르기, 칠할 칸. 유닛을 고르지 않아도 쓸 수 있고, 고른 유닛은 그대로 둔다.
    public partial class BattleSelection
    {
        /// <summary>지정 중인 스펠. 없으면 null.</summary>
        private PendingSpell _spell;

        /// <summary>스펠을 지정하는 중인지(다 고르고 확정을 기다리는 동안 포함).</summary>
        public bool IsSpellPending => _spell != null;

        /// <summary>지정 중인 스펠에서 고른 칸 수(단계별 안내 문구의 순번). 지정 중이 아니면 0.</summary>
        public int SpellChosenCount => _spell?.Chosen.Count ?? 0;

        /// <summary>스펠 버튼: 지금 턴인 팀의 스펠 지정 모드로 들어간다. 쓸 수 없으면 이유를 알리고 그대로 둔다. 지정 없이 쓰는 스펠은 바로 후보가 된다.</summary>
        public void BeginSpell()
        {
            if (!AcceptsInput(State))
                return;

            Team team = State.CurrentTeam;
            SpellInfo spell = Game.GetSpell(team);
            if (spell == null)
                return;

            IReadOnlyList<Position> targets = Game.GetSpellTargets(team);
            SpellFailReason reason = spell.Usable;
            if (reason == SpellFailReason.None)
            {
                bool castable = spell.Definition.TargetCount > 0
                    ? targets.Count > 0
                    : Game.GetSpellFailReason(team, targets) == SpellFailReason.None;
                if (!castable)
                    reason = SpellFailReason.InvalidTarget;
            }

            if (reason != SpellFailReason.None)
            {
                _host.ReportFailure(FailReasonText.Describe(reason));
                return;
            }

            ClearActionCandidate();
            ClearPendingModes();
            _spell = new PendingSpell(team, spell, targets);
            Redraw();
            SelectionChanged?.Invoke();
        }

        public void CancelSpell()
        {
            if (_spell == null)
                return;

            ClearPendingModes();
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>스펠 지정 중에 칸을 눌렀다: 고를 수 있는 칸이면 고르고, 아니면 스펠 지정을 끝낸다. 지정 없이 쓰는 스펠은 적용될 아군을 누르면 그대로 둔다.</summary>
        private void OnSpellTargetClicked(Position clicked)
        {
            if (!_spell.TryChoose(Game, clicked))
            {
                if (!TeamSpellCells().Contains(clicked))
                    CancelSpell();
                return;
            }

            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>취소 입력(PC 우클릭): 마지막으로 고른 칸을 되돌리고, 고른 칸이 없으면 스펠 지정을 끝낸다.</summary>
        private void UndoSpell()
        {
            if (!_spell.TryUndo(Game))
            {
                CancelSpell();
                return;
            }

            Redraw();
            SelectionChanged?.Invoke();
        }

        private bool IsSpellCell(Position cell) => _spell.Candidates.Contains(cell) || Game.GetSpellTargets(_spell.Team).Contains(cell);

        /// <summary>고를 수 있는 칸과 고른 칸. 지정 없이 쓰는 스펠은 적용될 아군을 고른 칸처럼 보인다.</summary>
        private void MarkSpellTargeting()
        {
            foreach (Position cell in _spell.Candidates)
                Mark(cell, CellHighlight.SpellTarget);
            foreach (Position cell in _spell.Chosen.Concat(TeamSpellCells()))
                Mark(cell, CellHighlight.SpellChosen);
        }

        /// <summary>지정 없이 쓰는 스펠이 적용될 아군의 칸. 지정하는 스펠이면 비어 있다.</summary>
        private IEnumerable<Position> TeamSpellCells()
        {
            if (_spell.Definition.TargetCount > 0)
                return Enumerable.Empty<Position>();

            return State.GetPlayer(_spell.Team).Units
                .Where(unit => unit.IsOnBoard && unit.IsTargetable)
                .Select(unit => unit.Position.Value);
        }
    }
}
