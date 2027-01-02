using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 캐릭터 선택 화면(프리팹 Resources/UI/CharacterSelect). 편성 단계 동안 화면 전체를 덮는다. 확정한 뒤에는 고른 것을 잠그고 상대를 기다린다.
    ///   - 위: 뒤로 가기(로컬 경기만), 보고 있는 캐릭터의 일러스트와 짧은 이름, 역할, 키워드, 체력/공격력/사거리. 오른쪽 위는 편성 남은 시간(온라인, LineupTimerView).
    ///   - 스킬: 기본 공격 + 스킬 타일. 누른 타일의 이름/비용/설명을 아래에 보이고, 옆 스킬샷 칸은 비워 둔다.
    ///   - 가운데: 역할 탭(전체/전투형/수호형/유틸형) + 그 역할의 캐릭터 카드(한 줄에 다섯인 격자, 넘치면 세로 스크롤). 카드를 누르면 그 캐릭터를 본다(편성은 바뀌지 않는다).
    ///   - 아래: 편성 칸(팀 인원만큼, X 로 뺀다)과 마름모 스펠 칸(고르면 빛난다. 누르면 스펠 선택 창 SpellSelectView), 보고 있는 캐릭터를 편성에 넣거나 빼는 버튼, 편성 확정(편성이 다 차고 스펠을 고르면).
    /// 세로로 긴 화면에서는 구역이 시안의 높이까지 늘고, 그보다 남는 높이는 캐릭터 격자가 쓴다(프리팹의 LayoutElement).
    /// 편성과 스펠 고르기, 확정은 배치 모델(PlacementDraft: LineupDraft, ToggleLineup, SelectSpell, ConfirmLineup)이 하고, 두 팀이 모두 확정하면 대진 화면(VersusView)이 이어받는다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// 부분 파일: 보고 있는 캐릭터(일러스트, 이름, 스킬 타일과 설명)는 CharacterSelectView.Character, 편성 칸과 스펠 칸, 아래 버튼은 CharacterSelectView.Lineup.
    /// </summary>
    public partial class CharacterSelectView : MonoBehaviour
    {
        public const string ResourcePath = "UI/CharacterSelect";

        /// <summary>탭 순서와 표시 이름. 코어의 Control(제어형)은 화면에서 유틸형으로 부른다. null 은 전체.</summary>
        private static readonly (CharacterRole? Role, string Label)[] TabRoles =
        {
            (null, "전체"),
            (CharacterRole.Combat, RoleText.Name(CharacterRole.Combat)),
            (CharacterRole.Guardian, RoleText.Name(CharacterRole.Guardian)),
            (CharacterRole.Control, RoleText.Name(CharacterRole.Control)),
        };

        [Serializable]
        private struct RoleTab
        {
            public Button button;
            public TMP_Text label;
            [Tooltip("고른 탭에만 켜는 강조(바탕 + 아래 선).")]
            public GameObject highlight;
        }

        [Tooltip("보이고 숨길 묶음(캔버스 아래 패널).")]
        [SerializeField] private GameObject panel;
        [SerializeField] private LineupTimerView timer;
        [Tooltip("로비로 나가기. 온라인 경기는 편성 중에 나가는 규칙이 없어 숨긴다.")]
        [SerializeField] private Button backButton;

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
        [Tooltip("일러스트의 얼굴 높이(CharacterVisual 얼굴 중심)가 일러스트 영역 위에서 내려올 거리(UI 단위).")]
        [SerializeField] private float illustrationFaceFromTop = 230f;
        [Tooltip("일러스트의 얼굴이 올 가로 위치(내용 왼쪽 끝부터, UI 단위). 왼쪽의 이름과 수치를 가리지 않게 오른쪽에 둔다.")]
        [SerializeField] private float illustrationFaceX = 690f;
        [Tooltip("얼굴을 맞추느라 일러스트 왼쪽 끝이 갈 수 있는 가장 오른쪽(UI 단위). 더 가면 왼쪽이 비어 보인다.")]
        [SerializeField] private float illustrationMaxLeft = 300f;
        [Tooltip("일러스트 오른쪽 끝을 흐리는 그늘. 화면이 내용 폭(1080)보다 넓어 그림이 화면 가운데에서 끊길 때만 켠다.")]
        [SerializeField] private GameObject illustrationRightShade;
        [Tooltip("내용이 들어가는 가운데 열. 폭을 화면 폭과 비교한다.")]
        [SerializeField] private RectTransform column;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text roleText;
        [SerializeField] private TMP_Text keywordsText;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private TMP_Text attackText;
        [SerializeField] private TMP_Text rangeText;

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
        [Tooltip("보고 있는 캐릭터를 편성에 넣는 버튼. 이미 넣은 캐릭터면 빼는 버튼이 된다.")]
        [SerializeField] private Button addButton;
        [SerializeField] private TMP_Text addText;
        [Tooltip("더하기 그림의 세로 막대. 빼는 버튼이면 꺼서 빼기 그림으로 보인다.")]
        [SerializeField] private Image addIconVertical;
        [SerializeField] private Image addIconHorizontal;
        [SerializeField] private Color addColor = new Color32(0xFF, 0xD2, 0x5F, 0xFF);
        [Tooltip("빼는 버튼의 바탕색. 편성 확정보다 눈에 덜 띄게 한다.")]
        [SerializeField] private Color removeColor = new Color32(0x51, 0x39, 0x81, 0xFF);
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
        /// <summary>이 화면을 연 팀(편성을 고르던 팀).</summary>
        private Team? _pickingTeam;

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

            timer.Bind(session);
            spellSelect.Bind(session);
            spellSelect.Confirmed += _placement.SelectSpell;
            spellSlot.Button.onClick.AddListener(OnSpellSlotClicked);
            backButton.onClick.AddListener(_session.ReturnToLobby);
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
            bool visible = _placement.PickingTeam.HasValue || _placement.IsWaitingForLineup;
            panel.SetActive(visible);
            if (!visible)
            {
                _shown = false;
                return;
            }

            // 한 화면 교대에서 다음 팀 차례가 되면 처음부터 다시 연다.
            if (!_shown || (_placement.PickingTeam.HasValue && _placement.PickingTeam != _pickingTeam))
                Open();
            if (_placement.IsWaitingForLineup)
                spellSelect.Close();

            RefreshAll();
        }

        /// <summary>화면이 열릴 때: 편성의 첫 캐릭터(없으면 탭의 첫 캐릭터)를 본다.</summary>
        private void Open()
        {
            _shown = true;
            _pickingTeam = _placement.PickingTeam;
            spellSelect.Close();
            EnsureCards();

            IReadOnlyList<string> draft = _placement.LineupDraft;

            _tab = 0;
            _focusedId = draft.Count > 0 ? draft[0] : VisibleCards().Select(c => c.Character.Id).FirstOrDefault();
            _skillIndex = DefaultSkillIndex(Find(_focusedId));
            ResetCardScroll();
        }

        private void RefreshAll()
        {
            backButton.gameObject.SetActive(!_session.IsOnline);
            illustrationRightShade.SetActive(((RectTransform)panel.transform).rect.width > column.rect.width + 1f);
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
                    card.Set(FindFace(character.Id), character.Name, character.Id == _focusedId, _placement.LineupDraft.Contains(character.Id),
                        PlacementDraft.IsConfigured(character));
                }
            }
        }

        private void ResetCardScroll()
        {
            if (cardScroll != null)
                cardScroll.verticalNormalizedPosition = 1f;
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

        /// <summary>편성을 고르는(확정했으면 기다리는) 팀.</summary>
        private Team LineupTeam => _placement.PickingTeam ?? _session.SoleLocalTeam ?? Team.Player1;

        private CharacterDefinition Find(string characterId) =>
            characterId == null ? null : _cards.Select(c => c.Character).FirstOrDefault(c => c.Id == characterId);

        private Sprite FindFace(string characterId) => _visuals != null ? _visuals.FindFace(characterId) : null;
    }
}
