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
    /// 배치 단계: 편성 고르기와 확정, 시작 칸 클릭(놓기, 빼기, 옮기기, 안내), 칠할 칸, 확정 뒤 다음 팀으로 넘어가기.
    /// 경기는 실제 로컬 경기(배치 단계부터)이고, 팀 조작은 _player1, _player2 로 정한다.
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

        /// <summary>배치에 쓸 수 있는 캐릭터를 앞에서부터 팀 인원만큼 편성하고 스펠(회복)과 함께 확정한다.</summary>
        private List<CharacterDefinition> ConfirmLineup(PlacementDraft draft)
        {
            List<CharacterDefinition> picks = Game.GetCharacters().Where(PlacementDraft.IsConfigured).Take(draft.RequiredCount).ToList();
            draft.StartLineupEdit(Game.GetCharacters().Select(c => c.Id));
            foreach (CharacterDefinition character in picks)
                draft.ToggleLineup(character);
            draft.SelectSpell(SpellIds.Recover);
            draft.ConfirmLineup();
            return picks;
        }

        [Fact]
        public void Lineup_CanBeConfirmedOnlyWhenFull_AndNotBeyondTheTeamSize()
        {
            PlacementDraft draft = Start();
            draft.SelectSpell(SpellIds.Stun);
            List<CharacterDefinition> configured = Game.GetCharacters().Where(PlacementDraft.IsConfigured).ToList();
            Assert.True(configured.Count > draft.RequiredCount);
            Assert.Equal(Game.State.Rules.Match.FirstTeam, draft.PlacingTeam);

            draft.StartLineupEdit(Game.GetCharacters().Select(c => c.Id));
            foreach (CharacterDefinition character in configured.Take(draft.RequiredCount - 1))
                draft.ToggleLineup(character);
            Assert.False(draft.CanConfirmLineup);
            draft.ConfirmLineup();
            Assert.False(draft.IsLineupConfirmed);

            draft.ToggleLineup(configured[draft.RequiredCount - 1]);
            Assert.True(draft.CanConfirmLineup);
            Assert.False(draft.CanToggleLineup(configured[draft.RequiredCount]));
            draft.ToggleLineup(configured[draft.RequiredCount]);
            Assert.Equal(draft.RequiredCount, draft.LineupDraft.Count);

            // 편성에 있는 캐릭터는 늘 뺄 수 있다.
            Assert.True(draft.CanToggleLineup(configured[0]));

            draft.ConfirmLineup();
            Assert.True(draft.IsLineupConfirmed);
            Assert.Equal(configured.Take(draft.RequiredCount).Select(c => c.Id), draft.Lineup);
        }

        [Fact]
        public void ReopenLineup_StartsTheNextEditFromTheLastLineup()
        {
            PlacementDraft draft = Start();
            List<CharacterDefinition> picks = ConfirmLineup(draft);

            draft.ReopenLineup();
            Assert.False(draft.IsLineupConfirmed);

            draft.StartLineupEdit(Game.GetCharacters().Select(c => c.Id));
            Assert.Equal(picks.Select(c => c.Id), draft.LineupDraft);

            // 이번 경기에 없는 캐릭터는 처음 값에서 빠진다.
            draft.StartLineupEdit(picks.Skip(1).Select(c => c.Id));
            Assert.Equal(picks.Skip(1).Select(c => c.Id), draft.LineupDraft);
        }

        [Fact]
        public void Spell_IsRequiredForTheLineup_AndKeptWhenTheLineupIsReopened()
        {
            PlacementDraft draft = Start();
            foreach (CharacterDefinition character in Game.GetCharacters().Where(PlacementDraft.IsConfigured).Take(draft.RequiredCount))
                draft.ToggleLineup(character);

            Assert.True(draft.IsLineupFull);
            Assert.True(draft.NeedsSpell);
            Assert.False(draft.CanConfirmLineup);
            draft.ConfirmLineup();
            Assert.False(draft.IsLineupConfirmed);

            draft.SelectSpell("SPELL_UNKNOWN");
            Assert.Null(draft.SpellId);

            draft.SelectSpell(SpellIds.Stun);
            draft.SelectSpell(SpellIds.Teleport);
            Assert.Equal(SpellIds.Teleport, draft.SpellId);
            Assert.True(draft.CanConfirmLineup);

            // 확정한 뒤에는 편성 변경으로 돌아와야 바꿀 수 있고, 고른 스펠은 남아 있다.
            draft.ConfirmLineup();
            draft.SelectSpell(SpellIds.Stun);
            Assert.Equal(SpellIds.Teleport, draft.SpellId);
            draft.ReopenLineup();
            Assert.Equal(SpellIds.Teleport, draft.SpellId);
            draft.SelectSpell(SpellIds.Stun);
            Assert.Equal(SpellIds.Stun, draft.SpellId);
        }

        [Fact]
        public void CellClicks_PlaceRemoveAndMove_AndExplainWhatCannotBeDone()
        {
            PlacementDraft draft = Start();
            Team team = draft.PlacingTeam.Value;
            List<CharacterDefinition> picks = ConfirmLineup(draft);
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
        public void Highlights_ShowStartCells_AndPlacedCellsAsSelected_OnlyAfterTheLineupIsConfirmed()
        {
            PlacementDraft draft = Start();
            Team team = draft.PlacingTeam.Value;
            Assert.Empty(draft.Highlights);

            List<CharacterDefinition> picks = ConfirmLineup(draft);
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
            Team first = draft.PlacingTeam.Value;
            List<CharacterDefinition> picks = ConfirmLineup(draft);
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
            Assert.Equal(SpellIds.Recover, _match.Authority.State.GetPlayer(first).SpellId);
            Assert.Null(draft.SpellId);
            Assert.Equal(TurnSystem.GetOpponent(first), draft.PlacingTeam);
            Assert.False(draft.IsLineupConfirmed);
            Assert.Empty(draft.Pending);
            Assert.Empty(draft.Lineup);
            Assert.Empty(_host.Failures);
        }

        [Fact]
        public void BotTeam_IsNotPlacedFromThisScreen()
        {
            _player1 = PlayerControl.Bot;
            PlacementDraft draft = Start();

            Assert.Equal(Team.Player1, _match.GetPlacingTeam(Game.State));
            Assert.Null(draft.PlacingTeam);
            Assert.Empty(draft.Highlights);
        }
    }
}
