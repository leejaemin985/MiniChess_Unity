using System.Collections.Generic;
using MiniChess.Client.Board;
using MiniChess.Client.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;

namespace MiniChess.Client.Bootstrap
{
    // 경기 화면을 여는 때와 결과 반영: 맵을 기다렸다가 경기 화면(BattleScreen) 열기, 진행 쪽 결과를 연출한 뒤 화면을 새 시점 경기로 맞추기.
    public partial class GameSession
    {
        /// <summary>맵 씬을 불러온 뒤: 맵을 기다리던 경기가 있으면 이제 시작한다.</summary>
        private void OnMapLoaded(MapSceneSettings map)
        {
            if (map == null)
            {
                ReportFailure("맵을 불러오지 못했습니다");
                return;
            }

            GameController pending = _pendingBegin;
            _pendingBegin = null;
            if (pending != null)
                BeginGame(pending);
        }

        /// <summary>
        /// 경기 화면을 연다. 판은 맵 씬의 칸을 쓰므로 맵이 아직 올라오지 않았으면 기다렸다가(OnMapLoaded) 시작한다.
        /// 맵 씬이 코어 보드와 맞지 않으면(칸/벽 위치 등) 보이는 판과 판정이 어긋나므로 시작하지 않는다.
        /// 경기 화면은 여기서 전투 자원(GameContent.PrepareBattle)을 넘겨받는다. 지금은 바로 준비되고,
        /// 원격에서 받게 되면 맵처럼 준비가 끝날 때까지 기다렸다가 연다.
        /// </summary>
        private void BeginGame(GameController game)
        {
            if (!screen.IsMapLoaded)
            {
                _pendingBegin = game;
                return;
            }

            if (!screen.TryPrepare(game, out BoardCoordinates coordinates))
            {
                ReportFailure("맵이 경기 판과 맞지 않아 시작할 수 없습니다");
                return;
            }

            BattleContent battle = _content.PrepareBattle();

            // 이전 경기의 유닛을 계속 붙잡고 있지 않도록 먼저 해제한다. 이전 경기의 남은 연출도 버린다.
            Selection.Deselect();
            screen.ClearPresentation();

            _match.Begin(game);
            screen.Open(coordinates, battle, gameOptions.Camera, _match.ViewTeam);

            StateChanged?.Invoke();
        }

        /// <summary>
        /// 진행 쪽이 명령 결과(시점 경기 + 그 시점에서 보이는 이벤트)를 알렸다. 연출을 먼저 하고, 타격 시점에 화면을 새 시점 경기로 바꾼다.
        /// 연출이 먼저: 타격 이펙트 위치를 유닛 뷰에서 읽으므로, Rebind 가 죽은 유닛의 뷰를 지우기 전에 재생한다.
        /// 맵을 기다리는 중이면 화면은 아직 없으므로 기다리는 경기만 최신 상태로 바꾼다(연출할 화면이 없어 이벤트는 넘긴다).
        /// </summary>
        private void OnMatchUpdated(GameController view, IReadOnlyList<GameEvent> events)
        {
            if (Game == null)
            {
                if (_pendingBegin != null)
                    _pendingBegin = view;
                return;
            }

            screen.Present(events, () => ApplyView(view));
        }

        /// <summary>화면을 시점 경기로 맞춘다. 새로 만든 시점 경기면 유닛 뷰를 새 유닛에 다시 잇는다(BattleScreen.Sync).</summary>
        private void ApplyView(GameController view)
        {
            screen.Sync(_match.ApplyView(view));
            StateChanged?.Invoke();
        }
    }
}
