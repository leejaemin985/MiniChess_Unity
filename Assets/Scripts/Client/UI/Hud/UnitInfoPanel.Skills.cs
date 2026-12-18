using System.Collections.Generic;
using MiniChess.Client.Visuals;
using MiniChess.Core.Actions;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills;
using MiniChess.Core.State;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    // 스킬과 평타 버튼: 비용과 쓸 수 있는지 표시, 누르면 선택 모델에 넘기기, 마우스를 올리면 사거리 미리보기와 툴팁.
    public partial class UnitInfoPanel
    {
        private void RefreshSkills(Unit unit)
        {
            List<SkillInfo> skills = _session.Game.GetSkills(unit.Id);
            // 평타 버튼이 늘 있으므로 스킬이 없어도 버튼 줄을 보인다.
            if (skillSection != null)
                skillSection.SetActive(true);
            RefreshAttackButton(unit);

            int before = _skillButtons.Count;
            Ensure(_skillButtons, skillTemplate, skillContainer, skills.Count);
            for (int i = before; i < _skillButtons.Count; i++)
            {
                int index = i;
                _skillButtons[i].Button.onClick.AddListener(() => OnSkillClicked(index));
                HoverRelay relay = HoverRelay.Attach(_skillButtons[i].gameObject);
                relay.Entered += () => OnSkillHover(index, true);
                relay.Exited += () => OnSkillHover(index, false);
                _skillIds.Add(null);
            }

            for (int i = 0; i < _skillButtons.Count; i++)
            {
                bool used = i < skills.Count;
                _skillButtons[i].gameObject.SetActive(used);
                _skillIds[i] = used ? skills[i].Id : null;
                if (!used)
                    continue;

                SkillInfo skill = skills[i];
                // 정보만 보는 유닛(상대 등)의 스킬은 보여주기만 하고 누를 수 없다.
                bool own = unit == _selection.Selected;
                bool usable = own && skill.Usable == SkillFailReason.None;
                bool active = own && _selection.PendingSkillId == skill.Id;
                _skillButtons[i].Button.interactable = own;
                // 실제로 내는 AP(테스트 모드의 AP 무료 포함). AP 게이지 미리보기와 같은 값이다.
                string cost = skill.Definition?.ApCost != null
                    ? HudPalette.Ap(_session.State.Rules.GetSkillCost(unit.Team, skill.Definition))
                    : $"{HudPalette.Diamond} ?";

                _skillButtons[i].Set(DisplayName(unit, skill.Id, skill.Definition), cost, null,
                    active ? activeColor : usable ? usableColor : unusableColor, active ? activeBorderColor : borderColor);

                float artFocus = 0.5f;
                Sprite art = skillDescriptions != null ? skillDescriptions.FindIcon(skill.Id, out artFocus) : null;
                _skillButtons[i].SetArt(art, artFocus, usable || active ? Color.white : unusableArtColor);
            }

            RefreshTooltip();
        }

        /// <summary>스킬 버튼 템플릿을 복제해 버튼 줄 맨 앞에 평타 버튼을 만든다(아이콘 = 기본 공격 아이콘, 글자 "평타").</summary>
        private void CreateAttackButton()
        {
            _attackButton = Instantiate(skillTemplate, skillContainer);
            _attackButton.name = "BasicAttack";
            _attackButton.transform.SetAsFirstSibling();
            _attackButton.gameObject.SetActive(true);
            var size = _attackButton.GetComponent<LayoutElement>();
            if (size != null && attackButtonWidth > 0f)
                size.minWidth = size.preferredWidth = attackButtonWidth;
            _attackButton.SetArt(null, 0.5f, Color.white);

            _attackButton.Button.onClick.AddListener(OnAttackClicked);
            HoverRelay relay = HoverRelay.Attach(_attackButton.gameObject);
            relay.Entered += () => _selection.PreviewAttack(true);
            relay.Exited += () => _selection.PreviewAttack(false);
        }

        /// <summary>평타 버튼: 내 유닛이면 누를 수 있고, 공격할 대상이 있으면 사용 가능 색, 평타 지정 중이면 강조. 비용은 AP 게이지 미리보기로 보인다.</summary>
        private void RefreshAttackButton(Unit unit)
        {
            bool own = unit == _selection.Selected;
            GameController game = _session.Game;
            bool usable = own && (game.GetAttackTargets(unit.Id).Count > 0 || game.GetAttackableObstacles(unit.Id).Count > 0);
            bool active = own && _selection.IsAttackPending;
            _attackButton.Button.interactable = own;
            _attackButton.Set("평타", string.Empty, _session.CharacterVisuals?.BasicAttackIcon,
                active ? activeColor : usable ? usableColor : unusableColor, active ? activeBorderColor : borderColor);
        }

        private void OnAttackClicked()
        {
            if (_selection.IsAttackPending)
                _selection.CancelAttack();
            else
                _selection.BeginAttack();
        }

        /// <summary>
        /// 설명 말풍선: 마우스를 올린 상태 칸 → 마우스를 올린 스킬 버튼 → 지정 중인 스킬 버튼 순으로 하나를 그 위에 띄운다. 설명이 없으면 숨긴다.
        /// </summary>
        private void RefreshTooltip()
        {
            // 패널 자체가 꺼지는 중(종료/씬 정리)이면 버튼의 HoverRelay.OnDisable 이 여기로 들어온다. 이때 말풍선을 켜거나 순서를 바꾸면 Unity 가 막고,
            // 꺼진 계층이라 캔버스도 찾지 못한다.
            if (_tooltip == null || !isActiveAndEnabled)
                return;

            if (TryGetStatusText(_hoverChip, out string statusText))
            {
                _tooltip.Show((RectTransform)_chips[_hoverChip].transform, statusText);
                return;
            }

            int index = _hoverSkill;
            if (!IsShownSkill(index))
            {
                string pending = _selection.Displayed == _selection.Selected ? _selection.PendingSkillId : null;
                index = pending != null ? _skillIds.IndexOf(pending) : -1;
            }

            string description = IsShownSkill(index) && skillDescriptions != null ? skillDescriptions.Find(_skillIds[index]) : null;
            if (description == null)
            {
                _tooltip.Hide();
                return;
            }

            _tooltip.Show((RectTransform)_skillButtons[index].transform, description);
        }

        private bool IsShownSkill(int index) =>
            index >= 0 && index < _skillButtons.Count && _skillIds[index] != null && _skillButtons[index].gameObject.activeInHierarchy;

        /// <summary>상태 칸의 말풍선 글: 상태 색 이름 + 설명. 설명이 없으면 false.</summary>
        private bool TryGetStatusText(int index, out string text)
        {
            text = null;
            if (index < 0 || index >= _chips.Count || _chipStatusIds[index] == null || !_chips[index].gameObject.activeInHierarchy)
                return false;

            StatusVisual visual = statusVisuals != null ? statusVisuals.Find(_chipStatusIds[index]) : null;
            if (visual == null || string.IsNullOrWhiteSpace(visual.Description))
                return false;

            text = $"<color=#{ColorUtility.ToHtmlStringRGB(visual.Color)}>{visual.DisplayName}</color>  {visual.Description}";
            return true;
        }

        /// <summary>스킬 버튼에 마우스가 올라오면 설명 말풍선과 보드 사거리 미리보기를 켜고, 나가면 끈다.</summary>
        private void OnSkillHover(int index, bool entered)
        {
            string skillId = index < _skillIds.Count ? _skillIds[index] : null;
            if (entered)
            {
                _hoverSkill = index;
                if (skillId != null)
                    _selection.PreviewSkill(skillId);
            }
            else
            {
                if (_hoverSkill == index)
                    _hoverSkill = -1;
                if (skillId != null)
                    _selection.ClearPreview(skillId);
            }

            RefreshTooltip();
        }

        private void OnSkillClicked(int index)
        {
            string skillId = _skillIds[index];
            if (skillId == null)
                return;

            if (_selection.PendingSkillId == skillId)
                _selection.CancelSkill();
            else
                _selection.BeginSkill(skillId);
        }

        /// <summary>스킬 정의의 이름(예: "강타"). 정의가 없으면 Id 에서 캐릭터 접두어를 뗀 것.</summary>
        private static string DisplayName(Unit unit, string skillId, SkillDefinition definition)
        {
            if (!string.IsNullOrEmpty(definition?.Name))
                return definition.Name;

            string prefix = unit.Stats.Base.Id + "_";
            return skillId.StartsWith(prefix) ? skillId.Substring(prefix.Length) : skillId;
        }
    }
}
