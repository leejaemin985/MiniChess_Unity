using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 시전자 자리에서 한 번 재생되는 이펙트(박격포 발사, 소환물 소멸 등). 끝나면 스스로 풀로 돌아간다.
    /// 파티클만으로 되는 것은 이 컴포넌트를 그대로 붙이고, 따로 하는 일이 있을 때만 파생 클래스를 만든다.
    /// </summary>
    public class CastEffect : EffectBase
    {
        protected override bool ReleaseWhenFinished => true;

        /// <param name="position">시전자 칸 윗면 중심(월드).</param>
        /// <param name="caster">시전자 유닛 뷰(상태 이펙트는 상태가 걸린 유닛). 그 몸체(설치물, 굳기 경계 등)를 따르는 연출이 쓴다. 없으면 null.</param>
        public void Place(Vector3 position, Transform caster = null)
        {
            transform.SetPositionAndRotation(position, Quaternion.identity);
            OnPlaced(caster);
        }

        /// <summary>Place 직후 호출된다(Spawn 이후). 시전자 몸체를 따르는 연출을 준비한다.</summary>
        protected virtual void OnPlaced(Transform caster) { }
    }
}
