using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>상태 하나의 전투 연출: 몸체 머티리얼(굳기/깨지기 시간, 애니메이션 멈춤), 걸릴 때/풀릴 때/반응 이펙트.</summary>
    [Serializable]
    public class StatusEffectEntry
    {
        [SerializeField, CoreId(CoreIdKind.Status)] private string statusId;

        [Tooltip("이 상태에 걸린 동안 유닛 몸체 전체에 씌울 머티리얼(예: 봉인 → 마법석). 비우면 몸체를 바꾸지 않는다.")]
        [SerializeField] private Material bodyMaterial;

        [Tooltip("몸체 머티리얼이 아래에서 위로 차올라 굳는 시간(초). 0 이면 바로 바뀐다. 굳기/깨지기 연출을 지원하는 머티리얼(마법석 셰이더)만.")]
        [SerializeField, Min(0f)] private float bodyApplyTime;

        [Tooltip("상태가 풀릴 때 몸체 머티리얼이 금 가며 조각나 사라지는 시간(초). 0 이면 바로 돌아온다.")]
        [SerializeField, Min(0f)] private float bodyRemoveTime;

        [Tooltip("켜면 몸체 머티리얼을 씌운 동안 애니메이션을 그 자세 그대로 멈춘다(예: 봉인 → 굳은 채 서 있음). 굳기가 시작될 때 멈추고 깨지기가 시작될 때 다시 움직인다. 몸체 머티리얼이 있는 상태만.")]
        [SerializeField] private bool freezeAnimation;

        [Tooltip("상태가 새로 걸릴 때 걸린 유닛 자리에서 한 번 재생할 이펙트(예: 봉인 → 굳기 경계를 따라 오르는 연기 링과 돌가루). 비우면 재생하지 않는다.")]
        [SerializeField] private CastEffect applyEffect;

        [Tooltip("상태가 풀릴 때 걸린 유닛 자리에서 한 번 재생할 이펙트(예: 봉인 → 대리석 조각). 비우면 재생하지 않는다.")]
        [SerializeField] private CastEffect removeEffect;

        [Tooltip("상태가 반응할 때 재생할 이펙트(예: 호위 → 보호 대상이 맞을 피해를 호위자가 대신 받음). 상태가 걸린 유닛 → 상태를 건 유닛으로 재생한다. 비우면 재생하지 않는다.")]
        [SerializeField] private LineEffect reactionEffect;

        public string StatusId => statusId;

        /// <summary>몸체 교체 머티리얼. 지정하지 않았으면 null.</summary>
        public Material BodyMaterial => bodyMaterial;

        /// <summary>몸체 머티리얼이 굳어 차오르는 시간(초). 0 이면 바로.</summary>
        public float BodyApplyTime => bodyApplyTime;

        /// <summary>몸체 머티리얼이 깨져 사라지는 시간(초). 0 이면 바로.</summary>
        public float BodyRemoveTime => bodyRemoveTime;

        /// <summary>몸체 머티리얼을 씌운 동안 애니메이션을 멈추는지.</summary>
        public bool FreezeAnimation => freezeAnimation;

        /// <summary>상태가 새로 걸릴 때 이펙트. 지정하지 않았으면 null.</summary>
        public CastEffect ApplyEffect => applyEffect;

        /// <summary>상태가 풀릴 때 이펙트. 지정하지 않았으면 null.</summary>
        public CastEffect RemoveEffect => removeEffect;

        /// <summary>상태 반응 이펙트(걸린 유닛 → 건 유닛). 지정하지 않았으면 null.</summary>
        public LineEffect ReactionEffect => reactionEffect;
    }

    /// <summary>
    /// 코어 상태 Id → 상태의 전투 연출. 연출이 없는 상태는 넣지 않는다. 이름, 색, 아이콘, 설명은 StatusVisual 에 있다.
    /// 전투 공용 자원(BattleCommonAssets)에 들어 있어 경기에 들어갈 때 받는다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Status Effect Catalog", fileName = "StatusEffectCatalog")]
    public class StatusEffectCatalog : ScriptableObject
    {
        [SerializeField] private List<StatusEffectEntry> entries = new List<StatusEffectEntry>();

        /// <summary>상태의 전투 연출. 없으면 null.</summary>
        public StatusEffectEntry Find(string statusId)
        {
            foreach (StatusEffectEntry entry in entries)
            {
                if (entry.StatusId == statusId)
                    return entry;
            }

            return null;
        }
    }
}
