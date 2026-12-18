using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 전투 단계의 유닛 선택과 행동 지시. 칸/대상을 클릭하면 바로 행동하지 않고 후보(Candidate)로 고른 뒤, 확정(ConfirmCandidate)해야 실행한다.
    ///   일반 모드: 클릭 → 현재 팀 유닛 선택 → 이동 가능 칸/공격 대상(적, 장애물) 하이라이트
    ///     → 이동 칸/공격 대상 클릭 시 후보로 고르고 경로(이동)·대상과 AP 비용을 보여준다. 다른 유효한 칸/대상을 누르면 후보만 바뀐다.
    ///   스킬 모드: 스킬 버튼 → 지정 가능 칸 하이라이트(마우스를 올리면 범위 미리보기) → 칸을 다 고르면 후보(범위와 비용 표시)
    ///     - 여러 칸 지정 스킬: 고른 칸을 표시하고 다음 후보를 다시 보여 준다. 다 고른 뒤 마지막 단계의 다른 칸을 누르면 마지막 칸만 바뀌고,
    ///       첫 단계의 칸을 누르면 그 칸부터 다시 고른다. 우클릭은 마지막 선택 취소.
    ///       지정 수가 바뀌는 스킬(연속 베기)은 코어가 지정 완료를 판정한다: 대상 다음에 다른 대상과 착지 칸(이동 칸 색)이 함께 보이고, 착지 칸을 고르면 끝.
    ///     - 자기 자신만 지정하는 스킬: 스킬 버튼을 누르면 바로 후보(범위 표시).
    ///     - 회전하는 범위의 스킬(기준 칸을 고정해도 회전으로 적용 칸이 달라지는 스킬): 후보의 기준 칸을 다시 누르거나, 하단 회전 버튼, PC 우클릭으로
    ///       범위를 시계 방향 90도씩 돌린다(이때 우클릭은 취소가 아니다. 취소는 다른 칸 좌클릭, 스킬 버튼, 취소 버튼). 지금 방향으로 쓸 수 없으면 확정만 막는다.
    ///   평타 모드: 평타 버튼 → 이동 칸 대신 기본 공격 사거리와 대상만 보임 → 대상(적, 장애물)을 누르면 공격 후보. 다른 칸을 누르면 평타 지정을 끝낸다.
    ///   후보가 있으면 하단에 취소/확정 버튼이 뜬다(UnitInfoPanel). 실제 AP 는 확정한 행동이 성공한 뒤에 차감된다.
    /// 실행 가능 여부 판정은 경기 쪽(ISelectionHost → 코어)에 맡기고, 거부 이유 표시도 그쪽이 한다.
    /// 어떤 칸을 어떤 색으로 칠할지(Highlights)까지 정하고, 입력을 받아 넘기고 보드에 그리는 일은 Unity 쪽(SelectionController)이 한다.
    /// </summary>
    public partial class BattleSelection
    {
        private readonly ISelectionHost _host;

        /// <summary>마우스를 올린 칸(범위 미리보기 기준). 없으면 null.</summary>
        private readonly Func<Position?> _hoveredCell;

        private Unit _selected;
        private Unit _inspected;
        private readonly List<Position> _moveDestinations = new List<Position>();
        private readonly List<Unit> _attackTargets = new List<Unit>();
        private readonly List<Position> _attackObstacles = new List<Position>();

        /// <summary>일반 모드의 후보(이동/공격/장애물 공격). 스킬 후보는 스킬 지정 상태(다 고름)로 판단한다.</summary>
        private CandidateKind _actionCandidate;
        private Position _candidateCell;
        private Unit _candidateTarget;
        private MovePreview _movePreview;

        /// <summary>평타 버튼으로 들어간 기본 공격 지정 모드(사거리와 대상만 보이고, 대상을 누르면 공격 후보).</summary>
        private bool _attackPending;
        /// <summary>평타 버튼에 마우스를 올렸다(사거리 미리보기).</summary>
        private bool _previewAttack;

        /// <summary>지정 중인 스킬. 일반 모드면 null.</summary>
        private PendingSkill _skill;
        /// <summary>마우스를 올린 스킬 버튼의 스킬(사거리 미리보기). 지정 중인 스킬이 있으면 그리지 않는다.</summary>
        private string _previewSkillId;

        public BattleSelection(ISelectionHost host, Func<Position?> hoveredCell)
        {
            _host = host;
            _hoveredCell = hoveredCell;
        }

        private GameController Game => _host.Game;
        private GameState State => _host.Game?.State;

        public Unit Selected => _selected;

        /// <summary>정보 패널에 보여줄 유닛: 선택한 유닛, 없으면 보는 중인 유닛.</summary>
        public Unit Displayed => _selected ?? _inspected;

        /// <summary>스킬 지정 중인 스킬 Id. 일반 모드면 null.</summary>
        public string PendingSkillId => _skill?.Id;

        /// <summary>평타 버튼으로 기본 공격 대상을 고르는 중인지.</summary>
        public bool IsAttackPending => _attackPending;

        /// <summary>지정 중인 스킬의 범위를 회전할 수 있는지.</summary>
        public bool CanRotatePending => _skill != null && _skill.CanRotate;

        /// <summary>확정을 기다리는 행동. 없으면 None.</summary>
        public CandidateKind Candidate
        {
            get
            {
                if (_selected == null)
                    return CandidateKind.None;
                if (_skill != null)
                    return IsSkillComplete ? CandidateKind.Skill : CandidateKind.None;
                return _actionCandidate;
            }
        }

        /// <summary>후보 행동의 AP 비용(이동은 경로 끝까지 간 비용). 후보가 없으면 0.</summary>
        public int CandidateCost
        {
            get
            {
                switch (Candidate)
                {
                    case CandidateKind.Move: return _movePreview?.Cost ?? 0;
                    case CandidateKind.Attack:
                    case CandidateKind.AttackObstacle: return BasicAttackCost;
                    case CandidateKind.Skill: return GetSkillCost(_skill.Id);
                    default: return 0;
                }
            }
        }

        /// <summary>
        /// 하단 AP 게이지에 미리 보일 비용(쓸 AP): 후보 행동 → 평타/스킬 지정 중 → 마우스를 올린 스킬/평타 버튼 순. 없으면 0.
        /// 실제 AP 는 행동이 확정된 뒤에 차감된다.
        /// </summary>
        public int PreviewApCost
        {
            get
            {
                if (Candidate != CandidateKind.None)
                    return CandidateCost;
                if (_attackPending)
                    return BasicAttackCost;
                if (_skill != null || _previewSkillId != null)
                    return GetSkillCost(_skill?.Id ?? _previewSkillId);
                return _previewAttack ? BasicAttackCost : 0;
            }
        }

        /// <summary>PreviewApCost 를 쓸 팀(미리보는 행동의 유닛 팀). 미리보기가 없으면 null.</summary>
        public Team? PreviewApTeam => PreviewApCost > 0 ? CostUnit?.Team : null;

        /// <summary>미리보는 행동의 유닛(PreviewApTeam 과 같은 기준). 테스트 규칙의 AP 무료 판정에 쓴다.</summary>
        private Unit CostUnit => Candidate != CandidateKind.None || _skill != null || _attackPending ? _selected : Displayed;

        private int BasicAttackCost
        {
            get
            {
                Unit unit = CostUnit;
                return unit != null ? State?.Rules.GetBasicAttackCost(unit.Team) ?? 0 : 0;
            }
        }

        /// <summary>후보가 있고 지금 조작할 차례인지(서버 결과 대기/행동 연출 중이 아님). 회전 버튼은 이것만 본다.</summary>
        public bool CanActOnCandidate => Candidate != CandidateKind.None && AcceptsInput(State);

        /// <summary>
        /// 지금 후보를 확정할 수 있는지: 조작할 차례이고, 스킬이면 지금 방향(회전)으로도 쓸 수 있어야 한다.
        /// 회전 가능한 스킬이 지금 방향에서 막히면 확정만 막고 회전은 열어 둔다.
        /// </summary>
        public bool CanConfirm => CanActOnCandidate && (Candidate != CandidateKind.Skill || GetCandidateSkillFailReason() == SkillFailReason.None);

        /// <summary>후보 스킬을 회전할 수 있는지(기준 칸을 고정했을 때 회전으로 적용 칸이 달라지는 스킬). 회전 버튼을 이때만 보인다.</summary>
        public bool CanRotateCandidate => Candidate == CandidateKind.Skill && _skill.CanRotate;

        /// <summary>선택 유닛, 스킬 지정 모드, 후보가 바뀌었다.</summary>
        public event Action SelectionChanged;

        /// <summary>하이라이트(Highlights)를 다시 만들었다. AP 미리보기(PreviewApCost)가 바뀌었을 수 있다.</summary>
        public event Action PreviewChanged;

        /// <summary>지정을 다 했는지(자기 지정 스킬은 늘 다 고른 것).</summary>
        private bool IsSkillComplete => _skill != null && (_skill.IsSelfOnly || (_selected != null && Game != null && _skill.IsComplete(Game, _selected)));

        public void Deselect()
        {
            _selected = null;
            _inspected = null;
            _moveDestinations.Clear();
            _attackTargets.Clear();
            _attackObstacles.Clear();
            ClearActionCandidate();
            ClearSkillMode();
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>선택한 유닛의 스킬 지정 모드로 들어간다. 사용할 수 없으면 이유를 알리고 그대로 둔다. 자기 자신만 지정하는 스킬은 바로 후보가 된다.</summary>
        public void BeginSkill(string skillId)
        {
            GameController game = Game;
            if (_selected == null || game == null)
                return;

            SkillInfo skill = game.GetSkills(_selected.Id).FirstOrDefault(info => info.Id == skillId);
            if (skill == null)
                return;

            if (skill.Usable != SkillFailReason.None)
            {
                _host.ReportFailure(FailReasonText.Describe(skill.Usable));
                return;
            }

            List<Position> targets = game.GetSkillTargets(_selected.Id, skillId);
            if (targets.Count == 0)
            {
                _host.ReportFailure(FailReasonText.Describe(SkillFailReason.InvalidTarget));
                return;
            }

            ClearActionCandidate();
            _attackPending = false;
            _skill = new PendingSkill(skill, targets);
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>
        /// 평타 버튼: 선택한 유닛의 기본 공격 지정 모드로 들어간다(이동 칸은 숨기고 사거리와 공격 대상만 보인다). 공격할 대상이 없으면 이유를 알리고 그대로 둔다.
        /// 대상(적, 장애물)을 누르면 공격 후보가 되고, 확정 버튼으로 실행한다.
        /// </summary>
        public void BeginAttack()
        {
            if (_selected == null || Game == null)
                return;

            if (_attackTargets.Count == 0 && _attackObstacles.Count == 0)
            {
                // 유닛 쪽 이유(AP, 상태이상, 이번 턴에 이미 침 등)가 먼저고, 없으면 사거리 안에 칠 대상이 없다.
                AttackFailReason reason = Game.GetBasicAttackFailReason(_selected.Id);
                _host.ReportFailure(FailReasonText.Describe(reason != AttackFailReason.None ? reason : AttackFailReason.InvalidTarget));
                return;
            }

            ClearActionCandidate();
            ClearSkillMode();
            _attackPending = true;
            Redraw();
            SelectionChanged?.Invoke();
        }

        public void CancelAttack()
        {
            if (!_attackPending)
                return;

            _attackPending = false;
            ClearActionCandidate();
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>평타 버튼에 마우스를 올렸을 때 기본 공격 사거리를 미리 그린다(on = false 면 끈다).</summary>
        public void PreviewAttack(bool on)
        {
            if (_previewAttack == on)
                return;

            _previewAttack = on;
            Redraw();
        }

        /// <summary>
        /// 보고 있는 유닛(선택 또는 정보만 보는 유닛)의 스킬 사거리를 미리 그린다(스킬 버튼에 마우스를 올렸을 때).
        /// 대상이 없거나 지금 쓸 수 없어도 사거리는 보이고, 내 유닛이면 지금 지정할 수 있는 칸을 더 진하게 그린다. 지정 중인 스킬이 있으면 그리지 않는다.
        /// </summary>
        public void PreviewSkill(string skillId)
        {
            if (_previewSkillId == skillId)
                return;

            _previewSkillId = skillId;
            Redraw();
        }

        /// <summary>skillId 미리보기를 끈다(다른 스킬로 바뀌었으면 그대로 둔다).</summary>
        public void ClearPreview(string skillId)
        {
            if (_previewSkillId != skillId)
                return;

            _previewSkillId = null;
            Redraw();
        }

        /// <summary>지정 중인 스킬의 범위를 시계 방향 90도씩 steps 번 돌린다(음수면 반시계). 회전할 수 없으면 무시.</summary>
        public void RotateSkill(int steps)
        {
            if (!CanRotatePending)
                return;

            _skill.Rotate(steps);
            Redraw();
            SelectionChanged?.Invoke();
        }

        public void CancelSkill()
        {
            if (_skill == null)
                return;

            ClearSkillMode();
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>
        /// 후보 행동을 실행한다. 보내면 후보와 지정 모드를 끝낸다(유닛 선택은 결과가 반영될 때 OnStateChanged 에서 새 상태로 다시 맞춘다).
        /// 실패하면(거부 이유는 경기 쪽이 알린다) 이동/공격 후보는 지우고, 스킬은 처음부터 다시 고르게 한다.
        /// </summary>
        public void ConfirmCandidate()
        {
            if (!CanConfirm)
                return;

            // 로컬은 보내는 동안 결과가 반영되어(OnStateChanged) 선택이 바뀔 수 있어, 보낸 후보의 종류를 먼저 잡아 둔다.
            CandidateKind kind = Candidate;
            bool sent;
            switch (kind)
            {
                case CandidateKind.Move:
                    sent = _host.TryMove(_selected, _candidateCell);
                    break;
                case CandidateKind.Attack:
                    sent = _host.TryAttack(_selected, _candidateTarget);
                    break;
                case CandidateKind.AttackObstacle:
                    sent = _host.TryAttackObstacle(_selected, _candidateCell);
                    break;
                case CandidateKind.Skill:
                    sent = _host.TryUseSkill(_selected, _skill.Id, _skill.CommandTargets(_selected), _skill.Rotation);
                    break;
                default:
                    return;
            }

            if (sent)
            {
                ClearActionCandidate();
                ClearSkillMode();
                Redraw();
                SelectionChanged?.Invoke();
            }
            else if (kind != CandidateKind.Skill)
                CancelCandidate();
            else if (_skill != null && !_skill.IsSelfOnly)
                RestartTargeting();
        }

        /// <summary>후보 스킬의 범위를 시계 방향 90도 돌린다(회전 버튼, 같은 칸 다시 탭, PC 우클릭). 회전할 수 없으면 무시.</summary>
        public void RotateCandidate()
        {
            if (CanRotateCandidate && AcceptsInput(State))
                RotateSkill(1);
        }

        /// <summary>후보 행동을 취소한다(취소 버튼). 유닛 선택은 그대로 두고, 스킬/평타 지정 중이었으면 그것도 끝낸다.</summary>
        public void CancelCandidate()
        {
            if (_skill != null)
            {
                CancelSkill();
                return;
            }

            if (_attackPending)
            {
                CancelAttack();
                return;
            }

            if (_actionCandidate == CandidateKind.None)
                return;

            ClearActionCandidate();
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>후보 스킬을 지금 방향(회전)으로 쓸 수 있는지. 후보 스킬이 없으면 None.</summary>
        private SkillFailReason GetCandidateSkillFailReason()
        {
            if (Candidate != CandidateKind.Skill || Game == null)
                return SkillFailReason.None;

            return Game.GetSkillFailReason(_selected.Id, _skill.Id, _skill.CommandTargets(_selected), _skill.Rotation);
        }

        #region Input

        /// <summary>보드 칸을 눌렀다(보드 밖이면 null).</summary>
        public void OnCellClicked(Position? clicked)
        {
            GameState state = State;

            // 배치 단계 입력은 PlacementController 가 처리한다. 경기 전(온라인 상대 대기)과 서버 결과 대기/행동 연출 중에는 무시한다.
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

            // 평타 지정 중: 공격할 수 있는 적/장애물은 공격 후보, 그 밖의 칸은 평타 지정을 끝낸다(이동하지 않는다).
            if (_attackPending)
            {
                if (occupant != null && _attackTargets.Contains(occupant))
                    SetActionCandidate(CandidateKind.Attack, clicked.Value, occupant, null);
                else if (cell.HasObstacle && _attackObstacles.Contains(clicked.Value))
                    SetActionCandidate(CandidateKind.AttackObstacle, clicked.Value, null, null);
                else
                    CancelAttack();
                return;
            }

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
                AttackFailReason reason = Game.GetAttackObstacleFailReason(_selected.Id, clicked.Value);
                if (reason == AttackFailReason.None)
                    SetActionCandidate(CandidateKind.AttackObstacle, clicked.Value, null, null);
                else
                    _host.ReportFailure(FailReasonText.Describe(reason));
                return;
            }

            // 공격 가능한 적 → 공격 후보
            if (occupant != null)
            {
                SetActionCandidate(CandidateKind.Attack, clicked.Value, occupant, null);
                return;
            }

            // 빈 칸 → 이동할 수 있으면 이동 후보(경로와 비용), 아니면 이유를 알리고 선택 해제
            MovePreview move = Game.GetMovePreview(_selected.Id, clicked.Value);
            if (move.FailReason == MoveFailReason.None)
            {
                SetActionCandidate(CandidateKind.Move, clicked.Value, null, move);
                return;
            }

            _host.ReportFailure(FailReasonText.Describe(move.FailReason));
            Deselect();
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
                // 이미 후보다. 기준 칸(자기 칸)을 다시 누르면 회전, 범위를 누르면 그대로, 다른 칸을 누르면 스킬 지정을 끝낸다.
                if (clicked == _selected.Position.Value)
                    RotateCandidate();
                else if (!_skill.SelfArea(Game, _selected).Contains(clicked))
                    CancelSkill();
                return;
            }

            if (IsSkillComplete)
            {
                OnCompleteSkillClicked(clicked);
                return;
            }

            if (!_skill.Candidates.Contains(clicked))
            {
                CancelSkill();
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
        }

        /// <summary>
        /// 다 고른 스킬(후보)에서 칸을 다시 눌렀다. 기준 칸(마지막으로 고른 칸)이면 회전, 마지막 단계의 다른 칸이면 마지막 칸만 바꾸고,
        /// 여러 칸 지정 스킬의 첫 단계 칸이면 그 칸부터 다시 고른다. 어느 쪽도 아니면 스킬 지정을 끝낸다.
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

            CancelSkill();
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

        #endregion

        /// <summary>행동 없이 유닛 정보만 보여준다(상대 유닛, 봇 턴 중 유닛 등). 칸만 표시하고 이동/공격 범위는 그리지 않는다.</summary>
        private void Inspect(Unit unit)
        {
            _selected = null;
            _inspected = unit;
            _moveDestinations.Clear();
            _attackTargets.Clear();
            _attackObstacles.Clear();
            ClearActionCandidate();
            ClearSkillMode();

            Redraw();
            SelectionChanged?.Invoke();
        }

        private void Select(Unit unit)
        {
            _selected = unit;
            _inspected = null;
            ClearActionCandidate();
            ClearSkillMode();

            GameController game = Game;
            _moveDestinations.Clear();
            _attackTargets.Clear();
            _moveDestinations.AddRange(game.GetMoveDestinations(unit.Id));
            _attackTargets.AddRange(game.GetAttackTargets(unit.Id));
            _attackObstacles.Clear();
            _attackObstacles.AddRange(game.GetAttackableObstacles(unit.Id));

            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>일반 모드의 후보(이동/공격/장애물 공격)를 고른다. 다른 후보가 있었으면 바꾼다.</summary>
        private void SetActionCandidate(CandidateKind kind, Position cell, Unit target, MovePreview move)
        {
            _actionCandidate = kind;
            _candidateCell = cell;
            _candidateTarget = target;
            _movePreview = move;
            Redraw();
            SelectionChanged?.Invoke();
        }

        private void ClearActionCandidate()
        {
            _actionCandidate = CandidateKind.None;
            _candidateTarget = null;
            _movePreview = null;
        }

        /// <summary>지정 모드(스킬, 평타)를 끝낸다.</summary>
        private void ClearSkillMode()
        {
            _attackPending = false;
            _skill = null;
        }

        private int GetSkillCost(string skillId)
        {
            Unit unit = CostUnit;
            GameState state = State;
            if (skillId == null || unit == null || state == null)
                return 0;

            return state.Rules.GetSkillCost(unit.Team, state.Skills.Find(skillId));
        }
    }
}
