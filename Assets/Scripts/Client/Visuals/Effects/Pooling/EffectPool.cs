using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>타입을 모르는 쪽(시전자 소유 객체)이 풀을 정리할 때 쓰는 공통 면.</summary>
    public interface IEffectPool
    {
        /// <summary>꺼내져 쓰이는 중인 수(사라지는 중 포함).</summary>
        int InUseCount { get; }

        /// <summary>모든 인스턴스와 풀 오브젝트를 지운다.</summary>
        void Dispose();
    }

    /// <summary>
    /// 이펙트 프리팹 하나의 풀. 만들 때 prewarm 개를 미리 만들어 container 아래에 꺼 두고, 모자라면 하나씩 늘린다.
    /// 꺼낸 이펙트는 EffectBase.Release 로 돌려준다.
    /// </summary>
    public class EffectPool<T> : IEffectPool where T : EffectBase
    {
        private readonly T _prefab;
        private readonly Transform _container;
        private readonly Action<EffectBase> _orphaned;
        private readonly Stack<T> _idle = new Stack<T>();
        private readonly List<T> _all = new List<T>();

        /// <param name="orphaned">쓰는 중에 꺼진 인스턴스를 받아 두었다가 ReclaimIfOrphaned 를 부를 쪽(EffectPoolSystem). EffectBase.Bind 참고.</param>
        public EffectPool(T prefab, Transform container, int prewarm, Action<EffectBase> orphaned)
        {
            _prefab = prefab;
            _container = container;
            _orphaned = orphaned;

            for (int i = 0; i < prewarm; i++)
                _idle.Push(CreateInstance());
        }

        public int Count => _all.Count;
        public int InUseCount => _all.Count - _idle.Count;

        /// <summary>
        /// 이펙트를 꺼내 position 으로 옮긴 뒤 재생한다. 위치를 먼저 잡아야 켜지는 순간(playOnAwake, prewarm)의 입자가
        /// 풀 위치나 직전에 쓰인 자리에 남지 않는다. 정확한 위치/방향은 이어서 Place 로 정한다.
        /// </summary>
        public T Get(Vector3 position)
        {
            T effect = _idle.Count > 0 ? _idle.Pop() : CreateInstance();
            effect.transform.position = position;
            effect.Spawn();
            return effect;
        }

        public void Dispose()
        {
            _idle.Clear();
            _all.Clear();
            if (_container != null)
                Object.Destroy(_container.gameObject);
        }

        private T CreateInstance()
        {
            T effect = Object.Instantiate(_prefab, _container);
            effect.name = $"{_prefab.name} {_all.Count}";
            effect.gameObject.SetActive(false);
            effect.Bind(Return, _orphaned, Forget);
            _all.Add(effect);
            return effect;
        }

        private void Return(EffectBase effect)
        {
            _idle.Push((T)effect);
        }

        /// <summary>쓰는 중에 지워진 인스턴스(부모와 함께 지워짐 등)를 목록에서 뺀다. 남겨 두면 InUseCount 가 줄지 않아 풀을 정리하지 못한다.</summary>
        private void Forget(EffectBase effect)
        {
            _all.Remove((T)effect);
        }
    }
}
