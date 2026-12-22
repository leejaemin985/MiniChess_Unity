using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Board;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills;
using MiniChess.Core.Skills.Effects;
using MiniChess.Core.Skills.Targeting;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    /// <summary>전투 선택의 보드 하이라이트: 지금 상태에서 어떤 칸을 어떤 색으로 칠할지.</summary>
    public partial class BattleSelection
    {
        private readonly List<(Position Cell, CellHighlight Kind)> _highlights = new List<(Position Cell, CellHighlight Kind)>();

        /// <summary>칠할 칸과 색(칠하는 순서). 같은 칸이 여러 번 나오면 나중 것이 보인다. PreviewChanged 때 다시 만든다.</summary>
        public IReadOnlyList<(Position Cell, CellHighlight Kind)> Highlights => _highlights;

        private void Redraw()
        {
            _previewEnemies.Clear();
            PreviewObstacleCount = 0;
            PreviewDamagePerEnemy = 0;
            BuildHighlights();
            PreviewDamageText = BuildDamagePreview();
            PreviewChanged?.Invoke();
        }

        private void Mark(Position cell, CellHighlight kind)
        {
            _highlights.Add((cell, kind));
        }

        private void BuildHighlights()
        {
            _highlights.Clear();

            // 후보나 지정 모드가 있으면 버튼 사거리 미리보기보다 그것을 먼저 보여준다.
            bool idle = _skill == null && !_attackPending && _actionCandidate == CandidateKind.None;
            if (idle && _previewSkillId != null && MarkSkillPreview())
                return;
            if (idle && _previewAttack && MarkAttackPreview())
                return;

            if (_selected == null && _inspected != null && _inspected.IsPlaced)
            {
                Mark(_inspected.Position.Value, CellHighlight.Selected);
                return;
            }

            if (_selected == null || !_selected.IsPlaced)
                return;

            Mark(_selected.Position.Value, CellHighlight.Selected);

            if (_skill != null)
            {
                MarkSkillTargeting();
                return;
            }

            // 평타 지정 중에는 이동 칸을 숨기고 사거리만 옅게 깐다.
            if (_attackPending)
            {
                foreach (Position cell in Game.GetAttackReach(_selected.Id))
                    Mark(cell, CellHighlight.AttackRange);
            }
            else
            {
                foreach (Position destination in _moveDestinations)
                    Mark(destination, CellHighlight.Move);
            }
            MarkAttackTargets();

            // 후보: 이동은 지나갈 경로와 도착 칸, 공격은 대상 칸.
            if (_actionCandidate == CandidateKind.Move && _movePreview != null)
            {
                foreach (Position step in _movePreview.Path)
                    Mark(step, CellHighlight.Path);
            }
            if (_actionCandidate != CandidateKind.None)
                Mark(_candidateCell, CellHighlight.Candidate);
        }

        /// <summary>스킬 지정 중: 지정 가능 칸, 범위(자기 지정은 자기 칸, 다 골랐으면 고른 칸, 아니면 마우스를 올린 칸 기준), 고른 칸, 밀려날 칸.</summary>
        private void MarkSkillTargeting()
        {
            bool complete = IsSkillComplete;
            if (!complete || _skill.IsSelfOnly)
            {
                // 시전자가 옮겨 갈 칸(연속 베기의 착지 칸, 수리검의 물러날 칸)은 대상 칸과 구분해 이동 칸 색으로 보인다.
                List<Position> landings = Game.GetSkillLandingCells(_selected.Id, _skill.Id, _skill.Chosen);
                foreach (Position target in _skill.Candidates)
                    Mark(target, landings.Contains(target) ? CellHighlight.Landing : CellHighlight.SkillTarget);
            }

            // 피해 범위의 기준은 첫 지정 칸이다. 후속 지정은 착지나 밀기 방향일 수 있다.
            Position? areaTarget = complete ? _skill.CommandTargets(_selected)[0] : _hoveredCell();
            if (areaTarget.HasValue && (complete || _skill.Candidates.Contains(areaTarget.Value)))
            {
                var area = Game.GetSkillArea(_selected.Id, _skill.Id, areaTarget.Value, _skill.Rotation);
                foreach (Position cell in area)
                    Mark(cell, CellHighlight.SkillArea);
                if (complete)
                    PreviewDamage(area);
            }

            foreach (Position chosen in _skill.Chosen)
                Mark(chosen, CellHighlight.SkillChosen);

            if (complete && _skill.Chosen.Count > 1)
            {
                // 첫 칸은 옮겨질 유닛의 위치다. 시전자와 다른 아군일 수 있다.
                if (_skill.Chosen.Count == 2 && State.Skills.Find(_skill.Id).Effects.Any(effect => effect is WarpUnitEffect))
                {
                    Mark(_skill.Chosen[0], CellHighlight.WarpEntry);
                    Mark(_skill.Chosen[1], CellHighlight.WarpExit);
                    return;
                }
                Position[] prior = _skill.Chosen.Take(_skill.Chosen.Count - 1).ToArray();
                Position last = _skill.LastChosen.Value;
                if (Game.GetSkillLandingCells(_selected.Id, _skill.Id, prior).Contains(last))
                    Mark(last, CellHighlight.Candidate);
            }
            MarkPushPreview(complete);
        }

        private readonly List<Unit> _previewEnemies = new List<Unit>();
        public IReadOnlyList<Unit> PreviewEnemies => _previewEnemies;
        public int PreviewEnemyCount => _previewEnemies.Count;
        public int PreviewObstacleCount { get; private set; }

        /// <summary>평타나 스킬의 기본 피해. 대상별 체력과 보호막의 감소량은 PreviewLosses.</summary>
        public int PreviewDamagePerEnemy { get; private set; }

        private void PreviewDamage(IReadOnlyList<Position> area)
        {
            var definition = State.Skills.Find(_skill.Id);
            if (definition.Effects.Count == 0)
                return;

            IReadOnlyList<Position> cells;
            switch (definition.Effects[0])
            {
                case ChainStrikeEffect chain:
                    cells = ChainStrikeTargeting.GetTargetCells(_skill.Chosen);
                    PreviewDamagePerEnemy = (cells.Count == 1 ? chain.SingleDamage : chain.MultiDamage) ?? 0;
                    break;
                case DamageEffect damage when damage.Filter == TargetFilter.Enemy:
                    cells = area;
                    PreviewDamagePerEnemy = damage.Amount ?? 0;
                    break;
                default:
                    return;
            }
            _previewEnemies.AddRange(TargetFilter.Enemy.GetUnits(State.Board, cells, _selected));
            foreach (Unit enemy in _previewEnemies)
                Mark(enemy.Position.Value, CellHighlight.SkillHit);
            foreach (Position cell in cells.Distinct())
            {
                if (ObstacleDamage.Find(State, cell) == null)
                    continue;
                PreviewObstacleCount++;
                Mark(cell, CellHighlight.SkillHit);
            }
        }

        /// <summary>
        /// 미는 스킬(자리 교정 등)의 예상 도착 칸을 표시한다: 다 골랐으면 고른 칸으로, 아니면 마지막 지정 칸에 마우스를 올렸을 때.
        /// 막혀서 밀리지 않으면 대상의 현재 칸이 표시된다. 미는 스킬이 아니면 코어가 null 을 돌려줘 아무것도 하지 않는다.
        /// </summary>
        private void MarkPushPreview(bool complete)
        {
            List<Position> targets;
            if (complete && !_skill.IsSelfOnly)
                targets = new List<Position>(_skill.Chosen);
            else
            {
                Position? hovered = _hoveredCell();
                if (!hovered.HasValue || !_skill.Candidates.Contains(hovered.Value) || _skill.Chosen.Count != _skill.TargetCount - 1)
                    return;

                targets = new List<Position>(_skill.Chosen) { hovered.Value };
            }

            Position? landing = Game.GetPushPreview(_selected.Id, _skill.Id, targets);
            if (landing.HasValue)
                Mark(landing.Value, CellHighlight.PushDestination);
        }

        /// <summary>기본 공격 사거리(옅게)와, 내 유닛이면 지금 공격할 수 있는 대상(진하게). 보고 있는 유닛이 없으면 false.</summary>
        private bool MarkAttackPreview()
        {
            Unit unit = Displayed;
            GameController game = Game;
            if (unit == null || !unit.IsPlaced || game == null)
                return false;

            Mark(unit.Position.Value, CellHighlight.Selected);
            foreach (Position cell in game.GetAttackReach(unit.Id))
                Mark(cell, CellHighlight.AttackRange);

            if (unit == _selected)
                MarkAttackTargets();

            return true;
        }

        private void MarkAttackTargets()
        {
            // 로컬 명령은 적중 연출을 기다리는 동안에도 이미 대상을 보드에서 제거할 수 있다.
            foreach (Unit target in _attackTargets)
            {
                if (target.Position is Position cell)
                    Mark(cell, CellHighlight.Attack);
            }
            foreach (Position obstacle in _attackObstacles)
            {
                if (ObstacleDamage.Find(State, obstacle) != null)
                    Mark(obstacle, CellHighlight.Attack);
            }
        }

        /// <summary>미리보기 스킬의 사거리(옅게)와, 내 유닛이면 지금 지정할 수 있는 칸(진하게). 보고 있는 유닛이 없으면 false.</summary>
        private bool MarkSkillPreview()
        {
            Unit unit = Displayed;
            GameController game = Game;
            if (unit == null || !unit.IsPlaced || game == null)
                return false;

            Mark(unit.Position.Value, CellHighlight.Selected);
            foreach (Position cell in game.GetSkillReach(unit.Id, _previewSkillId))
                Mark(cell, CellHighlight.SkillRange);

            if (unit == _selected)
            {
                foreach (Position cell in game.GetSkillTargets(unit.Id, _previewSkillId))
                    Mark(cell, CellHighlight.SkillTarget);
            }

            return true;
        }
    }
}
