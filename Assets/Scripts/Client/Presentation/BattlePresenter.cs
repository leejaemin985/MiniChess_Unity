using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Board;
using MiniChess.Client.Common;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Effects;
using MiniChess.Core.Events;
using MiniChess.Core.Movement;
using MiniChess.Core.Skills.Targeting;
using MiniChess.Core.State;
using MiniChess.Core.Statuses.Library;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 행동 하나의 결과(코어 이벤트 목록)를 연출하고, 연출이 끝나는 타격 시점에 상태 반영(apply)을 부른다(로컬/온라인 공용).
    /// 이벤트가 어디서 왔는지(로컬 실제 경기, 서버)는 모르고, 상태 반영도 넘겨받은 apply 로만 한다.
    /// 연출 중에 들어온 다음 갱신(온라인 상대 행동 등)은 차례를 기다린다. 연출 중에는 입력을 받지 않는다(IsPresenting).
    /// 연출에 쓰는 경기 상태는 연출을 시작할 때 화면이 보여 주는 상태(Initialize 의 state)다.
    /// 로컬 교대/봇끼리는 이미 반영된 새 상태, 온라인/로컬 숨김 경기는 반영 전 상태라 둘 모두에서 맞는 조회(시전자, 스킬 정의 등)만 한다.
    /// </summary>
    public class BattlePresenter : MonoBehaviour
    {
        [Tooltip("기본 공격/스킬 시전 아이콘을 띄우는 시간(초).")]
        [SerializeField, Min(0f)] private float actionIconDuration = 0.7f;
        [Tooltip("기본 공격 타격 시점(초, 동작 시작부터). 공격 클립에 Hit 이벤트가 없거나 애니메이션 없는 몸체(캡슐 등)일 때 쓴다.")]
        [SerializeField, Min(0f)] private float defaultHitDelay = 0.2f;

        /// <summary>연속 베기 이동의 최소 시간(초). 클립의 Land 이벤트가 MoveStart 보다 앞서 있어도 이만큼은 움직인다.</summary>
        private const float MinChainTravelTime = 0.05f;

        /// <summary>피해 맞은 유닛 뷰가 지정한 대상 칸에 있다고 보는 거리(칸 크기보다 충분히 작게).</summary>
        private const float CellMatchDistance = 0.2f;

        private UnitsView _units;
        private BoardView _board;
        private FieldEffectsView _fieldEffects;
        private SkillEffectsView _skillEffects;
        private StatusEffectsView _statusEffects;
        private AttackEffectsView _attackEffects;
        private DamageNumbersView _damageNumbers;
        private CharacterVisualCatalog _characterVisuals;
        private SkillEffectCatalog _skillEffectCatalog;
        private Func<GameState> _state;
        private BoardCoordinates _coordinates;

        /// <summary>타격 시점을 기다리는 연출. 그동안 도착한 다음 화면 갱신은 _queue 에서 차례를 기다린다.</summary>
        private bool _presenting;
        private readonly Queue<Action> _queue = new Queue<Action>();

        /// <summary>PlayActionStart 가 몸체 동작과 시전 아이콘을 먼저 시작한 스킬 사용(타격 시점에 PlayEvents 가 다시 시작하지 않게).</summary>
        private readonly HashSet<SkillUsedEvent> _startedSkills = new HashSet<SkillUsedEvent>();
        /// <summary>PlayActionStart 가 조준하는 투사체(장거리 조준)를 먼저 쏜 스킬 사용(PlayEvents 가 다시 쏘지 않게).</summary>
        private readonly HashSet<SkillUsedEvent> _launchedProjectiles = new HashSet<SkillUsedEvent>();
        /// <summary>PlayActionStart 가 대상을 지나는 시점에 따로 띄우기로 한 피해(연속 베기). PlayEvents 가 다시 띄우지 않는다.</summary>
        private readonly HashSet<UnitDamagedEvent> _deferredDamage = new HashSet<UnitDamagedEvent>();

        /// <summary>행동 연출(공격 모션 → 타격)을 재생하는 중인지. 그동안 화면은 이전 상태를 보여 주므로 새 입력을 받지 않는다.</summary>
        public bool IsPresenting => _presenting;

        /// <summary>타격 시점을 기다리는 연출을 시작했다(입력 잠금을 화면에 알릴 때 쓴다). 끝은 apply 가 알린다.</summary>
        public event Action PresentingStarted;

        /// <param name="state">연출을 시작할 때 화면이 보여 주는 경기 상태.</param>
        public void Initialize(
            UnitsView units, BoardView board, FieldEffectsView fieldEffects, SkillEffectsView skillEffects,
            StatusEffectsView statusEffects, AttackEffectsView attackEffects, DamageNumbersView damageNumbers,
            CharacterVisualCatalog characterVisuals, SkillEffectCatalog skillEffectCatalog, Func<GameState> state)
        {
            _units = units;
            _board = board;
            _fieldEffects = fieldEffects;
            _skillEffects = skillEffects;
            _statusEffects = statusEffects;
            _attackEffects = attackEffects;
            _damageNumbers = damageNumbers;
            _characterVisuals = characterVisuals;
            _skillEffectCatalog = skillEffectCatalog;
            _state = state;
        }

        public void Build(BoardCoordinates coordinates)
        {
            _coordinates = coordinates;
        }

        private GameState State => _state?.Invoke();

        /// <summary>진행 중인 연출과 대기 중인 갱신을 버린다(새 경기).</summary>
        public void Clear()
        {
            StopAllCoroutines();
            _presenting = false;
            _queue.Clear();
            _startedSkills.Clear();
            _launchedProjectiles.Clear();
            _deferredDamage.Clear();
            if (_damageNumbers != null)
                _damageNumbers.Clear();
            if (_attackEffects != null)
                _attackEffects.CancelPending();
        }

        /// <summary>
        /// 행동 하나의 결과를 연출하고 화면에 반영한다(apply: 상태 반영). 기본 공격, 또는 클립에 Hit 이벤트가 있는 스킬이면 모션을 먼저 시작하고,
        /// 타격 시점(클립의 Hit 이벤트)까지 나머지 연출(타격/범위 이펙트, 연쇄 반응, 사망)과 상태 반영(HP, 사망)을 미룬다(PlayActionStart).
        /// 그 밖의 행동은 지금처럼 바로 연출하고 반영한다.
        /// 연출 중에 들어온 다음 갱신(온라인 상대 행동 등)은 차례를 기다린다.
        /// </summary>
        public void Present(IReadOnlyList<GameEvent> events, Action apply)
        {
            if (_presenting)
            {
                _queue.Enqueue(() => Present(events, apply));
                return;
            }

            float hitDelay = 0f;
            try
            {
                hitDelay = PlayActionStart(events);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            if (hitDelay <= 0f)
            {
                PlayEventsSafely(events);
                ApplySafely(apply);
                return;
            }

            _presenting = true;
            PresentingStarted?.Invoke(); // 입력 잠금을 화면(턴 종료 버튼 등)에 알린다
            StartCoroutine(PresentAfter(hitDelay, events, apply));
        }

        private IEnumerator PresentAfter(float delay, IReadOnlyList<GameEvent> events, Action apply)
        {
            yield return new WaitForSeconds(delay);

            PlayEventsSafely(events);
            _presenting = false;
            ApplySafely(apply);

            // 꺼낸 갱신이 바로 끝나는 것(이동, 턴 종료 등)이면 다음 것도 이어서 꺼낸다. 하나만 꺼내면 나머지가 남은 채 연출이 끝난 것으로 보여,
            // 새로 온 갱신이 먼저 재생되고 남은 것이 나중에 더 오래된 상태로 화면을 덮는다. 다시 타격을 기다리면 그 연출이 끝날 때 이어서 비운다.
            while (!_presenting && _queue.Count > 0)
                _queue.Dequeue()();
        }

        /// <summary>
        /// 연출 중 예외가 나도 상태 반영(apply)과 대기 중인 갱신은 이어지게 한다.
        /// 연출이 예외로 끊기면 화면이 서버와 어긋난 채 멈춰, 이미 쓴 스킬/지난 턴을 다시 요청하게 된다(웹 빌드에서 겪음).
        /// </summary>
        private void PlayEventsSafely(IReadOnlyList<GameEvent> events)
        {
            try
            {
                PlayEvents(events);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>상태 반영이 예외로 끊겨도 대기 중인 갱신은 이어서 처리되게 한다(PlayEventsSafely 와 같은 이유).</summary>
        private static void ApplySafely(Action apply)
        {
            try
            {
                apply();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// 행동의 시작 연출. 타격 시점까지의 시간(초)을 돌려준다(0 이면 기다리지 않고 바로 연출).
        ///   - 기본 공격: 공격자마다 공격 모션과 기본 공격 아이콘. 첫 공격자의 공격 클립 Hit 이벤트 시간(없으면 defaultHitDelay).
        ///     기본 공격 투사체(궁수 화살 등)가 있으면 그 시간에 쏘고, 타격은 날아가는 시간만큼 늦춰 도착할 때 보인다.
        ///   - 스킬: 시전자의 스킬 클립에 Hit 이벤트가 있을 때만 스킬 모션과 시전 아이콘을 먼저 시작하고 그 시간을 기다린다.
        ///     Hit 이벤트가 없는 스킬은 지금처럼 PlayEvents 에서 바로 모션과 이펙트를 함께 재생한다.
        ///     조준하는 투사체(장거리 조준)가 있는 스킬은 모션과 함께 투사체를 먼저 쏘고, 명중까지 걸리는 시간을 타격 시점으로 쓴다.
        ///     연속 베기는 모션과 함께 대상 위들을 거쳐 착지 칸으로 순간이동하는 연출을 시작하고, 착지 시간을 타격 시점으로 쓴다(PlayChainStrikeTravel).
        ///   - 모션을 시작할 때 시전 방향으로 몸을 튼다(평타: 맞는 유닛/장애물 칸, 스킬: 첫 지정 칸). 도는 시간이 짧아 타격 전에 다 돈다.
        /// </summary>
        private float PlayActionStart(IReadOnlyList<GameEvent> events)
        {
            float hitDelay = 0f;
            foreach (GameEvent gameEvent in events)
            {
                int actorId;
                UnitAction action;
                float? hitTime;
                Vector3? facePoint = null;
                switch (gameEvent)
                {
                    case UnitAttackedEvent attacked:
                        actorId = attacked.AttackerId;
                        action = UnitAction.Attack;
                        hitTime = _units.GetHitTime(actorId, action) ?? defaultHitDelay;
                        if (_units.TryGetView(attacked.TargetId, out UnitView target))
                        {
                            facePoint = target.transform.position;
                            hitTime += LaunchBasicAttackProjectile(actorId, target.transform.position, hitTime.Value);
                        }
                        ShowActionIcon(actorId, _characterVisuals?.BasicAttackIcon);
                        break;
                    case ObstacleHitEvent hit:
                        actorId = hit.AttackerId;
                        action = UnitAction.Attack;
                        hitTime = _units.GetHitTime(actorId, action) ?? defaultHitDelay;
                        if (_coordinates != null)
                        {
                            facePoint = _coordinates.ToWorld(hit.Position);
                            hitTime += LaunchBasicAttackProjectile(actorId, facePoint.Value, hitTime.Value);
                        }
                        ShowActionIcon(actorId, _characterVisuals?.BasicAttackIcon);
                        break;
                    case SkillUsedEvent used:
                        actorId = used.CasterId;
                        action = GetSkillAction(used.CasterId, used.SkillId);
                        facePoint = GetSkillFacePoint(used);
                        hitTime = _units.GetHitTime(actorId, action);
                        if (State.Skills.Find(used.SkillId)?.Targeting is ChainStrikeTargeting)
                        {
                            // 연속 베기는 대상 위들을 거쳐 착지할 때까지 상태 반영을 미루고, 대상 위에 나타나는 순간 피해를 띄운다.
                            hitTime = PlayChainStrikeTravel(events, used, action);
                        }
                        else if (_skillEffects.HasAimedProjectile(used.SkillId))
                        {
                            // 조준하는 투사체(장거리 조준)는 모션과 함께 먼저 쏘고, 타격은 명중할 때 보인다.
                            hitTime = _skillEffects.PlayProjectile(used.CasterId, used.SkillId, used.AffectedCells);
                            _launchedProjectiles.Add(used);
                        }
                        if (hitTime == null)
                            continue;
                        _startedSkills.Add(used);
                        ShowActionIcon(actorId, _characterVisuals?.SkillCastIcon);
                        _skillEffects.PlayHandCast(used.CasterId, used.SkillId);
                        break;
                    default:
                        continue;
                }

                if (facePoint.HasValue)
                    _units.FaceTowards(actorId, facePoint.Value);
                _units.PlayAction(actorId, action);
                if (hitDelay <= 0f)
                    hitDelay = Mathf.Max(hitTime.Value, Mathf.Epsilon);
            }

            return hitDelay;
        }

        /// <summary>
        /// 스킬 시전 방향: 첫 지정 칸(대상 유닛, 설치 칸, 돌진 칸, 연속 베기의 첫 대상 등). 자기 칸이면 UnitView 가 돌지 않는다.
        /// 지정 칸이 숨겨진 스킬(상대의 덫/포격)은 null 이라 돌지 않는다(방향으로 위치가 드러나지 않게).
        /// </summary>
        private Vector3? GetSkillFacePoint(SkillUsedEvent used)
        {
            if (_coordinates == null || used.Targets == null || used.Targets.Count == 0)
                return null;

            return _coordinates.ToWorld(used.Targets[0]);
        }

        /// <summary>
        /// 연속 베기(ChainStrikeTargeting) 시작 연출. 시전자가 스킬 클립의 MoveStart 이벤트 시간에 순간이동 노이즈로 사라지고,
        /// 대상마다 그 대상 위로 순간이동해 잠깐 보였다가 다시 사라지고, 착지 칸으로 순간이동해 Land 이벤트 시간에 나타난다
        /// (몸 방향은 그대로, 모션은 계속 재생, 타이밍은 UnitsView 인스펙터의 chainBlink). 대상 위에 보이는 순간 그 대상의 피해 숫자를 띄운다.
        /// 스킬 이펙트 카탈로그에 연속 베기 연출(chainStrikeEffect)이 있으면 몸 연기, 사라짐/나타남 펑, 대상 위 베기를 함께 재생한다.
        /// 착지 시간(초)을 돌려주며 상태 반영(HP, 사망)은 그때 한다. 이벤트가 없으면 0초 출발, 클립 끝 착지.
        /// </summary>
        private float PlayChainStrikeTravel(IReadOnlyList<GameEvent> events, SkillUsedEvent used, UnitAction action)
        {
            float start = _units.GetEventTime(used.CasterId, action, UnitActions.MoveStartEvent) ?? 0f;
            float land = _units.GetEventTime(used.CasterId, action, UnitActions.LandEvent) ?? _units.GetActionLength(used.CasterId, action);
            land = Mathf.Max(land, start + MinChainTravelTime);

            IReadOnlyList<Position> targetCells = ChainStrikeTargeting.GetTargetCells(used.Targets);
            Position landing = used.Targets[used.Targets.Count - 1];
            ChainStrikeEffect strikeEffect = _skillEffects != null ? _skillEffects.PlayChainStrike(used.CasterId, used.SkillId) : null;
            List<float> flashTimes = _units.PlayChainBlinkStrike(used.CasterId, targetCells, landing, start, land, strikeEffect);
            if (flashTimes.Count == 0 || _coordinates == null)
                return land;

            int castIndex = 0;
            while (castIndex < events.Count && events[castIndex] != used)
                castIndex++;

            // 시전자가 직접 준 피해를 맞은 유닛의 자리(뷰는 아직 반영 전이라 원래 칸)로 몇 번째 대상인지 찾는다.
            for (int i = castIndex + 1; i < events.Count && !(events[i] is SkillUsedEvent); i++)
            {
                if (!(events[i] is UnitDamagedEvent damaged) || damaged.SourceId != used.CasterId || damaged.Type != DamageType.Direct)
                    continue;
                if (!_units.TryGetView(damaged.TargetId, out UnitView target))
                    continue;

                for (int k = 0; k < targetCells.Count; k++)
                {
                    Vector3 offset = target.transform.localPosition - _coordinates.ToWorld(targetCells[k]);
                    offset.y = 0f;
                    if (offset.sqrMagnitude > CellMatchDistance * CellMatchDistance)
                        continue;

                    _deferredDamage.Add(damaged);
                    StartCoroutine(PlayDamageAfter(damaged, flashTimes[k]));
                    break;
                }
            }

            return land;
        }

        private IEnumerator PlayDamageAfter(UnitDamagedEvent damaged, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_damageNumbers != null)
                _damageNumbers.Play(damaged);
        }

        /// <summary>
        /// 일어난 일을 연출한다(로컬/온라인 공용).
        ///   - 기본 공격: 맞은 자리에 타격 이펙트(공격 모션과 아이콘은 PlayActionStart 가 먼저, 이것은 타격 시점에 불린다). 스킬: 시전자 위에 스킬 시전 아이콘, 범위 이펙트(일자 베기 등).
        ///     (유닛 뷰 위치를 쓰므로 뷰를 새 상태로 맞추기 전에 호출한다)
        ///   - 스킬로 시전자가 직접 이동했으면(돌진 등) 그 경로에 경로 이펙트.
        ///   - 스킬로 시전자가 유닛을 순간이동시키거나 자리를 바꿨으면(실 관문, 분신 교환) 워프 이펙트, 그 유닛들은 가라앉았다 솟아오른다.
        ///   - 칸을 거치는 이동(일반 이동, 돌진, 밀려남/당겨짐)은 순간이동 대신 거친 칸을 차례로 지나간다(워프/위치 교환은 바로).
        ///   - 장애물 공격: 깔린 장애물 이펙트(실 그물 등)가 출렁인다.
        ///   - 소환: 소환자 → 소환 칸 소환 이펙트(분신: 그림자가 미끄러져 감), 새 소환물 뷰는 바닥에서 솟아오른다. 소환물 사망: 그 자리에서 소멸 이펙트.
        ///   - 상태가 새로 걸리거나 풀림: 그 유닛 자리에서 걸림/풀림 이펙트(봉인 → 마법석 문양/파편). 몸체가 굳고 깨지는 연출은 UnitView 가 상태대로 맞춘다.
        ///   - 호위자가 피해를 대신 받음: 보호 대상 → 호위자로 호위 반응 이펙트.
        ///   - 피해: UnitDamagedEvent 의 실제 HP 피해/보호막 흡수량을 캐릭터 위 숫자로 표시한다(피로도 포함).
        ///   - 덫 발동/해체, 포격 착탄: 그 칸을 잠깐 표시한다(온라인에서 숨겨져 있던 상대 덫/조준 칸이 이때 드러난다).
        /// </summary>
        private void PlayEvents(IEnumerable<GameEvent> events)
        {
            IReadOnlyList<GameEvent> list = events as IReadOnlyList<GameEvent> ?? events.ToList();
            PlayMoves(list);
            for (int i = 0; i < list.Count; i++)
            {
                GameEvent gameEvent = list[i];
                if (gameEvent is SkillUsedEvent cast)
                {
                    PlaySkillPath(list, i, cast);
                    PlaySkillWarps(list, i, cast);
                }

                switch (gameEvent)
                {
                    case UnitAttackedEvent attacked:
                        // 공격 모션과 아이콘은 PlayActionStart 가 타격 시점보다 먼저 시작했다.
                        _attackEffects.PlayOnUnit(GetBasicAttackEffect(attacked.AttackerId), attacked.AttackerId, attacked.TargetId);
                        break;
                    case ObstacleHitEvent hit:
                        _attackEffects.PlayOnCell(GetBasicAttackEffect(hit.AttackerId), hit.AttackerId, hit.Position);
                        break;
                    case ObstacleDamagedEvent obstacleDamaged:
                        _fieldEffects.PlayReaction(obstacleDamaged.Position, CellEffectLayer.Obstacle);
                        if (_board.GetObstacleDamageAnchor(obstacleDamaged.Position) is Vector3 anchor)
                            _damageNumbers.Play(obstacleDamaged, anchor);
                        break;
                    case SkillUsedEvent used:
                        // 스킬 클립에 Hit 이벤트가 있으면 모션, 아이콘, 손 시전 이펙트는 PlayActionStart 가 타격 시점보다 먼저 시작했다.
                        if (!_startedSkills.Remove(used))
                        {
                            if (GetSkillFacePoint(used) is Vector3 facePoint)
                                _units.FaceTowards(used.CasterId, facePoint);
                            _units.PlayAction(used.CasterId, GetSkillAction(used.CasterId, used.SkillId));
                            ShowActionIcon(used.CasterId, _characterVisuals?.SkillCastIcon);
                            _skillEffects.PlayHandCast(used.CasterId, used.SkillId);
                        }

                        _skillEffects.Play(used.CasterId, used.SkillId, used.AffectedCells);
                        _skillEffects.PlayCast(used.CasterId, used.SkillId);
                        _skillEffects.PlayHit(used.CasterId, used.SkillId, used.AffectedCells);
                        Dictionary<Position, Position> pushes = FindPushes(list, i);
                        if (!_launchedProjectiles.Remove(used))
                            _skillEffects.PlayProjectile(used.CasterId, used.SkillId, used.AffectedCells, pushes);
                        _skillEffects.PlayPush(used.CasterId, used.SkillId, used.Targets, pushes);
                        PlaySkillDamageHits(list, i, used);
                        break;
                    case CellEffectTriggeredEvent triggered when triggered.OwnerTeam.HasValue:
                        _board.RevealTrap(triggered.Position, triggered.OwnerTeam.Value);
                        _fieldEffects.PlayTrigger(triggered.Kind, triggered.Position, triggered.OwnerTeam);
                        break;
                    case CellEffectRemovedEvent removed when removed.Reason == CellEffectRemoveReason.Disarmed && removed.OwnerTeam.HasValue:
                        _board.RevealTrap(removed.Position, removed.OwnerTeam.Value);
                        break;
                    case StatusAppliedEvent applied when !applied.Refreshed:
                        _statusEffects.PlayApplied(applied.Status.StatusId, applied.TargetId);
                        break;
                    case StatusRemovedEvent removed when removed.Reason != StatusRemoveReason.Replaced:
                        _statusEffects.PlayRemoved(removed.StatusId, removed.TargetId);
                        break;
                    case UnitDamagedEvent damaged when _deferredDamage.Remove(damaged):
                        // 연속 베기: PlayActionStart 가 대상을 지나는 시점에 이미 띄웠다.
                        break;
                    case UnitDamagedEvent damaged:
                        _damageNumbers.Play(damaged);
                        if (damaged.Type == DamageType.Redirected)
                            PlayGuardReaction(list, i, damaged);
                        break;
                    case UnitSummonedEvent summoned when summoned.Summon.Position.HasValue:
                        _skillEffects.PlaySummon(summoned.OwnerId, summoned.Summon.Position.Value);
                        _units.ExpectSummon(summoned.Summon.Id);
                        break;
                    case UnitDiedEvent died:
                        _skillEffects.PlayVanish(died.UnitId);
                        break;
                    case StrikeLandedEvent landed:
                        _board.RevealStrike(landed.Strike.Cells, landed.Strike.SourceTeam);
                        _skillEffects.PlayStrike(landed.Strike.SourceId, landed.Strike.SkillId, landed.Strike.Cells);
                        break;
                }
            }
        }

        /// <summary>
        /// 공격자 캐릭터에 기본 공격 투사체(궁수 화살 등)가 있으면 releaseTime 초 뒤(활을 놓는 시점)에 target 으로 쏘고 날아가는 시간을 돌려준다.
        /// 타격(타격 이펙트, 피해 숫자)은 그만큼 늦어져 도착할 때 보인다. 투사체가 없으면(소환물 포함) 0.
        /// </summary>
        private float LaunchBasicAttackProjectile(int attackerId, Vector3 target, float releaseTime)
        {
            Unit attacker = State.FindUnit(attackerId);
            if (_characterVisuals == null || attacker == null || attacker.IsSummon)
                return 0f;

            ProjectileEffect projectile = _characterVisuals.Find(attacker.Stats.Base.Id)?.BasicAttackProjectile;
            return _attackEffects.PlayProjectile(projectile, attackerId, target, releaseTime);
        }

        /// <summary>
        /// 공격자의 기본 공격 타격 이펙트: 캐릭터별로 따로 있으면 그것, 없으면 공용.
        /// 소환물(분신 등)은 자기 시각 데이터가 없으므로 소환자 시각 데이터의 소환물 타격 이펙트를 쓴다.
        /// </summary>
        private HitEffect GetBasicAttackEffect(int attackerId)
        {
            if (_characterVisuals == null)
                return null;

            Unit attacker = State.FindUnit(attackerId);
            if (attacker == null)
                return _characterVisuals.BasicAttackEffect;

            if (attacker.IsSummon && attacker.SummonOwner != null)
            {
                HitEffect summonEffect = _characterVisuals.Find(attacker.SummonOwner.Stats.Base.Id)?.SummonBasicAttackEffect;
                if (summonEffect != null)
                    return summonEffect;
            }

            return _characterVisuals.FindBasicAttackEffect(attacker.Stats.Base.Id);
        }

        /// <summary>스킬이 시전자 캐릭터의 몇 번째 칸인지로 몸체 동작을 고른다. 2번 칸이면 Skill2, 그 밖(1번 칸, 추가 스킬, 시전자를 못 찾음)은 Skill1.</summary>
        private UnitAction GetSkillAction(int casterId, string skillId)
        {
            Unit caster = State.FindUnit(casterId);
            string[] slots = caster != null ? State.Characters.Find(caster.Stats.Base.Id)?.SkillSlots : null;
            return slots != null && slots.Length > 1 && slots[1] == skillId ? UnitAction.Skill2 : UnitAction.Skill1;
        }

        /// <summary>
        /// events[castIndex] 의 스킬 사용 뒤(다음 스킬 사용 전까지) 시전자가 일으킨 순간이동마다 워프 이펙트(실 관문 등)를 재생하고,
        /// 이펙트가 있으면 옮겨지는 유닛을 출발 칸으로 가라앉혔다가 도착 칸에서 솟아오르게 한다(없으면 원래대로 바로 옮겨짐).
        /// 위치 교환(분신 교환 등)은 두 유닛의 이동이 한 쌍으로 기록되므로 이펙트는 첫 이동에서 한 번만 재생하고, 두 유닛 모두 가라앉았다 솟아오른다.
        /// </summary>
        private void PlaySkillWarps(IReadOnlyList<GameEvent> events, int castIndex, SkillUsedEvent used)
        {
            WarpEffect swapEffect = null;
            for (int i = castIndex + 1; i < events.Count && !(events[i] is SkillUsedEvent); i++)
            {
                if (!(events[i] is UnitMovedEvent moved) || moved.InitiatorId != used.CasterId)
                    continue;
                if (moved.Kind != MoveKind.Warp && moved.Kind != MoveKind.Swap)
                    continue;

                WarpEffect effect;
                if (moved.Kind == MoveKind.Swap)
                    effect = swapEffect ?? (swapEffect = _skillEffects.PlayWarp(used.CasterId, used.SkillId, moved.From, moved.To));
                else
                    effect = _skillEffects.PlayWarp(used.CasterId, used.SkillId, moved.From, moved.To);

                if (effect != null)
                    _units.PlayPortal(moved.UnitId, moved.From, moved.To, effect.SinkDelay, effect.SinkTime, effect.RiseTime);
            }
        }

        /// <summary>
        /// 카탈로그에 피해 타격 이펙트가 있는 스킬(돌진 등)이면 events[castIndex] 의 스킬 사용 뒤(다음 스킬 사용 전까지) 시전자가 직접 피해를 준 유닛마다
        /// 그 이펙트를 재생한다. 시전자가 돌진했으면 도착한 뒤에 재생한다(맞은 자리는 지금 읽어 둔다).
        /// </summary>
        private void PlaySkillDamageHits(IReadOnlyList<GameEvent> events, int castIndex, SkillUsedEvent used)
        {
            HitEffect effect = _skillEffectCatalog != null ? _skillEffectCatalog.FindDamageHit(used.SkillId) : null;
            if (effect == null)
                return;

            bool dashed = false;
            for (int i = castIndex + 1; i < events.Count && !(events[i] is SkillUsedEvent); i++)
            {
                if (events[i] is UnitMovedEvent moved && moved.UnitId == used.CasterId && moved.Kind == MoveKind.Dash)
                    dashed = true;
            }

            float delay = dashed ? _units.DashDuration : 0f;
            for (int i = castIndex + 1; i < events.Count && !(events[i] is SkillUsedEvent); i++)
            {
                if (events[i] is UnitDamagedEvent damaged && damaged.SourceId == used.CasterId && damaged.Type == DamageType.Direct)
                    _attackEffects.PlayOnUnit(effect, used.CasterId, damaged.TargetId, delay);
            }
        }

        /// <summary>
        /// events[castIndex] 의 스킬 사용 뒤(다음 스킬 사용 전까지) 밀려나거나 당겨진 유닛의 처음 칸 → 마지막 도착 칸.
        /// 이동 이벤트는 칸마다 기록되므로 유닛마다 첫 출발 칸과 마지막 도착 칸을 잇는다.
        /// </summary>
        private static Dictionary<Position, Position> FindPushes(IReadOnlyList<GameEvent> events, int castIndex)
        {
            var starts = new Dictionary<int, Position>();
            var ends = new Dictionary<int, Position>();
            for (int i = castIndex + 1; i < events.Count && !(events[i] is SkillUsedEvent); i++)
            {
                if (events[i] is UnitMovedEvent moved && (moved.Kind == MoveKind.Knockback || moved.Kind == MoveKind.Pull))
                {
                    if (!starts.ContainsKey(moved.UnitId))
                        starts[moved.UnitId] = moved.From;
                    ends[moved.UnitId] = moved.To;
                }
            }

            var pushes = new Dictionary<Position, Position>();
            foreach (KeyValuePair<int, Position> start in starts)
                pushes[start.Value] = ends[start.Key];
            return pushes;
        }

        /// <summary>
        /// 호위자가 피해를 대신 받았으면(Redirected) 보호 대상 → 호위자로 호위 반응 이펙트를 재생한다.
        /// 보호 대상은 이 뒤에 기록되는 같은 출처의 직접 피해 대상이다(호위 가로채기가 원래 피해 처리 도중에 일어나므로).
        /// 호위자 캐릭터에 막기 반응(Block) 클립이 있으면, 클립의 Hit 시점(가장 세게 밀어내는 순간)이 반응이 닿는 순간과 겹치게 재생한다.
        /// </summary>
        private void PlayGuardReaction(IReadOnlyList<GameEvent> events, int redirectIndex, UnitDamagedEvent redirected)
        {
            for (int i = redirectIndex + 1; i < events.Count; i++)
            {
                if (events[i] is UnitDamagedEvent original && original.Type == DamageType.Direct && original.SourceId == redirected.SourceId)
                {
                    float arrive = _statusEffects.PlayReaction(StatusLibrary.GuardId, original.TargetId, redirected.TargetId);
                    int guardId = redirected.TargetId;
                    if (_units.HasAction(guardId, UnitAction.Block))
                    {
                        float delay = Mathf.Max(0f, arrive - (_units.GetHitTime(guardId, UnitAction.Block) ?? 0f));
                        StartCoroutine(PlayActionAfter(guardId, UnitAction.Block, delay));
                    }
                    return;
                }
            }
        }

        private IEnumerator PlayActionAfter(int unitId, UnitAction action, float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            _units.PlayAction(unitId, action);
        }

        /// <summary>
        /// events[castIndex] 의 스킬 사용 뒤(다음 스킬 사용 전까지) 시전자가 스스로 이동한 경로가 있으면 경로 이펙트를 재생하고,
        /// 돌진이면 유닛을 미끄러지듯 옮기고, 스킬 모션이 끝날 때까지 무기 궤적을 끈다(이동 이벤트는 칸마다 기록되므로 첫 출발 칸 → 마지막 도착 칸).
        /// </summary>
        private void PlaySkillPath(IReadOnlyList<GameEvent> events, int castIndex, SkillUsedEvent used)
        {
            UnitMovedEvent first = null;
            UnitMovedEvent last = null;
            for (int i = castIndex + 1; i < events.Count && !(events[i] is SkillUsedEvent); i++)
            {
                if (events[i] is UnitMovedEvent moved && moved.UnitId == used.CasterId && moved.IsVoluntary)
                {
                    first = first ?? moved;
                    last = moved;
                }
            }

            if (first == null)
                return;

            _skillEffects.PlayPath(used.CasterId, used.SkillId, first.From, last.To);

            // 돌진 스킬은 이동과 모션(휘두르기 포함) 모두 무기 궤적 없이 보인다.
            if (last.Kind == MoveKind.Dash)
                _units.SuppressWeaponTrails(used.CasterId, GetSkillAction(used.CasterId, used.SkillId));
        }

        /// <summary>
        /// 이번에 일어난 이동을 유닛마다 모아, 순간이동 대신 거친 칸을 차례로 지나가게 한다(일반 이동, 돌진, 밀려남/당겨짐).
        /// 워프/위치 교환이 섞인 유닛은 원래 뜻대로 바로 옮긴다(연출 없음). 돌진만으로 이동한 유닛은 돌진 속도로 지나고,
        /// 밀려남/당겨짐이 섞인 유닛은 타격 연출이 닿을 때까지 기다렸다가 감속하며 미끄러진다.
        /// </summary>
        private void PlayMoves(IReadOnlyList<GameEvent> events)
        {
            var paths = new Dictionary<int, (List<Position> Cells, bool Dash, bool Knockback, bool Instant)>();
            foreach (GameEvent gameEvent in events)
            {
                if (!(gameEvent is UnitMovedEvent moved))
                    continue;

                if (!paths.TryGetValue(moved.UnitId, out var path))
                    path = (new List<Position>(), true, false, false);

                bool instant = moved.Kind == MoveKind.Warp || moved.Kind == MoveKind.Swap;
                path.Cells.Add(moved.To);
                bool knockback = moved.Kind == MoveKind.Knockback || moved.Kind == MoveKind.Pull;
                paths[moved.UnitId] = (path.Cells, path.Dash && moved.Kind == MoveKind.Dash, path.Knockback || knockback, path.Instant || instant);
            }

            foreach (KeyValuePair<int, (List<Position> Cells, bool Dash, bool Knockback, bool Instant)> pair in paths)
            {
                if (pair.Value.Instant)
                    continue;

                UnitMoveStyle style = pair.Value.Knockback ? UnitMoveStyle.Knockback : pair.Value.Dash ? UnitMoveStyle.Dash : UnitMoveStyle.Walk;
                _units.PlayMove(pair.Key, pair.Value.Cells, style);
            }
        }

        private void ShowActionIcon(int unitId, Sprite icon)
        {
            if (icon != null)
                _units.ShowActionIcon(State.FindUnit(unitId), icon, actionIconDuration);
        }
    }
}
