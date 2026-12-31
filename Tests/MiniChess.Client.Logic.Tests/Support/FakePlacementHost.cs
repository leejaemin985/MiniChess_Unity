using MiniChess.Client.Bootstrap;
using MiniChess.Client.Interaction;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.State;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>
    /// 편성과 배치의 경기 쪽. 실제 로컬 경기 진행(MatchSession)에 묻고 보내며, 안내는 Failures 에 남긴다.
    /// 결과는 바로 화면 경기에 반영하고(GameSession.ApplyView 대신), 반영 알림은 테스트가 PlacementDraft.OnStateChanged 로 직접 한다.
    /// </summary>
    internal sealed class FakePlacementHost : IPlacementHost
    {
        private readonly MatchSession _match;

        public FakePlacementHost(MatchSession match)
        {
            _match = match;
            _match.Updated += (view, events) => _match.ApplyView(view);
        }

        public List<string> Failures { get; } = new List<string>();

        public GameController Game => _match.Game;

        public int MatchId => _match.MatchId;

        public Team? GetPickingTeam(GameState state) => _match.GetPickingTeam(state);

        public Team? GetPlacingTeam(GameState state) => _match.GetPlacingTeam(state);

        public bool IsLocallyControlled(Team team) => _match.IsLocallyControlled(team);

        public void ReportFailure(string message) => Failures.Add(message);

        public bool TrySelectLineup(Team team, IReadOnlyList<string> characterIds, string spellId) => _match.TrySelectLineup(team, characterIds, spellId);

        public bool TryPlaceUnits(Team team, IReadOnlyList<UnitPlacement> placements) => _match.TryPlaceUnits(team, placements);
    }
}
