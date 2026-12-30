using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;

namespace MiniChess.Client.Interaction
{
    // 하단 버튼(스킬, 평타, 회전, 확정, 취소)과 버튼에 마우스를 올린 미리보기가 부르는 것.
    public partial class BattleSelection
    {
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
            ClearPendingModes();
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
            ClearPendingModes();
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

            ClearPendingModes();
            Redraw();
            SelectionChanged?.Invoke();
        }

        /// <summary>
        /// 후보 행동을 실행한다. 보내면 후보와 지정 모드를 끝낸다(유닛 선택은 결과가 반영될 때 OnStateChanged 에서 새 상태로 다시 맞춘다).
        /// 실패하면(거부 이유는 경기 쪽이 알린다) 이동/공격/스펠 후보는 지우고, 스킬은 처음부터 다시 고르게 한다.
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
                case CandidateKind.Spell:
                    sent = _host.TryCastSpell(_spell.Chosen.ToArray());
                    break;
                default:
                    return;
            }

            if (sent)
            {
                ClearActionCandidate();
                ClearPendingModes();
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

        /// <summary>후보 행동을 취소한다(취소 버튼). 유닛 선택은 그대로 두고, 스킬/평타/스펠 지정 중이었으면 그것도 끝낸다.</summary>
        public void CancelCandidate()
        {
            if (_spell != null)
            {
                CancelSpell();
                return;
            }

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
    }
}
