using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;

namespace MiniChess.Client.Bootstrap
{
    // 경기 화면을 여는 때와 결과 반영: 자원이 갖춰지면(GameSession.Content) 경기 화면(BattleScreen) 열기, 진행 쪽 결과를 연출한 뒤 화면을 새 시점 경기로 맞추기.
    public partial class GameSession
    {
        /// <summary>경기를 시작한다. 맵과 전투 자원은 이때 받기 시작하므로(기본 앱에 없다), 없으면 받은 뒤에 경기 화면을 연다(OpenMatch).</summary>
        private void BeginGame(GameController game)
        {
            ClearPending();
            if (CanShow(game.State))
            {
                OpenMatch(game);
                return;
            }

            _pendingBegin = game;
            PrepareContent();
        }

        /// <summary>
        /// 경기 화면을 연다. 맵 씬이 코어 보드와 맞지 않으면(칸/벽 위치 등) 보이는 판과 판정이 어긋나므로 시작하지 않는다.
        /// 이전 경기의 유닛과 이펙트는 새 화면을 열며 지워지므로, 그 뒤에 이번 경기에 없는 캐릭터의 자원을 푼다.
        /// </summary>
        private void OpenMatch(GameController game)
        {
            if (!screen.TryPrepare(game, out BoardCoordinates coordinates))
            {
                ReportFailure("맵이 경기 판과 맞지 않아 시작할 수 없습니다");
                return;
            }

            // 이전 경기의 유닛을 계속 붙잡고 있지 않도록 먼저 해제한다. 이전 경기의 남은 연출도 버린다.
            Selection.Deselect();
            screen.ClearPresentation();

            _match.Begin(game);
            screen.Open(coordinates, _content.Battle, gameOptions, _match.ViewTeam);
            _content.ReleaseCharactersExcept(MatchCharacters.Collect(game.State));

            StateChanged?.Invoke();
            PrepareContent();
        }

        /// <summary>
        /// 진행 쪽이 명령 결과(시점 경기 + 그 시점에서 보이는 이벤트)를 알렸다.
        /// 경기 화면을 아직 열지 못했으면 기다리는 경기만 최신 상태로 바꾼다(연출할 화면이 없어 이벤트는 넘긴다).
        /// 보일 캐릭터를 아직 받는 중이면 받은 뒤에 순서대로 보인다.
        /// </summary>
        private void OnMatchUpdated(GameController view, IReadOnlyList<GameEvent> events)
        {
            if (Game == null)
            {
                if (_pendingBegin != null)
                    _pendingBegin = view;
                return;
            }

            if (_pendingUpdates.Count == 0 && CanShow(view.State))
            {
                Present(view, events);
                return;
            }

            _pendingUpdates.Enqueue((view, events));
            PrepareContent();
            StatusChanged?.Invoke();
        }

        /// <summary>
        /// 연출을 먼저 하고, 타격 시점에 화면을 새 시점 경기로 바꾼다.
        /// 연출이 먼저: 타격 이펙트 위치를 유닛 뷰에서 읽으므로, Rebind 가 죽은 유닛의 뷰를 지우기 전에 재생한다.
        /// </summary>
        private void Present(GameController view, IReadOnlyList<GameEvent> events)
        {
            screen.Present(events, () => ApplyView(view));
        }

        /// <summary>화면을 시점 경기로 맞춘다. 새로 만든 시점 경기면 유닛 뷰를 새 유닛에 다시 잇는다(BattleScreen.Sync). 편성이 더 공개됐으면 그 캐릭터를 받기 시작한다.</summary>
        private void ApplyView(GameController view)
        {
            screen.Sync(_match.ApplyView(view));
            StateChanged?.Invoke();
            if (_content.MissingCharacters(MatchCharacters.Collect(view.State)).Count > 0)
                PrepareContent();
        }
    }
}
