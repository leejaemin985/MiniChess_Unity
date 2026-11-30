using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 팔 두 마디(위팔-아래팔-손) IK: 손 뼈를 target 의 위치·회전에 맞춘다. Humanoid 가 아닌 리깅에도 쓴다.
    ///   - 소품(창 등)만 애니메이션하고, 손이 소품의 손잡이 지점(target)을 따라가게 할 때 쓴다.
    ///   - 매 프레임 기본 자세(restRotations)로 되돌린 뒤 풀어서, 지나온 경로와 상관없이 같은 target 이면 같은 자세가 나온다.
    ///     기본 자세는 처음 돌 때 지금 자세로 잡는다(바꾸려면 컨텍스트 메뉴 Capture Rest Pose).
    ///   - 팔꿈치는 hint 쪽으로 굽힌다. 에디터에서도 돌아서 애니메이션 창 미리보기에서 바로 따라온다.
    /// </summary>
    [ExecuteAlways]
    public class TwoBoneHandIK : MonoBehaviour
    {
        private const float Epsilon = 0.0001f;
        private const float GizmoSize = 0.05f;

        [SerializeField] private Transform upper;
        [SerializeField] private Transform lower;
        [SerializeField] private Transform hand;
        [Tooltip("손 뼈가 놓일 위치·회전.")]
        [SerializeField] private Transform target;
        [Tooltip("팔꿈치가 향할 지점. 비우면 기본 자세에서 굽은 쪽 그대로.")]
        [SerializeField] private Transform hint;
        [SerializeField, Range(0f, 1f)] private float weight = 1f;
        [SerializeField, HideInInspector] private Quaternion[] restRotations;

        /// <summary>에디터(셋업 메뉴/스크립트)에서 뼈와 목표를 연결하고, 지금 자세를 기본 자세로 잡는다.</summary>
        public void Setup(Transform upperBone, Transform lowerBone, Transform handBone, Transform handTarget, Transform elbowHint)
        {
            upper = upperBone;
            lower = lowerBone;
            hand = handBone;
            target = handTarget;
            hint = elbowHint;
            CaptureRestPose();
        }

        [ContextMenu("Capture Rest Pose")]
        public void CaptureRestPose()
        {
            if (upper == null || lower == null || hand == null)
                return;
            restRotations = new[] { upper.localRotation, lower.localRotation, hand.localRotation };
        }

        private void LateUpdate() => Apply();

        /// <summary>기본 자세로 되돌린 뒤 손을 target 에 맞춘다. 매 프레임 LateUpdate 가 부르고, 에디터 미리보기(PropSlamMotion)는 직접 부른다.</summary>
        public void Apply()
        {
            if (upper == null || lower == null || hand == null || target == null)
                return;
            if (restRotations == null || restRotations.Length != 3)
                CaptureRestPose();

            upper.localRotation = restRotations[0];
            lower.localRotation = restRotations[1];
            hand.localRotation = restRotations[2];
            if (weight <= 0f)
                return;

            Solve(Vector3.Lerp(hand.position, target.position, weight));
            hand.rotation = Quaternion.Slerp(hand.rotation, target.rotation, weight);
        }

        /// <summary>위팔·아래팔을 돌려 손을 goal 에 보낸다. 팔꿈치 각도를 먼저 맞추고, 팔을 goal 쪽으로 돌린 뒤, 어깨-goal 축으로 돌려 팔꿈치를 hint 쪽에 둔다.</summary>
        private void Solve(Vector3 goal)
        {
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            Vector3 ab = b - a, cb = c - b;
            float abLength = ab.magnitude, cbLength = cb.magnitude;
            float atLength = Mathf.Clamp((goal - a).magnitude, Mathf.Abs(abLength - cbLength) + Epsilon, abLength + cbLength - Epsilon);

            Vector3 axis = Vector3.Cross(ab, cb);
            if (axis.sqrMagnitude < Epsilon * Epsilon && hint != null)
                axis = Vector3.Cross(ab, hint.position - b);
            if (axis.sqrMagnitude >= Epsilon * Epsilon)
            {
                float oldAngle = TriangleAngle((c - a).magnitude, abLength, cbLength);
                float newAngle = TriangleAngle(atLength, abLength, cbLength);
                lower.rotation = Quaternion.AngleAxis((oldAngle - newAngle) * Mathf.Rad2Deg, axis.normalized) * lower.rotation;
            }

            upper.rotation = Quaternion.FromToRotation(hand.position - a, goal - a) * upper.rotation;

            if (hint == null)
                return;
            Vector3 reach = goal - a;
            Vector3 elbow = Vector3.ProjectOnPlane(lower.position - a, reach);
            Vector3 toHint = Vector3.ProjectOnPlane(hint.position - a, reach);
            if (elbow.sqrMagnitude >= Epsilon * Epsilon && toHint.sqrMagnitude >= Epsilon * Epsilon)
                upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, toHint, reach), reach) * upper.rotation;
        }

        /// <summary>세 변이 side, adjacent1, adjacent2 인 삼각형에서 side 맞은편 각(라디안).</summary>
        private static float TriangleAngle(float side, float adjacent1, float adjacent2)
        {
            float cos = (adjacent1 * adjacent1 + adjacent2 * adjacent2 - side * side) / (2f * adjacent1 * adjacent2);
            return Mathf.Acos(Mathf.Clamp(cos, -1f, 1f));
        }

        private void OnDrawGizmosSelected()
        {
            if (target != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(target.position, GizmoSize);
            }
            if (hint != null && lower != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(hint.position, GizmoSize);
                Gizmos.DrawLine(lower.position, hint.position);
            }
        }
    }
}
