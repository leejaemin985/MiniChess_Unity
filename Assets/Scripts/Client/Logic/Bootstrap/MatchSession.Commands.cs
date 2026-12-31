using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Bot;
using MiniChess.Client.Channels;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;
using MiniChess.Protocol;

namespace MiniChess.Client.Bootstrap
{
    // 명령: 사람 입력과 봇 행동을 명령 메시지로 만들어 지금 경기 방식의 진행 쪽으로 보낸다(요청 팀과 턴 번호를 채운다).
    public sealed partial class MatchSession
    {
        /// <summary>한 팀의 편성과 스펠(null 이면 스펠 없이)을 확정한다. 두 팀이 모두 확정하면 코어가 편성을 공개하고 배치 단계로 넘어간다.</summary>
        public bool TrySelectLineup(Team team, IReadOnlyList<string> characterIds, string spellId = null)
        {
            return Submit(team, new SelectLineupMessage { CharacterIds = characterIds.ToList(), SpellId = spellId });
        }

        /// <summary>한 팀의 배치를 확정한다. 두 팀이 모두 확정하면 코어가 Battle 을 시작한다.</summary>
        public bool TryPlaceUnits(Team team, IReadOnlyList<UnitPlacement> placements)
        {
            return Submit(team, new PlaceUnitsMessage
            {
                Placements = placements.Select(p => new PlacementEntry { CharacterId = p.CharacterId, Position = p.Position }).ToList(),
            });
        }

        public bool TryMove(Unit unit, Position destination)
        {
            return SubmitAsActor(new MoveMessage { UnitId = unit.Id, Destination = destination });
        }

        public bool TryAttack(Unit attacker, Unit target)
        {
            return SubmitAsActor(new AttackMessage { UnitId = attacker.Id, TargetUnitId = target.Id });
        }

        /// <summary>기본 공격으로 장애물을 친다.</summary>
        public bool TryAttackObstacle(Unit attacker, Position target)
        {
            return SubmitAsActor(new AttackObstacleMessage { UnitId = attacker.Id, Target = target });
        }

        /// <summary>스킬을 사용한다. 지정 칸은 지정 순, rotation 은 회전하는 범위의 스킬에만 의미가 있다.</summary>
        public bool TryUseSkill(Unit caster, string skillId, IReadOnlyList<Position> targets, AreaRotation rotation = AreaRotation.R0)
        {
            return SubmitAsActor(new UseSkillMessage { UnitId = caster.Id, SkillId = skillId, Targets = targets.ToList(), Rotation = rotation });
        }

        /// <summary>편성 때 고른 팀 스펠을 쓴다. 지정 칸은 지정 순(지정 없는 스펠이면 빈 목록).</summary>
        public bool TryCastSpell(IReadOnlyList<Position> targets)
        {
            return SubmitAsActor(new CastSpellMessage { Targets = targets.ToList() });
        }

        public bool TryEndTurn()
        {
            return SubmitAsActor(new EndTurnMessage());
        }

        /// <summary>
        /// 기권한다. 상대 턴에도 할 수 있다. 기권하는 팀은 이 화면이 조작하는 팀이고, 한 화면 교대면 현재 턴의 팀이다.
        /// 봇끼리의 경기면 보내지 않는다.
        /// </summary>
        public bool TrySurrender()
        {
            if (Game == null)
                return false;

            Team team = SoleLocalTeam ?? Game.State.CurrentTeam;
            return IsLocallyControlled(team) && Submit(team, new SurrenderMessage());
        }

        /// <summary>봇이 고른 행동을 사람 입력과 같은 명령으로 보낸다. 요청 팀은 행동의 팀이다.</summary>
        public bool TrySubmitBotAction(BotAction action)
        {
            switch (action.Kind)
            {
                case BotActionKind.Move:
                    return Submit(action.Team, new MoveMessage { UnitId = action.UnitId, Destination = action.Cell });
                case BotActionKind.Attack:
                    return Submit(action.Team, new AttackMessage { UnitId = action.UnitId, TargetUnitId = action.TargetUnitId });
                case BotActionKind.AttackObstacle:
                    return Submit(action.Team, new AttackObstacleMessage { UnitId = action.UnitId, Target = action.Cell });
                case BotActionKind.UseSkill:
                    return Submit(action.Team, new UseSkillMessage
                    {
                        UnitId = action.UnitId, SkillId = action.SkillId, Targets = action.Targets.ToList(), Rotation = action.Rotation,
                    });
                case BotActionKind.CastSpell:
                    return Submit(action.Team, new CastSpellMessage { Targets = action.Targets.ToList() });
                case BotActionKind.EndTurn:
                    return Submit(action.Team, new EndTurnMessage());
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action.Kind, null);
            }
        }

        /// <summary>
        /// 명령을 지금 경기 방식의 진행 쪽으로 보낸다(턴 번호는 보이는 경기의 것). 로컬은 바로 실행해 성공 여부를 돌려준다.
        /// 온라인은 서버로 보내고 true 를 돌려준다(결과는 나중에 온다: 실패는 Rejected, 성공은 Updated).
        /// 보이는 경기가 없으면 보내지 않는다.
        /// </summary>
        public bool Submit(Team team, CommandMessage command)
        {
            if (Game == null)
                return false;

            command.TurnNumber = Game.State.TurnNumber;
            IMatchChannel channel = IsOnline ? (IMatchChannel)Online : _local;
            return channel != null && channel.Submit(team, command);
        }

        /// <summary>사람 입력의 요청 팀으로 보낸다: 로컬은 현재 턴의 팀, 온라인은 내 팀(서버가 연결 기준으로 다시 정한다).</summary>
        private bool SubmitAsActor(CommandMessage command)
        {
            if (Game == null)
                return false;

            Team team = IsOnline && LocalTeam.HasValue ? LocalTeam.Value : Game.State.CurrentTeam;
            return Submit(team, command);
        }
    }
}
