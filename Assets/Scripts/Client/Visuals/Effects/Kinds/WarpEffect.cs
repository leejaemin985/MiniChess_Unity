using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 시전자가 유닛 하나를 순간이동시키는 연출의 기반(실 관문 등). 시전자 자리, 출발 칸, 도착 칸에서 한 번 재생되고 끝나면 스스로 풀로 돌아간다.
    /// 옮겨지는 유닛은 SinkDelay 뒤 SinkTime 동안 출발 칸으로 가라앉고, RiseTime 동안 도착 칸에서 솟아오른다(UnitView.BeginPortal).
    /// 걸어서 지나는 워프(실 관문)는 BeginWalk 를 재정의해 걷는 길을 돌려주고, 유닛은 가라앉는 대신 걸어서 문을 지난다(UnitView.BeginPortalWalk).
    /// </summary>
    public abstract class WarpEffect : EffectBase
    {
        [Tooltip("유닛이 가라앉기 시작하는 시간(초). 관문이 다 열리는 시점과 맞춘다.")]
        [SerializeField, Min(0f)] private float sinkDelay = 0.45f;
        [SerializeField, Min(0.01f)] private float sinkTime = 0.2f;
        [SerializeField, Min(0.01f)] private float riseTime = 0.2f;

        protected override bool ReleaseWhenFinished => true;

        public float SinkDelay => sinkDelay;
        public float SinkTime => sinkTime;
        public float RiseTime => riseTime;

        /// <summary>유닛이 통과한 뒤 문을 걷는 시간. 새 입력은 계속 받는다.</summary>
        public virtual float ClosingTime => 0f;

        /// <summary>칸 한 변 길이(월드). 칸 안에 무언가를 세우는 이펙트가 쓴다. SkillEffectsView 가 Place 전에 넣는다.</summary>
        public float CellSize { get; set; } = 1f;

        /// <param name="caster">시전자 칸 윗면 중심(월드).</param>
        /// <param name="from">옮겨지는 유닛의 출발 칸 윗면 중심(월드).</param>
        /// <param name="to">도착 칸 윗면 중심(월드).</param>
        public abstract void Place(Vector3 caster, Vector3 from, Vector3 to);

        /// <summary>
        /// 유닛이 가라앉았다 솟는 대신 문을 걸어서 지나는 워프면 걷기를 시작하고 걷는 길과 시간을 돌려준다. 아니면 null(기본).
        /// moveSpeed 는 유닛의 일반 이동 속도(m/초)이고, 이펙트는 그것을 기준으로 걷는 속도와 문이 닫히는 시각을 정한다. Place 다음에 부른다.
        /// </summary>
        public virtual PortalWalk? BeginWalk(float moveSpeed) => null;
    }
}
