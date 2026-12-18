using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Data;
using MiniChess.Core.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 캐릭터 선택 화면(프리팹 Resources/UI/CharacterSelect). 배치 단계에서 편성을 확정하기 전까지 화면 전체를 덮는다.
    ///   - 위: 역할 탭(전체/전투형/수호형/유틸형) + 그 역할의 캐릭터 카드(얼굴 영역, 넘치면 가로 스크롤).
    ///   - 가운데: 보고 있는 캐릭터의 일러스트(얼굴이 카드 줄 바로 아래에 오게 자름)와 짧은 이름, 한 줄 소개.
    ///   - 스킬: 평타 + 스킬 타일. 누른 타일의 이름/비용/설명을 아래에 보이고, 옆 스킬샷 칸은 비워 둔다.
    ///   - 아래: 편성 칸(팀 인원만큼), 편성에 추가/빼기, 배치 시작(편성이 다 차면).
    /// 고른 편성은 배치 시작 때 PlacementController.ConfirmLineup 으로 넘기고, 그 뒤 배치 패널이 이어받는다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// </summary>
    public class CharacterSelectView : MonoBehaviour
    {
        public const string ResourcePath = "UI/CharacterSelect";

        /// <summary>탭 순서와 표시 이름. 코어의 Control(제어형)은 화면에서 유틸형으로 부른다. null 은 전체.</summary>
        private static readonly (CharacterRole? Role, string Label)[] TabRoles =
        {
            (null, "전체"),
            (CharacterRole.Combat, "전투형"),
            (CharacterRole.Guardian, "수호형"),
            (CharacterRole.Control, "유틸형"),
        };

        [Serializable]
        private struct RoleTab
        {
            public Button button;
            public TMP_Text label;
            [Tooltip("고른 탭에만 켜는 강조(바탕 + 아래 화살표).")]
            public GameObject highlight;
        }

        [Tooltip("보이고 숨길 묶음(캔버스 아래 패널).")]
        [SerializeField] private GameObject panel;

        [Header("Tabs / Cards")]
        [Tooltip("순서: 전체, 전투형, 수호형, 유틸형.")]
        [SerializeField] private RoleTab[] tabs = Array.Empty<RoleTab>();
        [SerializeField] private Color tabColor = new Color(1f, 1f, 1f, 0.6f);
        [SerializeField] private Color selectedTabColor = Color.white;
        [SerializeField] private ScrollRect cardScroll;
        [SerializeField] private Transform cardContainer;
        [SerializeField] private CharacterCardView cardTemplate;

        [Header("Character")]
        [SerializeField] private CoverImage illustration;
        [Tooltip("일러스트의 얼굴 높이(CharacterVisual 얼굴 중심)가 일러스트 영역 위에서 내려올 거리(UI 단위). 카드 줄 바로 아래에 얼굴이 오게 맞춘다.")]
        [SerializeField] private float illustrationFaceFromTop = 170f;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text taglineText;

        [Header("Skills")]
        [SerializeField] private Transform skillContainer;
        [SerializeField] private SkillButtonView skillTemplate;
        [SerializeField] private Color skillColor = new Color32(0x24, 0x23, 0x2B, 0xFF);
        [SerializeField] private Color skillBorderColor = new Color(1f, 1f, 1f, 0.18f);
        [SerializeField] private Color selectedSkillBorderColor = new Color32(0xF2, 0xC9, 0x6B, 0xFF);
        [SerializeField] private TMP_Text skillNameText;
        [Tooltip("\"|  ◆ 3 AP\" 처럼 스킬 이름 옆에 붙는 비용.")]
        [SerializeField] private TMP_Text skillCostText;
        [SerializeField] private TMP_Text skillDescriptionText;
        [SerializeField] private SkillDescriptionCatalog skillDescriptions;

        [Header("Lineup")]
        [SerializeField] private TMP_Text lineupText;
        [SerializeField] private Transform slotContainer;
        [SerializeField] private CharacterCardView slotTemplate;
        [SerializeField] private Button addButton;
        [SerializeField] private TMP_Text addText;
        [SerializeField] private Button startButton;
        [SerializeField] private TMP_Text startText;
        [SerializeField] private Color buttonTextColor = new Color32(0x2A, 0x21, 0x12, 0xFF);
        [Tooltip("누를 수 없는 버튼(편성이 덜 찼음 등)의 글자 색.")]
        [SerializeField] private Color disabledButtonTextColor = new Color(1f, 1f, 1f, 0.35f);

        private GameSession _session;
        private PlacementController _placement;
        private CharacterVisualCatalog _visuals;

        private readonly List<(CharacterDefinition Character, CharacterCardView Card)> _cards = new List<(CharacterDefinition, CharacterCardView)>();
        private readonly List<CharacterCardView> _slots = new List<CharacterCardView>();
        private readonly List<SkillButtonView> _skillTiles = new List<SkillButtonView>();
        /// <summary>스킬 타일에 보이는 스킬 Id(평타는 null).</summary>
        private readonly List<string> _tileSkillIds = new List<string>();

        /// <summary>확정 전 편성(고른 순서).</summary>
        private readonly List<string> _draft = new List<string>();
        private int _tab;
        private string _focusedId;
        private int _skillIndex;
        private bool _shown;

        public void Bind(GameSession session)
        {
            _session = session;
            _placement = session.Placement;
            _visuals = session.CharacterVisuals;
            if (skillDescriptions == null)
                skillDescriptions = Resources.Load<SkillDescriptionCatalog>(SkillDescriptionCatalog.ResourcePath);

            KoreanFont.ApplyToDefaultTexts(gameObject);
            cardTemplate.gameObject.SetActive(false);
            slotTemplate.gameObject.SetActive(false);
            skillTemplate.gameObject.SetActive(false);

            for (int i = 0; i < tabs.Length && i < TabRoles.Length; i++)
            {
                int index = i;
                tabs[i].label.text = TabRoles[i].Label;
                tabs[i].button.onClick.AddListener(() => SelectTab(index));
            }

            addButton.onClick.AddListener(OnAddClicked);
            startButton.onClick.AddListener(OnStartClicked);

            _placement.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_placement != null)
                _placement.Changed -= Refresh;
        }

        private void Refresh()
        {
            Team? team = _placement.PlacingTeam;
            bool visible = team.HasValue && !_placement.IsLineupConfirmed && _session.Game != null;
            panel.SetActive(visible);
            if (!visible)
            {
                _shown = false;
                return;
            }

            if (!_shown)
                Open();

            RefreshAll();
        }

        /// <summary>화면이 열릴 때: 지난 편성(편성 변경으로 돌아왔으면)을 처음 값으로, 그 첫 캐릭터(없으면 탭의 첫 캐릭터)를 본다.</summary>
        private void Open()
        {
            _shown = true;
            EnsureCards();

            _draft.Clear();
            _draft.AddRange(_placement.Lineup.Where(id => _cards.Any(c => c.Character.Id == id)));

            _tab = 0;
            _focusedId = _draft.Count > 0 ? _draft[0] : VisibleCards().Select(c => c.Character.Id).FirstOrDefault();
            _skillIndex = DefaultSkillIndex(Find(_focusedId));
            ResetCardScroll();
        }

        private void RefreshAll()
        {
            RefreshTabs();
            RefreshCards();
            RefreshCharacter();
            RefreshLineup();
        }

        #region Tabs / Cards

        private void SelectTab(int index)
        {
            if (_tab == index)
                return;

            _tab = index;
            ResetCardScroll();
            RefreshAll();
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                bool selected = i == _tab;
                if (tabs[i].highlight != null)
                    tabs[i].highlight.SetActive(selected);
                tabs[i].label.color = selected ? selectedTabColor : tabColor;
            }
        }

        private IEnumerable<(CharacterDefinition Character, CharacterCardView Card)> VisibleCards()
        {
            CharacterRole? role = _tab < TabRoles.Length ? TabRoles[_tab].Role : null;
            return _cards.Where(c => !role.HasValue || c.Character.Role == role.Value);
        }

        /// <summary>경기의 캐릭터 목록으로 카드를 만든다. 새 경기에서 목록이 바뀌면 다시 만든다.</summary>
        private void EnsureCards()
        {
            IReadOnlyList<CharacterDefinition> characters = _session.Game.GetCharacters();
            if (_cards.Select(c => c.Character.Id).SequenceEqual(characters.Select(c => c.Id)))
                return;

            foreach (var entry in _cards)
                Destroy(entry.Card.gameObject);
            _cards.Clear();

            foreach (CharacterDefinition character in characters)
            {
                CharacterCardView card = Instantiate(cardTemplate, cardContainer);
                card.name = $"Card {character.Id}";
                string id = character.Id;
                card.Button.onClick.AddListener(() => Focus(id));
                _cards.Add((character, card));
            }
        }

        private void RefreshCards()
        {
            HashSet<string> visible = new HashSet<string>(VisibleCards().Select(c => c.Character.Id));
            foreach ((CharacterDefinition character, CharacterCardView card) in _cards)
            {
                bool show = visible.Contains(character.Id);
                card.gameObject.SetActive(show);
                if (show)
                {
                    card.Set(FindFace(character.Id), ShortName(character), character.Id == _focusedId, _draft.Contains(character.Id),
                        PlacementController.IsConfigured(character));
                }
            }
        }

        private void ResetCardScroll()
        {
            if (cardScroll != null)
                cardScroll.horizontalNormalizedPosition = 0f;
        }

        private void Focus(string characterId)
        {
            if (_focusedId == characterId)
                return;

            _focusedId = characterId;
            _skillIndex = DefaultSkillIndex(Find(characterId));
            RefreshAll();
        }

        #endregion

        #region Character / Skills

        private void RefreshCharacter()
        {
            CharacterDefinition character = Find(_focusedId);
            CharacterVisual visual = character != null && _visuals != null ? _visuals.Find(character.Id) : null;

            Sprite art = visual != null ? visual.Illustration : null;
            illustration.gameObject.SetActive(art != null);
            if (art != null)
                illustration.SetAnchored(art, visual.FaceCenter.y, illustrationFaceFromTop, Color.white);

            nameText.text = character != null ? ShortName(character) : string.Empty;
            taglineText.text = visual != null ? visual.Tagline : string.Empty;

            RefreshSkills(character);
        }

        /// <summary>평타 + 스킬 칸 + 추가 스킬 순. 캐릭터를 바꾸면 첫 스킬을 본다(스킬이 없으면 평타).</summary>
        private static List<string> SkillIds(CharacterDefinition character)
        {
            var ids = new List<string> { null };
            if (character != null)
            {
                ids.AddRange(character.SkillSlots.Where(id => !string.IsNullOrEmpty(id)));
                ids.AddRange(character.ExtraSkillIds.Where(id => !string.IsNullOrEmpty(id)));
            }
            return ids;
        }

        private static int DefaultSkillIndex(CharacterDefinition character) => SkillIds(character).Count > 1 ? 1 : 0;

        private void RefreshSkills(CharacterDefinition character)
        {
            List<string> ids = SkillIds(character);
            _skillIndex = Mathf.Clamp(_skillIndex, 0, ids.Count - 1);

            while (_skillTiles.Count < ids.Count)
            {
                int index = _skillTiles.Count;
                SkillButtonView tile = Instantiate(skillTemplate, skillContainer);
                tile.name = $"Skill {index}";
                tile.Button.onClick.AddListener(() => SelectSkill(index));
                _skillTiles.Add(tile);
                _tileSkillIds.Add(null);
            }

            for (int i = 0; i < _skillTiles.Count; i++)
            {
                bool used = i < ids.Count;
                _skillTiles[i].gameObject.SetActive(used);
                _tileSkillIds[i] = used ? ids[i] : null;
                if (!used)
                    continue;

                Color border = i == _skillIndex ? selectedSkillBorderColor : skillBorderColor;
                if (ids[i] == null)
                {
                    _skillTiles[i].Set("평타", string.Empty, _visuals != null ? _visuals.BasicAttackIcon : null, skillColor, border);
                    _skillTiles[i].SetArt(null, 0.5f, Color.white);
                    continue;
                }

                _skillTiles[i].Set(SkillName(character, ids[i]), string.Empty, null, skillColor, border);
                float focus = 0.5f;
                Sprite art = skillDescriptions != null ? skillDescriptions.FindIcon(ids[i], out focus) : null;
                _skillTiles[i].SetArt(art, focus, Color.white);
            }

            RefreshSkillDetail(character, ids[_skillIndex]);
        }

        private void SelectSkill(int index)
        {
            if (_skillIndex == index)
                return;

            _skillIndex = index;
            RefreshSkills(Find(_focusedId));
        }

        /// <summary>고른 타일의 이름, 비용(◆ n AP), 설명. 평타는 공격력/사거리를 설명으로 쓴다.</summary>
        private void RefreshSkillDetail(CharacterDefinition character, string skillId)
        {
            if (character == null)
            {
                skillNameText.text = skillCostText.text = skillDescriptionText.text = string.Empty;
                return;
            }

            // 배치하는 팀이 실제로 내는 AP(테스트 모드의 AP 무료 포함).
            Team team = _placement.PlacingTeam ?? Team.Player1;
            if (skillId == null)
            {
                skillNameText.text = "평타";
                skillCostText.text = CostLabel(_session.State.Rules.GetBasicAttackCost(team));
                skillDescriptionText.text = $"공격력 {character.Attack?.ToString() ?? "?"}의 피해 · 사거리 {character.AttackRange?.ToString() ?? "?"}";
                return;
            }

            SkillDefinition definition = _session.State.Skills.Find(skillId);
            skillNameText.text = SkillName(character, skillId);
            skillCostText.text = CostLabel(definition?.ApCost != null ? _session.State.Rules.GetSkillCost(team, definition) : (int?)null);
            skillDescriptionText.text = skillDescriptions != null ? skillDescriptions.Find(skillId) ?? string.Empty : string.Empty;
        }

        private static string CostLabel(int? cost) =>
            $"<color=#FFFFFF40>|</color>  {HudPalette.Diamond} {cost?.ToString() ?? "?"} AP";

        private string SkillName(CharacterDefinition character, string skillId)
        {
            SkillDefinition definition = _session.State.Skills.Find(skillId);
            if (!string.IsNullOrEmpty(definition?.Name))
                return definition.Name;

            string prefix = character.Id + "_";
            return skillId.StartsWith(prefix) ? skillId.Substring(prefix.Length) : skillId;
        }

        #endregion

        #region Lineup

        private void RefreshLineup()
        {
            int required = _placement.RequiredCount;
            while (_slots.Count < required)
            {
                int index = _slots.Count;
                CharacterCardView slot = Instantiate(slotTemplate, slotContainer);
                slot.name = $"Slot {index}";
                slot.Button.onClick.AddListener(() => OnSlotClicked(index));
                _slots.Add(slot);
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].gameObject.SetActive(i < required);
                if (i < _draft.Count)
                    _slots[i].Set(FindFace(_draft[i]), null, _draft[i] == _focusedId, false, true);
                else
                    _slots[i].SetEmpty();
            }

            string whose = TeamNames.Whose(_session, _placement.PlacingTeam ?? Team.Player1);
            lineupText.text = $"{whose} 편성  <color=#{ColorUtility.ToHtmlStringRGB(HudPalette.ApFilled)}>{_draft.Count}</color> / {required}";

            CharacterDefinition focused = Find(_focusedId);
            bool inLineup = _focusedId != null && _draft.Contains(_focusedId);
            addText.text = inLineup ? "편성에서 빼기" : "편성에 추가";
            addButton.interactable = focused != null
                && (inLineup || (_draft.Count < required && PlacementController.IsConfigured(focused)));
            startButton.interactable = _draft.Count == required;
            addText.color = addButton.interactable ? buttonTextColor : disabledButtonTextColor;
            if (startText != null)
                startText.color = startButton.interactable ? buttonTextColor : disabledButtonTextColor;
        }

        /// <summary>채워진 편성 칸을 누르면 그 캐릭터를 본다(빼기는 편성에서 빼기 버튼으로).</summary>
        private void OnSlotClicked(int index)
        {
            if (index < _draft.Count)
                Focus(_draft[index]);
        }

        private void OnAddClicked()
        {
            if (_focusedId == null)
                return;

            if (!_draft.Remove(_focusedId))
            {
                if (_draft.Count >= _placement.RequiredCount)
                    return;
                _draft.Add(_focusedId);
            }

            RefreshAll();
        }

        private void OnStartClicked()
        {
            // 확정하면 Changed → Refresh 에서 이 화면이 닫히고 배치 패널이 열린다.
            _placement.ConfirmLineup(_draft.ToList());
        }

        #endregion

        private CharacterDefinition Find(string characterId) =>
            characterId == null ? null : _cards.Select(c => c.Character).FirstOrDefault(c => c.Id == characterId);

        private Sprite FindFace(string characterId) => _visuals != null ? _visuals.FindFace(characterId) : null;

        /// <summary>짧은 이름(CharacterVisual). 없으면 코어 캐릭터 이름.</summary>
        private string ShortName(CharacterDefinition character) =>
            (_visuals != null ? _visuals.Find(character.Id)?.DisplayName : null) ?? character.Name;
    }
}
