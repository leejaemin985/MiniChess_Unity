using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Spells;
using MiniChess.Core.State;
using MiniChess.Core.Turns;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    /// <summary>
    /// 대진 화면(프리팹 Resources/UI/VersusScreen): 편성을 마치고 배치하기 전에 두 팀의 픽과 스펠을 마주 보여 준다. 위가 보는 사람의 팀이다.
    /// 보일 때는 VersusReveal 이 정하고, 버튼을 누르거나 시간이 지나면 닫혀 그 아래의 배치 화면이 나온다. 등장 연출은 부분 파일 VersusView.Motion 에 있다.
    /// 모양은 프리팹에서 자유롭게 바꾸고, 아래 참조만 유지하면 된다.
    /// </summary>
    public partial class VersusView : MonoBehaviour
    {
        public const string ResourcePath = "UI/VersusScreen";

        /// <summary>한 팀이 보일 것: 분대 이름, 캐릭터(고른 순서), 스펠. 스펠이 없으면 SpellName 은 null.</summary>
        private struct Squad
        {
            public string Title;
            public IReadOnlyList<(CharacterVisual Visual, string Name)> Characters;
            public string SpellName;
            public Sprite SpellIcon;
        }

        [Serializable]
        private struct SquadPanel
        {
            [Tooltip("분대 이름과 스펠이 있는 띠.")]
            public RectTransform banner;
            public TMP_Text title;
            [Tooltip("왼쪽부터 고른 순서.")]
            public VersusCardView[] cards;
            [Tooltip("스펠 아이콘과 이름 묶음. 스펠이 없으면 끈다.")]
            public GameObject spell;
            public Image spellIcon;
            public TMP_Text spellName;
        }

        [Tooltip("보이고 숨길 묶음(캔버스 아래 패널).")]
        [SerializeField] private GameObject panel;
        [SerializeField] private SquadPanel top;
        [SerializeField] private SquadPanel bottom;
        [SerializeField] private Button nextButton;

        [Tooltip("화면이 열리고 저절로 넘어갈 때까지의 시간(초). 등장 연출을 포함한다.")]
        [SerializeField, Min(0f)] private float autoNextSeconds = 5f;

        private GameSession _session;
        private readonly VersusReveal _reveal = new VersusReveal();
        private bool _shown;
        private float _elapsed;

        private void Awake()
        {
            KoreanFont.ApplyToDefaultTexts(gameObject);
            nextButton.onClick.AddListener(Dismiss);
            BuildMotion();
            panel.SetActive(false);
        }

        public void Bind(GameSession session)
        {
            _session = session;
            _session.StateChanged += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_session != null)
                _session.StateChanged -= Refresh;
        }

        private void Refresh()
        {
            GameState state = _session.State;
            bool hasLocalTeam = state != null && (_session.IsLocallyControlled(Team.Player1) || _session.IsLocallyControlled(Team.Player2));
            bool show = _reveal.ShouldShow(state, _session.MatchId, hasLocalTeam);
            if (show == _shown)
                return;

            _shown = show;
            panel.SetActive(show);
            if (!show)
                return;

            Team mine = _session.SoleLocalTeam ?? Team.Player1;
            Fill(top, CreateSquad(state, mine));
            Fill(bottom, CreateSquad(state, TurnSystem.GetOpponent(mine)));
            _elapsed = 0f;
            ApplyMotion(0f);
        }

        private void Update()
        {
            if (!_shown)
                return;

            // 화면을 처음 켜는 프레임이 길어도 연출 앞부분을 건너뛰지 않는다.
            _elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            ApplyMotion(_elapsed);
            if (_elapsed >= autoNextSeconds)
                Dismiss();
        }

        private void Dismiss()
        {
            _reveal.Dismiss(_session.MatchId);
            Refresh();
        }

        private Squad CreateSquad(GameState state, Team team)
        {
            PlayerState player = state.GetPlayer(team);
            CharacterVisualCatalog characters = _session.Content.Lobby.Characters;
            SpellVisualCatalog spells = _session.Content.Lobby.Spells;
            SpellDefinition spell = player.SpellId != null ? state.Spells.Find(player.SpellId) : null;

            return new Squad
            {
                Title = SquadTitle(team),
                Characters = player.Lineup
                    .Select(id => (characters != null ? characters.Find(id) : null, state.Characters.Find(id)?.Name ?? id))
                    .ToList(),
                SpellName = spell?.Name,
                SpellIcon = spell != null && spells != null ? spells.FindIcon(spell.Id, out _) : null,
            };
        }

        private string SquadTitle(Team team)
        {
            Team? mine = _session.SoleLocalTeam;
            if (!mine.HasValue)
                return $"{TeamText.Name(team)} 분대";
            return team == mine.Value ? "아군 분대" : "상대 분대";
        }

        private static void Fill(SquadPanel target, Squad squad)
        {
            target.title.text = squad.Title;

            for (int i = 0; i < target.cards.Length; i++)
            {
                bool used = i < squad.Characters.Count;
                target.cards[i].gameObject.SetActive(used);
                if (used)
                    target.cards[i].Set(squad.Characters[i].Visual, squad.Characters[i].Name);
            }

            target.spell.SetActive(squad.SpellName != null);
            target.spellName.text = squad.SpellName;
            target.spellIcon.sprite = squad.SpellIcon;
            target.spellIcon.enabled = squad.SpellIcon != null;
        }
    }
}
