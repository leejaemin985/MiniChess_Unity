using MiniChess.Client.Board;
using MiniChess.Client.Interaction;
using MiniChess.Client.Tests.Support;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Presets;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 전투 선택: 클릭과 취소로 후보를 고르고 확정하는 흐름, 칠하는 칸, AP 미리보기. 프리셋 규칙과 테스트 맵의 실제 경기로 확인한다.
    /// Player1(선공): 전사 (0,1), 궁수 (1,1), 재봉사 (2,1), 낫 (3,1). Player2: 전사 (0,5), 궁수 (1,5), 원예부 (2,5), 낫 (3,5).
    /// </summary>
    public class BattleSelectionTests
    {
        private static readonly Position WarriorCell = new Position(0, 1);
        private static readonly Position ArcherCell = new Position(1, 1);
        private static readonly Position SeamstressCell = new Position(2, 1);
        private static readonly Position ScytheCell = new Position(3, 1);
        private static readonly Position EnemyArcherCell = new Position(1, 5);

        /// <summary>궁수 앞 칸. 여기로 오면 상대 궁수(1,5)가 사거리 안이다.</summary>
        private static readonly Position ArcherForward = new Position(1, 2);

        private readonly GameController _game;
        private readonly FakeSelectionHost _host;
        private readonly BattleSelection _selection;
        private readonly int[] _p1;
        private readonly int[] _p2;
        private Position? _hovered;

        public BattleSelectionTests()
        {
            _game = GameController.Create(new GameConfig
            {
                Rules = PrototypeTestPreset.CreateRules(),
                Map = PrototypeTestPreset.CreateTestMap(),
                Characters = PrototypeTestPreset.CreateCharacters(),
                Skills = PrototypeTestPreset.CreateSkills(),
            });
            _p1 = Place(Team.Player1, 1, WarriorPiece.PieceId, ArcherPiece.PieceId, SeamstressPiece.PieceId, ScythePiece.PieceId);
            _p2 = Place(Team.Player2, 5, WarriorPiece.PieceId, ArcherPiece.PieceId, GardenerPiece.PieceId, ScythePiece.PieceId);
            Assert.Equal(GamePhase.Battle, _game.State.Phase);
            Assert.Equal(Team.Player1, _game.State.CurrentTeam);

            _host = new FakeSelectionHost(_game);
            _selection = new BattleSelection(_host, () => _hovered);
        }

        private int[] Place(Team team, int y, params string[] lineup)
        {
            var placements = lineup.Select((id, x) => new UnitPlacement(id, new Position(x, y))).ToList();
            return _game.PlaceUnits(new PlaceUnitsRequest(team, placements)).Result.Units.Select(unit => unit.Id).ToArray();
        }

        private List<Position> Marked(CellHighlight kind) =>
            _selection.Highlights.Where(mark => mark.Kind == kind).Select(mark => mark.Cell).ToList();

        /// <summary>그 칸에 보이는 색(같은 칸을 여러 번 칠하면 나중 것). 칠하지 않았으면 null.</summary>
        private CellHighlight? ShownAt(Position cell) =>
            _selection.Highlights.Where(mark => mark.Cell == cell).Select(mark => (CellHighlight?)mark.Kind).LastOrDefault();

        private HashSet<Position> Area(int unitId, string skillId, Position target, AreaRotation rotation) =>
            _game.GetSkillArea(unitId, skillId, target, rotation).ToHashSet();

        /// <summary>궁수를 골라 이동 후보를 확정하고 결과를 반영한다.</summary>
        private void MoveArcherForward()
        {
            _selection.OnCellClicked(ArcherCell);
            _selection.OnCellClicked(ArcherForward);
            _selection.ConfirmCandidate();
            _selection.OnStateChanged();
            Assert.Equal(ArcherForward, _game.State.FindUnit(_p1[1]).Position);
        }

        [Fact]
        public void ClickingOwnUnit_SelectsIt_AndMarksItsMoves()
        {
            _selection.OnCellClicked(ArcherCell);

            Assert.Equal(_p1[1], _selection.Selected.Id);
            Assert.Equal(CellHighlight.Selected, ShownAt(ArcherCell));
            Assert.Equal(_game.GetMoveDestinations(_p1[1]).ToHashSet(), Marked(CellHighlight.Move).ToHashSet());
            Assert.Empty(Marked(CellHighlight.Attack)); // 사거리 안에 적이 없다
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(0, _selection.PreviewApCost);
        }

        [Fact]
        public void MoveCandidate_ShowsPathAndCost_ConfirmSendsIt_AndResultReselects()
        {
            _selection.OnCellClicked(ArcherCell);
            _selection.OnCellClicked(ArcherForward);

            MovePreview preview = _game.GetMovePreview(_p1[1], ArcherForward);
            Assert.Equal(CandidateKind.Move, _selection.Candidate);
            Assert.Equal(preview.Cost, _selection.CandidateCost);
            Assert.Equal(preview.Cost, _selection.PreviewApCost);
            Assert.Equal(Team.Player1, _selection.PreviewApTeam);
            Assert.Equal(CellHighlight.Candidate, ShownAt(ArcherForward));
            Assert.True(_selection.CanConfirm);

            _selection.ConfirmCandidate();

            Assert.Equal(new[] { $"Move {_p1[1]} {ArcherForward}" }, _host.Sent);
            Assert.Equal(CandidateKind.None, _selection.Candidate); // 보내면 후보를 지운다
            Assert.Equal(_p1[1], _selection.Selected.Id);

            _selection.OnStateChanged();

            Assert.Equal(ArcherForward, _selection.Selected.Position);
            Assert.Contains(EnemyArcherCell, Marked(CellHighlight.Attack));
        }

        [Fact]
        public void EnemyOutOfRange_IsOnlyInspected_InRangeBecomesAttackCandidate()
        {
            _selection.OnCellClicked(ArcherCell);
            _selection.OnCellClicked(EnemyArcherCell);

            Assert.Null(_selection.Selected);
            Assert.Equal(_p2[1], _selection.Displayed.Id);
            Assert.Equal(new[] { (EnemyArcherCell, CellHighlight.Selected) }, _selection.Highlights);

            MoveArcherForward();
            _selection.OnCellClicked(EnemyArcherCell);

            Assert.Equal(CandidateKind.Attack, _selection.Candidate);
            Assert.Equal(_game.State.Rules.GetBasicAttackCost(Team.Player1), _selection.CandidateCost);
            _selection.ConfirmCandidate();
            Assert.Equal($"Attack {_p1[1]} {_p2[1]}", _host.Sent.Last());
        }

        [Fact]
        public void UnreachableCell_ReportsWhy_AndKeepsUnit()
        {
            var far = new Position(0, 4);
            MoveFailReason reason = _game.GetMovePreview(_p1[0], far).FailReason;
            Assert.NotEqual(MoveFailReason.None, reason);

            _selection.OnCellClicked(WarriorCell);
            _selection.OnCellClicked(far);

            Assert.Equal(FailReasonText.Describe(reason), Assert.Single(_host.Failures));
            Assert.Equal(_p1[0], _selection.Selected.Id);
            Assert.Empty(_host.Sent);
        }

        [Fact]
        public void InvalidMove_ClearsPriorConfirmationAndCost_WithoutLosingUnit()
        {
            _selection.OnCellClicked(ArcherCell);
            _selection.OnCellClicked(ArcherForward);
            Assert.True(_selection.CanConfirm);
            _selection.OnCellClicked(new Position(0, 4));
            Assert.False(_selection.CanConfirm);
            Assert.Equal(0, _selection.PreviewApCost);
            Assert.Equal(_p1[1], _selection.Selected.Id);
            _selection.ConfirmCandidate();
            Assert.Empty(_host.Sent);
        }

        [Fact]
        public void AttackMode_NeedsATarget_HidesMoves_AndEndsOnAnotherCell()
        {
            _selection.OnCellClicked(ArcherCell);
            _selection.BeginAttack();

            Assert.False(_selection.IsAttackPending);
            Assert.Equal(FailReasonText.Describe(AttackFailReason.InvalidTarget), Assert.Single(_host.Failures));

            MoveArcherForward();
            _selection.BeginAttack();

            Assert.True(_selection.IsAttackPending);
            Assert.Empty(Marked(CellHighlight.Move));
            Assert.Equal(_game.GetAttackReach(_p1[1]).ToHashSet(), Marked(CellHighlight.AttackRange).ToHashSet());
            Assert.Equal(_game.State.Rules.GetBasicAttackCost(Team.Player1), _selection.PreviewApCost);

            // 빈 칸을 누르면 이동하지 않고 평타 지정만 끝낸다
            _selection.OnCellClicked(new Position(1, 3));

            Assert.False(_selection.IsAttackPending);
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(_p1[1], _selection.Selected.Id);
            Assert.Single(_host.Sent);
        }

        [Fact]
        public void RotatingSkill_PreviewsHoveredArea_RotatesByTapOrRightClick_AndSendsTheRotation()
        {
            int scythe = _p1[3];
            var target = new Position(3, 3);
            _selection.OnCellClicked(ScytheCell);
            _selection.BeginSkill(ScythePiece.SlashId);

            Assert.Equal(ScythePiece.SlashId, _selection.PendingSkillId);
            Assert.Equal(_game.GetSkillTargets(scythe, ScythePiece.SlashId).ToHashSet(), Marked(CellHighlight.SkillTarget).ToHashSet());
            Assert.Empty(Marked(CellHighlight.SkillArea));

            _hovered = target;
            _selection.OnHoverChanged(target);
            Assert.Equal(Area(scythe, ScythePiece.SlashId, target, AreaRotation.R0), Marked(CellHighlight.SkillArea).ToHashSet());

            _selection.OnCellClicked(target);
            Assert.Equal(CandidateKind.Skill, _selection.Candidate);
            Assert.True(_selection.CanRotateCandidate);
            Assert.Equal(_game.State.Rules.GetSkillCost(Team.Player1, _game.State.Skills.Find(ScythePiece.SlashId)), _selection.CandidateCost);

            // 기준 칸을 다시 누르면 회전, PC 우클릭도 회전(취소가 아니다)
            _selection.OnCellClicked(target);
            Assert.Equal(Area(scythe, ScythePiece.SlashId, target, AreaRotation.R90), Marked(CellHighlight.SkillArea).ToHashSet());
            _selection.OnCancelClicked();
            Assert.Equal(Area(scythe, ScythePiece.SlashId, target, AreaRotation.R180), Marked(CellHighlight.SkillArea).ToHashSet());
            for (int i = 0; i < 3; i++)
                _selection.OnCancelClicked();
            Assert.Equal(ScythePiece.SlashId, _selection.PendingSkillId);

            _selection.ConfirmCandidate();

            Assert.Equal($"Skill {scythe} {ScythePiece.SlashId} [{target}] R90", Assert.Single(_host.Sent));
            Assert.Null(_selection.PendingSkillId);
        }

        [Fact]
        public void SkillTargeting_IgnoresMistaps_AndMobileBackUndoesRatherThanRotates()
        {
            var outside = new Position(6, 0);
            Assert.DoesNotContain(outside, _game.GetSkillTargets(_p1[3], ScythePiece.SlashId));

            _selection.OnCellClicked(ScytheCell);
            _selection.BeginSkill(ScythePiece.SlashId);
            _selection.OnCellClicked(outside);

            Assert.Single(_host.Failures);
            Assert.Equal(ScythePiece.SlashId, _selection.PendingSkillId);
            _selection.OnCellClicked(new Position(3, 3));
            _selection.OnCellClicked(outside);
            Assert.Equal(CandidateKind.Skill, _selection.Candidate);
            _selection.StepBack();
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(ScythePiece.SlashId, _selection.PendingSkillId);
            _selection.StepBack();
            Assert.Null(_selection.PendingSkillId);
            Assert.Equal(_p1[3], _selection.Selected.Id);
        }

        [Fact]
        public void SlashPreview_RecountsVisibleTargetsOnRotation_AndClearsOnBack()
        {
            _selection.OnCellClicked(ScytheCell);
            _selection.OnCellClicked(new Position(4, 1));
            _selection.ConfirmCandidate();
            _selection.OnStateChanged();
            _selection.OnCellClicked(new Position(4, 4));
            _selection.ConfirmCandidate();
            _selection.OnStateChanged();
            Assert.Equal(new Position(4, 4), _selection.Selected.Position);
            _selection.BeginSkill(ScythePiece.SlashId);
            _selection.OnCellClicked(new Position(2, 5));
            Assert.Equal(3, _selection.PreviewEnemyCount);
            Assert.Equal(3, Marked(CellHighlight.SkillHit).Count);
            Assert.Equal(6, _selection.PreviewDamagePerEnemy);
            _selection.RotateCandidate();
            Assert.Equal(1, _selection.PreviewEnemyCount);
            Assert.Single(Marked(CellHighlight.SkillHit));
            _selection.StepBack();
            Assert.Empty(_selection.PreviewEnemies);
            Assert.Equal(0, _selection.PreviewDamagePerEnemy);
        }

        [Fact]
        public void TwoStepSkill_ShowsNextCandidates_RestartsFromFirstStep_AndRightClickUndoes()
        {
            int seamstress = _p1[2];
            List<Position> firstStep = _game.GetSkillTargets(seamstress, SeamstressPiece.WarpId);
            Position ally = firstStep[0];
            Position otherAlly = firstStep.First(cell => cell != ally);
            _selection.OnCellClicked(SeamstressCell);
            _selection.BeginSkill(SeamstressPiece.WarpId);

            _selection.OnCellClicked(ally);
            List<Position> secondStep = _game.GetSkillTargets(seamstress, SeamstressPiece.WarpId, new[] { ally });
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(new[] { ally }, Marked(CellHighlight.SkillChosen));
            Assert.Equal(secondStep.ToHashSet(), Marked(CellHighlight.SkillTarget).ToHashSet());

            _selection.OnCellClicked(new Position(6, 6));
            Assert.Equal(1, _selection.ChosenCount);
            Assert.Equal(secondStep.ToHashSet(), Marked(CellHighlight.SkillTarget).ToHashSet());

            Position destination = secondStep[0];
            _selection.OnCellClicked(destination);
            Assert.Equal(CandidateKind.Skill, _selection.Candidate);
            Assert.False(_selection.CanRotateCandidate);

            // 다 고른 뒤 첫 단계의 다른 칸을 누르면 그 칸부터 다시 고른다
            _selection.OnCellClicked(otherAlly);
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(new[] { otherAlly }, Marked(CellHighlight.SkillChosen));

            // 우클릭은 마지막 지정을 하나씩 되돌리고, 고른 칸이 없으면 지정을 끝낸다
            _selection.OnCancelClicked();
            Assert.Equal(SeamstressPiece.WarpId, _selection.PendingSkillId);
            Assert.Empty(Marked(CellHighlight.SkillChosen));
            Assert.Equal(firstStep.ToHashSet(), Marked(CellHighlight.SkillTarget).ToHashSet());
            _selection.OnCancelClicked();
            Assert.Null(_selection.PendingSkillId);

            _selection.BeginSkill(SeamstressPiece.WarpId);
            _selection.OnCellClicked(ally);
            _selection.OnCellClicked(destination);
            _selection.ConfirmCandidate();
            Assert.Equal($"Skill {seamstress} {SeamstressPiece.WarpId} [{ally} {destination}] R0", Assert.Single(_host.Sent));
        }

        [Fact]
        public void RejectedCommand_ClearsActionCandidate_AndRestartsSkillTargeting()
        {
            _host.Reject = true;

            _selection.OnCellClicked(ArcherCell);
            _selection.OnCellClicked(ArcherForward);
            _selection.ConfirmCandidate();
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Equal(_p1[1], _selection.Selected.Id);

            _selection.OnCellClicked(ScytheCell);
            _selection.BeginSkill(ScythePiece.SlashId);
            _selection.OnCellClicked(new Position(3, 3));
            _selection.ConfirmCandidate();
            Assert.Equal(ScythePiece.SlashId, _selection.PendingSkillId);
            Assert.Equal(CandidateKind.None, _selection.Candidate);
            Assert.Empty(Marked(CellHighlight.SkillChosen));
        }

        [Fact]
        public void Overlap_PrefersWhatTheTapCanActOn()
        {
            _selection.OnCellClicked(ArcherCell);

            // 선택한 유닛 자신이 이동 칸을 가리면 이동 칸, 다른 아군은 선택 전환이라 유닛
            Assert.Equal(ArcherForward, _selection.ResolveOverlap(ArcherCell, ArcherForward));
            Assert.Equal(WarriorCell, _selection.ResolveOverlap(WarriorCell, ArcherForward));

            _selection.Deselect();
            Assert.Equal(ArcherCell, _selection.ResolveOverlap(ArcherCell, ArcherForward));
        }

        [Fact]
        public void OtherTeamsTurn_OnlyInspects_AndBusyIgnoresInput()
        {
            _host.Controls = Team.Player2;
            _selection.OnCellClicked(ArcherCell);
            Assert.Null(_selection.Selected);
            Assert.Equal(_p1[1], _selection.Displayed.Id);

            _host.Controls = null;
            _host.IsBusy = true;
            _selection.OnCellClicked(WarriorCell);
            Assert.Equal(_p1[1], _selection.Displayed.Id);
        }

        [Fact]
        public void StateChange_EndsTargeting_KeepsSelection_UntilTheTurnPasses()
        {
            _selection.OnCellClicked(ScytheCell);
            _selection.BeginSkill(ScythePiece.SlashId);

            _selection.OnStateChanged();
            Assert.Null(_selection.PendingSkillId);
            Assert.Equal(_p1[3], _selection.Selected.Id);

            Assert.True(_game.EndTurn(new EndTurnRequest(Team.Player1)).Success);
            _selection.OnStateChanged();
            Assert.Null(_selection.Selected);
        }

        [Fact]
        public void SkillButtonHover_PreviewsReachAndCost()
        {
            int scythe = _p1[3];
            _selection.OnCellClicked(ScytheCell);
            _selection.PreviewSkill(ScythePiece.SlashId);

            Assert.Equal(_game.GetSkillReach(scythe, ScythePiece.SlashId).ToHashSet(), Marked(CellHighlight.SkillRange).ToHashSet());
            Assert.Equal(_game.State.Rules.GetSkillCost(Team.Player1, _game.State.Skills.Find(ScythePiece.SlashId)), _selection.PreviewApCost);
            Assert.Equal(Team.Player1, _selection.PreviewApTeam);

            _selection.ClearPreview(ScythePiece.SlashId);
            Assert.Empty(Marked(CellHighlight.SkillRange));
            Assert.Equal(0, _selection.PreviewApCost);
        }
    }
}
