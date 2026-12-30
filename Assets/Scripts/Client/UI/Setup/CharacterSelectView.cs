using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Data;
using MiniChess.Core.Spells;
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
    ///   - 아래: 편성 칸(팀 인원만큼)과 스펠 칸(누르면 스펠 선택 창 SpellSelectView), 편성에 추가/빼기, 배치 시작(편성이 다 차고 스펠을 고르면).
    /// 편성과 스펠 고르기, 확정은 배치 모델(PlacementDraft: LineupDraft, ToggleLineup, SelectSpell, ConfirmLineup)이 하고, 확정 뒤에는 배치 패널이 이어받는다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// 보고 있는 캐릭터(일러스트, 이름, 스킬 타일과 설명)는 부분 파일 CharacterSelectView.Character 에 있다.
    /// </summary>
    public partial class CharacterSelectView : MonoBehaviour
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

        [Header("Lineup")]
        [SerializeField] private TMP_Text lineupText;
        [SerializeField] private Transform slotContainer;
        [SerializeField] private CharacterCardView slotTemplate;
        [Tooltip("편성 옆 스펠 칸. 누르면 스펠 선택 창을 연다.")]
        [SerializeField] private SpellTileView spellSlot;
        [Tooltip("스펠을 고르기 전 스펠 칸에 보일 아이콘.")]
        [SerializeField] private Sprite emptySpellIcon;
        [SerializeField] private SpellSelectView spellSelect;
        [SerializeField] private Button addButton;
        [SerializeField] private TMP_Text addText;
        [SerializeField] private Button startButton;
        [SerializeField] private TMP_Text startText;
        [SerializeField] private Color buttonTextColor = new Color32(0x2A, 0x21, 0x12, 0xFF);
        [Tooltip("누를 수 없는 버튼(편성이 덜 찼음 등)의 글자 색.")]
        [SerializeField] private Color disabledButtonTextColor = new Color(1f, 1f, 1f, 0.35f);

        private GameSession _session;
        private PlacementDraft _placement;
        /// <summary>캐릭터 이름, 일러스트, 얼굴(로비 자원). 없으면 null.</summary>
        private CharacterVisualCatalog _visuals;
        /// <summary>스킬 설명과 스킬 그림(로비 자원). 없으면 null.</summary>
        private SkillDescriptionCatalog _skillDescriptions;

        private readonly List<(CharacterDefinition Character, CharacterCardView Card)> _cards = new List<(CharacterDefinition, CharacterCardView)>();
        private readonly List<CharacterCardView> _slots = new List<CharacterCardView>();
        private readonly List<SkillButtonView> _skillTiles = new List<SkillButtonView>();
        /// <summary>스킬 타일에 보이는 스킬 Id(평타는 null).</summary>
        private readonly List<string> _tileSkillIds = new List<string>();

        private int _tab;
        private string _focusedId;
        private int _skillIndex;
        private bool _shown;

        public void Bind(GameSession session)
        {
            _session = session;
            _placement = session.Placement;
            _visuals = session.Content.Lobby.Characters;
            _skillDescriptions = session.Content.Lobby.SkillDescriptions;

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

            spellSelect.Bind(session);
            spellSelect.Confirmed += _placement.SelectSpell;
            spellSlot.Button.onClick.AddListener(OnSpellSlotClicked);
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
            spellSelect.Close();
            EnsureCards();

            _placement.StartLineupEdit(_cards.Select(c => c.Character.Id));
            IReadOnlyList<string> draft = _placement.LineupDraft;

            _tab = 0;
            _focusedId = draft.Count > 0 ? draft[0] : VisibleCards().Select(c => c.Character.Id).FirstOrDefault();
            _skillIndex = DefaultSkillIndex(Find(_focusedId));
            ResetCardScroll();
        }

        private void RefreshAll()
        {
            RefreshTabs();
            RefreshCards();
            RefreshCharacter();
            RefreshLineup();
            RefreshSpellSlot();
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
                    card.Set(FindFace(character.Id), ShortName(character), character.Id == _focusedId, _placement.LineupDraft.Contains(character.Id),
                        PlacementDraft.IsConfigured(character));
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

            IReadOnlyList<string> draft = _placement.LineupDraft;
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].gameObject.SetActive(i < required);
                if (i < draft.Count)
                    _slots[i].Set(FindFace(draft[i]), null, draft[i] == _focusedId, false, true);
                else
                    _slots[i].SetEmpty();
            }

            string whose = TeamText.Whose(_placement.PlacingTeam ?? Team.Player1, _session.SoleLocalTeam);
            lineupText.text = $"{whose} 편성  <color=#{ColorUtility.ToHtmlStringRGB(HudPalette.ApFilled)}>{draft.Count}</color> / {required}";

            bool inLineup = _focusedId != null && draft.Contains(_focusedId);
            addText.text = inLineup ? "편성에서 빼기" : "편성에 추가";
            addButton.interactable = _placement.CanToggleLineup(Find(_focusedId));
            startButton.interactable = _placement.CanConfirmLineup;
            addText.color = addButton.interactable ? buttonTextColor : disabledButtonTextColor;
            if (startText != null)
                startText.color = startButton.interactable ? buttonTextColor : disabledButtonTextColor;
        }

        private void RefreshSpellSlot()
        {
            string spellId = _placement.SpellId;
            SpellDefinition spell = _session.Game.GetSpells().FirstOrDefault(s => s.Id == spellId);
            if (spell == null)
            {
                spellSlot.SetEmpty(emptySpellIcon, _placement.IsLineupFull && _placement.NeedsSpell);
                return;
            }

            SpellVisualCatalog visuals = _session.Content.Lobby.Spells;
            Color color = Color.white;
            Sprite icon = visuals != null ? visuals.FindIcon(spellId, out color) : null;
            spellSlot.Set(spell.Name, icon, color, true);
        }

        private void OnSpellSlotClicked()
        {
            if (_placement.PlacingTeam.HasValue)
                spellSelect.Open(_placement.PlacingTeam.Value, _placement.SpellId);
        }

        /// <summary>채워진 편성 칸을 누르면 그 캐릭터를 본다(빼기는 편성에서 빼기 버튼으로).</summary>
        private void OnSlotClicked(int index)
        {
            if (index < _placement.LineupDraft.Count)
                Focus(_placement.LineupDraft[index]);
        }

        /// <summary>보고 있는 캐릭터를 편성에 넣거나 뺀다. 바뀌면 Changed → Refresh 로 다시 그린다.</summary>
        private void OnAddClicked()
        {
            _placement.ToggleLineup(Find(_focusedId));
        }

        private void OnStartClicked()
        {
            // 확정하면 Changed → Refresh 에서 이 화면이 닫히고 배치 패널이 열린다.
            _placement.ConfirmLineup();
        }

        #endregion

        private CharacterDefinition Find(string characterId) =>
            characterId == null ? null : _cards.Select(c => c.Character).FirstOrDefault(c => c.Id == characterId);

        private Sprite FindFace(string characterId) => _visuals != null ? _visuals.FindFace(characterId) : null;

        /// <summary>짧은 이름(CharacterVisual). 없으면 코어 캐릭터 이름.</summary>
        private string ShortName(CharacterDefinition character) =>
            _visuals != null ? _visuals.FindShortName(character.Id, character.Name) : character.Name;
    }
}
