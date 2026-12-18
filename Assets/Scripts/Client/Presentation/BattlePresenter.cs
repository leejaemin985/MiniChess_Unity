using System;
using System.Collections;
using System.Collections.Generic;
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
        private Func<GameState> _state;
        private BoardCoordinates _coordinates;

        /// <summary>타격 시점을 기다리는 연출. 그동안 도착한 다음 화면 갱신은 _queue 에서 차례를 기다린다.</summary>
        private bool _presenting;
        private readonly Queue<Action> _queue = new Queue<Action>();

        /// <summary>
        /// 행동 하나(이벤트 목록)의 연출 진행. 이벤트를 스킬 사용 단위로 묶어 두고,
        /// 시작 연출(PlayActionStart)이 먼저 처리한 것을 타격 시점 연출(PlayEvents)에 넘긴다. 그 행동의 연출이 끝나면 버려진다.
        /// </summary>
        private sealed class Playback
        {
            public Playback(IReadOnlyList<GameEvent> events)
            {
                Events = events;
                Casts = SkillCastGroup.Split(events);
            }

            public IReadOnlyList<GameEvent> Events { get; }

            /// <summary>스킬 사용마다 그 결과 이벤트 묶음.</summary>
            public Dictionary<SkillUsedEvent, SkillCastGroup> Casts { get; }

            /// <summary>시작 연출이 몸체 동작, 시전 아이콘, 손 시전 이펙트를 먼저 시작한 스킬 사용.</summary>
            public HashSet<SkillUsedEvent> StartedSkills { get; } = new HashSet<SkillUsedEvent>();

            /// <summary>시작 연출이 조준하는 투사체(장거리 조준)를 먼저 쏜 스킬 사용.</summary>
            public HashSet<SkillUsedEvent> LaunchedProjectiles { get; } = new HashSet<SkillUsedEvent>();

            /// <summary>시작 연출이 대상을 지나는 시점에 따로 띄우기로 한 피해(연속 베기).</summary>
            public HashSet<UnitDamagedEvent> DeferredDamage { get; } = new HashSet<UnitDamagedEvent>();

            /// <summary>시작 연출이 착탄 이펙트(떨어지는 포탄)를 먼저 재생하고 조준 칸을 드러낸 예약 공격 착탄.</summary>
            public HashSet<StrikeLandedEvent> LandedStrikes { get; } = new HashSet<StrikeLandedEvent>();

            /// <summary>시작 연출이 이동 연출을 먼저 시작했는지(덫에 걸리는 이동).</summary>
            public bool MovesStarted { get; set; }
        }

        /// <summary>행동 연출(공격 모션 → 타격)을 재생하는 중인지. 그동안 화면은 이전 상태를 보여 주므로 새 입력을 받지 않는다.</summary>
        public bool IsPresenting => _presenting;

        /// <summary>타격 시점을 기다리는 연출을 시작했다(입력 잠금을 화면에 알릴 때 쓴다). 끝은 apply 가 알린다.</summary>
        public event Action PresentingStarted;

        /// <param name="state">연출을 시작할 때 화면이 보여 주는 경기 상태.</param>
        public void Initialize(
            UnitsView units, BoardView board, FieldEffectsView fieldEffects, SkillEffectsView skillEffects,
            StatusEffectsView statusEffects, AttackEffectsView attackEffects, DamageNumbersView damageNumbers,
            CharacterVisualCatalog characterVisuals, Func<GameState> state)
        {
            _units = units;
            _board = board;
            _fieldEffects = fieldEffects;
            _skillEffects = skillEffects;
            _statusEffects = statusEffects;
            _attackEffects = attackEffects;
            _damageNumbers = damageNumbers;
            _characterVisuals = characterVisuals;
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
            if (_damageNumbers != null)
                _damageNumbers.Clear();
            if (_attackEffects != null)
                _attackEffects.CancelPending();
            if (_skillEffects != null)
                _skillEffects.CancelPending();
        }

        /// <summary>
        /// 행동 하나의 결과를 연출하고 화면에 반영한다(apply: 상태 반영). 기본 공격, 또는 클립에 Hit 이벤트가 있는 스킬이면 모션을 먼저 시작하고,
        /// 타격 시점(클립의 Hit 이벤트)까지 나머지 연출(타격/범위 이펙트, 연쇄 반응, 사망)과 상태 반영(HP, 사망)을 미룬다(PlayActionStart).
        /// 예약 공격 착탄도 착탄 이펙트(떨어지는 포탄)를 먼저 재생하고 터지는 시점까지 미룬다.
        /// 이동하다 덫에 걸리면 이동 연출을 먼저 시작하고 덫 칸에 닿을 때까지 미룬다(덫이 닫히는 순간 피해, 상태, 사망이 보인다).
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

            Playback playback = null;
            float hitDelay = 0f;
            try
            {
                playback = new Playback(events);
                hitDelay = PlayActionStart(playback);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            if (hitDelay <= 0f)
            {
                PlayEventsSafely(playback);
                ApplySafely(apply);
                return;
            }

            _presenting = true;
            StartCoroutine(PresentAfter(hitDelay, playback, apply));
            NotifyPresentingStarted();
        }

        /// <summary>
        /// 입력 잠금을 화면(턴 종료 버튼 등)에 알린다. 받는 쪽이 예외를 던져도 연출(코루틴)은 이미 시작해 두었으므로
        /// 타격 시점에 상태가 반영되고 잠금이 풀린다. 시작 전에 알리면 예외로 코루틴이 시작되지 않아 입력이 영영 잠긴다.
        /// </summary>
        private void NotifyPresentingStarted()
        {
            try
            {
                PresentingStarted?.Invoke();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private IEnumerator PresentAfter(float delay, Playback playback, Action apply)
        {
            yield return new WaitForSeconds(delay);

            PlayEventsSafely(playback);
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
        private void PlayEventsSafely(Playback playback)
        {
            try
            {
                PlayEvents(playback);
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
        /// 행동의 시작 연출. 타격 시점까지의 시간(초)을 돌려준다(0 이면 기다리지 않고 바로 연출). 여러 행동이 있으면 첫 행동의 타격 시점.
        ///   - 기본 공격: 공격자마다 공격 모션과 기본 공격 아이콘(StartBasicAttack).
        ///   - 스킬: 먼저 시작해야 하는 스킬만 모션과 시전 아이콘을 먼저 시작한다(StartSkillEarly). 나머지는 PlayEvents 에서 바로 시작한다.
        ///   - 예약 공격 착탄: 조준 칸을 드러내고 착탄 이펙트를 먼저 재생한다. 터지는 시점이 타격 시점(StartStrike).
        ///   - 위 행동 없이 이동하다 덫에 걸림: 이동 연출을 먼저 시작한다. 걸린 유닛이 덫 칸에 닿는 시점이 타격 시점(StartTrapMove).
        /// </summary>
        private float PlayActionStart(Playback playback)
        {
            float hitDelay = 0f;
            foreach (GameEvent gameEvent in playback.Events)
            {
                float? hitTime;
                switch (gameEvent)
                {
                    case UnitAttackedEvent attacked:
                        hitTime = StartBasicAttack(
                            attacked.AttackerId,
                            _units.TryGetView(attacked.TargetId, out UnitView target) ? target.transform.position : (Vector3?)null);
                        break;
                    case ObstacleHitEvent hit:
                        hitTime = StartBasicAttack(hit.AttackerId, _coordinates != null ? _coordinates.ToWorld(hit.Position) : (Vector3?)null);
                        break;
                    case SkillUsedEvent used:
                        hitTime = StartSkillEarly(playback, used);
                        break;
                    case StrikeLandedEvent landed:
                        hitTime = StartStrike(playback, landed);
                        break;
                    default:
                        continue;
                }

                if (hitTime.HasValue && hitDelay <= 0f)
                    hitDelay = Mathf.Max(hitTime.Value, Mathf.Epsilon);
            }

            return hitDelay > 0f ? hitDelay : StartTrapMove(playback);
        }

        /// <summary>
        /// 공격, 스킬, 착탄 없이 이동하다 덫에 걸린 행동(일반 이동)이면 이동 연출을 먼저 시작하고, 걸린 유닛이 덫 칸에 닿기까지의 시간(초)을 돌려준다.
        /// 덫 발동(닫힘)과 그 결과(피해 숫자, 상태, 사망), 상태 반영(HP, 상태 아이콘)은 그때 보인다. 덫에 걸리지 않았거나 다른 행동이 섞였으면 0.
        /// 스킬과 공격으로 밀려나거나 돌진하다 걸린 덫은 그 행동의 타격 시점에 결과가 보이고, 덫이 닫히는 연출만 닿을 때 재생된다(PlayTrapTrigger).
        /// </summary>
        private float StartTrapMove(Playback playback)
        {
            bool trapped = false;
            foreach (GameEvent gameEvent in playback.Events)
            {
                if (gameEvent is UnitAttackedEvent || gameEvent is ObstacleHitEvent || gameEvent is SkillUsedEvent || gameEvent is StrikeLandedEvent)
                    return 0f;
                if (gameEvent is CellEffectTriggeredEvent triggered && triggered.OwnerTeam.HasValue)
                    trapped = true;
            }

            if (!trapped)
                return 0f;

            PlayMoves(playback);
            playback.MovesStarted = true;
            float arrival = 0f;
            foreach (GameEvent gameEvent in playback.Events)
            {
                if (gameEvent is CellEffectTriggeredEvent triggered && triggered.OwnerTeam.HasValue)
                    arrival = Mathf.Max(arrival, _units.GetArrivalDelay(triggered.UnitId, triggered.Position) ?? 0f);
            }

            return arrival;
        }

        /// <summary>
        /// 기본 공격의 시작 연출: 공격 모션과 기본 공격 아이콘, 맞는 자리(target, 유닛/장애물 칸)로 몸 돌리기와 그 자리를 몸체 부품(재봉사 바늘 비행 등)에 넘기기. 타격 시점(초)을 돌려준다
        /// (공격 클립의 Hit 이벤트, 없으면 defaultHitDelay). 기본 공격 투사체(궁수 화살 등)가 있으면 그 시간에 쏘고,
        /// 타격은 날아가는 시간만큼 늦춰 도착할 때 보인다. 도는 시간이 짧아 타격 전에 다 돈다.
        /// </summary>
        private float StartBasicAttack(int attackerId, Vector3? target)
        {
            float hitTime = _units.GetHitTime(attackerId, UnitAction.Attack) ?? defaultHitDelay;
            if (target.HasValue)
                hitTime += LaunchBasicAttackProjectile(attackerId, target.Value, hitTime);
            ShowActionIcon(attackerId, _characterVisuals?.BasicAttackIcon);

            if (target.HasValue)
            {
                _units.FaceTowards(attackerId, target.Value);
                _units.AimAttack(attackerId, target.Value);
            }
            _units.PlayAction(attackerId, UnitAction.Attack);
            return hitTime;
        }

        /// <summary>
        /// 타격 시점을 기다려야 하는 스킬이면 모션과 시전 아이콘을 먼저 시작하고 타격 시점(초)을 돌려준다. 아니면 null(PlayEvents 가 바로 시작).
        ///   - 스킬 클립에 Hit 이벤트가 있으면 그 시간.
        ///   - 조준하는 투사체(장거리 조준)가 있으면 모션과 함께 투사체를 먼저 쏘고, 명중까지 걸리는 시간.
        ///     손을 놓는 순간에 쏘는 투사체(정화, 압축열탄)는 클립의 Hit 시간을 넘겨 그때 발사한다(이펙트가 따로 프레임을 맞추지 않는다).
        ///   - 범위 가운데로 던지는 투사체(독가스 약병)는 Hit 이벤트(손을 놓는 순간)에 던지고, Hit 시간 + 떨어지기까지 걸리는 시간.
        ///   - 연속 베기는 모션과 함께 대상 위들을 거쳐 착지 칸으로 순간이동하는 연출을 시작하고, 착지 시간(PlayChainStrikeTravel).
        /// </summary>
        private float? StartSkillEarly(Playback playback, SkillUsedEvent used)
        {
            UnitAction action = GetSkillAction(playback.Casts[used]);
            float? hitTime = _units.GetHitTime(used.CasterId, action);
            if (State.Skills.Find(used.SkillId)?.Targeting is ChainStrikeTargeting)
            {
                // 연속 베기는 대상 위들을 거쳐 착지할 때까지 상태 반영을 미루고, 대상 위에 나타나는 순간 피해를 띄운다.
                hitTime = PlayChainStrikeTravel(playback, used, action);
            }
            else if (_skillEffects.HasAimedProjectile(used.SkillId))
            {
                // 조준하는 투사체(장거리 조준)는 모션과 함께 먼저 쏘고, 타격은 명중할 때 보인다.
                hitTime = _skillEffects.PlayProjectile(used.CasterId, used.SkillId, used.AffectedCells, casterHitTime: hitTime);
                playback.LaunchedProjectiles.Add(used);
            }
            else if (hitTime.HasValue && _skillEffects.ThrowsToAreaCenter(used.SkillId))
            {
                // 범위 가운데로 던지는 투사체는 손을 놓는 순간 던지고, 타격(장판 등 상태 반영)은 떨어질 때 보인다.
                hitTime += _skillEffects.ThrowToAreaCenter(used.CasterId, used.SkillId, used.AffectedCells, hitTime.Value);
                playback.LaunchedProjectiles.Add(used);
            }

            if (hitTime == null)
                return null;

            playback.StartedSkills.Add(used);
            StartSkillMotion(used, action);
            return hitTime;
        }

        /// <summary>
        /// 예약 공격 착탄의 시작 연출: 조준 칸을 드러내고(온라인에서 숨겨져 있던 상대 조준 칸 포함) 착탄 이펙트를 재생한다.
        /// 이펙트가 터지기까지 걸리는 시간(포탄 낙하)이 있으면 그 시간을 돌려주고, 피해와 사망은 그때 보인다. 바로 터지면 null(PlayEvents 가 바로 이어서).
        /// </summary>
        private float? StartStrike(Playback playback, StrikeLandedEvent landed)
        {
            _board.RevealStrike(landed.Strike.Cells, landed.Strike.SourceTeam);
            float impactDelay = _skillEffects.PlayStrike(landed.Strike.SourceId, landed.Strike.SkillId, landed.Strike.Cells);
            playback.LandedStrikes.Add(landed);
            return impactDelay > 0f ? impactDelay : (float?)null;
        }

        /// <summary>
        /// 스킬 모션 시작: 시전 방향으로 몸 돌리기, 스킬 모션, 시전 아이콘, 손 시전 이펙트, 모션 시작 때 재생하는 시전 이펙트(속박 덫 설치 등).
        /// 시전 방향은 첫 지정 칸(대상 유닛, 설치 칸, 돌진 칸, 연속 베기의 첫 대상 등)이다. 자기 칸이면 UnitView 가 돌지 않는다.
        /// 지정 칸이 숨겨진 스킬(상대의 덫/포격)은 돌지 않는다(방향으로 위치가 드러나지 않게).
        /// </summary>
        private void StartSkillMotion(SkillUsedEvent used, UnitAction action)
        {
            if (_coordinates != null && used.Targets != null && used.Targets.Count > 0)
                _units.FaceTowards(used.CasterId, _coordinates.ToWorld(used.Targets[0]));
            _units.PlayAction(used.CasterId, action);
            ShowActionIcon(used.CasterId, _characterVisuals?.SkillCastIcon);
            _skillEffects.PlayHandCast(used.CasterId, used.SkillId);
            if (_skillEffects.CastsOnMotionStart(used.SkillId))
                _skillEffects.PlayCast(used.CasterId, used.SkillId);
        }

        /// <summary>
        /// 연속 베기(ChainStrikeTargeting) 시작 연출. 시전자가 스킬 클립의 MoveStart 이벤트 시간에 순간이동 노이즈로 사라지고,
        /// 대상마다 그 대상 위로 순간이동해 잠깐 보였다가 다시 사라지고, 착지 칸으로 순간이동해 Land 이벤트 시간에 나타난다
        /// (몸 방향은 그대로, 모션은 계속 재생, 타이밍은 UnitsView 인스펙터의 chainBlink). 대상 위에 보이는 순간 그 대상의 피해 숫자를 띄운다.
        /// 스킬 이펙트 카탈로그에 연속 베기 연출(chainStrikeEffect)이 있으면 몸 연기, 사라짐/나타남 펑, 대상 위 베기를 함께 재생한다.
        /// 착지 시간(초)을 돌려주며 상태 반영(HP, 사망)은 그때 한다. 이벤트가 없으면 0초 출발, 클립 끝 착지.
        /// </summary>
        private float PlayChainStrikeTravel(Playback playback, SkillUsedEvent used, UnitAction action)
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

            // 시전자가 직접 준 피해를 맞은 유닛의 자리(뷰는 아직 반영 전이라 원래 칸)로 몇 번째 대상인지 찾는다.
            foreach (UnitDamagedEvent damaged in playback.Casts[used].DirectDamages)
            {
                if (!_units.TryGetView(damaged.TargetId, out UnitView target))
                    continue;

                for (int k = 0; k < targetCells.Count; k++)
                {
                    Vector3 offset = target.transform.localPosition - _coordinates.ToWorld(targetCells[k]);
                    offset.y = 0f;
                    if (offset.sqrMagnitude > CellMatchDistance * CellMatchDistance)
                        continue;

                    playback.DeferredDamage.Add(damaged);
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
        ///     덫 발동은 밟은 유닛이 그 칸에 닿을 때 발동 이펙트를 재생한다. 발동 이펙트가 있는 덫(곰덫)은 칸 표식 없이 이펙트만 보인다(PlayTrapTrigger).
        ///     포격 착탄은 보통 PlayActionStart 가 착탄 이펙트와 함께 먼저 처리했다(StartStrike).
        /// </summary>
        private void PlayEvents(Playback playback)
        {
            IReadOnlyList<GameEvent> events = playback.Events;
            // 덫에 걸리는 이동은 PlayActionStart 가 이동 연출을 먼저 시작했다(StartTrapMove).
            if (!playback.MovesStarted)
                PlayMoves(playback);
            for (int i = 0; i < events.Count; i++)
            {
                switch (events[i])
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
                        PlaySkill(playback, playback.Casts[used]);
                        break;
                    case CellEffectTriggeredEvent triggered when triggered.OwnerTeam.HasValue:
                        PlayTrapTrigger(events, triggered);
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
                    case UnitDamagedEvent damaged when playback.DeferredDamage.Contains(damaged):
                        // 연속 베기: PlayActionStart 가 대상을 지나는 시점에 이미 띄웠다.
                        break;
                    case UnitDamagedEvent damaged:
                        _damageNumbers.Play(damaged);
                        if (damaged.Type == DamageType.Redirected)
                            PlayGuardReaction(events, i, damaged);
                        break;
                    case UnitSummonedEvent summoned when summoned.Summon.Position.HasValue:
                        _skillEffects.PlaySummon(summoned.OwnerId, summoned.Summon.Position.Value);
                        _units.ExpectSummon(summoned.Summon.Id);
                        break;
                    case UnitDiedEvent died:
                        _skillEffects.PlayVanish(died.UnitId);
                        break;
                    case StrikeLandedEvent landed when playback.LandedStrikes.Contains(landed):
                        // 조준 칸 공개와 착탄 이펙트는 PlayActionStart 가 터지는 시점보다 먼저 시작했다.
                        break;
                    case StrikeLandedEvent landed:
                        _board.RevealStrike(landed.Strike.Cells, landed.Strike.SourceTeam);
                        _skillEffects.PlayStrike(landed.Strike.SourceId, landed.Strike.SkillId, landed.Strike.Cells);
                        break;
                }
            }
        }

        /// <summary>
        /// 덫 발동: 밟은 유닛이 덫 칸에 닿을 때(이동 연출 중이면 도착까지 기다린다) 발동 이펙트를 재생한다. 발동 이펙트가 없는 덫은 그 칸을 표식으로 잠깐 표시한다.
        /// 덫이 소모되면 깔린 덫 이펙트(설치한 팀에게 보이는 것)는 발동 이펙트가 시작될 때까지 남겨 둔다(밟기 전에 사라지지 않게).
        /// PlayMoves 가 이동 연출을 먼저 시작한 뒤 부른다.
        /// </summary>
        private void PlayTrapTrigger(IReadOnlyList<GameEvent> events, CellEffectTriggeredEvent triggered)
        {
            float delay = _units.GetArrivalDelay(triggered.UnitId, triggered.Position) ?? 0f;
            bool consumed = false;
            foreach (GameEvent gameEvent in events)
            {
                if (gameEvent is CellEffectRemovedEvent removed && removed.Reason == CellEffectRemoveReason.Consumed
                    && removed.Position == triggered.Position && removed.Layer == triggered.Layer)
                {
                    consumed = true;
                    break;
                }
            }

            _fieldEffects.PlayTrigger(triggered.Kind, triggered.Position, triggered.Layer, triggered.OwnerTeam, delay, consumed);
            // 발동 이펙트(닫히는 곰덫 등)가 있으면 칸 표식 없이 이펙트만 보인다.
            if (_fieldEffects.HasTriggerVisual(triggered.Kind))
                return;
            if (delay > 0f)
                StartCoroutine(RevealTrapAfter(triggered.Position, triggered.OwnerTeam.Value, delay));
            else
                _board.RevealTrap(triggered.Position, triggered.OwnerTeam.Value);
        }

        private IEnumerator RevealTrapAfter(Position cell, Team ownerTeam, float delay)
        {
            yield return new WaitForSeconds(delay);
            _board.RevealTrap(cell, ownerTeam);
        }

        /// <summary>
        /// 스킬 사용의 타격 시점 연출: 시전자가 이동한 경로, 일으킨 워프, 모션(먼저 시작하지 않았으면), 스킬 이펙트(라인, 시전, 타격, 투사체, 밀기).
        /// 투사체와 밀기 이펙트에는 이 스킬로 밀려난 유닛의 도착 칸을 넘긴다(밀린 자리에 이어 붙이는 연출).
        /// </summary>
        private void PlaySkill(Playback playback, SkillCastGroup cast)
        {
            SkillUsedEvent used = cast.Used;
            PlaySkillPath(cast);
            PlaySkillWarps(cast);

            // 먼저 시작해야 하는 스킬이면 모션, 아이콘, 손 시전 이펙트는 PlayActionStart 가 타격 시점보다 먼저 시작했다.
            if (!playback.StartedSkills.Contains(used))
                StartSkillMotion(used, GetSkillAction(cast));

            _skillEffects.Play(used.CasterId, used.SkillId, used.AffectedCells);
            // 모션 시작 때 재생하는 시전 이펙트는 StartSkillMotion 이 이미 재생했다.
            if (!_skillEffects.CastsOnMotionStart(used.SkillId))
                _skillEffects.PlayCast(used.CasterId, used.SkillId);
            _skillEffects.PlayHit(used.CasterId, used.SkillId, used.AffectedCells);
            if (!playback.LaunchedProjectiles.Contains(used))
            {
                // 클립에 Hit 이벤트가 없어 먼저 던지지 못한 범위 가운데 투척은 지금 던진다(결과는 이미 반영된다).
                if (_skillEffects.ThrowsToAreaCenter(used.SkillId))
                    _skillEffects.ThrowToAreaCenter(used.CasterId, used.SkillId, used.AffectedCells, 0f);
                else
                    _skillEffects.PlayProjectile(used.CasterId, used.SkillId, used.AffectedCells, cast.Pushes);
            }
            _skillEffects.PlayPush(used.CasterId, used.SkillId, used.Targets, cast.Pushes);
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

        /// <summary>
        /// 스킬 사용의 몸체 동작. 시전자의 설치 여부를 바꾼 스킬(박격포 포격으로 설치, 해체)이고 캐릭터가 설치/해체 클립을 끼웠으면 Install/Uninstall.
        /// 그 밖에는 스킬이 시전자 캐릭터의 몇 번째 칸인지로 고른다. 2번 칸이면 Skill2, 그 밖(1번 칸, 추가 스킬, 시전자를 못 찾음)은 Skill1.
        /// </summary>
        private UnitAction GetSkillAction(SkillCastGroup cast)
        {
            SkillUsedEvent used = cast.Used;
            if (cast.CasterInstalled is bool installed)
            {
                UnitAction change = installed ? UnitAction.Install : UnitAction.Uninstall;
                if (_units.HasAction(used.CasterId, change))
                    return change;
            }

            Unit caster = State.FindUnit(used.CasterId);
            string[] slots = caster != null ? State.Characters.Find(caster.Stats.Base.Id)?.SkillSlots : null;
            return slots != null && slots.Length > 1 && slots[1] == used.SkillId ? UnitAction.Skill2 : UnitAction.Skill1;
        }

        /// <summary>
        /// 시전자가 일으킨 순간이동마다 워프 이펙트(실 관문 등)를 재생하고, 이펙트가 있으면 옮겨지는 유닛을 출발 칸으로 가라앉혔다가
        /// 도착 칸에서 솟아오르게 한다(없으면 원래대로 바로 옮겨짐). 실 관문(ThreadPortalEffect)은 가라앉는 대신 입구로 걸어 들어가 출구에서 걸어 나온다.
        /// 위치 교환(분신 교환 등)은 두 유닛의 이동이 한 쌍으로 기록되므로 이펙트는 첫 이동에서 한 번만 재생하고, 두 유닛 모두 가라앉았다 솟아오른다.
        /// </summary>
        private void PlaySkillWarps(SkillCastGroup cast)
        {
            SkillUsedEvent used = cast.Used;
            WarpEffect swapEffect = null;
            foreach (UnitMovedEvent moved in cast.Warps)
            {
                WarpEffect effect;
                if (moved.Kind == MoveKind.Swap)
                    effect = swapEffect ?? (swapEffect = _skillEffects.PlayWarp(used.CasterId, used.SkillId, moved.From, moved.To));
                else
                    effect = _skillEffects.PlayWarp(used.CasterId, used.SkillId, moved.From, moved.To);

                if (effect is ThreadPortalEffect portal)
                    _units.PlayPortalWalk(moved.UnitId, moved.From, moved.To, portal);
                else if (effect != null)
                    _units.PlayPortal(moved.UnitId, moved.From, moved.To, effect.SinkDelay, effect.SinkTime, effect.RiseTime);
            }
        }

        /// <summary>
        /// 호위자가 피해를 대신 받았으면(Redirected) 보호 대상 → 호위자로 호위 반응 이펙트를 재생한다.
        /// 보호 대상은 이 뒤에 기록되는 같은 출처의 직접 피해 대상이다(호위 가로채기가 원래 피해 처리 도중에 일어나므로).
        /// 기본 공격에서도 일어나므로 스킬 사용 묶음이 아니라 목록 끝까지 찾는다.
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
        /// 시전자가 스스로 이동한 경로가 있으면 경로 이펙트를 재생하고, 돌진이면 스킬 모션이 끝날 때까지 무기 궤적을 끈다
        /// (이동 이벤트는 칸마다 기록되므로 첫 출발 칸 → 마지막 도착 칸).
        /// </summary>
        private void PlaySkillPath(SkillCastGroup cast)
        {
            UnitMovedEvent first = cast.FirstCasterMove;
            UnitMovedEvent last = cast.LastCasterMove;
            if (first == null)
                return;

            SkillUsedEvent used = cast.Used;
            _skillEffects.PlayPath(used.CasterId, used.SkillId, first.From, last.To);

            // 돌진 스킬은 이동과 모션(휘두르기 포함) 모두 무기 궤적 없이 보인다.
            if (last.Kind == MoveKind.Dash)
                _units.SuppressWeaponTrails(used.CasterId, GetSkillAction(cast));
        }

        /// <summary>
        /// 이번에 일어난 이동을 유닛마다 모아, 순간이동 대신 거친 칸을 차례로 지나가게 한다(일반 이동, 돌진, 밀려남/당겨짐).
        /// 워프/위치 교환이 섞인 유닛은 원래 뜻대로 바로 옮긴다(연출 없음). 돌진만으로 이동한 유닛은 돌진 속도로 지나고,
        /// 밀려남/당겨짐이 섞인 유닛은 그 스킬 이펙트(충격탄, 자리 교정의 가시)가 닿을 때까지 기다렸다가 감속하며 미끄러진다(GetPushReachTimes).
        /// </summary>
        private void PlayMoves(Playback playback)
        {
            Dictionary<int, float> reachTimes = GetPushReachTimes(playback);
            var paths = new Dictionary<int, (List<Position> Cells, bool Dash, bool Knockback, bool Instant)>();
            foreach (GameEvent gameEvent in playback.Events)
            {
                if (!(gameEvent is UnitMovedEvent moved))
                    continue;

                if (!paths.TryGetValue(moved.UnitId, out var path))
                    path = (new List<Position>(), true, false, false);

                bool instant = moved.Kind == MoveKind.Warp || moved.Kind == MoveKind.Swap;
                path.Cells.Add(moved.To);
                bool knockback = moved.Kind == MoveKind.Knockback;
                paths[moved.UnitId] = (path.Cells, path.Dash && moved.Kind == MoveKind.Dash, path.Knockback || knockback, path.Instant || instant);
            }

            foreach (KeyValuePair<int, (List<Position> Cells, bool Dash, bool Knockback, bool Instant)> pair in paths)
            {
                if (pair.Value.Instant)
                    continue;

                UnitMoveStyle style = pair.Value.Knockback ? UnitMoveStyle.Knockback : pair.Value.Dash ? UnitMoveStyle.Dash : UnitMoveStyle.Walk;
                _units.PlayMove(pair.Key, pair.Value.Cells, style, reachTimes.TryGetValue(pair.Key, out float reach) ? reach : (float?)null);
            }
        }

        /// <summary>
        /// 스킬로 밀려나거나 당겨진 유닛마다, 타격 시점부터 그 스킬 이펙트가 닿기까지의 시간(초). 이펙트로 알 수 없는 유닛은 빠진다(유닛 쪽 기본 지연).
        /// 모션과 함께 먼저 쏜 투사체는 타격 시점에 이미 닿았으므로 투사체로 보지 않는다.
        /// </summary>
        private Dictionary<int, float> GetPushReachTimes(Playback playback)
        {
            var reachTimes = new Dictionary<int, float>();
            if (_skillEffects == null)
                return reachTimes;

            foreach (SkillCastGroup cast in playback.Casts.Values)
            {
                bool projectileAtHit = !playback.LaunchedProjectiles.Contains(cast.Used);
                foreach (KeyValuePair<int, Position> pushed in cast.PushedUnits)
                {
                    if (_skillEffects.GetPushReachTime(cast.Used.CasterId, cast.Used.SkillId, pushed.Value, projectileAtHit) is float reach)
                        reachTimes[pushed.Key] = reach;
                }
            }

            return reachTimes;
        }

        private void ShowActionIcon(int unitId, Sprite icon)
        {
            if (icon != null)
                _units.ShowActionIcon(State.FindUnit(unitId), icon, actionIconDuration);
        }
    }
}
