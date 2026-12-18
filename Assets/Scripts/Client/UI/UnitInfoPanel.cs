using System;
using System.Collections.Generic;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills;
using MiniChess.Core.State;
using MiniChess.Core.Statuses;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 화면 아래 유닛 정보 패널(프리팹). 선택한 유닛, 없으면 정보만 보는 유닛(상대 유닛 등)을 보여준다: 얼굴, 이름, HP, 보호막, 상태효과, 스킬 버튼.
    /// 모양은 프리팹(Resources/UI/UnitInfoPanel)에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// 상태 칸은 상태 칸 프리팹, 스킬 버튼은 템플릿(비활성 자식)을 복제해 만든다. 유닛을 고르지 않았으면 Content 를 숨긴다.
    /// 스킬 버튼을 누르면 스킬 지정 모드로 들어가고, 다시 누르면 취소한다(사용 불가면 이유가 토스트로 뜬다).
    /// 스킬 버튼이나 상태 칸에 마우스를 올리면 그 위에 짧은 설명 말풍선을 띄운다(스킬: SkillDescriptionCatalog, 상태: StatusVisual 설명).
    /// 마우스를 올린 것이 없으면 지정 중인 스킬 버튼 위에 띄운다. 누를 수 없는 스킬(상대 유닛, 대상 없음)도 마우스를 올리면 볼 수 있다.
    /// 스킬 버튼에 마우스를 올리면 보드에 그 스킬의 사거리도 미리 그린다(SelectionController.PreviewSkill).
    /// </summary>
    public class UnitInfoPanel : MonoBehaviour
    {
        public const string ResourcePath = "UI/UnitInfoPanel";
        public const string StatusChipPrefabPath = "UI/StatusChip";

        [Tooltip("하단 HUD 바탕. 전투 중에만 보인다(배치 단계는 배치 패널이 아래를 쓴다).")]
        [SerializeField] private GameObject bottom;
        [Tooltip("팀 공용 AP 게이지. 유닛 선택과 상관없이 같은 자리에 보인다.")]
        [SerializeField] private ApGaugeView apGauge;
        [Tooltip("유닛을 골랐을 때만 보이는 부분.")]
        [SerializeField] private GameObject content;

        [Header("Confirm (확정 전 후보가 있을 때만)")]
        [SerializeField] private GameObject confirmBar;
        [SerializeField] private Button cancelButton;
        [Tooltip("회전 가능한 스킬 후보일 때만 취소와 확정 사이에 보인다. 숨으면 확정 버튼이 그 자리까지 왼쪽으로 넓어진다(취소 자리/폭, 확정 오른쪽 끝/높이는 그대로).")]
        [SerializeField] private Button rotateButton;
        [SerializeField] private Button confirmButton;
        [Tooltip("\"돌진 확정 · ◆ 3\".")]
        [SerializeField] private TMP_Text confirmText;

        [Header("Unit")]
        [SerializeField] private Image portrait;
        [Tooltip("팀 색으로 칠할 얼굴 테두리/배경. 비워도 된다.")]
        [SerializeField] private Image portraitFrame;
        [Tooltip("얼굴 데이터가 없을 때 보일 자리 표시. 비워도 된다.")]
        [SerializeField] private GameObject portraitPlaceholder;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text hpText;
        [Tooltip("HP 비율만큼 가로로 채워지는 막대(앵커로 늘린다).")]
        [SerializeField] private RectTransform hpFill;

        [Header("Shield")]
        [Tooltip("보호막 양만큼 HP 막대 왼쪽부터 덮는 막대(앵커로 늘린다). 비율 기준은 최대 HP.")]
        [SerializeField] private RectTransform shieldFill;
        [Tooltip("보호막이 있을 때만 보이는 아이콘+숫자 묶음.")]
        [SerializeField] private GameObject shieldGroup;
        [SerializeField] private TMP_Text shieldText;

        [Header("Statuses")]
        [SerializeField] private Transform statusContainer;
        [Tooltip("상태 칸 프리팹. 비우면 Resources/UI/StatusChip 을 불러온다.")]
        [SerializeField] private StatusChipView statusChipPrefab;
        [Tooltip("상태 이름/색/아이콘. 비우면 Resources/StatusVisualCatalog 를 불러온다.")]
        [SerializeField] private StatusVisualCatalog statusVisuals;
        [Tooltip("표시 데이터가 없는 상태의 색.")]
        [SerializeField] private Color fallbackStatusColor = new Color(1f, 0.82f, 0.3f);

        [Header("Skills")]
        [SerializeField] private Transform skillContainer;
        [SerializeField] private SkillButtonView skillTemplate;
        [Tooltip("스킬이 없으면 숨길 구분선 등. 비워도 된다.")]
        [SerializeField] private GameObject skillSection;
        [SerializeField] private Color usableColor = new Color(0.2f, 0.25f, 0.35f, 1f);
        [SerializeField] private Color unusableColor = new Color(0.16f, 0.17f, 0.2f, 0.8f);
        [SerializeField] private Color activeColor = new Color(0.95f, 0.55f, 0.1f, 1f);
        [Tooltip("스킬 버튼 테두리: 평소 / 지정 중.")]
        [SerializeField] private Color borderColor = new Color(1f, 1f, 1f, 0.12f);
        [SerializeField] private Color activeBorderColor = new Color(0.95f, 0.75f, 0.35f, 1f);
        [Tooltip("사용할 수 없는 스킬(AP 부족 등, 정보만 보는 유닛의 스킬 포함) 그림에 곱할 색(어둡게).")]
        [SerializeField] private Color unusableArtColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        [Tooltip("스킬 설명(지정 중인 스킬 버튼 위 말풍선)과 스킬 그림. 비우면 Resources/SkillDescriptionCatalog 를 불러온다.")]
        [SerializeField] private SkillDescriptionCatalog skillDescriptions;
        [Tooltip("평타 버튼 폭. 0 이면 스킬 버튼과 같은 폭(템플릿의 LayoutElement).")]
        [SerializeField, Min(0f)] private float attackButtonWidth;

        private GameSession _session;
        private SelectionController _selection;
        private Func<Team, Color> _teamColor;

        private readonly List<StatusChipView> _chips = new List<StatusChipView>();
        private readonly List<SkillButtonView> _skillButtons = new List<SkillButtonView>();
        private readonly List<string> _skillIds = new List<string>();
        private readonly List<string> _chipStatusIds = new List<string>();
        /// <summary>스킬 버튼 줄 맨 앞의 평타(기본 공격) 버튼. 스킬 버튼 템플릿을 복제해 만든다.</summary>
        private SkillButtonView _attackButton;
        private InfoBubbleView _tooltip;
        /// <summary>마우스가 올라와 있는 스킬 버튼/상태 칸 순번. 없으면 -1.</summary>
        private int _hoverSkill = -1;
        private int _hoverChip = -1;

        public void Bind(GameSession session, Func<Team, Color> teamColor)
        {
            _session = session;
            _selection = session.Selection;
            _teamColor = teamColor;
            if (statusVisuals == null)
                statusVisuals = Resources.Load<StatusVisualCatalog>(StatusVisualCatalog.ResourcePath);
            if (statusChipPrefab == null)
                statusChipPrefab = Resources.Load<StatusChipView>(StatusChipPrefabPath);

            if (skillDescriptions == null)
                skillDescriptions = Resources.Load<SkillDescriptionCatalog>(SkillDescriptionCatalog.ResourcePath);

            KoreanFont.ApplyToDefaultTexts(gameObject);
            skillTemplate.gameObject.SetActive(false);
            CreateAttackButton();
            _tooltip = InfoBubbleView.Create(transform);
            cancelButton.onClick.AddListener(_selection.CancelCandidate);
            rotateButton.onClick.AddListener(_selection.RotateCandidate);
            confirmButton.onClick.AddListener(_selection.ConfirmCandidate);

            _selection.SelectionChanged += Refresh;
            _selection.PreviewChanged += RefreshGauge;
            _session.StateChanged += Refresh;
            _session.StatusChanged += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_selection != null)
            {
                _selection.SelectionChanged -= Refresh;
                _selection.PreviewChanged -= RefreshGauge;
            }
            if (_session != null)
            {
                _session.StateChanged -= Refresh;
                _session.StatusChanged -= Refresh;
            }
        }

        private void Refresh()
        {
            // 선택한 유닛, 없으면 정보만 보는 유닛(상대 유닛 등).
            Unit unit = _selection.Displayed;
            GameState state = _session.State;
            RefreshGauge();

            bool visible = unit != null && state != null && !state.IsGameOver && unit.IsPlaced;
            content.SetActive(visible);
            if (!visible)
            {
                _tooltip.Hide();
                return;
            }

            RefreshUnit(unit);
            RefreshStatuses(unit);
            RefreshSkills(unit);
        }

        /// <summary>
        /// 하단 바탕과 팀 공용 AP 게이지. 이 화면이 조작하는 팀(한 화면 교대면 지금 턴인 팀)의 AP 를 보이고,
        /// 그 팀 유닛의 행동을 미리보는 중이면 비용만큼 사선으로 칠한다.
        /// </summary>
        private void RefreshGauge()
        {
            GameState state = _session.State;
            bool battle = state != null && state.Phase == GamePhase.Battle && !state.IsGameOver;
            bottom.SetActive(battle);
            if (!battle)
                return;

            Team team = TeamNames.Viewing(_session, state.CurrentTeam);
            ApPool ap = state.GetPlayer(team).Ap;
            int preview = _selection.PreviewApTeam == team ? _selection.PreviewApCost : 0;
            apGauge.Show(ap.Current, ap.Max, preview);
            RefreshConfirm();
        }

        /// <summary>
        /// 후보 행동이 있으면 취소/(회전)/확정 버튼("돌진 확정 · ◆ 3"). 회전 버튼은 회전 가능한 스킬 후보일 때만 보인다.
        /// 서버 결과 대기/행동 연출 중에는 누를 수 없고, 스킬이 지금 방향으로 쓸 수 없으면 확정만 막는다(회전은 그대로 열어 둔다).
        /// </summary>
        private void RefreshConfirm()
        {
            SelectionController.CandidateKind kind = _selection.Candidate;
            confirmBar.SetActive(kind != SelectionController.CandidateKind.None);
            if (kind == SelectionController.CandidateKind.None)
                return;

            confirmText.text = $"{CandidateLabel(kind)} 확정 · {HudPalette.Ap(_selection.CandidateCost)}";
            confirmButton.interactable = _selection.CanConfirm;
            rotateButton.gameObject.SetActive(_selection.CanRotateCandidate);
            rotateButton.interactable = _selection.CanActOnCandidate;
        }

        private string CandidateLabel(SelectionController.CandidateKind kind)
        {
            switch (kind)
            {
                case SelectionController.CandidateKind.Move: return "이동";
                case SelectionController.CandidateKind.Attack:
                case SelectionController.CandidateKind.AttackObstacle: return "공격";
                default:
                    Unit unit = _selection.Selected;
                    string skillId = _selection.PendingSkillId;
                    return unit != null && skillId != null ? DisplayName(unit, skillId, _session.State?.Skills.Find(skillId)) : "스킬";
            }
        }

        private void RefreshUnit(Unit unit)
        {
            Sprite face = FindFace(unit);
            portrait.sprite = face;
            portrait.enabled = face != null;
            if (portraitPlaceholder != null)
                portraitPlaceholder.SetActive(face == null);
            if (portraitFrame != null)
                portraitFrame.color = _teamColor(unit.Team);

            nameText.text = unit.Stats.Base.Name;
            hpText.text = $"{unit.Stats.CurrentHp} / {unit.Stats.MaxHp} HP";

            SetFill(hpFill, Ratio(unit.Stats.CurrentHp, unit.Stats.MaxHp));

            int shield = unit.Stats.Shield;
            shieldGroup.SetActive(shield > 0);
            shieldText.text = shield.ToString();
            shieldFill.gameObject.SetActive(shield > 0);
            SetFill(shieldFill, Ratio(shield, unit.Stats.MaxHp));
        }

        /// <summary>상태효과(부여 순). 아이콘/색/이름은 StatusVisualCatalog 에서, 숫자는 남은 횟수(영구 상태는 비움).</summary>
        private void RefreshStatuses(Unit unit)
        {
            var entries = new List<(string Id, string Count)>();
            foreach (StatusEffect status in unit.Statuses)
                entries.Add((status.Definition.Id, status.Definition.IsPermanent ? string.Empty : status.Remaining.ToString()));

            int before = _chips.Count;
            Ensure(_chips, statusChipPrefab, statusContainer, entries.Count);
            for (int i = before; i < _chips.Count; i++)
            {
                KoreanFont.ApplyToDefaultTexts(_chips[i].gameObject);
                int index = i;
                HoverRelay relay = HoverRelay.Attach(_chips[i].gameObject);
                relay.Entered += () => { _hoverChip = index; RefreshTooltip(); };
                relay.Exited += () => { if (_hoverChip == index) _hoverChip = -1; RefreshTooltip(); };
                _chipStatusIds.Add(null);
            }

            for (int i = 0; i < _chips.Count; i++)
            {
                bool used = i < entries.Count;
                _chips[i].gameObject.SetActive(used);
                _chipStatusIds[i] = used ? entries[i].Id : null;
                if (!used)
                    continue;

                (string id, string count) = entries[i];
                StatusVisual visual = statusVisuals != null ? statusVisuals.Find(id) : null;
                _chips[i].Set(
                    visual != null ? visual.Icon : null,
                    visual != null ? visual.DisplayName : id,
                    count,
                    visual != null ? visual.Color : fallbackStatusColor);
            }
        }

        private static float Ratio(int value, int max) => max > 0 ? Mathf.Clamp01((float)value / max) : 0f;

        /// <summary>막대를 왼쪽부터 ratio 만큼 채운다.</summary>
        private static void SetFill(RectTransform fill, float ratio)
        {
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(ratio, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
        }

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

        /// <summary>유닛 얼굴. 소환물은 자기 데이터가 없으면 소환자 얼굴을 쓴다.</summary>
        private Sprite FindFace(Unit unit)
        {
            CharacterVisualCatalog visuals = _session.CharacterVisuals;
            if (visuals == null)
                return null;

            Sprite face = visuals.FindFace(unit.Stats.Base.Id);
            if (face == null && unit.IsSummon && unit.SummonOwner != null)
                face = visuals.FindFace(unit.SummonOwner.Stats.Base.Id);
            return face;
        }

        /// <summary>스킬 정의의 이름(예: "강타"). 정의가 없으면 Id 에서 캐릭터 접두어를 뗀 것.</summary>
        private static string DisplayName(Unit unit, string skillId, SkillDefinition definition)
        {
            if (!string.IsNullOrEmpty(definition?.Name))
                return definition.Name;

            string prefix = unit.Stats.Base.Id + "_";
            return skillId.StartsWith(prefix) ? skillId.Substring(prefix.Length) : skillId;
        }

        /// <summary>템플릿을 복제해 항목을 count 개 이상 확보한다. 남는 항목은 호출한 쪽이 숨긴다.</summary>
        private static void Ensure<T>(List<T> items, T template, Transform container, int count) where T : Component
        {
            while (items.Count < count)
                items.Add(Instantiate(template, container));
        }
    }
}
