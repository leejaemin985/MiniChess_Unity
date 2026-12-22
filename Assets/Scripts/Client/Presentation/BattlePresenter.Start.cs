using System.Collections;
using System.Collections.Generic;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Common;
using MiniChess.Core.Events;
using MiniChess.Core.Skills.Targeting;
using MiniChess.Core.State;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    // 시작 연출(PlayActionStart): 타격 시점을 기다려야 하는 행동은 모션, 아이콘, 먼저 쏘는 투사체를 지금 시작하고 타격 시점(초)을 정한다.
    public partial class BattlePresenter
    {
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
            if (!ActionEvents.IsTrappedMove(playback.Events))
                return 0f;

            PlayMoves(playback);
            playback.MovesStarted = true;
            float arrival = 0f;
            foreach (GameEvent gameEvent in playback.Events)
            {
                if (gameEvent is CellEffectTriggeredEvent triggered && ActionEvents.IsTrapTrigger(triggered))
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
            _audio?.Prepare(false);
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
        ///   - 자리 교정은 가시가 솟아 대상에 닿을 때까지 기다린다. 막힘이나 처치로 이동이 없어도 같다.
        /// </summary>
        private float? StartSkillEarly(Playback playback, SkillUsedEvent used)
        {
            SkillCastGroup cast = playback.Casts[used];
            UnitAction action = GetSkillAction(cast);
            float? hitTime = _units.GetHitTime(used.CasterId, action);
            var targeting = State.Skills.Find(used.SkillId)?.Targeting;
            if (targeting is ChainStrikeTargeting)
            {
                // 연속 베기는 대상 위들을 거쳐 착지할 때까지 상태 반영을 미루고, 대상 위에 나타나는 순간 피해를 띄운다.
                hitTime = PlayChainStrikeTravel(playback, used, action);
            }
            else if (targeting is PushDirectionTargeting &&
                     _skillEffects.PlayPush(used.CasterId, used.SkillId, used.Targets, cast.Pushes, requireImpactTime: true) is PushEffect push)
            {
                hitTime = push.ImpactDelay;
                playback.StartedPushes.Add(cast, push.transform.forward);
                // 충격이 도착한 뒤까지 다음 이동 범위가 착지 표시를 덮지 않게 한다.
                _board.HoldHighlights(hitTime.GetValueOrDefault() + push.TravelTime + 0.30f);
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
            _skillEffects.PlayHandCast(used.CasterId, used.SkillId, action);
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

            foreach (ObstacleDamagedEvent obstacle in playback.Casts[used].DirectObstacleDamages)
            {
                for (int k = 0; k < targetCells.Count; k++)
                {
                    if (targetCells[k] != obstacle.Position)
                        continue;
                    playback.DeferredDamage.Add(obstacle);
                    StartCoroutine(PlayDamageAfter(obstacle, flashTimes[k]));
                    break;
                }
            }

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

        private IEnumerator PlayDamageAfter(GameEvent damaged, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_damageNumbers == null)
                yield break;
            if (damaged is UnitDamagedEvent unit)
                PlayDamageImpact(unit);
            else if (damaged is ObstacleDamagedEvent obstacle)
                PlayObstacleImpact(obstacle);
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
    }
}
