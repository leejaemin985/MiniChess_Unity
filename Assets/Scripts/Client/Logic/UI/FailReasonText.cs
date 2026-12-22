using System;
using MiniChess.Core.Actions;
using MiniChess.Protocol;
using MiniChess.Protocol.Requests;

namespace MiniChess.Client.UI
{
    /// <summary>코어 실패 이유를 화면에 띄울 문구로 바꾼다.</summary>
    public static class FailReasonText
    {
        /// <summary>요청 형식이 잘못됨(요청 검사, 각 규칙 실패 enum 의 InvalidRequest 공용).</summary>
        private const string InvalidRequestText = "잘못된 요청입니다";

        /// <summary>
        /// 명령 결과의 실패 사유(코어 실패 enum 이름 또는 서버 사유)를 문구로 바꾼다. 어떤 enum 인지는 명령 종류로 정한다.
        /// </summary>
        public static string Describe(CommandMessage command, string reason)
        {
            switch (reason)
            {
                case RequestFailures.StaleTurn: return "이미 지난 턴의 요청입니다";
                case RequestFailures.InvalidRequest: return InvalidRequestText;
                case RequestFailures.NotReady: return "아직 경기가 시작되지 않았습니다";
                case RequestFailures.GameOver: return "경기가 끝났습니다";
            }

            switch (command)
            {
                case PlaceUnitsMessage _ when Enum.TryParse(reason, out PlaceFailReason place): return Describe(place);
                case MoveMessage _ when Enum.TryParse(reason, out MoveFailReason move): return Describe(move);
                case AttackMessage _ when Enum.TryParse(reason, out AttackFailReason attack): return Describe(attack);
                case AttackObstacleMessage _ when Enum.TryParse(reason, out AttackFailReason attack): return Describe(attack);
                case UseSkillMessage _ when Enum.TryParse(reason, out SkillFailReason skill): return Describe(skill);
                case EndTurnMessage _ when Enum.TryParse(reason, out EndTurnFailReason endTurn): return Describe(endTurn);
                default: return reason;
            }
        }

        public static string Describe(MoveFailReason reason)
        {
            switch (reason)
            {
                case MoveFailReason.NotBattlePhase: return "전투 단계가 아닙니다";
                case MoveFailReason.NotYourTurn: return "상대 턴입니다";
                case MoveFailReason.UnitNotOnBoard: return "전장에 없는 기물입니다";
                case MoveFailReason.NotStraightLine: return "직선으로 이동할 수 있는 칸을 고르세요";
                case MoveFailReason.PathBlocked: return "이동 경로가 막혀 있습니다";
                case MoveFailReason.NotEnoughAp: return "AP가 부족합니다";
                case MoveFailReason.ActionsEnded: return "이번 턴의 행동을 마쳤습니다";
                case MoveFailReason.Rooted: return "속박 중이라 이동할 수 없습니다";
                case MoveFailReason.DistanceLimited: return "이번 턴의 이동 한도에 도달했습니다";
                case MoveFailReason.Installed: return "설치를 해제한 뒤 이동하세요";
                case MoveFailReason.Sealed: return "봉인 중에는 이동할 수 없습니다";
                case MoveFailReason.Stunned: return "기절 중에는 이동할 수 없습니다";
                case MoveFailReason.UnknownUnit: return "기물을 찾을 수 없습니다";
                case MoveFailReason.NotYourUnit: return "아군 기물을 고르세요";
                case MoveFailReason.Unknown: return "지금은 이동할 수 없습니다";
                case MoveFailReason.InvalidRequest: return InvalidRequestText;
                default: return reason.ToString();
            }
        }

