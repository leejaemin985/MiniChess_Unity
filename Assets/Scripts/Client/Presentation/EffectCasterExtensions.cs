using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Common;
using MiniChess.Core.State;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 코어 유닛/팀으로 이펙트 주체(EffectCaster)를 찾는다. 키는 유닛 Id 이고, 설치자를 모르는 효과는 팀별 공용 키(음수)를 쓴다
    /// (EffectCasterRegistry 는 음수 키를 경기 끝까지 지우지 않는다). 풀 오브젝트 이름은 "캐릭터Id#유닛Id (팀)"(예: "FLAME#3 (Player1)").
    /// </summary>
    public static class EffectCasterExtensions
    {
        /// <summary>팀도 모르는 효과의 공용 키(팀 공용 키 -1, -2 다음).</summary>
        private const int UnknownTeamKey = -3;

        /// <summary>유닛의 이펙트 주체.</summary>
        public static EffectCaster ForUnit(this EffectCasterRegistry casters, Unit unit)
        {
            return casters.Get(unit.Id, $"{unit.Stats.Base.Id}#{unit.Id} ({unit.Team})");
        }

        /// <summary>설치자를 모르는 효과(덫 발동, 사망한 설치자의 장판 복원)의 팀 공용 주체. 팀도 모르면 공용 하나.</summary>
        public static EffectCaster ForTeam(this EffectCasterRegistry casters, Team? team)
        {
            return team.HasValue
                ? casters.Get(-1 - (int)team.Value, $"Unknown ({team.Value})")
                : casters.Get(UnknownTeamKey, "Unknown");
        }
    }
}
