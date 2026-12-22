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

        [MenuItem(ReviewMenu, true)]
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
        private static void RestartReview()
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

            bool ready = session.TryPlaceUnits(Team.Player1, new[]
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
    }
}
#endif
