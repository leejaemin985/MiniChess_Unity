namespace MiniChess.Client.Units
{
    /// <summary>유닛 이동 연출 방식.</summary>
    public enum UnitMoveStyle
    {
        /// <summary>일반 이동: 칸마다 일정한 속도.</summary>
        Walk,

        /// <summary>돌진: 짧게 감속하며 미끄러짐.</summary>
        Dash,

        /// <summary>밀려남/당겨짐: 타격 시점까지 기다렸다가 감속하며 미끄러짐.</summary>
        Knockback,
    }
}
