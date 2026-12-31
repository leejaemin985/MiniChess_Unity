using MiniChess.Client.Board;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Channels;
using MiniChess.Client.Interaction;
using MiniChess.Client.Network;
using MiniChess.Client.Tests.Support;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Spells;
using MiniChess.Core.State;
using MiniChess.Core.Turns;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 편성과 배치 단계: 편성 고르기와 확정, 상대 기다리기, 시작 칸 클릭(놓기, 빼기, 옮기기, 안내), 칠할 칸, 확정 뒤 다음 팀으로 넘어가기.
    /// 경기는 실제 로컬 경기(편성 단계부터)이고, 팀 조작은 _player1, _player2 로 정한다.
    /// </summary>
    public class PlacementDraftTests
    {
        private PlayerControl _player1 = PlayerControl.Human;
        private PlayerControl _player2 = PlayerControl.Human;
        private FakePlacementHost _host;
        private MatchSession _match;

        private PlacementDraft Start()
        {
            _match = new MatchSession(OnlineHarness.CreateUnusedClient(),() => false, team => team == Team.Player1 ? _player1 : _player2, new TestLog());
            GameController view = _match.StartLocal(new LocalMatchSettings
            {
                Player1IsBot = _player1 == PlayerControl.Bot,
                Player2IsBot = _player2 == PlayerControl.Bot,
            });
            Assert.NotNull(view);
            _match.Begin(view);

            _host = new FakePlacementHost(_match);
            var draft = new PlacementDraft(_host);
            draft.OnStateChanged();
            return draft;
        }

        private GameController Game => _match.Game;

        private List<CharacterDefinition> Configured => Game.GetCharacters().Where(PlacementDraft.IsConfigured).ToList();

        /// <summary>지금 고르는 팀으로 쓸 수 있는 캐릭터를 앞에서부터 팀 인원만큼 편성하고 스펠과 함께 확정한다.</summary>
        private List<CharacterDefinition> ConfirmLineup(PlacementDraft draft, string spellId = SpellIds.Recover)
        {
            List<CharacterDefinition> picks = Configured.Take(draft.RequiredCount).ToList();
            foreach (CharacterDefinition character in picks)
                draft.ToggleLineup(character);
            draft.SelectSpell(spellId);
            draft.ConfirmLineup();
            draft.OnStateChanged();
            return picks;
        }

        /// <summary>두 팀 편성을 마쳐 배치 단계로 넘어간다. 배치할 첫 팀의 편성을 돌려준다.</summary>
        private List<CharacterDefinition> ConfirmBothLineups(PlacementDraft draft)
        {
            List<CharacterDefinition> picks = ConfirmLineup(draft);
            ConfirmLineup(draft);
            Assert.Equal(GamePhase.Setup, Game.State.Phase);
            return picks;
        }

        [Fact]
        public void Lineup_CanBeConfirmedOnlyWhenFull_AndNotBeyondTheTeamSize()
        {
            PlacementDraft draft = Start();
            Team first = Game.State.Rules.Match.FirstTeam;
            draft.SelectSpell(SpellIds.Stun);
            List<CharacterDefinition> configured = Configured;
            Assert.True(configured.Count > draft.RequiredCount);
            Assert.Equal(first, draft.PickingTeam);
            Assert.Null(draft.PlacingTeam);

            foreach (CharacterDefinition character in configured.Take(draft.RequiredCount - 1))
                draft.ToggleLineup(character);
            Assert.False(draft.CanConfirmLineup);
            draft.ConfirmLineup();
            Assert.False(Game.State.GetPlayer(first).HasLineup);

            draft.ToggleLineup(configured[draft.RequiredCount - 1]);
            Assert.True(draft.CanConfirmLineup);
            Assert.False(draft.CanToggleLineup(configured[draft.RequiredCount]));
            draft.ToggleLineup(configured[draft.RequiredCount]);
            Assert.Equal(draft.RequiredCount, draft.LineupDraft.Count);

            // 편성에 있는 캐릭터는 늘 뺄 수 있다.
            Assert.True(draft.CanToggleLineup(configured[0]));

            draft.ConfirmLineup();
            Assert.Equal(configured.Take(draft.RequiredCount).Select(c => c.Id), Game.State.GetPlayer(first).Lineup);
            Assert.Equal(SpellIds.Stun, Game.State.GetPlayer(first).SpellId);
        }

        [Fact]
        public void Lineups_GoTeamByTeam_ThenPlacementStartsWithTheFirstTeam()
        {
            PlacementDraft draft = Start();
            Team first = draft.PickingTeam.Value;

            List<CharacterDefinition> picks = ConfirmLineup(draft);
            Assert.Equal(TurnSystem.GetOpponent(first), draft.PickingTeam);
            Assert.False(draft.IsWaitingForLineup);
            Assert.Empty(draft.LineupDraft); // 앞 팀이 고른 것이 다음 팀 화면에 남지 않는다
            Assert.Null(draft.SpellId);

            ConfirmLineup(draft);
            Assert.Null(draft.PickingTeam);
            Assert.Equal(first, draft.PlacingTeam);
            Assert.Equal(picks.Select(c => c.Id), draft.Lineup);
        }

        [Fact]
        public void Spell_IsRequiredForTheLineup()
        {
            PlacementDraft draft = Start();
            foreach (CharacterDefinition character in Configured.Take(draft.RequiredCount))
                draft.ToggleLineup(character);

            Assert.True(draft.IsLineupFull);
            Assert.True(draft.NeedsSpell);
            Assert.False(draft.CanConfirmLineup);
            draft.ConfirmLineup();
            Assert.False(Game.State.GetPlayer(draft.PickingTeam.Value).HasLineup);

            draft.SelectSpell("SPELL_UNKNOWN");
            Assert.Null(draft.SpellId);

            draft.SelectSpell(SpellIds.Stun);
            draft.SelectSpell(SpellIds.Teleport);
            Assert.Equal(SpellIds.Teleport, draft.SpellId);
            Assert.True(draft.CanConfirmLineup);
        }

        // 상대(봇)가 아직 고르는 중이면 확정한 편성을 보인 채로 잠근다. 상대가 먼저 고른 것만으로는 내가 고르던 것이 지워지지 않는다.
        [Fact]
        public void AgainstABot_WaitsAfterConfirming_AndKeepsTheDraftWhenTheBotPicksFirst()
        {
            _player2 = PlayerControl.Bot;
            PlacementDraft draft = Start();
            List<CharacterDefinition> picks = ConfirmLineup(draft, SpellIds.Endure);

            Assert.True(draft.IsWaitingForLineup);
            Assert.Null(draft.PickingTeam);
            Assert.Equal(picks.Select(c => c.Id), draft.LineupDraft);
            Assert.Equal(SpellIds.Endure, draft.SpellId);
            Assert.False(draft.CanToggleLineup(picks[0]));
            draft.SelectSpell(SpellIds.Stun);
            Assert.Equal(SpellIds.Endure, draft.SpellId);

            draft = Start();
            draft.ToggleLineup(Configured[0]);
            Assert.True(_match.TrySelectLineup(Team.Player2, Configured.Take(draft.RequiredCount).Select(c => c.Id).ToList()));
            draft.OnStateChanged();
            Assert.Equal(new[] { Configured[0].Id }, draft.LineupDraft);
            Assert.True(Game.State.GetPlayer(Team.Player2).HasLineup);
            Assert.Empty(Game.State.GetPlayer(Team.Player2).Lineup);
        }

        // 사람이 후공이어도 봇을 기다리지 않고 바로 고른다.
        [Fact]
        public void HumanSecondTeam_PicksWithoutWaitingForTheBot()
        {
            _player1 = PlayerControl.Bot;
            PlacementDraft draft = Start();

            Assert.Equal(Team.Player2, draft.PickingTeam);
        }

        [Fact]
        public void CellClicks_PlaceRemoveAndMove_AndExplainWhatCannotBeDone()
        {
            PlacementDraft draft = Start();
            List<CharacterDefinition> picks = ConfirmBothLineups(draft);
            Team team = draft.PlacingTeam.Value;
            IReadOnlyList<Position> cells = Game.GetPlacementCells(team);

            draft.OnCellClicked(Game.GetPlacementCells(TurnSystem.GetOpponent(team))[0]);
            draft.OnCellClicked(cells[0]);
            Assert.Equal(new[] { "자기 영역(시작 칸)에만 배치할 수 있습니다", "배치할 캐릭터를 먼저 고르세요" }, _host.Failures);
            Assert.Empty(draft.Pending);

            draft.SelectCharacter(picks[0].Id);
            draft.OnCellClicked(cells[0]);
            Assert.Equal(picks[0].Id, draft.Pending[cells[0]]);
            Assert.Null(draft.SelectedCharacterId);

            // 놓인 캐릭터를 다른 칸에 놓으면 자리를 옮긴다.
            draft.SelectCharacter(picks[0].Id);
            draft.OnCellClicked(cells[1]);
            Assert.Equal(new[] { cells[1] }, draft.Pending.Keys);

            // 놓인 칸을 누르면 빼고 그 캐릭터를 다시 고른 상태가 된다.
            draft.OnCellClicked(cells[1]);
            Assert.Empty(draft.Pending);
            Assert.Equal(picks[0].Id, draft.SelectedCharacterId);

            draft.OnCancelClicked();
            Assert.Null(draft.SelectedCharacterId);
        }

        [Fact]
        public void Highlights_ShowStartCells_AndPlacedCellsAsSelected_OnlyWhilePlacing()
        {
            PlacementDraft draft = Start();
            Assert.Empty(draft.Highlights);

            List<CharacterDefinition> picks = ConfirmBothLineups(draft);
            Team team = draft.PlacingTeam.Value;
            Position first = Game.GetPlacementCells(team)[0];
            draft.SelectCharacter(picks[0].Id);
            draft.OnCellClicked(first);

            List<(Position Cell, CellHighlight Kind)> highlights = draft.Highlights.ToList();
            Assert.Equal(Game.GetPlacementCells(team), highlights.Select(h => h.Cell));
            Assert.Equal(CellHighlight.Selected, highlights.Single(h => h.Cell == first).Kind);
            Assert.All(highlights.Where(h => h.Cell != first), h => Assert.Equal(CellHighlight.Move, h.Kind));
        }

        [Fact]
        public void Confirm_PlacesTheTeam_AndTheNextTeamStartsWithAnEmptyDraft()
        {
            PlacementDraft draft = Start();
            List<CharacterDefinition> picks = ConfirmBothLineups(draft);
            Team first = draft.PlacingTeam.Value;
            IReadOnlyList<Position> cells = Game.GetPlacementCells(first);
            for (int i = 0; i < picks.Count; i++)
            {
                draft.SelectCharacter(picks[i].Id);
                draft.OnCellClicked(cells[i]);
            }

            Assert.True(draft.CanConfirm);
            draft.Confirm();
            draft.OnStateChanged();

            Assert.True(Game.State.GetPlayer(first).HasPlaced);
            Assert.Equal(TurnSystem.GetOpponent(first), draft.PlacingTeam);
            Assert.Empty(draft.Pending);
            Assert.Empty(_host.Failures);
        }

        [Fact]
        public void BotTeam_IsNotPlacedFromThisScreen()
        {
            _player1 = PlayerControl.Bot;
            PlacementDraft draft = Start();
            Assert.True(_match.TrySelectLineup(Team.Player1, Configured.Take(draft.RequiredCount).Select(c => c.Id).ToList()));
            ConfirmLineup(draft);

            Assert.Equal(Team.Player1, _match.GetPlacingTeam(Game.State));
            Assert.Null(draft.PlacingTeam);
            Assert.Empty(draft.Highlights);
        }
    }
}
