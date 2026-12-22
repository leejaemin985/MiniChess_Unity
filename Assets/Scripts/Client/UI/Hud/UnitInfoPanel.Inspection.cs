using System.Collections.Generic;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Actions;
using MiniChess.Core.Controller;
using MiniChess.Core.State;
using MiniChess.Core.Statuses;
using UnityEngine;

namespace MiniChess.Client.UI
{
    // 길게 누르면 설명과 사거리를 고정한다. 이미 조준 중이면 보드와 AP는 원래 행동을 우선한다.
    public partial class UnitInfoPanel
    {
        private readonly List<HoverRelay> _pressRelays = new List<HoverRelay>();
        private string _pinnedSkillId;
        private bool _pinnedAttack;

        private void BindSkillPress(HoverRelay relay, int index)
        {
            _pressRelays.Add(relay);
            relay.Held += () => InspectAction(index);
        }

        private void BindStatusPress(HoverRelay relay, int index)
        {
            _pressRelays.Add(relay);
            relay.Tapped += () => ShowStatus(index, true);
            relay.Held += () => ShowStatus(index, true);
        }

        // 유닛이나 턴이 바뀌는 동안 누르고 있던 자리의 새 스킬이 선택되지 않게 한다.
        private void ResetInspection()
        {
            foreach (HoverRelay relay in _pressRelays)
                relay.CancelPress();
            if (_tooltip.IsPinned)
                _tooltip.Hide();
        }

        private void InspectAction(int index)
        {
            Unit unit = _selection.Displayed;
            if (unit == null || _session.IsBusy || _tooltip.IsPinned || !content.activeInHierarchy)
                return;

            if (index < 0)
            {
                InspectAttack(unit);
                return;
            }

            if (!IsShownSkill(index))
                return;

            GameController game = _session.Game;
            SkillInfo skill = game.GetSkills(unit.Id).Find(item => item.Id == _skillIds[index]);
            if (skill == null)
                return;

            string title = SkillText.Name(unit.Stats.Base.Id, skill.Id, skill.Definition);
            if (skill.Definition?.ApCost != null)
                title += CostLabel(_session.State.Rules.GetSkillCost(_session.State, unit, skill.Definition));
            if (skill.CanRotate)
                title += "   <size=75%><color=#DED6ED>회전 가능</color></size>";

            string reason = null;
            if (unit == _selection.Selected)
            {
                if (skill.Usable != SkillFailReason.None)
                    reason = FailReasonText.Describe(skill.Usable);
                else if (game.GetSkillTargets(unit.Id, skill.Id).Count == 0)
                    reason = "지금 지정할 수 있는 대상이 없습니다";
            }

            _pinnedSkillId = skill.Id;
            _selection.PreviewSkill(skill.Id);
            Pin(title, _skillDescriptions?.Find(skill.Id) ?? ShortName(unit),
                _skillDescriptions?.FindIcon(skill.Id, out _), Color.white, reason);
        }

        private void InspectAttack(Unit unit)
        {
            GameController game = _session.Game;
            string reason = null;
            if (unit == _selection.Selected)
            {
                AttackFailReason unavailable = game.GetBasicAttackFailReason(unit.Id);
                if (unavailable != AttackFailReason.None)
                    reason = FailReasonText.Describe(unavailable);
                else if (game.GetAttackTargets(unit.Id).Count == 0 && game.GetAttackableObstacles(unit.Id).Count == 0)
                    reason = "사거리 안에 공격할 대상이 없습니다";
            }

            _pinnedAttack = true;
            _selection.PreviewAttack(true);
            string title = "기본 공격" + CostLabel(_session.State.Rules.GetBasicAttackCost(unit.Team));
            string body = $"공격력 {unit.Stats.Attack}   ·   사거리 {unit.Stats.AttackRange}칸   ·   적 또는 장애물";
            Pin(title, body, _session.Content.Lobby.Characters?.BasicAttackIcon, Color.white, reason);
        }

        private static string CostLabel(int cost) => $"   <size=82%><color=#CCB4FF>{cost} AP</color></size>";

        private bool ShowStatus(int index, bool pin)
        {
            Unit unit = _selection.Displayed;
            if (_session.IsBusy || _tooltip.IsPinned || unit == null || index < 0 || index >= unit.Statuses.Count ||
                index >= _chipStatusIds.Count || _chipStatusIds[index] == null || !_chips[index].gameObject.activeInHierarchy)
                return false;

            StatusEffect status = unit.Statuses[index];
            StatusVisual visual = _statusVisuals?.Find(_chipStatusIds[index]);
            if (visual == null || visual.StatusId != status.Definition.Id || string.IsNullOrWhiteSpace(visual.Description))
                return false;

            string title = $"<color=#{ColorUtility.ToHtmlStringRGB(visual.Color)}>{visual.DisplayName}</color>";
            if (!status.Definition.IsPermanent)
                title += $"   <size=80%><color=#DED6ED>남은 횟수  {status.Remaining}</color></size>";

            if (pin)
                Pin(title, visual.Description, visual.Icon, visual.Color, null);
            else
                _tooltip.Show(Bottom, title, visual.Description, visual.Icon, visual.Color);
            return true;
        }

        private void Pin(string title, string body, Sprite icon, Color tint, string reason)
        {
            _hoverSkill = _hoverChip = -1;
            _readout.text = IsTargeting || _selection.Candidate != CandidateKind.None
                ? "선택 유지 중   ·   화면을 탭해 설명 닫기"
                : "화면을 탭해 설명 닫기";
            _tooltip.Show(Bottom, title, body, icon, tint, reason, CloseInspection);
        }

        private void CloseInspection()
        {
            if (_pinnedSkillId != null)
                _selection.ClearPreview(_pinnedSkillId);
            if (_pinnedAttack)
                _selection.PreviewAttack(false);
            _pinnedSkillId = null;
            _pinnedAttack = false;
            if (content.activeInHierarchy)
                _readout.text = ActionSummary();
        }
    }
}
