using MiniChess.Client.Interaction;
using MiniChess.Client.Tests.Support;
using MiniChess.Core.Actions;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Presets;
using MiniChess.Core.State;
using MiniChess.Core.Statuses.Library;
using Xunit;

namespace MiniChess.Client.Tests
{
    public class BattleHpPreviewTests
    {
        private readonly GameConfig _config = new GameConfig
        {
            Rules = PrototypeTestPreset.CreateRules(),
            Map = PrototypeTestPreset.CreateTestMap(),
            Characters = PrototypeTestPreset.CreateCharacters(),
            Skills = PrototypeTestPreset.CreateSkills(),
        };
        private readonly GameController _game;
        private static readonly Position Target = new Position(1, 1);
        private static readonly Position Guard = new Position(2, 1);
        private static readonly Position Attacker = new Position(1, 2);
        private static readonly Position Scythe = new Position(2, 3);

        public BattleHpPreviewTests()
        {
            _game = GameController.Create(_config);
            Place(Team.Player1, 1, GardenerPiece.PieceId, WarriorPiece.PieceId, ChainGuardPiece.PieceId, AssassinPiece.PieceId);
            Place(Team.Player2, 5, ArcherPiece.PieceId, WarriorPiece.PieceId, ScythePiece.PieceId, AssassinPiece.PieceId);
        }

        private void Place(Team team, int row, params string[] pieces)
        {
            var units = pieces.Select((id, x) => new UnitPlacement(id, new Position(x, row))).ToList();
            Assert.True(_game.PlaceUnits(new PlaceUnitsRequest(team, units)).Success);
        }

        private Unit At(Position cell) => _game.State.Board.GetLivingUnit(cell);

        private void Advance(int x, Position cell)
        {
            Assert.True(_game.EndTurn(new EndTurnRequest(Team.Player1)).Success);
            int id = At(new Position(x, 5)).Id;
            Assert.True(_game.Move(new MoveRequest(Team.Player2, id, cell)).Success);
        }

        private void Protect(Position protector, string skill)
        {
            Assert.True(_game.UseSkill(new UseSkillRequest(Team.Player1, At(protector).Id, skill, Target)).Success);
        }

