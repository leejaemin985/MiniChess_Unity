using System.Collections.Generic;
using MiniChess.Core.Combat;
using MiniChess.Core.Effects;
using MiniChess.Core.Events;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 행동 하나의 이벤트 목록에서 연출이 묻는 것: 덫에 걸린 이동인지, 발동한 덫이 소모됐는지, 호위가 대신 받은 피해의 원래 대상.
    /// Unity 를 모른다(코어 이벤트만 읽는다).
    /// </summary>
    public static class ActionEvents
    {
        /// <summary>
        /// 공격, 스킬, 착탄 없이 이동하다 덫(설치한 팀이 있는 칸 효과)에 걸린 행동인지(일반 이동). 이때는 이동 연출을 먼저 시작하고
        /// 걸린 유닛이 덫 칸에 닿는 순간을 타격 시점으로 본다. 다른 행동이 섞였으면 그 행동의 타격 시점을 쓰므로 false.
        /// </summary>
        public static bool IsTrappedMove(IReadOnlyList<GameEvent> events)
        {
            bool trapped = false;
            foreach (GameEvent gameEvent in events)
            {
                if (gameEvent is UnitAttackedEvent || gameEvent is ObstacleHitEvent || gameEvent is SkillUsedEvent || gameEvent is StrikeLandedEvent)
                    return false;
                if (IsTrapTrigger(gameEvent))
                    trapped = true;
            }

            return trapped;
        }

        /// <summary>설치한 팀이 있는 칸 효과(덫)의 발동인지. 장판처럼 주인이 없는 칸 효과의 발동은 아니다.</summary>
        public static bool IsTrapTrigger(GameEvent gameEvent) => gameEvent is CellEffectTriggeredEvent triggered && triggered.OwnerTeam.HasValue;

        /// <summary>발동한 칸 효과가 같은 행동에서 소모되어 사라졌는지(같은 칸, 같은 층).</summary>
        public static bool IsConsumed(IReadOnlyList<GameEvent> events, CellEffectTriggeredEvent triggered)
        {
            foreach (GameEvent gameEvent in events)
            {
                if (gameEvent is CellEffectRemovedEvent removed && removed.Reason == CellEffectRemoveReason.Consumed
                    && removed.Position == triggered.Position && removed.Layer == triggered.Layer)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 호위자가 대신 받은 피해(Redirected, 목록의 redirectIndex 번째)의 원래 피해: 그 뒤에 기록되는 같은 출처의 직접 피해다
        /// (호위 가로채기가 원래 피해 처리 도중에 일어나므로). 기본 공격에서도 일어나므로 목록 끝까지 찾는다. 없으면 null.
        /// </summary>
        public static UnitDamagedEvent FindGuardedDamage(IReadOnlyList<GameEvent> events, int redirectIndex)
        {
            if (!(events[redirectIndex] is UnitDamagedEvent redirected))
                return null;

            for (int i = redirectIndex + 1; i < events.Count; i++)
            {
                if (events[i] is UnitDamagedEvent original && original.Type == DamageType.Direct && original.SourceId == redirected.SourceId)
                    return original;
            }

            return null;
        }
    }
}
