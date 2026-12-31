using System.Collections.Generic;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 편성과 배치(PlacementDraft)가 경기 쪽에 묻고 요청하는 것. Unity 에서는 GameSession 이 맡는다.
    /// 확정은 보냈는지(로컬은 성공했는지)만 돌려주고, 거부 이유는 경기 쪽이 따로 알린다.
    /// </summary>
    public interface IPlacementHost
    {
        /// <summary>이 화면의 시점 경기(표시와 조회 전용). 경기가 없으면 null.</summary>
        GameController Game { get; }

        /// <summary>지금 경기의 번호. 같은 경기인지는 Game 객체가 아니라 이 번호로 판단한다.</summary>
        int MatchId { get; }

        /// <summary>지금 이 화면에서 편성을 고를 팀(봇 팀은 아니다). 없으면 null.</summary>
        Team? GetPickingTeam(GameState state);

        /// <summary>지금 배치할 팀(봇 팀일 수 있다). 배치 단계가 아니면 null.</summary>
        Team? GetPlacingTeam(GameState state);

        /// <summary>이 화면의 사람이 조작하는 팀인지.</summary>
        bool IsLocallyControlled(Team team);

        /// <summary>배치 안내(예: 시작 칸이 아님)를 띄운다.</summary>
        void ReportFailure(string message);

        bool TrySelectLineup(Team team, IReadOnlyList<string> characterIds, string spellId);

        bool TryPlaceUnits(Team team, IReadOnlyList<UnitPlacement> placements);
    }
}
