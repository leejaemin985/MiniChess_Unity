using System.Collections.Generic;
using MiniChess.Client.Board;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    // 경기 화면: 맵을 기다렸다가 경기 화면 열기(뷰 만들기, 카메라), 진행 쪽 결과를 연출한 뒤 화면을 새 시점 경기로 맞추기.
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
        /// 경기 화면의 뷰는 여기서 전투 자원(GameContent.PrepareBattle)을 넘겨받는다. 지금은 바로 준비되고,
        /// 원격에서 받게 되면 맵처럼 준비가 끝날 때까지 기다렸다가 연다.
        /// </summary>
        private void BeginGame(GameController game)
        {
            if (mapLoader.Current == null)
            {
                _pendingBegin = game;
                return;
            }

            if (!mapLoader.TryPrepare(game.State.Board, out BoardCoordinates coordinates))
            {
                ReportFailure("맵이 경기 판과 맞지 않아 시작할 수 없습니다");
                return;
            }

            BattleContent battle = _content.PrepareBattle();

            // 이전 경기의 유닛을 계속 붙잡고 있지 않도록 먼저 해제한다. 이전 경기의 남은 연출도 버린다.
            Selection.Deselect();
            presenter.Clear();

            _match.Begin(game);
            Coordinates = coordinates;

            // 보드는 칸 효과를 그릴 때 장판 이펙트가 있는 종류인지 장판 뷰에 묻는다(HasFieldVisual). 그래서 장판 뷰를 먼저 준비한다.
            fieldEffectsView.Build(Coordinates, battle.FieldEffects);
            boardView.Build(State.Board, Coordinates, mapLoader.Current);
            boardView.SyncEffects(State.Board);
            boardView.SyncStrikes(State);
            _effectCasters.Clear();
            fieldEffectsView.Sync(State);
            tokensView.Build(Coordinates, battle.HpToken, battle.ApToken);
            tokensView.Sync(State);
            // 몸체는 자기 시작 구역에서 상대 쪽(보드 중심 방향)을 본다 = 그 팀 화면의 카메라 방향.
            unitsView.Build(State, Coordinates, battle.Characters, battle.Statuses, battle.SharedShield, GetViewYaw);
            attackEffectsView.Build(Coordinates);
            skillEffectsView.Build(Coordinates, battle.SkillEffects);
            statusEffectsView.Build(battle.Statuses);
            presenter.Build(Coordinates, battle.Characters);
            CameraSettings cameraSettings = gameOptions.Camera;
            cameraRig.Frame(Coordinates, cameraSettings, cameraSettings.FaceLocalTeam ? GetViewYaw(_match.ViewTeam) : 0f);
            cameraInput.Initialize(cameraRig, cameraSettings, boardInput);
            boardInput.Initialize(cameraRig.Camera, Coordinates, unitsView);

            StateChanged?.Invoke();
        }

        /// <summary>
        /// team 의 시작 구역 쪽에서 보드 중심을 바라보는 카메라 yaw(도, 90 단위). 내 진영이 화면 아래쪽에 오게 한다.
        /// 시작 구역이 없거나 보드 중심에 있으면 Player1 0, Player2 180.
        /// </summary>
        private float GetViewYaw(Team team)
        {
            float fallback = team == Team.Player1 ? 0f : 180f;

            IReadOnlyList<Position> spawns = Game.GetPlacementCells(team);
            if (spawns == null || spawns.Count == 0)
                return fallback;

            Vector3 spawnCenter = Vector3.zero;
            foreach (Position position in spawns)
                spawnCenter += Coordinates.ToWorld(position);
            spawnCenter /= spawns.Count;

            // 카메라는 시작 구역 쪽에 서서 보드 중심을 본다 → 바라보는 방향은 (중심 - 시작 구역).
            Vector3 forward = Coordinates.Center - spawnCenter;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return fallback;

            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            return Mathf.Round(yaw / 90f) * 90f;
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

            presenter.Present(events, () => ApplyView(view));
        }

        /// <summary>
        /// 화면을 시점 경기로 맞춘다. 새로 만든 시점 경기(온라인, 로컬 숨김 경기)면 같은 Id 의 유닛 뷰를 새 유닛에 다시 잇고
        /// (새 상태에 없는 유닛의 뷰는 지운다), 실제 경기 그대로(로컬 교대/봇끼리)면 이미 바뀐 상태를 다시 그리기만 한다.
        /// </summary>
        private void ApplyView(GameController view)
        {
            if (_match.ApplyView(view))
                unitsView.Rebind(State);

            unitsView.Sync();
            boardView.SyncEffects(State.Board);
            boardView.SyncStrikes(State);
            fieldEffectsView.Sync(State);
            tokensView.Sync(State);
            StateChanged?.Invoke();
        }
    }
}