        public static string Describe(AttackFailReason reason)
        {
            switch (reason)
            {
                case AttackFailReason.NotBattlePhase: return "전투 단계가 아닙니다";
                case AttackFailReason.NotYourTurn: return "상대 턴입니다";
                case AttackFailReason.AttackerNotOnBoard: return "공격자가 전장에 없습니다";
                case AttackFailReason.InvalidTarget: return "공격할 수 있는 대상을 고르세요";
                case AttackFailReason.TargetNotEnemy: return "적을 고르세요";
                case AttackFailReason.OutOfRange: return "사거리 밖입니다";
                case AttackFailReason.NotEnoughAp: return "AP가 부족합니다";
                case AttackFailReason.ActionsEnded: return "이번 턴의 행동을 마쳤습니다";
                case AttackFailReason.BlockedByStatus: return "지금은 공격할 수 없습니다";
                case AttackFailReason.Installed: return "설치 중에는 공격할 수 없습니다";
                case AttackFailReason.UnknownUnit: return "기물을 찾을 수 없습니다";
                case AttackFailReason.NotYourUnit: return "아군 기물을 고르세요";
                case AttackFailReason.AlreadyUsedThisTurn: return "이번 턴에 이미 공격했습니다";
                case AttackFailReason.InvalidRequest: return InvalidRequestText;
                default: return reason.ToString();
            }
        }

        public static string Describe(SkillFailReason reason)
        {
            switch (reason)
            {
                case SkillFailReason.NotBattlePhase: return "전투 단계가 아닙니다";
                case SkillFailReason.NotYourTurn: return "상대 턴입니다";
                case SkillFailReason.CasterNotOnBoard: return "시전자가 전장에 없습니다";
                case SkillFailReason.SkillNotOwned: return "보유하지 않은 스킬입니다";
                case SkillFailReason.ConfigMissing: return "아직 사용할 수 없는 스킬입니다";
                case SkillFailReason.ActionsEnded: return "이번 턴의 행동을 마쳤습니다";
                case SkillFailReason.ConditionNotMet: return "스킬 사용 조건을 충족하지 못했습니다";
                case SkillFailReason.InvalidTarget: return "지정할 수 없는 대상입니다";
                case SkillFailReason.NotEnoughAp: return "AP가 부족합니다";
                case SkillFailReason.BlockedByStatus: return "지금은 스킬을 사용할 수 없습니다";
                case SkillFailReason.UnknownUnit: return "기물을 찾을 수 없습니다";
                case SkillFailReason.NotYourUnit: return "아군 기물을 고르세요";
                case SkillFailReason.AlreadyUsedThisTurn: return "이번 턴에 이미 사용한 스킬입니다";
                case SkillFailReason.InvalidRequest: return InvalidRequestText;
                default: return reason.ToString();
            }
        }

        public static string Describe(PlaceFailReason reason)
        {
            switch (reason)
            {
                case PlaceFailReason.NotSetupPhase: return "배치 단계가 아닙니다";
                case PlaceFailReason.AlreadyPlaced: return "이미 배치를 확정했습니다";
                case PlaceFailReason.WrongUnitCount: return "팀 인원 수를 맞춰야 합니다";
                case PlaceFailReason.UnknownCharacter: return "알 수 없는 캐릭터";
                case PlaceFailReason.CharacterNotConfigured: return "수치가 설정되지 않은 캐릭터";
                case PlaceFailReason.DuplicateCharacter: return "같은 캐릭터는 한 번만 배치할 수 있습니다";
                case PlaceFailReason.NotSpawnCell: return "자기 영역(시작 칸)에만 배치할 수 있습니다";
                case PlaceFailReason.DuplicatePosition: return "한 칸에 하나만 배치할 수 있습니다";
                case PlaceFailReason.InvalidRequest: return InvalidRequestText;
                default: return reason.ToString();
            }
        }

        public static string Describe(EndTurnFailReason reason)
        {
            switch (reason)
            {
                case EndTurnFailReason.NotBattlePhase: return "전투 단계가 아닙니다";
                case EndTurnFailReason.NotYourTurn: return "상대 턴입니다";
                case EndTurnFailReason.InvalidRequest: return InvalidRequestText;
                default: return reason.ToString();
            }
        }
    }
}
