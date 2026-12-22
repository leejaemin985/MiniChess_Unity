#if UNITY_EDITOR
using MiniChess.Core.Actions;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Common;
using UnityEditor;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    public partial class GameSession
    {
        private const string ReviewMenu = "MiniChess/Debug/Restart Local Battle Review";
        private const string ProtectionMenu = "MiniChess/Debug/Restart Local Shield Review";

        [MenuItem(ReviewMenu, true)]
        [MenuItem(ProtectionMenu, true)]
        private static bool CanRestartReview() => GetReviewSession() != null;

        private static GameSession GetReviewSession()
        {
            if (!Application.isPlaying)
                return null;
            var session = FindFirstObjectByType<GameSession>();
            if (session == null || session.screen == null || !session.screen.IsMapLoaded)
                return null;
            if (session.IsBusy || session.HasConnection || session.IsModeChosen && session.IsOnline)
                return null;
            return session;
        }

        [MenuItem(ReviewMenu)]
        private static void RestartReview() => RestartReviewMatch(false);

        [MenuItem(ProtectionMenu)]
        private static void RestartProtectionReview() => RestartReviewMatch(true);

        private static void RestartReviewMatch(bool protection)
        {
            var session = GetReviewSession();
            if (session == null)
                return;

            session.SetControl(Team.Player1, PlayerControl.Human);
            session.SetControl(Team.Player2, PlayerControl.Human);
            session.TestFreeAp = session.TestUnlimitedActions = session.TestUnlimitedZones = false;
            bool wasQuickStart = session.quickStart;
            try
            {
                session.quickStart = false;
                session.StartLocal();
            }
            finally
            {
                session.quickStart = wasQuickStart;
            }

            bool ready = protection ? PlaceProtectionTeams(session) : session.TryPlaceUnits(Team.Player1, new[]
            {
                new UnitPlacement(ScythePiece.PieceId, new Position(2, 1)),
                new UnitPlacement(AssassinPiece.PieceId, new Position(4, 1)),
                new UnitPlacement(SeamstressPiece.PieceId, new Position(5, 0)),
                new UnitPlacement(InquisitorPiece.PieceId, new Position(1, 0)),
            }) && session.TryPlaceUnits(Team.Player2, new[]
            {
                new UnitPlacement(SculptorPiece.PieceId, new Position(2, 5)),
                new UnitPlacement(FlamePiece.PieceId, new Position(1, 5)),
                new UnitPlacement(MortarPiece.PieceId, new Position(5, 6)),
                new UnitPlacement(WarriorPiece.PieceId, new Position(4, 5)),
            });
            if (!ready)
                Debug.LogWarning("전투 검수용 배치가 거부되었습니다. 맵과 기물 설정을 확인하세요.", session);
        }

        // 아래쪽 전사에게 보호막 또는 호위를 걸고, 위쪽 전사로 내려와 기본 공격과 강타를 비교한다.
        private static bool PlaceProtectionTeams(GameSession session)
        {
            return session.TryPlaceUnits(Team.Player1, new[]
            {
                new UnitPlacement(GardenerPiece.PieceId, new Position(0, 1)),
                new UnitPlacement(WarriorPiece.PieceId, new Position(1, 1)),
                new UnitPlacement(ChainGuardPiece.PieceId, new Position(2, 1)),
                new UnitPlacement(AssassinPiece.PieceId, new Position(3, 1)),
            }) && session.TryPlaceUnits(Team.Player2, new[]
            {
                new UnitPlacement(ArcherPiece.PieceId, new Position(0, 5)),
                new UnitPlacement(WarriorPiece.PieceId, new Position(1, 5)),
                new UnitPlacement(ScythePiece.PieceId, new Position(2, 5)),
                new UnitPlacement(AssassinPiece.PieceId, new Position(3, 5)),
            });
        }
    }
}
#endif
