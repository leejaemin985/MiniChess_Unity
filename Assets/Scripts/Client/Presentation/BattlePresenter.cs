using System;
using System.Collections;
using System.Collections.Generic;
using MiniChess.Client.Board;
using MiniChess.Client.Common;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Core.Events;
using MiniChess.Core.State;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 행동 하나의 결과(코어 이벤트 목록)를 연출하고, 연출이 끝나는 타격 시점에 상태 반영(apply)을 부른다(로컬/온라인 공용).
    /// 이벤트가 어디서 왔는지(로컬 실제 경기, 서버)는 모르고, 상태 반영도 넘겨받은 apply 로만 한다.
    /// 연출 중에 들어온 다음 갱신(온라인 상대 행동 등)은 차례를 기다린다. 연출 중에는 입력을 받지 않는다(IsPresenting).
    /// 연출에 쓰는 경기 상태는 연출을 시작할 때 화면이 보여 주는 상태(Initialize 의 state)다.
    /// 로컬 교대/봇끼리는 이미 반영된 새 상태, 온라인/로컬 숨김 경기는 반영 전 상태라 둘 모두에서 맞는 조회(시전자, 스킬 정의 등)만 한다.
    /// 연출은 두 부분 파일에 있다: 타격 시점 전에 먼저 시작하는 것(모션, 조준형 투사체, 연속 베기, 착탄, 덫 이동)은 BattlePresenter.Start,
    /// 타격 시점에 이벤트마다 하는 것(이펙트, 피해 숫자, 이동, 워프, 상태, 호위 반응)은 BattlePresenter.Events.
    /// </summary>
    public partial class BattlePresenter : MonoBehaviour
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
        private BattleAudio _audio;
        private Transform _afterimages;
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

            /// <summary>시전과 함께 솟기 시작한 가시의 방향. 이동이 없어도 직접 맞은 대상의 반동에 쓴다.</summary>
            public Dictionary<SkillCastGroup, Vector3> StartedPushes { get; } = new Dictionary<SkillCastGroup, Vector3>();

            public Vector3? GetPushDirection(UnitDamagedEvent damage)
            {
                foreach (var push in StartedPushes)
                {
                    // 호위자가 대신 받은 피해나 밀려난 뒤의 덫 피해에는 가시 방향을 적용하지 않는다.
                    foreach (UnitDamagedEvent direct in push.Key.DirectDamages)
                        if (direct == damage)
                            return push.Value;
                }
                return null;
            }

            /// <summary>시작 연출이 대상을 지나는 시점에 따로 띄우기로 한 피해(연속 베기).</summary>
            public HashSet<GameEvent> DeferredDamage { get; } = new HashSet<GameEvent>();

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
            Func<GameState> state)
        {
            _units = units;
            _board = board;
            _fieldEffects = fieldEffects;
            _skillEffects = skillEffects;
            _statusEffects = statusEffects;
            _attackEffects = attackEffects;
            _damageNumbers = damageNumbers;
            _state = state;
        }

        /// <param name="characterVisuals">캐릭터별 기본 공격 이펙트와 행동 아이콘(전투 자원). null 이면 그 연출만 빠진다.</param>
        public void Build(BoardCoordinates coordinates, CharacterVisualCatalog characterVisuals)
        {
            _coordinates = coordinates;
            _characterVisuals = characterVisuals;
            _audio ??= new BattleAudio(gameObject);
        }

        private GameState State => _state?.Invoke();

        /// <summary>진행 중인 연출과 대기 중인 갱신을 버린다(새 경기).</summary>
        public void Clear()
        {
            StopAllCoroutines();
            _audio?.Stop();
            _board?.ResumeHighlights();
            _presenting = false;
            _queue.Clear();
            if (_afterimages != null)
            {
                Destroy(_afterimages.gameObject);
                _afterimages = null;
            }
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
        /// 자리 교정의 가시와 예약 공격의 포탄은 먼저 재생하고 대상에 닿는 시점까지 미룬다.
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
                if (hitDelay > 0f || playback.Casts.Count > 0)
                    _board.HoldHighlights(hitDelay + 0.33f);
                if (playback.Casts.Count > 0)
                    _audio?.Prepare(true);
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
            if (playback.StartedPushes.Count > 0)
            {
                // StonePushEffect.Update와 같은 프레임부터 시간을 재고, 가시가 닿은 프레임에 상태까지 반영한다.
                double start = Time.timeAsDouble;
                while ((float)(Time.timeAsDouble - start) < delay)
                    yield return null;
            }
            else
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

        private void ShowActionIcon(int unitId, Sprite icon)
        {
            if (icon != null)
                _units.ShowActionIcon(State.FindUnit(unitId), icon, actionIconDuration);
        }
    }
}
