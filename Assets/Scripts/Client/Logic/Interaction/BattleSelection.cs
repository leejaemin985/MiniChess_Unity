using System;
using System.Collections.Generic;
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
    ///   스펠 모드: 스펠 버튼 → 대상 칸(보라) → 다 고르면 후보. 유닛이 아니라 팀이 쓰므로 고른 유닛과 무관하고, 다른 칸을 누르면 스펠 지정을 끝낸다.
    ///   후보가 있으면 하단에 취소/확정 버튼이 뜬다(UnitInfoPanel). 실제 AP 는 확정한 행동이 성공한 뒤에 차감된다.
    /// 실행 가능 여부 판정은 경기 쪽(ISelectionHost → 코어)에 맡기고, 거부 이유 표시도 그쪽이 한다.
    /// 어떤 칸을 어떤 색으로 칠할지(Highlights)까지 정하고, 입력을 받아 넘기고 보드에 그리는 일은 Unity 쪽(SelectionController)이 한다.
    /// 부분 파일: 하단 버튼(스킬, 평타, 회전, 확정, 취소)이 부르는 것은 BattleSelection.Buttons, 보드 입력과 상태 변경은 BattleSelection.Input,
    /// 팀 스펠 지정은 BattleSelection.Spell, 칠할 칸은 BattleSelection.Highlights.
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
                if (_spell != null)
                    return _spell.IsComplete ? CandidateKind.Spell : CandidateKind.None;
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
                    case CandidateKind.Spell: return _spell.ApCost;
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
                if (_spell != null)
                    return _spell.ApCost;
                if (_attackPending)
                    return BasicAttackCost;
                if (_skill != null || _previewSkillId != null)
                    return GetSkillCost(_skill?.Id ?? _previewSkillId);
                return _previewAttack ? BasicAttackCost : 0;
            }
        }

        /// <summary>PreviewApCost 를 쓸 팀(미리보는 행동의 유닛이나 스펠의 팀). 미리보기가 없으면 null.</summary>
        public Team? PreviewApTeam => PreviewApCost > 0 ? _spell?.Team ?? CostUnit?.Team : null;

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
            ClearPendingModes();
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>행동 없이 유닛 정보만 보여준다(상대 유닛, 봇 턴 중 유닛 등). 칸만 표시하고 이동/공격 범위는 그리지 않는다.</summary>
        private void Inspect(Unit unit)
        {
            _selected = null;
            _inspected = unit;
            _moveDestinations.Clear();
            _attackTargets.Clear();
            _attackObstacles.Clear();
            ClearActionCandidate();
            ClearPendingModes();

            Redraw();
            SelectionChanged?.Invoke();
        }

        private void Select(Unit unit)
        {
            _selected = unit;
            _inspected = null;
            ClearActionCandidate();
            ClearPendingModes();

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

        /// <summary>지정 모드(스킬, 평타, 스펠)를 끝낸다.</summary>
        private void ClearPendingModes()
        {
            _attackPending = false;
            _skill = null;
            _spell = null;
        }

        private int GetSkillCost(string skillId)
        {
            Unit unit = CostUnit;
            GameState state = State;
            if (skillId == null || unit == null || state == null)
                return 0;

            return state.Rules.GetSkillCost(state, unit, state.Skills.Find(skillId));
        }
    }
}
