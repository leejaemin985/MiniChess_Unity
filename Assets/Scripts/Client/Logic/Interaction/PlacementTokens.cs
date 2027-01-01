using System.Collections.Generic;
using MiniChess.Core.Common;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    /// <summary>배치 단계에서 얼굴 토큰으로 보일 캐릭터 하나.</summary>
    public readonly struct PlacementTokenInfo
    {
        public PlacementTokenInfo(Team team, string characterId, Position cell, bool isSelected)
        {
            Team = team;
            CharacterId = characterId;
            Cell = cell;
            IsSelected = isSelected;
        }

        public Team Team { get; }

        public string CharacterId { get; }

        public Position Cell { get; }

        /// <summary>옮기려고 고른 캐릭터인지.</summary>
        public bool IsSelected { get; }
    }

    /// <summary>
    /// 배치 단계에서 보드에 얼굴 토큰으로 보일 캐릭터들: 확정 전 배치(PlacementDraft.Pending)와, 확정해 코어 유닛이 된 팀.
    /// 캐릭터 모델은 전투가 시작될 때 나타나므로(UnitSpawnView) 그때까지 토큰이 자리를 보인다.
    /// </summary>
    public static class PlacementTokens
    {
        /// <param name="state">이 화면의 시점 경기 상태. 없거나 배치 단계가 아니면 빈 목록.</param>
        public static List<PlacementTokenInfo> Collect(PlacementDraft draft, GameState state)
        {
            var tokens = new List<PlacementTokenInfo>();
            if (state == null || state.Phase != GamePhase.Setup)
                return tokens;

            foreach (Unit unit in state.AllUnits())
            {
                if (unit.IsPlaced)
                    tokens.Add(new PlacementTokenInfo(unit.Team, unit.Stats.Base.Id, unit.Position.Value, false));
            }

            if (!draft.PlacingTeam.HasValue)
                return tokens;

            foreach (KeyValuePair<Position, string> pair in draft.Pending)
                tokens.Add(new PlacementTokenInfo(draft.PlacingTeam.Value, pair.Value, pair.Key, pair.Value == draft.SelectedCharacterId));
            return tokens;
        }
    }
}
