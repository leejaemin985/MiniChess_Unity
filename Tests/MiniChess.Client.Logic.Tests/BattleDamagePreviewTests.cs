using MiniChess.Client.Board;
using MiniChess.Client.Interaction;
using MiniChess.Client.Tests.Support;
using MiniChess.Core.Actions;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Presets;
using Xunit;

namespace MiniChess.Client.Tests
{
    public class BattleDamagePreviewTests
    {
        private readonly BattleSelection _selection;
        private static readonly Position Obstacle = new Position(1, 3);
        private static readonly Position Enemy = new Position(1, 5);

        public BattleDamagePreviewTests()
        {
            var game = GameController.Create(new GameConfig
            {
                Rules = PrototypeTestPreset.CreateRules(),
                Map = PrototypeTestPreset.CreateTestMap(),
                Characters = PrototypeTestPreset.CreateCharacters(),
                Skills = PrototypeTestPreset.CreateSkills(),
            });
            var pieces = new[] { WarriorPiece.PieceId, AssassinPiece.PieceId, SeamstressPiece.PieceId, ScythePiece.PieceId };
            foreach (var team in new[] { Team.Player1, Team.Player2 })
            {
                int row = team == Team.Player1 ? 1 : 5;
                var units = pieces.Select((id, x) => new UnitPlacement(id, new Position(x, row))).ToList();
                Assert.True(game.PlaceUnits(new PlaceUnitsRequest(team, units)).Success);
            }

            _selection = new BattleSelection(new FakeSelectionHost(game), () => null);
            _selection.OnCellClicked(new Position(2, 1));
            _selection.BeginSkill(SeamstressPiece.ObstacleId);
            _selection.OnCellClicked(Obstacle);
            _selection.ConfirmCandidate();
            _selection.OnStateChanged();
            Assert.True(game.State.Board.GetCell(Obstacle).HasObstacle);
            _selection.OnCellClicked(new Position(1, 1));
        }

        [Fact]
        public void AttackOnObstacle_UsesAttackPowerAndClearsOnCancel()
        {
            _selection.OnCellClicked(new Position(2, 1));
            _selection.BeginAttack();
            _selection.OnCellClicked(Obstacle);
            Assert.Equal(CandidateKind.AttackObstacle, _selection.Candidate);
            Assert.Equal(1, _selection.PreviewObstacleCount);
            Assert.Equal(_selection.Selected.Stats.Attack, _selection.PreviewDamagePerEnemy);
            Assert.Empty(_selection.PreviewLosses);
            _selection.CancelCandidate();
            Assert.Equal(0, _selection.PreviewObstacleCount);
            Assert.Empty(_selection.PreviewDamageText);
        }

        [Fact]
        public void Shuriken_PreviewsDamageOnObstacle_AndMovementOnRetreatCell()
        {
            var step = new Position(1, 0);
            _selection.BeginSkill(AssassinPiece.ShurikenId);
            _selection.OnCellClicked(Obstacle);
            _selection.OnCellClicked(step);
            Assert.True(_selection.CanConfirm);
            Assert.Contains((Obstacle, CellHighlight.SkillArea), _selection.Highlights);
            Assert.DoesNotContain((step, CellHighlight.SkillArea), _selection.Highlights);
            Assert.Contains((step, CellHighlight.Candidate), _selection.Highlights);
            Assert.Equal(1, _selection.PreviewObstacleCount);
            Assert.Empty(_selection.PreviewEnemies);
            Assert.Equal(4, _selection.PreviewDamagePerEnemy);
        }

        [Fact]
        public void Chain_CountsObstacleAndEnemy_ExcludesLanding_AndRecalculatesAfterBack()
        {
            var landing = new Position(1, 4);
            _selection.BeginSkill(AssassinPiece.ChainSlashId);
            _selection.OnCellClicked(Obstacle);
            _selection.OnCellClicked(Enemy);
            _selection.OnCellClicked(landing);
            Assert.True(_selection.CanConfirm);
            Assert.Equal(1, _selection.PreviewObstacleCount);
            Assert.Equal(Enemy, Assert.Single(_selection.PreviewEnemies).Position);
            Assert.Equal(6, _selection.PreviewDamagePerEnemy);
            Assert.Equal((6, 0), Assert.Single(_selection.PreviewLosses).Value);
            Assert.DoesNotContain((landing, CellHighlight.SkillHit), _selection.Highlights);

            _selection.StepBack();
            Assert.Equal(0, _selection.PreviewObstacleCount);
            Assert.Empty(_selection.PreviewEnemies);
            Assert.Empty(_selection.PreviewLosses);
            _selection.StepBack();
            _selection.OnCellClicked(landing);
            Assert.True(_selection.CanConfirm);
            Assert.Equal(1, _selection.PreviewObstacleCount);
            Assert.Empty(_selection.PreviewEnemies);
            Assert.Equal(10, _selection.PreviewDamagePerEnemy);
        }
    }
}
