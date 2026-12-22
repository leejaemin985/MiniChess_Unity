using MiniChess.Client.Board;
using MiniChess.Client.Interaction;
using MiniChess.Client.Tests.Support;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Presets;
using MiniChess.Core.Setup;
using Xunit;

namespace MiniChess.Client.Tests
{
    public class WarpPreviewTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Warp_ShowsBothEndpointsOnlyWhileComplete(bool moveSelf)
        {
            var lineup = new[] { SeamstressPiece.PieceId, WarriorPiece.PieceId, ScythePiece.PieceId, ArcherPiece.PieceId };
            var game = QuickBattleFactory.Create(PrototypeTestPreset.CreateRules(), PrototypeTestPreset.CreateTestMap(),
                PrototypeTestPreset.CreateCharacters(), lineup, PrototypeTestPreset.CreateSkills());
            var selection = new BattleSelection(new FakeSelectionHost(game), () => null);
            var caster = game.State.CurrentPlayer.Units.Single(unit => unit.HasSkill(SeamstressPiece.WarpId));
            var entry = game.GetSkillTargets(caster.Id, SeamstressPiece.WarpId).First(cell => (cell == caster.Position) == moveSelf);
            var exits = game.GetSkillTargets(caster.Id, SeamstressPiece.WarpId, new[] { entry });
            Assert.True(exits.Count >= 2);

            selection.OnCellClicked(caster.Position);
            selection.BeginSkill(SeamstressPiece.WarpId);
            selection.OnCellClicked(entry);
            Assert.DoesNotContain(selection.Highlights, h => h.Kind == CellHighlight.WarpEntry || h.Kind == CellHighlight.WarpExit);
            foreach (var exit in exits.Take(2))
            {
                selection.OnCellClicked(exit);
                Assert.Equal(CellHighlight.WarpEntry, selection.Highlights.Last(h => h.Cell == entry).Kind);
                Assert.Equal(CellHighlight.WarpExit, selection.Highlights.Last(h => h.Cell == exit).Kind);
                Assert.Single(selection.Highlights, h => h.Kind == CellHighlight.WarpExit);
                Assert.Equal(0, selection.PreviewDamagePerEnemy);
            }
            selection.StepBack();
            Assert.Equal(1, selection.ChosenCount);
            Assert.DoesNotContain(selection.Highlights, h => h.Kind == CellHighlight.WarpEntry || h.Kind == CellHighlight.WarpExit);
        }
    }
}