        private BattleSelection Aim(Position cell, bool restored = false)
        {
            var game = restored ? GameController.Restore(_config, _game.GetSnapshot(Team.Player2)) : _game;
            var selection = new BattleSelection(new FakeSelectionHost(game), () => null);
            selection.OnCellClicked(cell);
            return selection;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ShieldSeparatesBasicAndSkillLoss_WithoutSpendingOrDamaging(bool restored)
        {
            Protect(new Position(0, 1), GardenerPiece.SingleShieldId);
            Advance(1, Attacker);
            int ap = _game.State.CurrentPlayer.Ap.Current;
            int hp = At(Target).Stats.CurrentHp;
            var selection = Aim(Attacker, restored);
            selection.OnCellClicked(Target);
            Assert.Equal(CandidateKind.Attack, selection.Candidate);
            Assert.Equal(1, selection.PreviewEnemyCount);
            Assert.Equal((0, 6), selection.PreviewLosses[At(Target).Id]);
            Assert.Equal("보호막 6 · HP 0", selection.PreviewDamageText);

            selection.BeginSkill(WarriorPiece.SmashId);
            selection.OnCellClicked(Target);
            Assert.Equal((4, 6), selection.PreviewLosses[At(Target).Id]);
            Assert.Equal(ap, _game.State.CurrentPlayer.Ap.Current);
            Assert.Equal(hp, At(Target).Stats.CurrentHp);
            Assert.Equal(6, At(Target).Stats.Shield);
            selection.StepBack();
            Assert.Empty(selection.PreviewLosses);
            Assert.Empty(selection.PreviewDamageText);
        }

        [Fact]
        public void LethalHitBeforePresentation_DropsDefeatedTargetFromAttackHighlights()
        {
            Advance(1, Attacker);
            int id = At(Attacker).Id;
            for (int i = 0; i < 3; i++)
            {
                Assert.True(_game.UseSkill(new UseSkillRequest(Team.Player2, id, WarriorPiece.SmashId, Target)).Success);
                Assert.True(_game.EndTurn(new EndTurnRequest(Team.Player2)).Success);
                Assert.True(_game.EndTurn(new EndTurnRequest(Team.Player1)).Success);
            }

            var selection = Aim(Attacker);
            selection.OnCellClicked(Target);
            Assert.True(selection.CanConfirm);
            Assert.Equal((2, 0), selection.PreviewLosses[At(Target).Id]);
            selection.ConfirmCandidate();
            Assert.Null(At(Target));
            selection.PreviewAttack(true);
            Assert.DoesNotContain((Target, MiniChess.Client.Board.CellHighlight.Attack), selection.Highlights);
            Assert.Empty(selection.PreviewLosses);
            selection.OnStateChanged();
            Assert.Equal(CandidateKind.None, selection.Candidate);
        }

        [Fact]
        public void GuardPreview_UsesOnlyRedirectedDamage_AndDoesNotChangeTheOriginal()
        {
            Protect(Guard, ChainGuardPiece.GuardId);
            Advance(1, Attacker);
            int hp = At(Guard).Stats.CurrentHp;
            int events = _game.State.Events.Count;
            var selection = Aim(Attacker);
            selection.BeginAttack();
            selection.OnCellClicked(Target);
            Assert.Contains("호위", selection.PreviewDamageText);
            Assert.Equal(At(Guard).Id, Assert.Single(selection.PreviewLosses).Key);
            Assert.Equal((4, 0), selection.PreviewLosses[At(Guard).Id]);
            Assert.Equal(hp, At(Guard).Stats.CurrentHp);
            Assert.Equal(events, _game.State.Events.Count);
            selection.ConfirmCandidate();
            Assert.Equal(hp - 4, At(Guard).Stats.CurrentHp);
            Assert.Empty(selection.PreviewLosses);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void GuardAndTargetInArea_CombinesHitsOnGuardOnlyWhereCoreCanResolve(bool restored)
        {
            Protect(Guard, ChainGuardPiece.GuardId);
            Advance(2, Scythe);
            var selection = Aim(Scythe, restored);
            selection.BeginSkill(ScythePiece.SlashId);
            selection.OnCellClicked(Target);
            Assert.Contains("호위", selection.PreviewDamageText);
            Assert.False(selection.PreviewLosses.ContainsKey(At(Target).Id));
            Assert.Equal((6, 0), selection.PreviewLosses[At(new Position(0, 1)).Id]);
            if (restored)
            {
                Assert.Contains("기본 피해", selection.PreviewDamageText);
                Assert.False(selection.PreviewLosses.ContainsKey(At(Guard).Id));
            }
            else
                Assert.Equal((10, 0), selection.PreviewLosses[At(Guard).Id]);
        }

        [Fact]
        public void CurseMark_IsConsumedOnlyOnConfirmation()
        {
            Advance(2, Scythe);
            Assert.True(_game.UseSkill(new UseSkillRequest(Team.Player2, At(Scythe).Id, ScythePiece.ShadowCloneId, Attacker)).Success);
            Assert.True(_game.Attack(new AttackRequest(Team.Player2, At(Attacker).Id, At(Target).Id)).Success);
            int hp = At(Target).Stats.CurrentHp;
            var restored = Aim(Scythe, restored: true);
            restored.BeginSkill(ScythePiece.SlashId);
            restored.OnCellClicked(Target);
            Assert.Contains("표식", restored.PreviewDamageText);
            Assert.False(restored.PreviewLosses.ContainsKey(At(Target).Id));

            var selection = Aim(Scythe);
            selection.BeginSkill(ScythePiece.SlashId);
            selection.OnCellClicked(Target);
            Assert.Contains("표식", selection.PreviewDamageText);
            Assert.Equal((11, 0), selection.PreviewLosses[At(Target).Id]);
            Assert.NotNull(At(Target).FindStatus(StatusLibrary.CurseMarkId));
            selection.ConfirmCandidate();
            Assert.Equal(hp - 11, At(Target).Stats.CurrentHp);
            Assert.Null(At(Target).FindStatus(StatusLibrary.CurseMarkId));
        }
    }
}
