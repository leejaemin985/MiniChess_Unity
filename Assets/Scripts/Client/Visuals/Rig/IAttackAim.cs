using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 기본 공격의 맞는 자리를 받는 몸체 부품(바늘 비행 등). 공격 모션을 시작할 때 UnitBody.AimAttack 이 몸체 아래에서 찾아 넘긴다.
    /// 맞는 자리에 따라 모양이 바뀌는 연출(대상까지 날아가는 무기)이 쓴다.
    /// </summary>
    public interface IAttackAim
    {
        /// <param name="target">맞는 칸 윗면 중심(월드).</param>
        void AimAt(Vector3 target);
    }
}
