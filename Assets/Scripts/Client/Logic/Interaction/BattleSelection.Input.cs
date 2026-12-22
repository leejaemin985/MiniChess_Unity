using System.Linq;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    // 보드 입력(칸 클릭, 취소, 마우스를 올린 칸, 겹친 탭)과 경기 상태가 바뀌었을 때 선택 다시 맞추기.
    public partial class BattleSelection
    {
        /// <summary>보드 칸을 눌렀다(보드 밖이면 null).</summary>
        public void OnCellClicked(Position? clicked)
        {
            GameState state = State;

            // 배치 단계 입력은 PlacementDraft 가 처리한다. 경기 전(온라인 상대 대기)과 서버 결과 대기/행동 연출 중에는 무시한다.
            if (state == null || state.Phase == GamePhase.Setup || _host.IsBusy)
                return;

            // 이 화면에서 조작하지 않는 팀(봇, 온라인 상대)의 턴에는 유닛 정보 보기만 된다.
            if (!AcceptsInput(state))
            {
                Unit unit = clicked.HasValue ? state.Board.GetCell(clicked.Value).Occupant : null;
                if (unit != null)
                    Inspect(unit);
                else
                    Deselect();
                return;
            }

            if (!clicked.HasValue && _skill != null && !state.IsGameOver)
                return;

            if (state.IsGameOver || !clicked.HasValue)
            {
                Deselect();
                return;
            }

            if (_skill != null)
            {
                OnSkillTargetClicked(clicked.Value);
                return;
            }

            BoardCell cell = state.Board.GetCell(clicked.Value);
            Unit occupant = cell.Occupant;

            // 아군 클릭 → 선택 전환
            if (occupant != null && occupant.Team == state.CurrentTeam)
            {
                Select(occupant);
                return;
            }

            if (_attackPending)
                OnAttackTargetClicked(clicked.Value, cell, occupant);
            else
                OnActionTargetClicked(clicked.Value, cell, occupant);
        }

        /// <summary>평타 지정 중: 공격할 수 있는 적/장애물은 공격 후보, 그 밖의 칸은 평타 지정을 끝낸다(이동하지 않는다).</summary>
        private void OnAttackTargetClicked(Position clicked, BoardCell cell, Unit occupant)
        {
            if (occupant != null && _attackTargets.Contains(occupant))
                SetActionCandidate(CandidateKind.Attack, clicked, occupant, null);
            else if (cell.HasObstacle && _attackObstacles.Contains(clicked))
                SetActionCandidate(CandidateKind.AttackObstacle, clicked, null, null);
            else
                CancelAttack();
        }

        /// <summary>일반 모드에서 아군이 아닌 칸을 눌렀다: 상대 유닛, 장애물, 빈 칸에 따라 공격/이동 후보를 고르거나 정보 보기, 이유 알리기.</summary>
        private void OnActionTargetClicked(Position clicked, BoardCell cell, Unit occupant)
        {
            // 상대 유닛 클릭 → 지금 공격할 수 있으면 공격 후보, 아니면(선택 없음/사거리 밖 등) 정보 보기
            if (occupant != null && !(_selected != null && _attackTargets.Contains(occupant)))
            {
                Inspect(occupant);
                return;
            }

            if (_selected == null || cell.IsWall)
            {
                Deselect();
                return;
            }

            // 장애물 클릭 → 공격할 수 있으면 공격 후보. 아니면 칠 수 없는 이유를 알린다(선택은 유지).
            if (cell.HasObstacle)
            {
                AttackFailReason reason = Game.GetAttackObstacleFailReason(_selected.Id, clicked);
                if (reason == AttackFailReason.None)
                    SetActionCandidate(CandidateKind.AttackObstacle, clicked, null, null);
                else
                {
                    CancelCandidate();
                    _host.ReportFailure(FailReasonText.Describe(reason));
                }
                return;
            }

            // 공격 가능한 적 → 공격 후보
            if (occupant != null)
            {
                SetActionCandidate(CandidateKind.Attack, clicked, occupant, null);
                return;
            }

            // 빈 칸 → 이동할 수 있으면 이동 후보(경로와 비용), 아니면 다시 고르도록 선택 유지
            MovePreview move = Game.GetMovePreview(_selected.Id, clicked);
            if (move.FailReason == MoveFailReason.None)
            {
                SetActionCandidate(CandidateKind.Move, clicked, null, move);
                return;
            }

            CancelCandidate();
            _host.ReportFailure(FailReasonText.Describe(move.FailReason));
        }

        /// <summary>취소 입력(PC 우클릭): 회전하는 스킬이면 회전, 아니면 마지막 지정 → 지정 모드 → 후보 → 선택 순으로 하나씩 되돌린다.</summary>
        public void OnCancelClicked()
        {
            if (!AcceptsInput(State))
                return;

            // 회전하는 범위의 스킬을 지정 중이면 우클릭은 회전이다.
            if (CanRotatePending)
            {
                RotateSkill(1);
                return;
            }

            StepBack();
        }

        /// <summary>터치의 뒤로는 범위를 돌리지 않고 가장 최근의 지정만 되돌린다.</summary>
        public void StepBack()
        {
            if (!AcceptsInput(State))
                return;

            if (_skill != null && _skill.Chosen.Count > 0)
            {
                _skill.RemoveLast();
                RefreshCandidates();
                SelectionChanged?.Invoke();
            }
            else if (_skill != null)
                CancelSkill();
            else if (_attackPending && _actionCandidate != CandidateKind.None)
            {
                // 평타 후보만 지우고 대상 고르기로 돌아간다.
                ClearActionCandidate();
                Redraw();
                SelectionChanged?.Invoke();
            }
            else if (_actionCandidate != CandidateKind.None || _attackPending)
                CancelCandidate();
            else
                Deselect();
        }

        /// <summary>마우스를 올린 칸이 바뀌었다. 지정 중인 스킬의 범위와 밀기 미리보기를 다시 그린다.</summary>
        public void OnHoverChanged(Position? hovered)
        {
            if (_skill != null && !IsSkillComplete)
                Redraw();
        }

        /// <summary>
        /// 탭이 유닛 몸통(unitCell)과 그 뒤 바닥 칸(floorCell)에 함께 걸렸을 때 쓸 칸(BoardInput.ResolveOverlap).
        /// 유닛이 지금 행동 대상이면 유닛, 아니면 바닥 칸이 행동 대상일 때 바닥, 둘 다 아니면 유닛(선택/정보 보기).
        /// 예: 선택한 유닛 자신이나 공격할 수 없는 적의 머리가 이동 칸을 가리면 이동 칸이 눌린다.
        /// </summary>
        public Position ResolveOverlap(Position unitCell, Position floorCell)
        {
            if (IsActionable(unitCell, isUnit: true))
                return unitCell;
            if (IsActionable(floorCell, isUnit: false))
                return floorCell;
            return unitCell;
        }

        /// <summary>행동 성공/턴 종료/새 경기 후(경기 쪽의 StateChanged) 선택을 현재 상태에 맞춘다. 스킬 지정 모드와 후보는 끝낸다.</summary>
        public void OnStateChanged()
        {
            GameState state = State;

            // 온라인은 상태가 바뀔 때마다 경기를 새로 만든다(서버 스냅샷 복원). 붙잡고 있던 유닛을 같은 Id 의 새 객체로 바꾼다.
            _selected = _selected != null ? state?.FindUnit(_selected.Id) : null;
            _inspected = _inspected != null ? state?.FindUnit(_inspected.Id) : null;

            Unit unit = _selected;
            ClearActionCandidate();
            ClearSkillMode();

            if (unit == null || !unit.IsPlaced || state.IsGameOver || unit.Team != state.CurrentTeam)
            {
                // 보던 유닛은 살아 있으면 계속 보여준다(봇 턴 동안 지켜보기 등).
                Unit inspected = _inspected;
                Deselect();
                if (inspected != null && inspected.IsPlaced && state != null && !state.IsGameOver)
                    Inspect(inspected);
                return;
            }

            Select(unit);
        }

        private void OnSkillTargetClicked(Position clicked)
        {
            if (_skill.IsSelfOnly)
            {
                // 자기 칸은 회전, 잘못 누른 칸은 이전 지정을 유지한다.
                if (clicked == _selected.Position.Value)
                    RotateCandidate();
                else if (!_skill.SelfArea(Game, _selected).Contains(clicked))
                    ReportInvalidTarget();
                return;
            }

            if (IsSkillComplete)
            {
                OnCompleteSkillClicked(clicked);
                return;
            }

            if (!_skill.Candidates.Contains(clicked))
            {
                ReportInvalidTarget();
                return;
            }

            _skill.Choose(clicked);
            if (IsSkillComplete)
            {
                // 다 골랐다: 후보(범위/비용 표시). 실행은 확정 버튼으로.
                Redraw();
                SelectionChanged?.Invoke();
                return;
            }

            RefreshCandidates();
            SelectionChanged?.Invoke();
        }

        private void ReportInvalidTarget() =>
            _host.ReportFailure(FailReasonText.Describe(SkillFailReason.InvalidTarget));

        /// <summary>
        /// 다 고른 스킬(후보)에서 칸을 다시 눌렀다. 기준 칸(마지막으로 고른 칸)이면 회전, 마지막 단계의 다른 칸이면 마지막 칸만 바꾸고,
        /// 여러 칸 지정 스킬의 첫 단계 칸이면 그 칸부터 다시 고른다. 어느 쪽도 아니면 지정을 유지한다.
        /// </summary>
        private void OnCompleteSkillClicked(Position clicked)
        {
            // 기준 칸(마지막으로 고른 칸)을 다시 누르면 범위를 돌린다(모바일은 우클릭이 없다). 회전하지 않는 스킬은 그대로.
            if (clicked == _skill.LastChosen)
            {
                RotateCandidate();
                return;
            }

            if (_skill.Candidates.Contains(clicked))
            {
                // 지정 수가 바뀌는 스킬은 마지막 칸을 바꾸면 지정이 다시 이어질 수 있다(연속 베기: 착지 칸 → 두 번째 대상).
                _skill.ReplaceLast(clicked);
                if (IsSkillComplete)
                    Redraw();
                else
                    RefreshCandidates();
                SelectionChanged?.Invoke();
                return;
            }

            if (_skill.IsFirstStepCell(Game, _selected, clicked))
            {
                _skill.RestartFrom(clicked);
                RefreshCandidates();
                SelectionChanged?.Invoke();
                return;
            }

            ReportInvalidTarget();
        }

        /// <summary>고른 칸 기준으로 다음 후보를 다시 구한다. 후보가 없으면 이유를 알리고 스킬 지정을 끝낸다.</summary>
        private void RefreshCandidates()
        {
            if (!_skill.RefreshCandidates(Game, _selected))
            {
                _host.ReportFailure(FailReasonText.Describe(SkillFailReason.InvalidTarget));
                CancelSkill();
                return;
            }

            Redraw();
        }

        private void RestartTargeting()
        {
            _skill.ClearChosen();
            RefreshCandidates();
            SelectionChanged?.Invoke();
        }

        /// <summary>
        /// 지금 누르면 행동(후보 고르기, 지정, 다른 아군 선택)이 되는 칸인지. 선택한 유닛이 없거나 조작할 차례가 아니면 어느 칸도 아니다.
        /// isUnit 이면 그 칸의 유닛을 누른 것: 다른 아군은 선택 전환 대상이다(선택한 유닛 자신은 아니다).
        /// </summary>
        private bool IsActionable(Position cell, bool isUnit)
        {
            GameState state = State;
            if (!AcceptsInput(state) || state.IsGameOver || _selected == null || !_selected.IsPlaced)
                return false;

            if (_skill != null)
            {
                if (_skill.IsSelfOnly)
                    return cell == _selected.Position.Value || _skill.SelfArea(Game, _selected).Contains(cell);
                if (_skill.Candidates.Contains(cell))
                    return true;
                return IsSkillComplete && _skill.IsFirstStepCell(Game, _selected, cell);
            }

            bool attackable = _attackTargets.Exists(target => target.Position == cell) || _attackObstacles.Contains(cell);
            if (_attackPending || attackable)
                return attackable;

            if (isUnit)
            {
                Unit occupant = state.Board.GetCell(cell).Occupant;
                return occupant != null && occupant.Team == state.CurrentTeam && occupant != _selected;
            }

            return _moveDestinations.Contains(cell);
        }

        /// <summary>
        /// 사람이 조작할 차례인지. 배치 단계, 이 화면에서 조작하지 않는 팀(봇, 온라인 상대)의 턴,
        /// 서버 결과를 기다리거나 행동을 연출하는 중에는 입력을 받지 않는다.
        /// </summary>
        private bool AcceptsInput(GameState state)
        {
            if (state == null || state.Phase == GamePhase.Setup || _host.IsBusy)
                return false;
            return !(state.Phase == GamePhase.Battle && !_host.IsLocallyControlled(state.CurrentTeam));
        }
    }
}
