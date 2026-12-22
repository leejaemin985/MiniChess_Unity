using System.Collections.Generic;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Events;
using MiniChess.Core.Movement;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 스킬 사용 하나와 그 결과 이벤트들. 코어는 스킬 사용(SkillUsedEvent) 뒤에 그 효과로 인한 이벤트를 이어서 기록하므로,
    /// 다음 스킬 사용 전까지의 이벤트를 그 스킬의 결과로 본다. 연출이 쓰는 묶음(시전자 이동 경로, 워프, 밀림, 직접 피해)을 만들 때 한 번에 모아 둔다.
    /// Unity 를 모른다(코어 이벤트만 읽는다).
    /// </summary>
    public sealed class SkillCastGroup
    {
        private SkillCastGroup(SkillUsedEvent used, IReadOnlyList<GameEvent> events, int start, int end)
        {
            Used = used;
            var warps = new List<UnitMovedEvent>();
            var damages = new List<UnitDamagedEvent>();
            var obstacleDamages = new List<ObstacleDamagedEvent>();
            var pushStarts = new Dictionary<int, Position>();
            var pushEnds = new Dictionary<int, Position>();

            for (int i = start; i < end; i++)
            {
                switch (events[i])
                {
                    case UnitMovedEvent moved:
                        if (moved.UnitId == used.CasterId && moved.IsVoluntary)
                        {
                            FirstCasterMove = FirstCasterMove ?? moved;
                            LastCasterMove = moved;
                        }
                        if (moved.InitiatorId == used.CasterId && (moved.Kind == MoveKind.Warp || moved.Kind == MoveKind.Swap))
                            warps.Add(moved);
                        if (moved.Kind == MoveKind.Knockback)
                        {
                            if (!pushStarts.ContainsKey(moved.UnitId))
                                pushStarts[moved.UnitId] = moved.From;
                            pushEnds[moved.UnitId] = moved.To;
                        }
                        break;
                    case UnitDamagedEvent damaged when damaged.SourceId == used.CasterId && damaged.Type == DamageType.Direct:
                        damages.Add(damaged);
                        break;
                    case ObstacleDamagedEvent obstacle when obstacle.SourceId == used.CasterId && obstacle.Type == DamageType.Direct:
                        obstacleDamages.Add(obstacle);
                        break;
                    case UnitInstallChangedEvent installChanged when installChanged.UnitId == used.CasterId:
                        CasterInstalled = installChanged.IsInstalled;
                        break;
                }
            }

            // 이동 이벤트는 칸마다 기록되므로 밀린 유닛마다 첫 출발 칸과 마지막 도착 칸을 잇는다.
            var pushes = new Dictionary<Position, Position>();
            foreach (KeyValuePair<int, Position> pushStart in pushStarts)
                pushes[pushStart.Value] = pushEnds[pushStart.Key];

            Warps = warps;
            Pushes = pushes;
            PushedUnits = pushStarts;
            DirectDamages = damages;
            DirectObstacleDamages = obstacleDamages;
        }

        public SkillUsedEvent Used { get; }

        /// <summary>시전자가 스스로 이동한(돌진 등) 첫 이동. 없으면 null.</summary>
        public UnitMovedEvent FirstCasterMove { get; }

        /// <summary>시전자가 스스로 이동한 마지막 이동(도착 칸과 이동 종류). 없으면 null.</summary>
        public UnitMovedEvent LastCasterMove { get; }

        /// <summary>시전자가 일으킨 순간이동/위치 교환(실 관문, 분신 교환 등, 기록 순). 위치 교환은 두 유닛의 이동이 한 쌍으로 기록된다.</summary>
        public IReadOnlyList<UnitMovedEvent> Warps { get; }

        /// <summary>밀려나거나 당겨진 유닛의 처음 칸 → 마지막 도착 칸.</summary>
        public IReadOnlyDictionary<Position, Position> Pushes { get; }

        /// <summary>밀려나거나 당겨진 유닛 Id → 처음 칸(스킬 이펙트가 닿는 자리). 밀려나기 시작하는 시점을 이펙트에 맞출 때 쓴다.</summary>
        public IReadOnlyDictionary<int, Position> PushedUnits { get; }

        /// <summary>시전자가 직접 준 피해(기록 순, 호위로 대신 받은 피해와 지속 피해는 빠진다).</summary>
        public IReadOnlyList<UnitDamagedEvent> DirectDamages { get; }
        public IReadOnlyList<ObstacleDamagedEvent> DirectObstacleDamages { get; }

        /// <summary>이 스킬로 시전자의 설치 여부가 바뀌었으면 바뀐 값(true = 설치, false = 해체, 박격포 포격/해체). 안 바뀌었으면 null.</summary>
        public bool? CasterInstalled { get; }

        /// <summary>events 를 스킬 사용 단위로 나눈다. 스킬 사용이 없으면 빈 사전.</summary>
        public static Dictionary<SkillUsedEvent, SkillCastGroup> Split(IReadOnlyList<GameEvent> events)
        {
            var groups = new Dictionary<SkillUsedEvent, SkillCastGroup>();
            for (int i = 0; i < events.Count; i++)
            {
                if (!(events[i] is SkillUsedEvent used))
                    continue;

                int end = i + 1;
                while (end < events.Count && !(events[end] is SkillUsedEvent))
                    end++;

                groups[used] = new SkillCastGroup(used, events, i + 1, end);
            }

            return groups;
        }
    }
}
