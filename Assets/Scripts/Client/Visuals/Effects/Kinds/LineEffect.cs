using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>두 점을 잇는 이펙트의 기반(일자 베기 등). 한 번 재생되고, 끝나면 스스로 풀로 돌아간다.</summary>
    public abstract class LineEffect : EffectBase
    {
        protected override bool ReleaseWhenFinished => true;

        /// <summary>월드 좌표 from 에서 to 로 재생한다(칸 윗면 높이 기준).</summary>
        public abstract void Place(Vector3 from, Vector3 to);

        /// <summary>Place 부터 끝 점(to)에 닿기까지 걸리는 시간(초). 끝 점 쪽 반응(호위자 막기 모션)을 이 시점에 맞춘다. 바로 닿으면 0.</summary>
        public virtual float ArriveTime => 0f;

        /// <summary>끝 점(to) 쪽 유닛이 바라보는 방향(월드)을 알려 준다(Place 다음에 호출). 그 방향에 맞춰 도는 이펙트(호위 반응)만 쓴다.</summary>
        public virtual void SetTargetFacing(Vector3 forward)
        {
        }
    }
}
