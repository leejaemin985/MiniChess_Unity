using System.Collections;
using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 스킬 이펙트를 재생한다. 이펙트는 시전자(EffectCaster)의 풀에서 꺼낸다.
    ///   - 라인(Play): 범위 칸 순서(모양 정의 순)의 첫 칸에서 마지막 칸으로 쓸고 지나가며, 양 끝 칸의 바깥 가장자리까지 늘린다.
    ///   - 시전(PlayCast): 시전자 자리에서 재생한다. 모션 시작 때 재생하는 스킬(CastsOnMotionStart)은 모션을 시작할 때 부른다.
    ///   - 손 시전(PlayHandCast): 스킬 모션 시작 때 시전자 손 소켓에 붙여 재생한다.
    ///   - 타격(PlayHit): 범위 각 칸에서 시전자 → 칸 방향으로 재생한다.
    ///   - 투사체(PlayProjectile): 시전자에서 범위 각 칸으로 날아가 명중한다. 명중까지 걸리는 시간을 돌려준다.
    ///   - 범위 가운데 투척(ThrowToAreaCenter): 손을 놓는 순간(지연 뒤) 시전자에서 범위 칸들의 가운데로 투사체 하나를 던진다. 떨어지기까지 걸리는 시간을 돌려준다.
    ///   - 경로(PlayPath): 시전자가 직접 이동한 경로의 출발 칸에서 도착 칸까지 재생하고, 이동 이펙트는 시전자에게 붙여 따라가게 한다.
    ///   - 착탄(PlayStrike): 범위 중심에 놓고 각 칸 위치를 함께 넘긴다.
    ///   - 워프(PlayWarp): 시전자가 일으킨 순간이동마다 시전자/출발 칸/도착 칸을 넘긴다.
    ///   - 소환/소멸(PlaySummon/PlayVanish): 소환자 캐릭터 데이터(CharacterVisual)의 소환물 이펙트. 소환은 소환자 → 소환 칸, 소멸은 사라진 자리.
    ///   - 밀기(PlayPush): 대상과 방향을 고르는 밀기 스킬에서 대상 칸 → 고른 방향으로, 실제 도착 칸까지 재생한다.
    /// </summary>
    public class SkillEffectsView : MonoBehaviour
    {
        [Tooltip("시전자 한 명이 스킬 이펙트별로 미리 만들어 두는 수. 모자라면 늘어난다.")]
        [SerializeField, Min(1)] private int poolSize = 2;

        private EffectCasterRegistry _casters;
        private SkillEffectCatalog _catalog;
        private UnitsView _units;
        private BoardCoordinates _coordinates;

        public void Initialize(EffectCasterRegistry casters, UnitsView units)
        {
            _casters = casters;
            _units = units;
        }

        /// <param name="catalog">스킬별 이펙트(전투 자원). null 이면 스킬 이펙트를 재생하지 않는다.</param>
        public void Build(BoardCoordinates coordinates, SkillEffectCatalog catalog)
        {
            _coordinates = coordinates;
            _catalog = catalog;
        }

        /// <summary>스킬 사용 연출. 이펙트가 없는 스킬이거나 범위가 한 칸뿐이면 재생하지 않는다.</summary>
        public void Play(int casterId, string skillId, IReadOnlyList<Position> cells)
        {
            LineEffect prefab = _catalog != null ? _catalog.Find(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || cells == null || cells.Count < 2)
                return;

            Vector3 from = _coordinates.ToWorld(cells[0]);
            Vector3 to = _coordinates.ToWorld(cells[cells.Count - 1]);
            Vector3 edge = (to - from).normalized * (_coordinates.CellSize * 0.5f);

            LineEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(from - edge);
            effect.Place(from - edge, to + edge);
        }

        /// <summary>시전 이펙트를 사용 때가 아니라 스킬 모션이 시작될 때 재생하는 스킬인지(속박 덫 설치 등).</summary>
        public bool CastsOnMotionStart(string skillId)
        {
            return _catalog != null && _catalog.CastsOnMotionStart(skillId);
        }

        /// <summary>스킬 사용 때 시전자 자리에서 재생하는 연출(박격포 발사 등). 이펙트가 없거나 시전자가 보드에 없으면 재생하지 않는다.</summary>
        public void PlayCast(int casterId, string skillId)
        {
            CastEffect prefab = _catalog != null ? _catalog.FindCast(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || _units == null)
                return;
            if (!_units.TryGetView(casterId, out UnitView view) || !view.Unit.IsPlaced)
                return;

            Vector3 position = _coordinates.ToWorld(view.Unit.Position.Value);
            CastEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(position);
            effect.Place(position, view.transform);
        }

        /// <summary>
        /// 스킬 모션이 시작될 때 시전자 손 소켓에 붙여 재생하는 연출(정원사 실드의 손 빛 등). 켜는 시점은 이펙트가 모션 시작 기준 프레임으로 정한다.
        /// 양손 이펙트(BothHands)는 반대손에도 하나를 더 붙인다.
        /// 이펙트가 없거나 시전자 몸체에 손 소켓(CharacterHandRig)이 없으면 재생하지 않는다.
        /// </summary>
        public void PlayHandCast(int casterId, string skillId, UnitAction action)
        {
            HandCastEffect prefab = _catalog != null ? _catalog.FindHandCast(skillId) : null;
            if (prefab == null || _casters == null || _units == null)
                return;
            if (!_units.TryGetView(casterId, out UnitView view))
                return;

            CharacterHandRig rig = view.GetComponentInChildren<CharacterHandRig>();
            if (rig == null)
                return;

            EffectPool<HandCastEffect> pool = GetCaster(casterId).GetPool(prefab, poolSize);
            float rate = view.GetActionRate(action);
            AttachHandCast(pool, rig.GetSocket(prefab.Hand), rate);
            if (prefab.BothHands)
                AttachHandCast(pool, rig.GetSocket(CharacterWeapon.Opposite(prefab.Hand)), rate);
        }

        private static void AttachHandCast(EffectPool<HandCastEffect> pool, Transform socket, float rate)
        {
            if (socket != null)
                pool.Get(socket.position).Attach(socket, rate);
        }

        /// <summary>
        /// 스킬 사용 때 범위 각 칸에서 시전자 → 칸 방향으로 재생하는 타격 연출(강타 등).
        /// 이펙트가 없거나 시전자가 보드에 없으면 재생하지 않는다.
        /// </summary>
        public void PlayHit(int casterId, string skillId, IReadOnlyList<Position> cells)
        {
            HitEffect prefab = _catalog != null ? _catalog.FindHit(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || _units == null || cells == null)
                return;
            if (!_units.TryGetView(casterId, out UnitView caster) || !caster.Unit.IsPlaced)
                return;

            EffectPool<HitEffect> pool = GetCaster(casterId).GetPool(prefab, poolSize);
            foreach (Position cell in cells)
            {
                Vector3 hitPoint = _coordinates.ToWorld(cell);
                pool.Get(hitPoint).Place(hitPoint, hitPoint - caster.transform.position);
            }
        }

        /// <summary>
        /// 스킬 사용 때 시전자에서 범위 각 칸으로 날아가는 투사체 연출(장거리 조준 등).
        /// pushedTo 는 범위 칸에 있던 유닛이 이 스킬로 밀려 도착한 칸(밀리지 않았으면 없음)이며, 밀린 자리에 이어 붙이는 연출(충격탄 등)에 넘긴다.
        /// casterHitTime 은 시전자 스킬 클립의 Hit 시간(조준형 투사체를 모션과 함께 꺼낼 때, 손을 놓는 순간에 쏘는 이펙트가 쓴다).
        /// 이펙트가 없거나 시전자가 보드에 없으면 재생하지 않는다.
        /// </summary>
        public float PlayProjectile(int casterId, string skillId, IReadOnlyList<Position> cells,
            IReadOnlyDictionary<Position, Position> pushedTo = null, float? casterHitTime = null)
        {
            ProjectileEffect prefab = _catalog != null ? _catalog.FindProjectile(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || _units == null || cells == null)
                return 0f;
            if (!_units.TryGetView(casterId, out UnitView caster) || !caster.Unit.IsPlaced)
                return 0f;

            Vector3 from = _coordinates.ToWorld(caster.Unit.Position.Value);
            EffectPool<ProjectileEffect> pool = GetCaster(casterId).GetPool(prefab, poolSize);
            float arrival = 0f;
            foreach (Position cell in cells)
            {
                Vector3 to = _coordinates.ToWorld(cell);
                ProjectileEffect effect = pool.Get(from);
                effect.Place(from, to, casterHitTime);
                effect.SetCaster(caster.transform);
                if (pushedTo != null && pushedTo.TryGetValue(cell, out Position destination))
                    effect.SetPushedTo(_coordinates.ToWorld(destination));
                arrival = Mathf.Max(arrival, prefab.GetArrivalTime(from, to, casterHitTime));
            }

            return arrival;
        }

        /// <summary>스킬의 투사체를 범위 가운데로 하나만 던지고 타격 결과를 떨어질 때 보이는지(독가스 약병 등).</summary>
        public bool ThrowsToAreaCenter(string skillId)
        {
            return _catalog != null && _catalog.ThrowsToAreaCenter(skillId);
        }

        /// <summary>
        /// 스킬 투사체 하나를 delay 초 뒤(손을 놓는 순간)에 시전자 자리 → 범위 칸들의 가운데로 던진다.
        /// 던진 뒤 떨어져 타격 결과를 보일 때까지의 시간(초)을 돌려준다. 던질 수 없으면(이펙트/시전자 뷰/범위 없음) 0 을 돌려주고 던지지 않는다.
        /// </summary>
        public float ThrowToAreaCenter(int casterId, string skillId, IReadOnlyList<Position> cells, float delay)
        {
            ProjectileEffect prefab = _catalog != null ? _catalog.FindProjectile(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || _units == null || cells == null || cells.Count == 0)
                return 0f;
            if (!_units.TryGetView(casterId, out UnitView caster) || !caster.Unit.IsPlaced)
                return 0f;

            Vector3 from = _coordinates.ToWorld(caster.Unit.Position.Value);
            Vector3 to = Vector3.zero;
            foreach (Position cell in cells)
                to += _coordinates.ToWorld(cell);
            to /= cells.Count;

            StartCoroutine(ThrowLater(casterId, prefab, from, to, delay));
            return prefab.GetArrivalTime(from, to);
        }

        /// <summary>기다리는 중인 투척을 모두 취소한다(새 경기 등).</summary>
        public void CancelPending()
        {
            StopAllCoroutines();
        }

        private IEnumerator ThrowLater(int casterId, ProjectileEffect prefab, Vector3 from, Vector3 to, float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            if (!_units.TryGetView(casterId, out UnitView caster))
                yield break;

            ProjectileEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(from);
            effect.Place(from, to);
            effect.SetCaster(caster.transform);
        }

        /// <summary>
        /// 스킬의 투사체가 발사 전에 조준하는지(LaunchDelay > 0, 장거리 조준 등). 그런 투사체는 모션과 함께 먼저 쏘고 명중할 때 타격을 보인다.
        /// </summary>
        public bool HasAimedProjectile(string skillId)
        {
            ProjectileEffect prefab = _catalog != null ? _catalog.FindProjectile(skillId) : null;
            return prefab != null && prefab.LaunchDelay > 0f;
        }

        /// <summary>
        /// 스킬로 시전자가 일으킨 순간이동(from 칸 → to 칸) 연출(실 관문 등)을 재생하고 그 이펙트를 돌려준다(옮겨지는 유닛의 가라앉기 시점에 쓴다).
        /// 이펙트가 없거나 시전자 뷰가 없으면 재생하지 않고 null.
        /// </summary>
        public WarpEffect PlayWarp(int casterId, string skillId, Position from, Position to)
        {
            WarpEffect prefab = _catalog != null ? _catalog.FindWarp(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || _units == null)
                return null;
            if (!_units.TryGetView(casterId, out UnitView caster))
                return null;

            WarpEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(caster.transform.position);
            effect.CellSize = _coordinates.CellSize;
            effect.Place(caster.transform.position, _coordinates.ToWorld(from), _coordinates.ToWorld(to));
            return effect;
        }

        /// <summary>
        /// 연속 베기 순간이동 연출을 시전자 자리에서 꺼내 시전자를 따라 몸 연기를 뿜기 시작하고 돌려준다(이후 단계는 UnitsView 가 부른다).
        /// 이펙트가 없거나 시전자 뷰가 없으면 null.
        /// </summary>
        public ChainStrikeEffect PlayChainStrike(int casterId, string skillId)
        {
            ChainStrikeEffect prefab = _catalog != null ? _catalog.FindChainStrike(skillId) : null;
            if (prefab == null || _casters == null || _units == null || !_units.TryGetView(casterId, out UnitView caster))
                return null;

            ChainStrikeEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(caster.transform.position);
            effect.Begin(caster.transform);
            return effect;
        }

        /// <summary>
        /// 소환 연출(분신: 그림자가 소환 칸으로 미끄러져 가 연기로 솟음)을 소환자 → 소환 칸으로 재생한다. 소환물 데이터가 없거나 소환자 뷰가 없으면 재생하지 않는다.
        /// 이펙트가 소환 칸에 닿는 시간(초, LineEffect.ArriveTime)을 알려 주면 돌려준다(소환물 몸체가 그때 솟아오른다). 재생하지 않았거나 모르면 null.
        /// </summary>
        public float? PlaySummon(int ownerId, Position cell)
        {
            LineEffect prefab = _units != null ? _units.FindSummonVisualByOwner(ownerId)?.SummonSpawnEffect : null;
            if (prefab == null || _casters == null || _coordinates == null || !_units.TryGetView(ownerId, out UnitView owner))
                return null;

            LineEffect effect = _casters.ForUnit(owner.Unit).GetPool(prefab, poolSize).Get(owner.transform.position);
            effect.Place(owner.transform.position, _coordinates.ToWorld(cell));
            return effect.ArriveTime > 0f ? effect.ArriveTime : (float?)null;
        }

        /// <summary>소환물이 사라지는(사망) 연출을 그 자리에서 재생한다. 소환물이 아니거나 데이터가 없으면 재생하지 않는다. 뷰를 숨기기 전에 호출한다.</summary>
        public void PlayVanish(int unitId)
        {
            if (_units == null || _casters == null || !_units.TryGetView(unitId, out UnitView view))
                return;

            CastEffect prefab = _units.FindSummonVisual(view.Unit)?.SummonVanishEffect;
            if (prefab != null)
                _casters.ForUnit(view.Unit).GetPool(prefab, 1).Get(view.transform.position).Place(view.transform.position);
        }

        /// <summary>
        /// 대상과 방향을 고르는 밀기 스킬(자리 교정 등) 연출. targets[0] 이 대상 칸, targets[1] 쪽이 미는 방향이다.
        /// pushedTo 는 이 스킬로 밀려난 유닛의 처음 칸 → 도착 칸이며, 이동이 없으면 막히거나 쓰러진 대상의 칸에 가시만 솟는다.
        /// 시전과 함께 시작할 때는 타격 시점을 제공하는 이펙트만 재생한다. 재생하지 않으면 null.
        /// </summary>
        public PushEffect PlayPush(int casterId, string skillId, IReadOnlyList<Position> targets,
            IReadOnlyDictionary<Position, Position> pushedTo, bool requireImpactTime = false)
        {
            PushEffect prefab = _catalog != null ? _catalog.FindPush(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || targets == null || targets.Count < 2)
                return null;
            if (requireImpactTime && prefab.ImpactDelay.GetValueOrDefault() <= 0f)
                return null;

            Position target = targets[0];
            Position landing = pushedTo != null && pushedTo.TryGetValue(target, out Position to) ? to : target;
            int cells = System.Math.Max(System.Math.Abs(landing.X - target.X), System.Math.Abs(landing.Y - target.Y));
            Vector3 from = _coordinates.ToWorld(target);

            PushEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(from);
            if (_units != null)
                effect.CellTime = _units.KnockbackCellDuration;
            effect.CastOrigin = _units != null && _units.TryGetView(casterId, out UnitView source) ? source.transform.position : (Vector3?)null;
            effect.Place(from, _coordinates.ToWorld(targets[1]) - from, _coordinates.ToWorld(landing), cells);
            return effect;
        }

        /// <summary>
        /// 이 스킬로 target 칸의 유닛이 밀려나거나 당겨질 때, 타격 시점부터 스킬 이펙트가 그 유닛에 닿기까지의 시간(초). 유닛은 이때 밀려나기 시작한다.
        ///   - 밀기 이펙트(자리 교정의 가시)가 있으면 그것이 닿는 시간(PushEffect.ImpactDelay).
        ///   - 타격 시점에 쏘는 투사체(충격탄)가 있으면 날아가 닿는 시간. 모션과 함께 먼저 쏜 조준형 투사체는 타격 시점에 이미 닿았으므로 보지 않는다(projectileAtHit = false).
        /// 알 수 없으면 null(유닛 쪽 기본 지연 UnitsView.knockbackDelay).
        /// </summary>
        public float? GetPushReachTime(int casterId, string skillId, Position target, bool projectileAtHit)
        {
            if (_catalog == null)
                return null;

            PushEffect push = _catalog.FindPush(skillId);
            if (push != null)
                return push.ImpactDelay;

            ProjectileEffect projectile = projectileAtHit && !_catalog.ThrowsToAreaCenter(skillId) ? _catalog.FindProjectile(skillId) : null;
            if (projectile == null || _coordinates == null || _units == null)
                return null;
            if (!_units.TryGetView(casterId, out UnitView caster) || !caster.Unit.IsPlaced)
                return null;

            return projectile.GetArrivalTime(_coordinates.ToWorld(caster.Unit.Position.Value), _coordinates.ToWorld(target));
        }

        /// <summary>스킬 사용 직후 시전자가 이동한 경로(from 칸 → to 칸)를 따라 재생하는 연출(돌진 등). 이펙트가 없으면 재생하지 않는다.</summary>
        public void PlayPath(int casterId, string skillId, Position from, Position to)
        {
            if (_catalog == null || _casters == null || _coordinates == null || from.Equals(to))
                return;

            Vector3 start = _coordinates.ToWorld(from);
            Vector3 end = _coordinates.ToWorld(to);
            PathEffect prefab = _catalog.FindPath(skillId);
            if (prefab != null)
            {
                PathEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(start);
                if (_units != null)
                    effect.TravelTime = _units.DashDuration;
                effect.Place(start, end);
            }

            HitEffect travel = _catalog.FindTravel(skillId);
            if (travel != null && _units != null && _units.TryGetView(casterId, out UnitView caster))
                GetCaster(casterId).GetPool(travel, poolSize).Get(caster.transform.position)
                    .Attach(caster.transform, end - start);
        }

        /// <summary>
        /// 예약 공격이 떨어질 때 범위 중심과 각 칸에서 재생하는 연출(박격포 착탄 등). 실제로 터지기까지의 시간(초, 포탄 낙하 등)을 돌려준다.
        /// 이펙트가 없거나 범위가 비면 재생하지 않고 0.
        /// </summary>
        public float PlayStrike(int casterId, string skillId, IReadOnlyList<Position> cells)
        {
            StrikeEffect prefab = _catalog != null ? _catalog.FindStrike(skillId) : null;
            if (prefab == null || _casters == null || _coordinates == null || cells == null || cells.Count == 0)
                return 0f;

            var points = new List<Vector3>(cells.Count);
            Vector3 center = Vector3.zero;
            foreach (Position cell in cells)
            {
                Vector3 point = _coordinates.ToWorld(cell);
                points.Add(point);
                center += point;
            }

            center /= points.Count;
            StrikeEffect effect = GetCaster(casterId).GetPool(prefab, poolSize).Get(center);
            effect.Place(center, points);
            return effect.ImpactDelay;
        }

        /// <summary>시전자의 이펙트 주체. 시전자 뷰가 없으면(사망 뒤 예약 공격 착탄 등) Id 로만 찾는다.</summary>
        private EffectCaster GetCaster(int casterId)
        {
            return _units != null && _units.TryGetView(casterId, out UnitView view)
                ? _casters.ForUnit(view.Unit)
                : _casters.Get(casterId, $"Unit#{casterId}");
        }
    }
}
