using System.Collections.Generic;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 전투 선택(BattleSelection)이 경기 쪽에 묻고 요청하는 것. Unity 에서는 GameSession 이 맡는다.
    /// 행동 요청은 보냈는지(로컬은 성공했는지)만 돌려주고, 거부 이유는 경기 쪽이 따로 알린다.
    /// </summary>
    public interface ISelectionHost
    {
        /// <summary>이 화면의 시점 경기(표시와 조회 전용). 경기가 없으면 null.</summary>
        GameController Game { get; }

        /// <summary>서버 결과를 기다리거나 행동을 연출하는 중이라 새 입력을 받지 않는지.</summary>
        bool IsBusy { get; }

        /// <summary>이 화면의 사람이 조작하는 팀인지.</summary>
        bool IsLocallyControlled(Team team);

        /// <summary>행동과 무관한 안내(예: 스킬 지정 불가)를 띄운다.</summary>
        void ReportFailure(string message);

        bool TryMove(Unit unit, Position destination);

        bool TryAttack(Unit attacker, Unit target);

        bool TryAttackObstacle(Unit attacker, Position target);

        bool TryUseSkill(Unit caster, string skillId, IReadOnlyList<Position> targets, AreaRotation rotation);

        /// <summary>지금 턴인 팀의 스펠을 쓴다. 지정 칸은 지정 순.</summary>
        bool TryCastSpell(IReadOnlyList<Position> targets);
    }
}
