using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Actions;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Controller;
using MiniChess.Core.State;
using TMPro;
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
                _skillButtons[i].PlaceCostOnArt();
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
                bool own = !_session.IsBusy && unit == _selection.Selected;
                bool usable = own && skill.Usable == SkillFailReason.None;
                bool active = own && _selection.PendingSkillId == skill.Id;
                _skillButtons[i].Button.interactable = own;
                // 그 유닛이 실제로 내는 AP(설치 중 포격 같은 조건부 비용, 테스트 모드의 AP 무료 포함). AP 게이지 미리보기와 같은 값이다.
                string cost = skill.Definition?.ApCost != null
                    ? HudPalette.Ap(_session.State.Rules.GetSkillCost(_session.State, unit, skill.Definition))
                    : $"{HudPalette.Diamond} ?";

                _skillButtons[i].Set(SkillText.Name(unit.Stats.Base.Id, skill.Id, skill.Definition), cost, null,
                    active ? activeColor : usable ? usableColor : unusableColor, active ? activeBorderColor : borderColor);

                float artFocus = 0.5f;
                Sprite art = _skillDescriptions != null ? _skillDescriptions.FindIcon(skill.Id, out artFocus) : null;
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
            bool own = !_session.IsBusy && unit == _selection.Selected;
            GameController game = _session.Game;
            bool usable = own && (game.GetAttackTargets(unit.Id).Count > 0 || game.GetAttackableObstacles(unit.Id).Count > 0);
            bool active = own && _selection.IsAttackPending;
            _attackButton.Button.interactable = own;
            _attackButton.Set("평타", string.Empty, _session.Content.Lobby.Characters?.BasicAttackIcon,
                active ? activeColor : usable ? usableColor : unusableColor, active ? activeBorderColor : borderColor);
        }

        private void OnAttackClicked()
        {
            if (_selection.IsAttackPending)
                _selection.CancelAttack();
            else
                _selection.BeginAttack();
        }

        // 이름과 HP를 가리지 않는 안내 줄. 보드 위에 새 패널을 얹지 않는다.
        private void BuildReadout()
        {
            var row = UiFactory.CreatePanel(content.transform, "ActionSummary", new Color32(54, 46, 75, 185));
            row.raycastTarget = false;
            row.transform.SetSiblingIndex(1);
            var layout = row.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = 76f;
            _readout = UiFactory.CreateText(row.transform, "Summary", 34f, TextAlignmentOptions.Center);
            UiFactory.Stretch(_readout.rectTransform);
            _readout.rectTransform.sizeDelta = new Vector2(-30f, -4f);
            _readout.enableWordWrapping = true;
            _readout.enableAutoSizing = true;
            _readout.fontSizeMin = 21f;
            _readout.fontSizeMax = 34f;
            _readout.color = new Color32(240, 232, 255, 255);
        }

        private string TargetPrompt()
        {
            if (_selection.IsAttackPending)
                return "공격할 적이나 장애물을 선택하세요";

            int chosen = _selection.ChosenCount;
            switch (_selection.PendingSkillId)
            {
                case AssassinPiece.ChainSlashId:
                    if (chosen == 0) return "첫 번째 대상을 고르세요";
                    return chosen == 1 ? "적을 더 고르거나 바로 착지하세요" : "착지할 칸을 고르세요";
                case AssassinPiece.ShurikenId:
                    return chosen == 0 ? "공격할 대상을 고르세요" : "물러날 칸을 고르세요";
                case SeamstressPiece.WarpId:
                    return chosen == 0 ? "이동시킬 아군을 고르세요" : "도착할 빈칸을 고르세요";
                case SculptorPiece.CorrectionId:
                    return chosen == 0 ? "밀어낼 대상을 고르세요" : "밀어낼 방향과 거리를 고르세요";
                default:
                    return _selection.TargetCount > 1 ? $"대상을 고르세요  ·  {chosen} / {_selection.TargetCount}" : "대상 칸을 고르세요";
            }
        }

        private string ActionSummary()
        {
            if (_session.IsBusy)
                return _session.IsAwaitingServer ? "서버 응답을 기다리는 중" : "행동 중";
            CandidateKind kind = _selection.Candidate;
            if (kind == CandidateKind.Skill)
            {
                int damage = _selection.PreviewDamagePerEnemy;
                int count = _selection.PreviewEnemyCount;
                int obstacles = _selection.PreviewObstacleCount;
                if (damage > 0)
                {
                    if (count + obstacles == 0)
                        return $"{CandidateLabel(kind)}  ·  범위 안에 피해 대상이 없습니다";
                    string targets = count > 0 ? $"적 {count}명" : "";
                    if (obstacles > 0)
                        targets += (count > 0 ? ", " : "") + $"장애물 {obstacles}개";
                    return $"{CandidateLabel(kind)}  ·  {targets}  ·  {(count + obstacles > 1 ? "각 " : "")}기본 피해 <color=#F8CF84>{damage}</color>";
                }
            }
            if (IsShownSkill(_hoverSkill))
                return _skillDescriptions?.Find(_skillIds[_hoverSkill]) ?? string.Empty;
            if (_selection.PendingSkillId != null)
                return _skillDescriptions?.Find(_selection.PendingSkillId) ?? CandidateLabel(CandidateKind.Skill);
            if (kind == CandidateKind.Move)
                return "표시된 경로를 따라 이동합니다";
            if (kind == CandidateKind.Attack || kind == CandidateKind.AttackObstacle || _selection.IsAttackPending)
                return "기본 공격";
            if (_selection.Selected == null)
                return "정보 보기  ·  스킬을 길게 눌러 설명을 확인하세요";
            return "이동할 칸이나 공격 대상, 스킬을 선택하세요";
        }

        private void RefreshTooltip()
        {
            // 패널 자체가 꺼지는 중(종료/씬 정리)이면 버튼의 HoverRelay.OnDisable 이 여기로 들어온다. 이때 말풍선을 켜거나 순서를 바꾸면 Unity 가 막고,
            // 꺼진 계층이라 캔버스도 찾지 못한다.
            if (_tooltip == null || !isActiveAndEnabled || _readout == null)
                return;

            _readout.text = ActionSummary();
            if (!_session.IsBusy && TryGetStatusText(_hoverChip, out string statusText))
                _tooltip.Show(Bottom, statusText);
            else
                _tooltip.Hide();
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

        /// <summary>스킬 버튼 위에서 스킬 설명과 보드 사거리 미리보기를 켜고, 나가면 끈다.</summary>
        private void OnSkillHover(int index, bool entered)
        {
            string skillId = index < _skillIds.Count ? _skillIds[index] : null;
            if (entered)
            {
                _hoverSkill = index;
                if (skillId != null && !_session.IsBusy)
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
