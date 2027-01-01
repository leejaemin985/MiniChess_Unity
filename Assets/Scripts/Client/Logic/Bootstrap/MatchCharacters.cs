using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Common;
using MiniChess.Core.State;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>경기 화면이 어느 캐릭터의 정보와 전투 자원을 언제까지 필요로 하는지 정한다.</summary>
    public static class MatchCharacters
    {
        /// <summary>
        /// 지금 시점 경기에 보이는 캐릭터 Id(겹치는 것은 한 번). 배치 전에는 편성에만 있고, 상대 편성은 공개된 뒤에만 시점 경기에 있다.
        /// 소환물은 소환자의 자원을 쓰므로 넣지 않는다.
        /// </summary>
        public static IReadOnlyCollection<string> Collect(GameState state)
        {
            return state.AllUnits().Where(unit => !unit.IsSummon).Select(unit => unit.Stats.Base.Id)
                .Concat(state.GetPlayer(Team.Player1).Lineup)
                .Concat(state.GetPlayer(Team.Player2).Lineup)
                .Distinct().ToList();
        }

        /// <summary>정보(얼굴, 일러스트, 스킬 설명)가 있어야 하는 캐릭터 Id. 편성 중에는 고를 수 있는 캐릭터 전부, 그 뒤에는 경기에 보이는 캐릭터만이다.</summary>
        public static IReadOnlyCollection<string> CollectInfo(GameState state)
        {
            return state.Phase == GamePhase.Lineup ? state.Characters.All.Select(character => character.Id).ToList() : Collect(state);
        }

        /// <summary>캐릭터 모델이 보여야 하는 단계인지. 편성과 배치 단계는 얼굴만 보이므로 캐릭터를 받는 동안에도 진행한다.</summary>
        public static bool NeedsBodies(GameState state)
        {
            return state.Phase != GamePhase.Lineup && state.Phase != GamePhase.Setup;
        }
    }
}
