using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 상태 이펙트를 재생한다. 상태별 이펙트는 StatusEffectCatalog 에서 찾고, 상태를 건 유닛(EffectCaster)의 풀에서 꺼낸다.
    ///   - 걸림/풀림(PlayApplied/PlayRemoved): 걸린 유닛 자리에서 한 번 재생한다(그 유닛의 풀).
    ///   - 반응(PlayReaction): 상태가 걸린 유닛 → 상태를 건 유닛으로 재생한다(호위: 보호 대상 → 호위자).
    /// </summary>
    public class StatusEffectsView : MonoBehaviour
    {
        [Tooltip("유닛 한 명이 상태 이펙트별로 미리 만들어 두는 수. 모자라면 늘어난다.")]
        [SerializeField, Min(1)] private int poolSize = 1;

        private EffectCasterRegistry _casters;
        private UnitsView _units;
        private StatusEffectCatalog _statusEffects;

        public void Initialize(EffectCasterRegistry casters, UnitsView units)
        {
            _casters = casters;
            _units = units;
        }

        /// <param name="statusEffects">상태별 이펙트(전투 자원). null 이면 상태 이펙트를 재생하지 않는다.</param>
        public void Build(StatusEffectCatalog statusEffects)
        {
            _statusEffects = statusEffects;
        }

        /// <summary>상태가 새로 걸린 순간의 이펙트를 걸린 유닛 자리에서 재생한다(봉인 → 굳기 경계를 따라 오르는 연기 링과 돌가루). 이펙트가 없거나 유닛이 보드에 없으면 재생하지 않는다.</summary>
        public void PlayApplied(string statusId, int targetId)
        {
            PlayOnUnit(_statusEffects != null ? _statusEffects.Find(statusId)?.ApplyEffect : null, targetId);
        }

        /// <summary>상태가 풀린 순간의 이펙트를 걸렸던 유닛 자리에서 재생한다(봉인 → 대리석 조각).</summary>
        public void PlayRemoved(string statusId, int targetId)
        {
            PlayOnUnit(_statusEffects != null ? _statusEffects.Find(statusId)?.RemoveEffect : null, targetId);
        }

        private void PlayOnUnit(CastEffect prefab, int targetId)
        {
            if (prefab == null || _casters == null || _units == null)
                return;
            if (!_units.TryGetView(targetId, out UnitView target) || !target.Unit.IsPlaced)
                return;

            // 걸린 유닛을 넘겨 그 몸체를 따르는 연출(굳기 경계를 따라 오르는 연기 링)이 몸체를 찾게 한다.
            _casters.ForUnit(target.Unit).GetPool(prefab, poolSize).Get(target.transform.position).Place(target.transform.position, target.transform);
        }

        /// <summary>
        /// 상태 반응 이펙트를 걸린 유닛 → 건 유닛으로 재생한다. 이펙트가 없거나 두 유닛 중 하나라도 보드에 없으면 재생하지 않는다.
        /// 반응이 건 유닛에 닿기까지 걸리는 시간(초, 호위: 빛이 호위자에게 도착)을 돌려준다. 재생하지 않았거나 바로 닿으면 0.
        /// </summary>
        public float PlayReaction(string statusId, int targetId, int sourceId)
        {
            LineEffect prefab = _statusEffects != null ? _statusEffects.Find(statusId)?.ReactionEffect : null;
            if (prefab == null || _casters == null || _units == null)
                return 0f;
            if (!_units.TryGetView(targetId, out UnitView target) || !_units.TryGetView(sourceId, out UnitView source))
                return 0f;

            LineEffect effect = _casters.ForUnit(source.Unit).GetPool(prefab, poolSize).Get(target.transform.position);
            effect.Place(target.transform.position, source.transform.position);
            effect.SetTargetFacing(source.Forward);
            return effect.ArriveTime;
        }
    }
}
