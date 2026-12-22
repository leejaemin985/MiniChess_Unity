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
    /// 화면 아래 유닛 정보 패널(프리팹). 선택한 유닛, 없으면 정보만 보는 유닛(상대 유닛 등)을 보여준다: 얼굴, 이름, HP, 보호막, 상태효과, 스킬 버튼.
    /// 모양은 프리팹(Resources/UI/UnitInfoPanel)에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// 상태 칸은 상태 칸 프리팹, 스킬 버튼은 템플릿(비활성 자식)을 복제해 만든다. 유닛을 고르지 않았으면 Content 를 숨긴다.
    /// 스킬 버튼을 누르면 스킬 지정 모드로 들어가고, 다시 누르면 취소한다(사용 불가면 이유가 토스트로 뜬다).
    /// 스킬 설명과 대상 선택 안내는 전용 줄에, 긴 상태 설명은 패널 위 말풍선에 표시한다.
    /// 스킬 버튼에 마우스를 올리면 보드에 그 스킬의 사거리도 미리 그린다(BattleSelection.PreviewSkill).
    /// 버튼과 안내는 Skills, 길게 누른 설명은 Inspection, 아군 선택은 Roster, 장식과 전환은 Style 에 있다.
    /// </summary>
    public partial class UnitInfoPanel : MonoBehaviour
    {
        public const string ResourcePath = "UI/UnitInfoPanel";
        public const string StatusChipPrefabPath = "UI/StatusChip";

        [Tooltip("하단 HUD 바탕. 전투 중에만 보인다(배치 단계는 배치 패널이 아래를 쓴다).")]
        [SerializeField] private GameObject bottom;
        internal RectTransform Bottom => (RectTransform)bottom.transform;
        [Tooltip("팀 공용 AP 게이지. 유닛 선택과 상관없이 같은 자리에 보인다.")]
        [SerializeField] private ApGaugeView apGauge;
        [Tooltip("유닛을 골랐을 때만 보이는 부분.")]
        [SerializeField] private GameObject content;

        [Header("Action (조준, 확정, 턴 종료)")]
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
        [Tooltip("평타 버튼 폭. 0 이면 스킬 버튼과 같은 폭(템플릿의 LayoutElement).")]
        [SerializeField, Min(0f)] private float attackButtonWidth;

        private GameSession _session;
        private BattleSelection _selection;
        private Func<Team, Color> _teamColor;
        /// <summary>상태 이름/색/아이콘(로비 자원). 없으면 null.</summary>
        private StatusVisualCatalog _statusVisuals;
        /// <summary>스킬 설명(지정 중인 스킬 버튼 위 말풍선)과 스킬 그림(로비 자원). 없으면 null.</summary>
        private SkillDescriptionCatalog _skillDescriptions;

        private readonly List<StatusChipView> _chips = new List<StatusChipView>();
        private readonly List<SkillButtonView> _skillButtons = new List<SkillButtonView>();
        private readonly List<string> _skillIds = new List<string>();
        private readonly List<string> _chipStatusIds = new List<string>();
        /// <summary>스킬 버튼 줄 맨 앞의 평타(기본 공격) 버튼. 스킬 버튼 템플릿을 복제해 만든다.</summary>
        private SkillButtonView _attackButton;
        private InfoBubbleView _tooltip;
        private TMP_Text _readout;
        private TMP_Text _backText;
        private bool _endingTurn;
        private static readonly Color Gold = new Color32(0xF8, 0xCF, 0x84, 0xFF);
        private static readonly Color Ink = new Color32(0x21, 0x19, 0x30, 0xFF);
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
            _tooltip = InfoBubbleView.Create(transform);
            BuildRoster();
            BuildReadout();
            StyleBattlePanel();
            _backText = cancelButton.GetComponentInChildren<TMP_Text>(true);
            cancelButton.onClick.AddListener(OnBack);
            rotateButton.onClick.AddListener(_selection.RotateCandidate);
            confirmButton.onClick.AddListener(OnPrimary);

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
            _endingTurn = false;
            // 선택한 유닛, 없으면 정보만 보는 유닛(상대 유닛 등).
            Unit unit = _selection.Displayed;
            GameState state = _session.State;
            RefreshGauge();

            bool visible = unit != null && state != null && !state.IsGameOver && unit.IsPlaced;
            content.SetActive(visible);
            RefreshRoster(!visible && state?.Phase == GamePhase.Battle);
            ShowSelection(visible ? unit.Id : (int?)null);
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

            Team team = _session.SoleLocalTeam ?? state.CurrentTeam;
            ApPool ap = state.GetPlayer(team).Ap;
            int preview = !_session.IsBusy && _selection.PreviewApTeam == team ? _selection.PreviewApCost : 0;
            apGauge.Show(ap.Current, ap.Max, preview);
            RefreshActionBar();
        }

        private bool IsTargeting => _selection.PendingSkillId != null || _selection.IsAttackPending;

        // 이미 고른 칸은 한 번에 하나씩만 취소한다. 우클릭의 회전 동작과 구분한다.
        private void OnBack()
        {
            if (_session.IsBusy)
                return;
            if (_endingTurn)
            {
                _endingTurn = false;
                RefreshActionBar();
                RefreshTooltip();
            }
            else if (IsTargeting || _selection.Candidate != CandidateKind.None)
                _selection.StepBack();
            else
                _selection.Deselect();
        }

        private void OnPrimary()
        {
            GameState state = _session.State;
            if (state?.Phase != GamePhase.Battle || _session.IsBusy || !_session.IsLocallyControlled(state.CurrentTeam))
                return;

            if (_selection.Candidate != CandidateKind.None)
            {
                if (_selection.CanConfirm)
                    _selection.ConfirmCandidate();
            }
            else if (!IsTargeting)
            {
                if (_endingTurn)
                {
                    _endingTurn = false;
                    _session.TryEndTurn();
                }
                else
                    _endingTurn = true;
                RefreshActionBar();
                RefreshTooltip();
            }
        }

        private void RefreshActionBar()
        {
            GameState state = _session.State;
            if (state?.Phase != GamePhase.Battle)
                return;

            bool busy = _session.IsBusy;
            bool control = !busy && _session.IsLocallyControlled(state.CurrentTeam);
            CandidateKind kind = _selection.Candidate;
            bool candidate = control && kind != CandidateKind.None;
            bool aiming = control && IsTargeting;
            bool ready = candidate && _selection.CanConfirm;
            bool gold = ready || (control && _endingTurn);

            confirmBar.SetActive(true);
            rotateButton.gameObject.SetActive(candidate && _selection.CanRotateCandidate);
            rotateButton.interactable = candidate && _selection.CanActOnCandidate;
            cancelButton.gameObject.SetActive(!busy && (_endingTurn || _selection.Displayed != null));
            _backText.text = _endingTurn ? "계속하기" : candidate || aiming ? "뒤로" : "선택 해제";
            confirmButton.interactable = control && (candidate ? ready : !aiming);
            confirmButton.targetGraphic.color = gold ? Gold : Ink;
            confirmText.color = gold ? Ink : Gold;
            StyleAction(gold, control && !aiming);
            if (!control)
                confirmText.text = busy ? "행동 중" : "상대 턴";
            else if (candidate)
                confirmText.text = $"{CandidateLabel(kind)} 확정  ·  {_selection.CandidateCost} AP";
            else if (aiming)
                confirmText.text = TargetPrompt();
            else
                confirmText.text = _endingTurn ? $"턴 종료 확정  ·  남은 {state.CurrentPlayer.Ap.Current} AP" : "턴 종료";
        }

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
            if (portraitFrame != null)
                portraitFrame.color = _teamColor(unit.Team);

            nameText.text = ShortName(unit);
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
                BindStatusPress(relay, index);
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

        private string ShortName(Unit unit) =>
            _session.Content.Lobby.Characters?.FindShortName(unit.Stats.Base.Id, unit.Stats.Base.Name) ?? unit.Stats.Base.Name;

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
