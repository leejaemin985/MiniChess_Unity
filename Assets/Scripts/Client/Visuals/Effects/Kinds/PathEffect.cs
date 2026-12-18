namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 시전자가 직접 이동한 경로(출발 칸 → 도착 칸)를 따라 재생하는 이펙트의 기반(돌진 경로 등). 카탈로그의 경로 이펙트(pathEffect)가 이 종류다.
    /// 시전자가 경로를 지나는 시간(TravelTime)은 연출 쪽(SkillEffectsView)이 유닛의 돌진 시간(UnitsView.DashDuration)을 Place 전에 넣는다.
    /// </summary>
    public abstract class PathEffect : LineEffect
    {
        /// <summary>시전자가 출발 칸에서 도착 칸까지 가는 시간(초).</summary>
        public float TravelTime { get; set; } = 0.25f;
    }
}
