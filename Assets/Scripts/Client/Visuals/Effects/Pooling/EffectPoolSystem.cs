using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 모든 이펙트 풀 오브젝트의 최상단 부모. 풀은 이펙트(프리팹)별 그룹 아래, 소유자 이름의 오브젝트로 만든다.
    ///   EffectPoolSystem / FX_FireField / FLAME#3 (Player1) / FX_FireField 0, 1, ...
    /// 풀 자체는 이펙트 주체(EffectCaster)가 갖고, 이 클래스는 오브젝트 배치와, 쓰는 중에 부모가 꺼진 이펙트를 풀로 돌려주는 일을 맡는다.
    /// </summary>
    public class EffectPoolSystem : MonoBehaviour
    {
        private readonly Dictionary<string, Transform> _groups = new Dictionary<string, Transform>();

        /// <summary>쓰는 중에 꺼진 이펙트(EffectBase.OnDisable). 꺼지는 도중에는 부모를 바꿀 수 없어 LateUpdate 에서 풀로 돌려준다.</summary>
        private readonly List<EffectBase> _orphans = new List<EffectBase>();

        public static EffectPoolSystem Create(string name = "EffectPoolSystem")
        {
            return new GameObject(name).AddComponent<EffectPoolSystem>();
        }

        public EffectPool<T> CreatePool<T>(T prefab, string ownerName, int prewarm) where T : EffectBase
        {
            var owner = new GameObject(ownerName).transform;
            owner.SetParent(GetGroup(prefab.name), false);
            return new EffectPool<T>(prefab, owner, prewarm, _orphans.Add);
        }

        private void LateUpdate()
        {
            // 돌려주는 중에 다른 이펙트가 꺼져 목록이 늘 수 있어 인덱스로 돈다. 그새 지워졌으면(null) 풀이 이미 잊었다.
            for (int i = 0; i < _orphans.Count; i++)
            {
                if (_orphans[i] != null)
                    _orphans[i].ReclaimIfOrphaned();
            }

            _orphans.Clear();
        }

        private Transform GetGroup(string effectName)
        {
            if (!_groups.TryGetValue(effectName, out Transform group) || group == null)
            {
                group = new GameObject(effectName).transform;
                group.SetParent(transform, false);
                _groups[effectName] = group;
            }

            return group;
        }
    }
}
