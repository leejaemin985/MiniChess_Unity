using System.Collections.Generic;
using System.Text.RegularExpressions;
using MiniChess.Client.Visuals;
using UnityEngine;

namespace MiniChess.Client.Editor
{
    /// <summary>
    /// 모델에 심은 흔들림 뼈를 이름으로 찾아 SpringBones 를 붙인다. 뼈 이름은 {묶음}_{줄기}_{번호}(예: Hair_C_1, Cloak_L2_1, 줄기 끝은 _End), 묶음은 Hair 와 Cloak 이다.
    /// 그런 뼈가 없는 모델에는 붙이지 않는다. 이전 프리팹에서 조정한 값은 이어받는다.
    /// </summary>
    internal static class SpringBonesBuilder
    {
        private static readonly SpringBones.Settings HairSettings = new SpringBones.Settings
        {
            frequency = 2.2f, damping = 0.4f, droop = 0.1f, wind = 0.16f, moveFollow = 0.65f, maxAngle = 28f,
        };

        private static readonly SpringBones.Settings CloakSettings = new SpringBones.Settings
        {
            frequency = 1.8f, damping = 0.45f, droop = 0.18f, wind = 0.2f, moveFollow = 0.65f, maxAngle = 24f,
        };

        /// <param name="previous">덮어쓰기 전 몸체 프리팹(없으면 null). 같은 이름의 묶음에서 조정한 값을 가져온다.</param>
        public static void Add(Animator animator, GameObject previous)
        {
            var groups = new List<SpringBones.Group>();
            AddGroup(groups, animator, "Hair", HairSettings, BodyColliders(animator));
            AddGroup(groups, animator, "Cloak", CloakSettings, LegColliders(animator));
            if (groups.Count == 0)
                return;

            SpringBones old = previous != null ? previous.GetComponentInChildren<SpringBones>(true) : null;
            if (old != null)
            {
                foreach (SpringBones.Group group in groups)
                {
                    foreach (SpringBones.Group tuned in old.Groups)
                    {
                        if (tuned.name == group.name)
                            group.settings = tuned.settings;
                    }
                }
            }

            animator.gameObject.AddComponent<SpringBones>().Setup(groups.ToArray());
        }

        private static void AddGroup(List<SpringBones.Group> groups, Animator animator, string name, SpringBones.Settings settings, SpringBones.Capsule[] colliders)
        {
            var roots = new List<Transform>();
            foreach (Transform bone in animator.GetComponentsInChildren<Transform>(true))
            {
                if (Regex.IsMatch(bone.name, $"^{name}_[A-Za-z0-9]+_1$"))
                    roots.Add(bone);
            }

            if (roots.Count > 0)
                groups.Add(new SpringBones.Group { name = name, settings = settings, roots = roots.ToArray(), colliders = colliders });
        }

        private static SpringBones.Capsule[] BodyColliders(Animator animator) => new[]
        {
            Capsule(animator, HumanBodyBones.Hips, HumanBodyBones.Chest, 0.075f),
            Capsule(animator, HumanBodyBones.Chest, HumanBodyBones.Neck, 0.085f),
        };

        private static SpringBones.Capsule[] LegColliders(Animator animator) => new[]
        {
            Capsule(animator, HumanBodyBones.Hips, HumanBodyBones.Chest, 0.1f),
            Capsule(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.075f),
            Capsule(animator, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.06f),
            Capsule(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.075f),
            Capsule(animator, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.06f),
        };

        private static SpringBones.Capsule Capsule(Animator animator, HumanBodyBones from, HumanBodyBones to, float radius) =>
            new SpringBones.Capsule { from = animator.GetBoneTransform(from), to = animator.GetBoneTransform(to), radius = radius };
    }
}
