using MiniChess.Client.Board;
using MiniChess.Client.Interaction;
using MiniChess.Client.Tests.Support;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Presets;
using MiniChess.Core.Spells;
using MiniChess.Core.State;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 전투 선택의 팀 스펠 지정: 버튼, 대상 고르기, 취소, 확정, 칠하는 칸.
    /// Player1: 전사 (0,1), 궁수 (1,1), 재봉사 (2,1), 낫 (3,1). Player2: 같은 편성으로 y = 5. 해금 라운드까지 턴을 넘긴 뒤 시작한다.
    /// </summary>
    public class BattleSelectionSpellTests
    {
        private static readonly Position AllyA = new Position(0, 1);
        private static readonly Position AllyB = new Position(1, 1);
        private static readonly Position EnemyA = new Position(0, 5);
        private static readonly Position EnemyB = new Position(1, 5);
        private static readonly Position EmptyA = new Position(0, 3);
        private static readonly Position EmptyB = new Position(1, 3);

        private GameController _game;
        private FakeSelectionHost _host;
        private BattleSelection _selection;

        private void Start(string spellId, bool unlocked = true)
        {
            _game = GameController.Create(new GameConfig
            {
                Rules = PrototypeTestPreset.CreateRules(),
                Map = PrototypeTestPreset.CreateTestMap(),
                Characters = PrototypeTestPreset.CreateCharacters(),
                Skills = PrototypeTestPreset.CreateSkills(),
            });
            foreach (Team team in new[] { Team.Player1, Team.Player2 })
                Assert.True(_game.SelectLineup(new SelectLineupRequest(team, Lineup, spellId)).Success);
            Place(Team.Player1, 1);
            Place(Team.Player2, 5);
            while (unlocked && _game.GetSpell(Team.Player1).Usable != SpellFailReason.None)
                Assert.True(_game.EndTurn(new EndTurnRequest(_game.State.CurrentTeam)).Success);

            _host = new FakeSelectionHost(_game);
            _selection = new BattleSelection(_host, () => null);
        }

        private static readonly string[] Lineup = { WarriorPiece.PieceId, ArcherPiece.PieceId, SeamstressPiece.PieceId, ScythePiece.PieceId };

        private void Place(Team team, int y)
        {
            var placements = Lineup.Select((id, x) => new UnitPlacement(id, new Position(x, y))).ToList();
            Assert.True(_game.PlaceUnits(new PlaceUnitsRequest(team, placements)).Success);
        }

        private HashSet<Position> Marked(CellHighlight kind) =>
            _selection.Highlights.Where(mark => mark.Kind == kind).Select(mark => mark.Cell).ToHashSet();

        private HashSet<Position> UnitCells(Team team) =>
            _game.State.GetPlayer(team).Units.Select(unit => unit.Position.Value).ToHashSet();

        [Fact]
        public void Locked_ReportsWhy_AndDoesNotStart()
        {
            Start(SpellIds.Stun, unlocked: false);

            _selection.BeginSpell();

            Assert.False(_selection.IsSpellPending);
            Assert.Equal(new[] { FailReasonText.Describe(SpellFailReason.SpellLocked) }, _host.Failures);
        }

        [Fact]
        public void WithoutAUnit_MarksEnemies_AndCastsOnTheChosenOne()
        {
            Start(SpellIds.Stun);

            _selection.BeginSpell();
            Assert.True(_selection.IsSpellPending);
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(UnitCells(Team.Player2), Marked(CellHighlight.SpellTarget));

            _selection.OnCellClicked(EnemyA);
            Assert.Equal(CandidateKind.Spell, _selection.Candidate);
            Assert.True(_selection.CanConfirm);

            // 다른 대상을 누르면 대상만 바뀐다.
            _selection.OnCellClicked(EnemyB);
            Assert.Equal(new[] { EnemyB }, Marked(CellHighlight.SpellChosen));

            _selection.ConfirmCandidate();
            Assert.Equal(new[] { $"Spell [{EnemyB}]" }, _host.Sent);
            Assert.False(_selection.IsSpellPending);
            Assert.Equal(SpellFailReason.SpellOnCooldown, _game.GetSpell(Team.Player1).Usable);
        }

        [Fact]
        public void TappingElsewhere_CancelsOnlyTheSpell_AndKeepsTheUnit()
        {
            Start(SpellIds.Stun);
            _selection.OnCellClicked(AllyA);
            _selection.BeginSpell();

            _selection.OnCellClicked(EmptyA);

            Assert.False(_selection.IsSpellPending);
            Assert.Equal(AllyA, _selection.Selected.Position);
            Assert.Empty(_host.Failures);
            Assert.NotEmpty(Marked(CellHighlight.Move));
        }

        [Fact]
        public void Teleport_PicksAllyThenCell_AndCanRestartOrUndo()
        {
            Start(SpellIds.Teleport);
            _selection.BeginSpell();
            Assert.Equal(UnitCells(Team.Player1), Marked(CellHighlight.SpellTarget));

            _selection.OnCellClicked(AllyA);
            Assert.Equal(1, _selection.SpellChosenCount);
            Assert.Contains(EmptyA, Marked(CellHighlight.SpellTarget));
            _selection.OnCellClicked(EmptyA);
            Assert.Equal(CandidateKind.Spell, _selection.Candidate);

            // 다른 아군을 누르면 그 아군부터 다시 고른다.
            _selection.OnCellClicked(AllyB);
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(new[] { AllyB }, Marked(CellHighlight.SpellChosen));

            _selection.OnCellClicked(EmptyA);
            _selection.OnCellClicked(EmptyB);
            Assert.Equal(new[] { AllyB, EmptyB }.ToHashSet(), Marked(CellHighlight.SpellChosen));

            _selection.OnCancelClicked();
            Assert.Equal(1, _selection.SpellChosenCount);
            _selection.OnCellClicked(EmptyB);
            _selection.ConfirmCandidate();
            Assert.Equal(new[] { $"Spell [{AllyB} {EmptyB}]" }, _host.Sent);
        }

        [Fact]
        public void TeamSpell_IsReadyAtOnce_AndMarksAllAllies()
        {
            Start(SpellIds.Phalanx);

            _selection.BeginSpell();

            Assert.True(_selection.CanConfirm);
            Assert.Equal(UnitCells(Team.Player1), Marked(CellHighlight.SpellChosen));
            _selection.OnCellClicked(AllyA);
            Assert.True(_selection.IsSpellPending);

            _selection.ConfirmCandidate();
            Assert.Equal(new[] { "Spell []" }, _host.Sent);
        }

        [Fact]
        public void SkillButton_ReplacesTheSpell_AndStateChangeEndsIt()
        {
            Start(SpellIds.Stun);
            _selection.OnCellClicked(new Position(3, 1));
            _selection.BeginSpell();
            _selection.BeginSkill(ScythePiece.SlashId);
            Assert.False(_selection.IsSpellPending);
            Assert.Equal(ScythePiece.SlashId, _selection.PendingSkillId);

            _selection.BeginSpell();
            Assert.Null(_selection.PendingSkillId);
            _selection.OnStateChanged();
            Assert.False(_selection.IsSpellPending);
        }
    }
}
