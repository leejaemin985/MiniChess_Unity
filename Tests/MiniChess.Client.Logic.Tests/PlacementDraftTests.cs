using MiniChess.Client.Board;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Channels;
using MiniChess.Client.Interaction;
using MiniChess.Client.Network;
using MiniChess.Client.Presentation;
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
    /// 편성과 배치 단계: 편성 고르기와 확정, 상대 기다리기, 시작 칸 클릭(놓기, 옮기기, 맞바꾸기, 안내), 끌기, 칠할 칸, 확정 뒤 다음 팀으로 넘어가기.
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

        /// <summary>배치 단계로 가서 편성의 앞 count 명을 시작 칸 앞에서부터 놓는다.</summary>
        private (PlacementDraft Draft, List<string> Ids, IReadOnlyList<Position> Cells) StartPlacing(int count)
        {
            PlacementDraft draft = Start();
            List<string> ids = ConfirmBothLineups(draft).Select(c => c.Id).ToList();
            IReadOnlyList<Position> cells = Game.GetPlacementCells(draft.PlacingTeam.Value);
            for (int i = 0; i < count; i++)
            {
                draft.SelectCharacter(ids[i]);
                draft.OnCellClicked(cells[i]);
            }

            return (draft, ids, cells);
        }

        private Position OutsideCell(PlacementDraft draft) => Game.GetPlacementCells(TurnSystem.GetOpponent(draft.PlacingTeam.Value))[0];

        [Fact]
        public void CellClicks_PlacePickUpAndMove_AndExplainWhatCannotBeDone()
        {
            (PlacementDraft draft, List<string> ids, IReadOnlyList<Position> cells) = StartPlacing(0);

            draft.OnCellClicked(OutsideCell(draft));
            draft.OnCellClicked(cells[0]);
            Assert.Equal(new[] { "자기 영역(시작 칸)에만 배치할 수 있습니다", "배치할 캐릭터를 먼저 고르세요" }, _host.Failures);
            Assert.Empty(draft.Pending);

            draft.SelectCharacter(ids[0]);
            draft.OnCellClicked(cells[0]);
            Assert.Equal(ids[0], draft.Pending[cells[0]]);
            Assert.Null(draft.SelectedCharacterId);

            // 놓인 칸을 누르면 그 자리에 둔 채 고르고, 다시 누르면 푼다.
            draft.OnCellClicked(cells[0]);
            Assert.Equal(ids[0], draft.SelectedCharacterId);
            Assert.Equal(cells[0], draft.SelectedCell);
            Assert.Equal(ids[0], draft.Pending[cells[0]]);
            draft.OnCellClicked(cells[0]);
            Assert.Null(draft.SelectedCharacterId);
            Assert.Equal(ids[0], draft.Pending[cells[0]]);

            // 고른 뒤 다른 칸을 누르면 옮긴다.
            draft.OnCellClicked(cells[0]);
            draft.OnCellClicked(cells[1]);
            Assert.Equal(new[] { cells[1] }, draft.Pending.Keys);
            Assert.Null(draft.SelectedCharacterId);

            draft.OnCellClicked(cells[1]);
            draft.OnCancelClicked();
            Assert.Null(draft.SelectedCharacterId);
            Assert.Equal(ids[0], draft.Pending[cells[1]]);
        }

        [Fact]
        public void ClickingAnotherPlacedCharacter_SwapsPlaces()
        {
            (PlacementDraft draft, List<string> ids, IReadOnlyList<Position> cells) = StartPlacing(2);

            draft.OnCellClicked(cells[0]);
            draft.OnCellClicked(cells[1]);

            Assert.Equal(ids[1], draft.Pending[cells[0]]);
            Assert.Equal(ids[0], draft.Pending[cells[1]]);
            Assert.Equal(2, draft.Pending.Count);
            Assert.Null(draft.SelectedCharacterId);
        }

        // 아직 놓지 않은 캐릭터로 놓인 캐릭터의 칸을 누르면 자리를 넘겨받고, 밀려난 캐릭터를 이어서 놓을 수 있다.
        [Fact]
        public void PlacingANewCharacterOnAnOccupiedCell_PicksUpTheOneThatWasThere()
        {
            (PlacementDraft draft, List<string> ids, IReadOnlyList<Position> cells) = StartPlacing(1);

            draft.SelectCharacter(ids[1]);
            draft.OnCellClicked(cells[0]);

            Assert.Equal(ids[1], draft.Pending[cells[0]]);
            Assert.False(draft.IsPlaced(ids[0]));
            Assert.Equal(ids[0], draft.SelectedCharacterId);
        }

        [Fact]
        public void Drag_MovesOrSwaps_AndDroppingElsewhereKeepsThePlace()
        {
            (PlacementDraft draft, List<string> ids, IReadOnlyList<Position> cells) = StartPlacing(2);
            Assert.True(draft.CanDrag(cells[0]));
            Assert.False(draft.CanDrag(cells[2]));

            draft.BeginDrag(cells[0]);
            Assert.Equal(ids[0], draft.SelectedCharacterId);
            draft.EndDrag(cells[2]);
            Assert.Equal(ids[0], draft.Pending[cells[2]]);
            Assert.False(draft.Pending.ContainsKey(cells[0]));
            Assert.Null(draft.SelectedCharacterId);

            draft.BeginDrag(cells[2]);
            draft.EndDrag(cells[1]);
            Assert.Equal(ids[0], draft.Pending[cells[1]]);
            Assert.Equal(ids[1], draft.Pending[cells[2]]);

            // 시작 칸 밖, 판 밖(끌기 취소), 제자리에 놓으면 그대로이고 고른 상태로 남는다.
            foreach (Position? dropped in new Position?[] { OutsideCell(draft), null, cells[1] })
            {
                draft.BeginDrag(cells[1]);
                draft.OnHoverChanged(cells[0]);
                draft.EndDrag(dropped);
                Assert.Equal(ids[0], draft.Pending[cells[1]]);
                Assert.Equal(ids[0], draft.SelectedCharacterId);
                Assert.Null(draft.TargetCell);
            }

            Assert.Empty(_host.Failures);
        }

        // 끄는 동안 제한 시간이 끝나 배치가 확정되면, 뒤늦게 놓아도 다음 팀 배치에 영향이 없다.
        [Fact]
        public void Drag_EndingAfterThePlacementIsOver_DoesNothing()
        {
            (PlacementDraft draft, List<string> _, IReadOnlyList<Position> cells) = StartPlacing(4);
            draft.BeginDrag(cells[0]);
            draft.Confirm();
            draft.OnStateChanged();

            draft.EndDrag(Game.GetPlacementCells(draft.PlacingTeam.Value)[0]);
            Assert.Empty(draft.Pending);
            Assert.Null(draft.SelectedCharacterId);
        }

        [Fact]
        public void Target_FollowsThePointerOverStartCells_OnlyWhileACharacterIsSelected()
        {
            (PlacementDraft draft, List<string> ids, IReadOnlyList<Position> cells) = StartPlacing(2);
            int redraws = 0;
            draft.HighlightsChanged += () => redraws++;

            draft.OnHoverChanged(cells[3]);
            Assert.Null(draft.TargetCell);
            Assert.Equal(0, redraws);

            draft.OnCellClicked(cells[0]);
            Assert.Null(draft.TargetCell); // 고르기 전에 가리키던 칸은 쓰지 않는다
            draft.OnHoverChanged(cells[3]);
            Assert.Equal(cells[3], draft.TargetCell);
            Assert.False(draft.IsSwapTarget);
            draft.OnHoverChanged(cells[1]);
            Assert.True(draft.IsSwapTarget);
            draft.OnHoverChanged(cells[0]);
            Assert.Null(draft.TargetCell);
            draft.OnHoverChanged(OutsideCell(draft));
            Assert.Null(draft.TargetCell);

            // 아직 놓지 않은 캐릭터는 놓을 칸만 보이고 맞바꾸기가 아니다.
            draft.SelectCharacter(ids[2]);
            draft.OnHoverChanged(cells[1]);
            Assert.Equal(cells[1], draft.TargetCell);
            Assert.Null(draft.SelectedCell);
            Assert.False(draft.IsSwapTarget);
        }

        [Fact]
        public void ResolveOverlap_PrefersTheBody_ExceptTheSelectedOneCoveringAStartCell()
        {
            (PlacementDraft draft, List<string> _, IReadOnlyList<Position> cells) = StartPlacing(2);
            Assert.Equal(cells[0], draft.ResolveOverlap(cells[0], cells[3]));

            draft.OnCellClicked(cells[0]);
            Assert.Equal(cells[3], draft.ResolveOverlap(cells[0], cells[3]));
            Assert.Equal(cells[0], draft.ResolveOverlap(cells[0], OutsideCell(draft)));
            Assert.Equal(cells[1], draft.ResolveOverlap(cells[1], cells[3]));
        }

        [Fact]
        public void Highlights_TellApartEmptyPlacedSelectedAndTargetCells_OnlyWhilePlacing()
        {
            Assert.Empty(Start().Highlights);

            (PlacementDraft draft, List<string> _, IReadOnlyList<Position> cells) = StartPlacing(2);
            draft.OnCellClicked(cells[0]);
            draft.OnHoverChanged(cells[2]);

            List<(Position Cell, CellHighlight Kind)> highlights = draft.Highlights.ToList();
            Assert.Equal(cells, highlights.Select(h => h.Cell));
            Assert.Equal(
                new[] { CellHighlight.PlaceSelected, CellHighlight.Placed, CellHighlight.PlaceTarget },
                highlights.Take(3).Select(h => h.Kind));
            Assert.All(highlights.Skip(3), h => Assert.Equal(CellHighlight.PlaceCell, h.Kind));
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

        /// <summary>지금 배치할 팀의 편성을 시작 칸 앞에서부터 놓고 확정한다.</summary>
        private void PlaceTeam(PlacementDraft draft)
        {
            IReadOnlyList<Position> cells = Game.GetPlacementCells(draft.PlacingTeam.Value);
            List<string> lineup = draft.Lineup.ToList();
            for (int i = 0; i < lineup.Count; i++)
            {
                draft.SelectCharacter(lineup[i]);
                draft.OnCellClicked(cells[i]);
            }

            draft.Confirm();
            draft.OnStateChanged();
        }

        [Fact]
        public void Tokens_KeepTheConfirmedTeamUntilTheBattleStarts()
        {
            PlacementDraft draft = Start();
            List<CharacterDefinition> picks = ConfirmBothLineups(draft);
            Team first = draft.PlacingTeam.Value;
            Team second = TurnSystem.GetOpponent(first);
            Assert.Empty(PlacementTokens.Collect(draft, Game.State));

            IReadOnlyList<Position> cells = Game.GetPlacementCells(first);
            draft.SelectCharacter(picks[0].Id);
            draft.OnCellClicked(cells[0]);
            draft.OnCellClicked(cells[0]);
            PlacementTokenInfo token = Assert.Single(PlacementTokens.Collect(draft, Game.State));
            Assert.Equal((first, picks[0].Id, cells[0], true), (token.Team, token.CharacterId, token.Cell, token.IsSelected));
            draft.OnCellClicked(cells[0]);

            PlaceTeam(draft);
            Assert.Equal(second, draft.PlacingTeam);
            List<PlacementTokenInfo> confirmed = PlacementTokens.Collect(draft, Game.State);
            Assert.Equal(draft.RequiredCount, confirmed.Count);
            Assert.All(confirmed, info => Assert.True(info.Team == first && !info.IsSelected));

            PlaceTeam(draft);
            Assert.Equal(GamePhase.Battle, Game.State.Phase);
            Assert.Empty(PlacementTokens.Collect(draft, Game.State));
        }

        [Fact]
        public void SpawnOrder_BringsOneUnitOfEachTeamPerStep_InPlacementOrder()
        {
            PlacementDraft draft = Start();
            ConfirmBothLineups(draft);
            int perTeam = draft.RequiredCount;
            PlaceTeam(draft);
            PlaceTeam(draft);

            List<List<int>> steps = SpawnOrder.Collect(Game.State);
            Assert.Equal(perTeam, steps.Count);
            Assert.All(steps, step => Assert.Equal(2, step.Count));
            foreach (Team team in new[] { Team.Player1, Team.Player2 })
            {
                IEnumerable<int> spawned = steps.SelectMany(step => step).Where(id => Game.State.FindUnit(id).Team == team);
                Assert.Equal(Game.State.GetPlayer(team).Units.Select(unit => unit.Id), spawned);
            }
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
