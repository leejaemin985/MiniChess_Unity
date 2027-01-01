using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using MiniChess.Core.Turns;

namespace MiniChess.Client.Presentation
{
    /// <summary>전투를 시작할 때 유닛이 나타나는 순서. Unity 를 모른다.</summary>
    public static class SpawnOrder
    {
        /// <summary>차례마다 같이 나타나는 유닛의 Id. 두 팀이 저마다 배치한 순서대로 한 명씩 나타나므로 한 차례에 팀마다 한 명이고, 한 팀이 더 많으면 남은 차례는 그 팀만 있다.</summary>
        public static List<List<int>> Collect(GameState state)
        {
            List<int> first = PlacedUnits(state, state.CurrentTeam);
            List<int> second = PlacedUnits(state, TurnSystem.GetOpponent(state.CurrentTeam));
            var steps = new List<List<int>>();
            for (int i = 0; i < first.Count || i < second.Count; i++)
            {
                var step = new List<int>();
                if (i < first.Count)
                    step.Add(first[i]);
                if (i < second.Count)
                    step.Add(second[i]);
                steps.Add(step);
            }

            return steps;
        }

        private static List<int> PlacedUnits(GameState state, Team team)
        {
            return state.GetPlayer(team).Units.Where(unit => unit.IsPlaced).Select(unit => unit.Id).ToList();
        }
    }
}
