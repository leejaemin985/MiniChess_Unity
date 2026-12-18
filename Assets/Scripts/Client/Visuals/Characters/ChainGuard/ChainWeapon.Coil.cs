using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    // 아래팔에 감은 사슬 고리: 한 번 깔아 두는 장식이라 매 프레임 계산이 없다.
    public partial class ChainWeapon
    {
        /// <summary>
        /// 쥐는 손 쪽 아래팔 뼈 로컬 공간에 나선으로 고리를 깐다. 뼈 아래에 붙여 두므로 매 프레임 계산이 없다.
        /// 손목 뼈의 로컬 위치(뼈 길이)는 자세와 상관없이 같아서 한 번만 계산해도 된다.
        /// </summary>
        private void BuildCoil()
        {
            Animator animator = _animator;
            if (animator == null || !animator.isHuman)
                return;

            bool right = GetComponent<CharacterWeapon>().Hand == WeaponHand.Right;
            Transform bone = animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform wrist = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (bone == null || wrist == null)
                return;

            Vector3 end = bone.InverseTransformPoint(wrist.position);
            float boneLength = end.magnitude;
            if (boneLength < 1e-4f)
                return;

            float scale = bone.lossyScale.x;
            Vector3 axis = end / boneLength;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            float radius = coilRadius / scale;
            float spacing = linkSpacing * (coilLinkScale / linkScale) / scale;

            Vector3 Helix(float t)
            {
                float along = Mathf.Lerp(coilRange.x, coilRange.y, t) * boneLength;
                float angle = t * coilTurns * Mathf.PI * 2f;
                return axis * along + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
            }

            // 나선을 촘촘히 따라가며 고리 간격마다 점을 찍는다.
            const int Samples = 400;
            var points = new List<Vector3> { Helix(0f) };
            Vector3 prev = points[0];
            float walked = 0f;
            for (int s = 1; s <= Samples; s++)
            {
                Vector3 p = Helix(s / (float)Samples);
                walked += Vector3.Distance(prev, p);
                prev = p;
                if (walked >= spacing)
                {
                    points.Add(p);
                    walked = 0f;
                }
            }

            PlaceCoilLinks(points, axis, bone, scale);
        }

        /// <summary>나선 위 점 사이마다 bone 아래에 고리를 둔다(점은 bone 로컬 공간, axis 는 뼈 방향).</summary>
        private void PlaceCoilLinks(List<Vector3> points, Vector3 axis, Transform bone, float scale)
        {
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 mid = (points[i] + points[i + 1]) * 0.5f;
                Vector3 outward = (mid - axis * Vector3.Dot(mid, axis)).normalized;
                // 짝수 고리는 팔에 눕고, 홀수 고리는 90° 세워 맞물린다.
                Quaternion look = Quaternion.LookRotation(points[i + 1] - points[i], outward);
                if ((i & 1) == 1)
                    look *= Quaternion.AngleAxis(90f, Vector3.forward);

                Transform link = CreateLink("CoilLink" + i, bone);
                link.localPosition = mid;
                link.localRotation = look;
                link.localScale = Vector3.one * (coilLinkScale / scale);
                _coilLinks.Add(link);
            }
        }
    }
}
