using System.Collections.Generic;
using MiniChess.Client.Visuals;
using MiniChess.Core.Actions;
using MiniChess.Core.Controller;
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
                bool own = IsOperable(unit);
                bool usable = own && skill.Usable == SkillFailReason.None;
                bool active = own && _selection.PendingSkillId == skill.Id;
                _skillButtons[i].Button.interactable = own;
                // 그 유닛이 실제로 내는 AP(설치 중 포격 같은 조건부 비용, 테스트 모드의 AP 무료 포함). AP 게이지 미리보기와 같은 값이다.
                string cost = skill.Definition?.ApCost != null
                    ? HudPalette.Ap(_session.State.Rules.GetSkillCost(_session.State, unit, skill.Definition))
                    : $"{HudPalette.Diamond} ?";

                SetButton(_skillButtons[i], SkillText.Name(unit.Stats.Base.Id, skill.Id, skill.Definition), cost, usable, active);

                SetSkillIcon(_skillButtons[i], skill.Id);
            }

            FitButtonNames();
            RefreshTooltip();
        }

        /// <summary>전투 아이콘. 아직 없는 스킬은 스킬 그림을 작게 넣는다.</summary>
        private void SetSkillIcon(ActionButtonView view, string skillId)
        {
            Sprite icon = _skillDescriptions != null ? _skillDescriptions.FindBattleIcon(skillId) : null;
            if (icon != null)
            {
                view.SetIcon(icon);
                return;
            }

            float focus = 0.5f;
            Sprite art = _skillDescriptions != null ? _skillDescriptions.FindIcon(skillId, out focus) : null;
            view.SetArt(art, focus);
        }

        /// <summary>보이는 버튼의 이름 글자 크기를 가장 긴 이름이 들어가는 크기로 통일한다(버튼마다 글자 크기가 달라 보이지 않게).</summary>
        private void FitButtonNames()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)skillContainer);
            float size = _attackButton.FittingNameSize();
            foreach (ActionButtonView view in _skillButtons)
            {
                if (view.gameObject.activeSelf)
                    size = Mathf.Min(size, view.FittingNameSize());
            }

            _attackButton.SetNameSize(size);
            foreach (ActionButtonView view in _skillButtons)
                view.SetNameSize(size);
        }

        /// <summary>공격·스킬 버튼을 누를 수 있는 유닛인지: 고른 내 유닛이고 스펠 지정 중이 아니다.</summary>
        private bool IsOperable(Unit unit) => unit == _selection.Selected && !_selection.IsSpellPending;

        private void SetButton(ActionButtonView view, string label, string cost, bool usable, bool active)
        {
            view.Set(label, cost, active ? activeColor : buttonColor, active ? activeBorderColor : borderColor, usable || active ? 1f : unusableAlpha);
        }

        /// <summary>스킬 버튼 템플릿을 복제해 버튼 줄 맨 앞에 평타 버튼을 만든다(아이콘 = 기본 공격 아이콘, 글자 "공격").</summary>
        private void CreateAttackButton()
        {
            _attackButton = Instantiate(skillTemplate, skillContainer);
            _attackButton.name = "BasicAttack";
            _attackButton.transform.SetAsFirstSibling();
            _attackButton.gameObject.SetActive(true);
            _attackButton.SetIcon(_session.Content.Lobby.Characters?.BasicAttackIcon);

            _attackButton.Button.onClick.AddListener(OnAttackClicked);
            HoverRelay relay = HoverRelay.Attach(_attackButton.gameObject);
            relay.Entered += () => _selection.PreviewAttack(true);
            relay.Exited += () => _selection.PreviewAttack(false);
        }

        /// <summary>평타 버튼: 내 유닛이면 누를 수 있고, 공격할 대상이 있으면 사용 가능 색, 평타 지정 중이면 강조.</summary>
        private void RefreshAttackButton(Unit unit)
        {
            bool own = IsOperable(unit);
            GameController game = _session.Game;
            bool usable = own && (game.GetAttackTargets(unit.Id).Count > 0 || game.GetAttackableObstacles(unit.Id).Count > 0);
            bool active = own && _selection.IsAttackPending;
            _attackButton.Button.interactable = own;
            SetButton(_attackButton, "공격", HudPalette.Ap(_session.State.Rules.GetBasicAttackCost(unit.Team)), usable, active);
        }

        private void OnAttackClicked()
        {
            if (_selection.IsAttackPending)
                _selection.CancelAttack();
            else
                _selection.BeginAttack();
        }

        /// <summary>
        /// 설명 말풍선: 마우스를 올린 상태 칸 → 마우스를 올린 스펠 버튼 → 마우스를 올린 스킬 버튼 → 지정 중인 스킬 버튼 순으로 하나를 그 위에 띄운다. 설명이 없으면 숨긴다.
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

            if (_hoverSpell && TryGetSpellText(out string spellText))
            {
                _tooltip.Show((RectTransform)spellButton.transform, spellText);
                return;
            }

            int index = _hoverSkill;
            if (!IsShownSkill(index))
            {
                string pending = _selection.Displayed == _selection.Selected ? _selection.PendingSkillId : null;
                index = pending != null ? _skillIds.IndexOf(pending) : -1;
            }

            string description = IsShownSkill(index) && _skillDescriptions != null ? _skillDescriptions.Find(_skillIds[index]) : null;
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

            StatusVisual visual = _statusVisuals != null ? _statusVisuals.Find(_chipStatusIds[index]) : null;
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
    }
}
