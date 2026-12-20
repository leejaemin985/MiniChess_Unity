namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 굳어 가는 몸체(UnitBody). 굳기 경계(_FillHeight)를 따라 올라가는 상태 이펙트(StatusBurstEffect 의 riser)가 유닛 아래에서 찾아 높이를 읽는다.
    /// </summary>
    public interface IPetrifyHeight
    {
        /// <summary>굳는 중이면 지금 차오른 경계 높이(월드 y)를 돌려준다. 굳는 중이 아니면 false.</summary>
        bool TryGetPetrifyHeight(out float height);
    }
}
