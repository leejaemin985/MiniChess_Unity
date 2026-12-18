using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 장판 이펙트(칸 효과가 있는 동안 깔림). 칸 하나 크기로 만들고, 칸 윗면 중심에 놓는다.
    /// 파티클만으로 되는 장판(화염지대, 독가스 등)은 이 컴포넌트를 그대로 붙이고, 따로 하는 일이 있을 때만 파생 클래스를 만든다.
    /// </summary>
    public class FieldEffect : EffectBase
    {
        /// <summary>칸 윗면 중심(월드)에 놓는다.</summary>
        public void Place(Vector3 cellTop)
        {
            transform.SetPositionAndRotation(cellTop, Quaternion.identity);
        }

        /// <summary>칸 효과가 맞았을 때의 반응(장애물 피격 등). 기본은 아무것도 안 한다.</summary>
        public virtual void React() { }
    }
}
