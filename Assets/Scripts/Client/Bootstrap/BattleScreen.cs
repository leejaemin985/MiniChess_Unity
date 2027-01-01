using System;
using System.Collections;
using System.Collections.Generic;
using MiniChess.Client.Board;
using MiniChess.Client.Common;
using MiniChess.Client.Interaction;
using MiniChess.Client.Presentation;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.State;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 경기 화면: 맵, 판과 유닛과 이펙트의 뷰, 연출(BattlePresenter), 카메라와 판 입력. 뷰 참조가 비어 있으면 자식 오브젝트로 직접 만들고 서로 잇는다(Initialize).
    /// 경기를 열 때(Open) 판 좌표와 전투 자원(BattleContent)으로 뷰를 다시 짓고, 결과를 반영할 때(Sync) 지금 시점 경기로 다시 그린다.
    /// 그리는 경기는 GameSession 이 넘긴 함수로 읽기만 한다(시점 경기, 조회 전용). 경기를 언제 열고 반영할지와 조작(선택, 배치, HUD, 봇)은 GameSession 이 정한다.
    /// </summary>
    public class BattleScreen : MonoBehaviour
    {
        [SerializeField] private MapLoader mapLoader;
        [SerializeField] private BoardView boardView;
        [SerializeField] private FieldEffectsView fieldEffectsView;
        [SerializeField] private TokensView tokensView;
        [SerializeField] private SkillEffectsView skillEffectsView;
        [SerializeField] private StatusEffectsView statusEffectsView;
        [SerializeField] private UnitsView unitsView;
        [SerializeField] private AttackEffectsView attackEffectsView;
        [SerializeField] private DamageNumbersView damageNumbersView;
        [SerializeField] private UnitSpawnView unitSpawnView;
        [SerializeField] private BattlePresenter presenter;
        [SerializeField] private BoardCameraRig cameraRig;
        [SerializeField] private BoardCameraInput cameraInput;
        [SerializeField] private BoardInput boardInput;

        /// <summary>이펙트 풀 오브젝트의 최상단 부모(씬 루트).</summary>
        private EffectPoolSystem _effectPools;

        /// <summary>유닛별 이펙트 풀 묶음(장판/평타가 함께 쓴다). 새 경기마다 비운다.</summary>
        private EffectCasterRegistry _effectCasters;

        /// <summary>그릴 시점 경기(GameSession.Game). 경기 화면이 없으면 null 을 돌려준다.</summary>
        private Func<GameController> _game;

        /// <summary>판 좌표(맵 씬의 칸). 경기를 열기 전에는 null.</summary>
        public BoardCoordinates Coordinates { get; private set; }

        /// <summary>칸 표시와 하이라이트. 선택과 배치가 칸을 칠한다.</summary>
        public BoardView BoardView => boardView;

        /// <summary>판 위 클릭(칸, 유닛). 선택과 배치가 입력을 받는다.</summary>
        public BoardInput BoardInput => boardInput;

        public UnitsView UnitsView => unitsView;

        /// <summary>맵 씬이 올라왔는지. 경기는 맵이 올라온 뒤에 연다.</summary>
        public bool IsMapLoaded => mapLoader.Current != null;

        /// <summary>행동 연출(공격 모션 → 타격)을 재생하는 중인지.</summary>
        public bool IsPresenting => presenter.IsPresenting;

        /// <summary>행동 연출을 시작했다.</summary>
        public event Action PresentingStarted
        {
            add => presenter.PresentingStarted += value;
            remove => presenter.PresentingStarted -= value;
        }

        /// <summary>상태를 반영한 뒤 이어진 연출(전투 시작 스폰)이 끝났다. 행동 연출의 끝은 상태 반영(Present 의 apply)이 알린다.</summary>
        public event Action PresentingEnded
        {
            add => presenter.HoldEnded += value;
            remove => presenter.HoldEnded -= value;
        }

        private GameState State => _game?.Invoke()?.State;

        private void Awake()
        {
            if (mapLoader == null) mapLoader = CreateChild<MapLoader>("MapLoader");
            if (boardView == null) boardView = CreateChild<BoardView>("BoardView");
            if (fieldEffectsView == null) fieldEffectsView = CreateChild<FieldEffectsView>("FieldEffectsView");
            if (tokensView == null) tokensView = CreateChild<TokensView>("TokensView");
            if (skillEffectsView == null) skillEffectsView = CreateChild<SkillEffectsView>("SkillEffectsView");
            if (statusEffectsView == null) statusEffectsView = CreateChild<StatusEffectsView>("StatusEffectsView");
            if (unitsView == null) unitsView = CreateChild<UnitsView>("UnitsView");
            if (attackEffectsView == null) attackEffectsView = CreateChild<AttackEffectsView>("AttackEffectsView");
            if (damageNumbersView == null) damageNumbersView = CreateChild<DamageNumbersView>("DamageNumbersView");
            if (unitSpawnView == null) unitSpawnView = CreateChild<UnitSpawnView>("UnitSpawnView");
            if (presenter == null) presenter = CreateChild<BattlePresenter>("BattlePresenter");
            if (cameraRig == null) cameraRig = CreateChild<BoardCameraRig>("CameraRig");
            if (cameraInput == null) cameraInput = CreateChild<BoardCameraInput>("CameraInput");
            if (boardInput == null) boardInput = CreateChild<BoardInput>("BoardInput");
        }

        /// <summary>뷰를 서로 잇는다. game: 그릴 시점 경기(GameSession.Game).</summary>
        public void Initialize(Func<GameController> game)
        {
            _game = game;
            _effectPools = EffectPoolSystem.Create();
            _effectCasters = new EffectCasterRegistry(_effectPools);
            fieldEffectsView.Initialize(_effectCasters);
            attackEffectsView.Initialize(_effectCasters, unitsView);
            damageNumbersView.Initialize(unitsView);
            skillEffectsView.Initialize(_effectCasters, unitsView);
            statusEffectsView.Initialize(_effectCasters, unitsView);
            unitSpawnView.Initialize(_effectCasters, unitsView);
            presenter.Initialize(
                unitsView, boardView, fieldEffectsView, skillEffectsView, statusEffectsView, attackEffectsView, damageNumbersView,
                () => State);
            boardView.HasFieldVisual = fieldEffectsView.HasVisual;
        }

        /// <summary>맵 씬을 받아 불러온다(비우면 MapLoader 의 기본 맵). 불러오지 못했으면 IsMapLoaded 가 false 로 남는다.</summary>
        public IEnumerator LoadMap(ContentLoader loader, string sceneName)
        {
            return mapLoader.Load(loader, sceneName, null);
        }

        /// <summary>맵 씬의 칸이 game 의 판과 맞는지 보고 판 좌표를 만든다. 맞지 않으면(칸/벽 위치 등) 보이는 판과 판정이 어긋나므로 false.</summary>
        public bool TryPrepare(GameController game, out BoardCoordinates coordinates)
        {
            return mapLoader.TryPrepare(game.State.Board, out coordinates);
        }

        /// <summary>
        /// 지금 시점 경기로 경기 화면을 연다: 판, 칸 효과, 토큰, 유닛, 이펙트 뷰를 짓고 카메라와 판 입력을 맞춘다.
        /// 전투 자원은 여기서 뷰마다 필요한 것만 넘긴다. viewTeam: 카메라가 그 팀 시작 구역 쪽에서 보게 할 팀(설정이 켜져 있을 때).
        /// </summary>
        public void Open(BoardCoordinates coordinates, BattleContent battle, GameOptions options, Team viewTeam)
        {
            Coordinates = coordinates;
            GameState state = State;
            CameraSettings cameraSettings = options.Camera;

            // 보드는 칸 효과를 그릴 때 장판 이펙트가 있는 종류인지 장판 뷰에 묻는다(HasFieldVisual). 그래서 장판 뷰를 먼저 준비한다.
            fieldEffectsView.Build(coordinates, battle.FieldEffects);
            boardView.Build(state.Board, coordinates, mapLoader.Current);
            boardView.SyncEffects(state.Board);
            boardView.SyncStrikes(state);
            _effectCasters.Clear();
            fieldEffectsView.Sync(state);
            tokensView.Build(coordinates, battle.HpToken, battle.ApToken);
            tokensView.Sync(state);
            unitSpawnView.Build(state, battle.SpawnLight);
            // 몸체는 자기 시작 구역에서 상대 쪽(보드 중심 방향)을 본다 = 그 팀 화면의 카메라 방향.
            unitsView.Build(state, coordinates, battle.Characters, battle.Statuses, battle.StatusEffects, battle.SharedShield, () => options.UnitScale, GetViewYaw);
            attackEffectsView.Build(coordinates);
            skillEffectsView.Build(coordinates, battle.SkillEffects);
            statusEffectsView.Build(battle.StatusEffects);
            presenter.Build(coordinates, battle.Characters);
            cameraRig.Frame(coordinates, cameraSettings, cameraSettings.FaceLocalTeam ? GetViewYaw(viewTeam) : 0f);
            cameraInput.Initialize(cameraRig, cameraSettings, boardInput);
            boardInput.Initialize(cameraRig.Camera, coordinates, unitsView);
        }

        /// <summary>캐릭터 전투 자원을 더 받은 뒤: 그동안 미룬 유닛 뷰를 만든다(전투가 시작될 때까지 숨겨 둔다).</summary>
        public void CreateWaitingUnits()
        {
            unitsView.Sync();
        }

        /// <summary>이벤트를 연출하고, 타격 시점(없으면 바로)에 apply 를 부른다. 연출 중에 온 것은 차례를 기다린다.</summary>
        public void Present(IReadOnlyList<GameEvent> events, Action apply)
        {
            presenter.Present(events, apply);
        }

        /// <summary>진행 중인 연출과 대기 중인 갱신을 버린다(그 apply 는 부르지 않는다).</summary>
        public void ClearPresentation()
        {
            presenter.Clear();
            unitSpawnView.Clear();
        }

        /// <summary>
        /// 지금 시점 경기로 다시 그린다. rebind: 시점 경기가 새 객체(온라인, 로컬 숨김 경기)라 같은 Id 의 유닛 뷰를 새 유닛에 다시 이어야 하는지
        /// (새 상태에 없는 유닛의 뷰는 지운다). 실제 경기 그대로(로컬 교대/봇끼리)면 이미 바뀐 상태를 다시 그리기만 한다.
        /// 배치가 끝나 전투가 시작됐으면 유닛이 팀마다 한 명씩 나타나고(UnitSpawnView), 그동안 입력과 다음 갱신을 막는다.
        /// </summary>
        public void Sync(bool rebind)
        {
            GameState state = State;
            if (rebind)
                unitsView.Rebind(state);

            unitsView.Sync();
            boardView.SyncEffects(state.Board);
            boardView.SyncStrikes(state);
            fieldEffectsView.Sync(state);
            tokensView.Sync(state);

            float spawnTime = unitSpawnView.PlayIfBattleStarted(state);
            if (spawnTime > 0f)
                presenter.Hold(spawnTime);
        }

        /// <summary>
        /// team 의 시작 구역 쪽에서 보드 중심을 바라보는 카메라 yaw(도, 90 단위). 내 진영이 화면 아래쪽에 오게 한다.
        /// 시작 구역이 없거나 보드 중심에 있으면 Player1 0, Player2 180.
        /// </summary>
        public float GetViewYaw(Team team)
        {
            float fallback = team == Team.Player1 ? 0f : 180f;

            IReadOnlyList<Position> spawns = _game().GetPlacementCells(team);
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

        private void Update()
        {
            // 죽은 유닛의 이펙트 풀은 남은 이펙트(장판 등)가 모두 사라진 뒤 지운다.
            GameState state = State;
            if (state != null)
                _effectCasters?.DisposeIdle(unitId => !(state.FindUnit(unitId)?.IsAlive ?? false));
        }

        private void OnDestroy()
        {
            if (_effectPools != null)
                Destroy(_effectPools.gameObject);
        }

        private T CreateChild<T>(string childName) where T : Component
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }
    }
}
