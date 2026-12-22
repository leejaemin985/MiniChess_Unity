using System.Collections;
using System.Collections.Generic;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Effects;
using MiniChess.Core.Events;
using MiniChess.Core.Movement;
using MiniChess.Core.State;
using MiniChess.Core.Statuses.Library;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    // 타격 시점의 연출(PlayEvents): 이벤트마다 이펙트, 피해 숫자, 이동, 워프, 상태, 덫, 호위 반응을 재생한다. 뷰를 새 상태로 맞추기 전에 부른다.
    public partial class BattlePresenter
    {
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
            // 덫에 걸리는 이동은 PlayActionStart 가 이동 연출을 먼저 시작했다(StartTrapMove).
            if (!playback.MovesStarted)
                PlayMoves(playback);
            for (int i = 0; i < playback.Events.Count; i++)
                PlayEvent(playback, i);
        }

        /// <summary>이벤트 목록의 index 번째 이벤트 하나를 연출한다(PlayEvents 설명 참고).</summary>
        private void PlayEvent(Playback playback, int index)
        {
            IReadOnlyList<GameEvent> events = playback.Events;
            switch (events[index])
            {
                case UnitAttackedEvent attacked:
                    // 공격 모션과 아이콘은 PlayActionStart 가 타격 시점보다 먼저 시작했다.
                    _attackEffects.PlayOnUnit(GetBasicAttackEffect(attacked.AttackerId), attacked.AttackerId, attacked.TargetId);
                    break;
                case ObstacleHitEvent hit:
                    _attackEffects.PlayOnCell(GetBasicAttackEffect(hit.AttackerId), hit.AttackerId, hit.Position);
                    break;
                case ObstacleDamagedEvent obstacleDamaged when !playback.DeferredDamage.Contains(obstacleDamaged):
                    PlayObstacleImpact(obstacleDamaged);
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
                    PlayDamageImpact(damaged, playback.GetPushDirection(damaged));
                    if (damaged.Type == DamageType.Redirected)
                        PlayGuardReaction(damaged, ActionEvents.FindGuardedDamage(events, index));
                    break;
                case UnitHealedEvent healed:
                    _damageNumbers.Play(healed);
                    break;
                case UnitSummonedEvent summoned when summoned.Summon.Position.HasValue:
                    _units.ExpectSummon(summoned.Summon.Id, _skillEffects.PlaySummon(summoned.OwnerId, summoned.Summon.Position.Value));
                    break;
                case UnitDiedEvent died:
                    PlayDefeat(died.UnitId);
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

        private void PlayObstacleImpact(ObstacleDamagedEvent damaged)
        {
            _fieldEffects.PlayReaction(damaged.Position, CellEffectLayer.Obstacle);
            if (_board.GetObstacleDamageAnchor(damaged.Position) is Vector3 anchor)
                _damageNumbers.Play(damaged, anchor);
            if (damaged.Type == DamageType.Direct)
                _audio?.Hit(damaged.Type, false);
        }

        private void PlayDefeat(int unitId)
        {
            _skillEffects.PlayVanish(unitId);
            if (!_units.TryGetView(unitId, out UnitView defeated) || defeated.Unit.IsSummon)
                return;

            _audio?.Defeat();
            if (_afterimages == null)
            {
                _afterimages = new GameObject("Defeat Afterimages").transform;
                _afterimages.SetParent(transform, false);
            }
            defeated.LeaveAfterimage(_afterimages);
        }

        // 일반 공격은 타격 시점, 연속 베기는 각 대상을 지나는 시점에 한 번만 호출한다.
        private void PlayDamageImpact(UnitDamagedEvent damaged, Vector3? pushDirection = null)
        {
            if (damaged.AppliedAmount <= 0 && damaged.ShieldAbsorbed <= 0)
                return;

            _damageNumbers.Play(damaged);
            _audio?.Hit(damaged.Type, damaged.AppliedAmount == 0);
            if (damaged.Type == DamageType.Fatigue || damaged.Type == DamageType.DoT ||
                damaged.Type == DamageType.MarkBonus || !_units.TryGetView(damaged.TargetId, out UnitView target))
                return;

            Vector3 direction = pushDirection ?? Vector3.zero;
            if (!pushDirection.HasValue && damaged.Type == DamageType.Direct && damaged.SourceId is int id && _units.TryGetView(id, out UnitView source))
            {
                direction = target.transform.position - source.transform.position;
                direction.y = 0f;
                // 연속 베기처럼 두 유닛이 같은 자리에 있으면 시전자의 진행 방향을 쓴다.
                if (direction.sqrMagnitude < 0.001f)
                    direction = source.Forward;
            }
            target.PlayImpact(direction, damaged.AppliedAmount == 0);
        }

        /// <summary>
        /// 덫 발동: 밟은 유닛이 덫 칸에 닿을 때(이동 연출 중이면 도착까지 기다린다) 발동 이펙트를 재생한다. 발동 이펙트가 없는 덫은 그 칸을 표식으로 잠깐 표시한다.
        /// 덫이 소모되면 깔린 덫 이펙트(설치한 팀에게 보이는 것)는 발동 이펙트가 시작될 때까지 남겨 둔다(밟기 전에 사라지지 않게).
        /// PlayMoves 가 이동 연출을 먼저 시작한 뒤 부른다.
        /// </summary>
        private void PlayTrapTrigger(IReadOnlyList<GameEvent> events, CellEffectTriggeredEvent triggered)
        {
            float delay = _units.GetArrivalDelay(triggered.UnitId, triggered.Position) ?? 0f;
            bool consumed = ActionEvents.IsConsumed(events, triggered);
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
            if (!playback.StartedPushes.ContainsKey(cast))
                _skillEffects.PlayPush(used.CasterId, used.SkillId, used.Targets, cast.Pushes);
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
        /// 시전자가 일으킨 순간이동마다 워프 이펙트(실 관문 등)를 재생하고, 이펙트가 있으면 옮겨지는 유닛을 출발 칸으로 가라앉혔다가
        /// 도착 칸에서 솟아오르게 한다(없으면 원래대로 바로 옮겨짐). 걸어서 지나는 워프(실 관문)는 가라앉는 대신 입구로 걸어 들어가 출구에서 걸어 나온다(UnitsView.PlayWarp).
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

                _board.HoldHighlights(_units.PlayWarp(moved.UnitId, moved.From, moved.To, effect));
            }
        }

        /// <summary>
        /// 호위자가 피해를 대신 받았으면(Redirected) 보호 대상(원래 피해 original 의 대상, ActionEvents.FindGuardedDamage) → 호위자로 호위 반응 이펙트를 재생한다.
        /// 호위자 캐릭터에 막기 반응(Block) 클립이 있으면, 클립의 Hit 시점(가장 세게 밀어내는 순간)이 반응이 닿는 순간과 겹치게 재생한다.
        /// </summary>
        private void PlayGuardReaction(UnitDamagedEvent redirected, UnitDamagedEvent original)
        {
            if (original == null)
                return;

            float arrive = _statusEffects.PlayReaction(StatusLibrary.GuardId, original.TargetId, redirected.TargetId);
            int guardId = redirected.TargetId;
            if (_units.HasAction(guardId, UnitAction.Block))
            {
                float delay = Mathf.Max(0f, arrive - (_units.GetHitTime(guardId, UnitAction.Block) ?? 0f));
                StartCoroutine(PlayActionAfter(guardId, UnitAction.Block, delay));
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
        /// 이번에 일어난 이동을 유닛마다 모아(MovePath), 순간이동 대신 거친 칸을 차례로 지나가게 한다(일반 이동, 돌진, 밀려남/당겨짐).
        /// 워프/위치 교환이 섞인 유닛은 원래 뜻대로 바로 옮긴다(연출 없음). 돌진만으로 이동한 유닛은 돌진 속도로 지나고,
        /// 밀려남/당겨짐이 섞인 유닛은 그 스킬 이펙트(충격탄, 자리 교정의 가시)가 닿을 때까지 기다렸다가 감속하며 미끄러진다(GetPushReachTimes).
        /// </summary>
        private void PlayMoves(Playback playback)
        {
            Dictionary<int, float> reachTimes = GetPushReachTimes(playback);
            foreach (MovePath path in MovePath.Collect(playback.Events))
                _units.PlayMove(path.UnitId, path.Cells, path.Style, reachTimes.TryGetValue(path.UnitId, out float reach) ? reach : (float?)null);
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
                bool pushArrived = playback.StartedPushes.ContainsKey(cast);
                foreach (KeyValuePair<int, Position> pushed in cast.PushedUnits)
                {
                    // 가시가 이미 닿았다. null은 기본 밀기 지연을 다시 더하므로 명시적으로 0을 넘긴다.
                    if (pushArrived && pushed.Value == cast.Used.Targets[0])
                        reachTimes[pushed.Key] = 0f;
                    else if (_skillEffects.GetPushReachTime(cast.Used.CasterId, cast.Used.SkillId, pushed.Value, projectileAtHit) is float reach)
                        reachTimes[pushed.Key] = reach;
                }
            }

            return reachTimes;
        }
    }
}
