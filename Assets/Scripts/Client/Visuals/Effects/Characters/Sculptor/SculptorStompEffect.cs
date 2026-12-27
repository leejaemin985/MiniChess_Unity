using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 자리 교정의 발 구르기 충격파(FX_SculptorStomp). 가시와 함께 꺼내(스킬 클립의 Hit = 발이 땅을 차는 순간),
    /// 구른 발(foot) 아래 바닥(시전자 높이)에 놓고 몸체가 보는 방향으로 돌린다. 파티클은 꺼낼 때 처음부터 재생한다.
    /// 시전자 몸체에 휴머노이드 뼈가 없으면 시전자 칸 중심에 놓는다.
    /// </summary>
    public sealed class SculptorStompEffect : CastEffect
    {
        [Tooltip("땅을 차는 발 뼈.")]
        [SerializeField] private HumanBodyBones foot = HumanBodyBones.RightFoot;

        protected override void OnPlaced(Transform caster)
        {
            if (caster == null)
                return;

            Animator animator = caster.GetComponentInChildren<Animator>();
            Transform body = animator != null ? animator.transform : caster;
            Transform bone = animator != null && animator.isHuman ? animator.GetBoneTransform(foot) : null;
            Vector3 position = bone != null ? bone.position : transform.position;
            position.y = caster.position.y;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, body.eulerAngles.y, 0f));
        }
    }
}
