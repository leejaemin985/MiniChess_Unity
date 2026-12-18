using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 월드 좌표로 움직이는 몸체 부품(마법 실 등). 몸체를 순간이동시키거나(관문 통과) 사본을 만들 때 UnitBody 가 몸체 아래에서 찾아 상태를 같이 옮긴다.
    /// 옮기지 않으면 부품이 옛 자리에서 끌려온다.
    /// </summary>
    public interface IWorldSpacePart
    {
        /// <summary>몸체가 offset 만큼 순간이동했다. 월드 좌표 상태를 같이 옮긴다.</summary>
        void Shift(Vector3 offset);

        /// <summary>사본 몸체의 같은 자리 부품(source)의 지금 상태를 가져온다(같은 자리에서 같은 모양으로 이어지게). 종류가 다르면 무시한다.</summary>
        void CopyStateFrom(IWorldSpacePart source);
    }
}
