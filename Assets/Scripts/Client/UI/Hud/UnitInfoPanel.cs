using System;
using System.Collections.Generic;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using MiniChess.Core.Statuses;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 화면 아래 패널(프리팹). 위부터 팀 AP, 유닛 정보(또는 지정 중인 스펠)와 확정 버튼, 공격·스킬 버튼과 팀 스펠 버튼.
    /// 유닛 정보는 선택한 유닛, 없으면 정보만 보는 유닛(상대 유닛 등)의 것이다: 얼굴, 이름, HP, 보호막, 상태효과(확정 버튼이 없을 때 그 자리), 스킬 버튼.
    /// 모양은 프리팹(Resources/UI/UnitInfoPanel)에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// 상태 칸은 상태 칸 프리팹, 스킬 버튼은 템플릿(비활성 자식)을 복제해 만든다. 유닛을 고르지 않았으면 유닛 정보와 스킬 버튼을 숨긴다(스펠 버튼은 전투 중 늘 보인다).
    /// 스킬 버튼을 누르면 스킬 지정 모드로 들어가고, 다시 누르면 취소한다(사용 불가면 이유가 토스트로 뜬다).
    /// 스킬 버튼이나 상태 칸에 마우스를 올리면 그 위에 짧은 설명 말풍선을 띄운다(스킬: SkillDescriptionCatalog, 상태: StatusVisual 설명).
    /// 마우스를 올린 것이 없으면 지정 중인 스킬 버튼 위에 띄운다. 누를 수 없는 스킬(상대 유닛, 대상 없음)도 마우스를 올리면 볼 수 있다.
    /// 스킬 버튼에 마우스를 올리면 보드에 그 스킬의 사거리도 미리 그린다(BattleSelection.PreviewSkill).
    /// 스킬 버튼, 평타 버튼, 툴팁은 부분 파일 UnitInfoPanel.Skills, 스펠 버튼과 스펠 정보는 UnitInfoPanel.Spell 에 있다.
    /// </summary>
    public partial class UnitInfoPanel : MonoBehaviour
    {
        public const string ResourcePath = "UI/UnitInfoPanel";
        public const string StatusChipPrefabPath = "UI/StatusChip";

        [Tooltip("하단 HUD 바탕. 전투 중에만 보인다(배치 단계는 배치 패널이 아래를 쓴다).")]
        [SerializeField] private GameObject bottom;
        [Tooltip("팀 공용 AP 게이지. 유닛 선택과 상관없이 같은 자리에 보인다.")]
        [SerializeField] private ApGaugeView apGauge;
        [Tooltip("유닛 정보 줄. 유닛을 골랐을 때만, 스펠 지정 중이 아니면 보인다.")]
        [SerializeField] private GameObject unitRow;

        [Header("Confirm (확정 전 후보가 있을 때만)")]
        [SerializeField] private GameObject confirmBar;
        [SerializeField] private Button cancelButton;
        [Tooltip("회전 가능한 스킬 후보일 때만 취소와 확정 사이에 보인다. 숨으면 확정 버튼이 그 자리까지 넓어진다.")]
        [SerializeField] private Button rotateButton;
        [SerializeField] private Button confirmButton;
        [Tooltip("\"돌진 확정 ◆ 3\".")]
        [SerializeField] private TMP_Text confirmText;
        [Tooltip("누를 수 없을 때 확정 버튼 전체를 흐리게 한다.")]
        [SerializeField] private Image confirmFill;
        [SerializeField] private Image confirmBorder;
        [SerializeField] private Color confirmColor = new Color32(0xF6, 0xCC, 0x64, 0xFF);
        [SerializeField] private Color confirmBorderColor = new Color32(0xFF, 0xF3, 0xA2, 0xFF);
        [SerializeField] private Color confirmTextColor = new Color32(0x2A, 0x1C, 0x2E, 0xFF);
        [SerializeField] private Color confirmOffColor = new Color32(0x5B, 0x53, 0x62, 0xFF);
        [SerializeField] private Color confirmOffBorderColor = new Color32(0x80, 0x78, 0x88, 0xFF);
        [SerializeField] private Color confirmOffTextColor = new Color32(0xB4, 0xAC, 0xBC, 0xFF);
        [Tooltip("확정 버튼 위 AP 마름모 색(금색 바탕에서 보이게 짙은 보라).")]
        [SerializeField] private Color confirmDiamondColor = new Color32(0x84, 0x48, 0xC8, 0xFF);

        [Header("Unit")]
        [SerializeField] private Image portrait;
        [Tooltip("얼굴 테두리. 고른 내 유닛이면 금색, 정보만 보는 유닛이면 팀 색.")]
        [SerializeField] private Image portraitFrame;
        [SerializeField] private Color portraitColor = new Color32(0xF2, 0xBE, 0x62, 0xFF);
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
        [Tooltip("표시 데이터가 없는 상태의 색.")]
        [SerializeField] private Color fallbackStatusColor = new Color(1f, 0.82f, 0.3f);

        [Header("Skills")]
        [SerializeField] private Transform skillContainer;
        [SerializeField] private ActionButtonView skillTemplate;
        [Tooltip("공격·스킬 버튼: 평소 / 지정 중.")]
        [SerializeField] private Color buttonColor = new Color32(0x2B, 0x20, 0x38, 0xFF);
        [SerializeField] private Color borderColor = new Color32(0x84, 0x55, 0xA8, 0xFF);
        [SerializeField] private Color activeColor = new Color32(0x6B, 0x35, 0xA6, 0xFF);
        [SerializeField] private Color activeBorderColor = new Color32(0xD9, 0xA6, 0xFF, 0xFF);
        [Tooltip("사용할 수 없는 버튼(AP 부족, 정보만 보는 유닛, 스펠 지정 중 등)의 불투명도.")]
        [SerializeField, Range(0f, 1f)] private float unusableAlpha = 0.45f;

        private GameSession _session;
        private BattleSelection _selection;
        private Func<Team, Color> _teamColor;
        /// <summary>상태 이름/색/아이콘(로비 자원). 없으면 null.</summary>
        private StatusVisualCatalog _statusVisuals;
        /// <summary>스킬 설명(지정 중인 스킬 버튼 위 말풍선)과 스킬 그림(로비 자원). 없으면 null.</summary>
        private SkillDescriptionCatalog _skillDescriptions;

        private readonly List<StatusChipView> _chips = new List<StatusChipView>();
        private readonly List<ActionButtonView> _skillButtons = new List<ActionButtonView>();
        private readonly List<string> _skillIds = new List<string>();
        private readonly List<string> _chipStatusIds = new List<string>();
        /// <summary>스킬 버튼 줄 맨 앞의 평타(기본 공격) 버튼. 스킬 버튼 템플릿을 복제해 만든다.</summary>
        private ActionButtonView _attackButton;
        private InfoBubbleView _tooltip;
        /// <summary>마우스가 올라와 있는 스킬 버튼/상태 칸 순번. 없으면 -1.</summary>
        private int _hoverSkill = -1;
        private int _hoverChip = -1;

        public void Bind(GameSession session, Func<Team, Color> teamColor)
        {
            _session = session;
            _selection = session.Selection;
            _teamColor = teamColor;
            _statusVisuals = session.Content.Lobby.Statuses;
            _skillDescriptions = session.Content.Lobby.SkillDescriptions;
            if (statusChipPrefab == null)
                statusChipPrefab = Resources.Load<StatusChipView>(StatusChipPrefabPath);

            KoreanFont.ApplyToDefaultTexts(gameObject);
            skillTemplate.gameObject.SetActive(false);
            CreateAttackButton();
            BindSpell();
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
            RefreshSpell();

            bool visible = unit != null && state != null && !state.IsGameOver && unit.IsPlaced;
            unitRow.SetActive(visible && !_selection.IsSpellPending);
            skillContainer.gameObject.SetActive(visible);
            if (!visible)
            {
                RefreshTooltip();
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

            Team team = HudTeam(state);
            ApPool ap = state.GetPlayer(team).Ap;
            int preview = _selection.PreviewApTeam == team ? _selection.PreviewApCost : 0;
            apGauge.Show(ap.Current, ap.Max, preview);
            RefreshConfirm();
        }

        /// <summary>하단 패널이 보일 팀: 이 화면이 조작하는 팀, 한 화면 교대면 지금 턴인 팀.</summary>
        private Team HudTeam(GameState state) => _session.SoleLocalTeam ?? state.CurrentTeam;

        /// <summary>
        /// 후보 행동이 있거나 스펠을 지정하는 중이면 취소/(회전)/확정 버튼("돌진 확정 ◆ 3")을 상태 칸 자리에 보인다. 회전 버튼은 회전 가능한 스킬 후보일 때만 보인다.
        /// 서버 결과 대기/행동 연출 중에는 누를 수 없고, 스킬이 지금 방향으로 쓸 수 없거나 스펠 대상을 아직 고르지 않았으면 확정만 막는다.
        /// </summary>
        private void RefreshConfirm()
        {
            CandidateKind kind = _selection.Candidate;
            bool visible = kind != CandidateKind.None || _selection.IsSpellPending;
            confirmBar.SetActive(visible);
            statusContainer.gameObject.SetActive(!visible);
            if (!visible)
                return;

            bool ready = _selection.CanConfirm;
            confirmButton.interactable = ready;
            confirmFill.color = ready ? confirmColor : confirmOffColor;
            confirmBorder.color = ready ? confirmBorderColor : confirmOffBorderColor;
            confirmText.color = ready ? confirmTextColor : confirmOffTextColor;
            confirmText.text = _selection.IsSpellPending ? SpellConfirmLabel() : $"{CandidateLabel(kind)} 확정 {ConfirmCost(_selection.CandidateCost)}";
            rotateButton.gameObject.SetActive(_selection.CanRotateCandidate);
            rotateButton.interactable = _selection.CanActOnCandidate;
        }

        private string ConfirmCost(int cost) => $"<color=#{ColorUtility.ToHtmlStringRGB(confirmDiamondColor)}>◆</color> {cost}";

        private string CandidateLabel(CandidateKind kind)
        {
            switch (kind)
            {
                case CandidateKind.Move: return "이동";
                case CandidateKind.Attack:
                case CandidateKind.AttackObstacle: return "공격";
                default:
                    Unit unit = _selection.Selected;
                    string skillId = _selection.PendingSkillId;
                    return unit != null && skillId != null ? SkillText.Name(unit.Stats.Base.Id, skillId, _session.State?.Skills.Find(skillId)) : "스킬";
            }
        }

        private void RefreshUnit(Unit unit)
        {
            Sprite face = FindFace(unit);
            portrait.sprite = face;
            portrait.enabled = face != null;
            if (portraitPlaceholder != null)
                portraitPlaceholder.SetActive(face == null);
            portraitFrame.color = unit == _selection.Selected ? portraitColor : _teamColor(unit.Team);

            CharacterVisualCatalog visuals = _session.Content.Lobby.Characters;
            string fullName = unit.Stats.Base.Name;
            nameText.text = visuals != null ? visuals.FindShortName(unit.Stats.Base.Id, fullName) : fullName;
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
                StatusVisual visual = _statusVisuals != null ? _statusVisuals.Find(id) : null;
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

        /// <summary>유닛 얼굴. 소환물은 자기 데이터가 없으면 소환자 얼굴을 쓴다.</summary>
        private Sprite FindFace(Unit unit)
        {
            CharacterVisualCatalog visuals = _session.Content.Lobby.Characters;
            if (visuals == null)
                return null;

            Sprite face = visuals.FindFace(unit.Stats.Base.Id);
            if (face == null && unit.IsSummon && unit.SummonOwner != null)
                face = visuals.FindFace(unit.SummonOwner.Stats.Base.Id);
            return face;
        }

        /// <summary>템플릿을 복제해 항목을 count 개 이상 확보한다. 남는 항목은 호출한 쪽이 숨긴다.</summary>
        private static void Ensure<T>(List<T> items, T template, Transform container, int count) where T : Component
        {
            while (items.Count < count)
                items.Add(Instantiate(template, container));
        }
    }
}
