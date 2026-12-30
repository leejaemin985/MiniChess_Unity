using MiniChess.Client.Interaction;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>
    /// 선택의 경기 쪽. 요청은 기록하고 실제 경기(Game)에 바로 실행한다(Reject 면 보내지 못한 것으로 돌려준다).
    /// 결과 반영(StateChanged)은 테스트가 BattleSelection.OnStateChanged 로 직접 알린다.
    /// </summary>
    internal sealed class FakeSelectionHost : ISelectionHost
    {
        public FakeSelectionHost(GameController game)
        {
            Game = game;
        }

        public GameController Game { get; }

        public bool IsBusy { get; set; }

        /// <summary>이 화면이 조작하는 팀. null 이면 두 팀 모두(한 화면 교대).</summary>
        public Team? Controls { get; set; }

        /// <summary>요청을 보내지 못한 것으로 돌려줄지.</summary>
        public bool Reject { get; set; }

        public List<string> Failures { get; } = new List<string>();

        /// <summary>보낸 요청("Move 3 (1, 2)" 꼴).</summary>
        public List<string> Sent { get; } = new List<string>();

        public bool IsLocallyControlled(Team team) => Controls == null || Controls == team;

        public void ReportFailure(string message) => Failures.Add(message);

        public bool TryMove(Unit unit, Position destination) =>
            Send($"Move {unit.Id} {destination}", () => Game.Move(new MoveRequest(unit.Team, unit.Id, destination)).Success);

        public bool TryAttack(Unit attacker, Unit target) =>
            Send($"Attack {attacker.Id} {target.Id}", () => Game.Attack(new AttackRequest(attacker.Team, attacker.Id, target.Id)).Success);

        public bool TryAttackObstacle(Unit attacker, Position target) =>
            Send($"AttackObstacle {attacker.Id} {target}", () => Game.AttackObstacle(new AttackObstacleRequest(attacker.Team, attacker.Id, target)).Success);

        public bool TryUseSkill(Unit caster, string skillId, IReadOnlyList<Position> targets, AreaRotation rotation) =>
            Send($"Skill {caster.Id} {skillId} [{string.Join(" ", targets)}] {rotation}",
                () => Game.UseSkill(new UseSkillRequest(caster.Team, caster.Id, skillId, targets, rotation)).Success);

        public bool TryCastSpell(IReadOnlyList<Position> targets) =>
            Send($"Spell [{string.Join(" ", targets)}]", () => Game.CastSpell(new CastSpellRequest(Game.State.CurrentTeam, targets)).Success);

        private bool Send(string command, Func<bool> execute)
        {
            Sent.Add(command);
            return !Reject && execute();
        }
    }
}
