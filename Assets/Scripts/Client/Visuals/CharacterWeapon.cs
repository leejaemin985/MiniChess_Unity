using System;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>무기를 쥐는 손.</summary>
    public enum WeaponHand
    {
        Right,
        Left,
    }

    /// <summary>
    /// 공용 Animator 컨트롤러(AC_Unit)의 상태. 이름이 상태 이름과 같다.
    /// 무기 프리팹(offHandReleases)에 번호로 저장되고 번호를 상태 해시 표의 순번으로 쓰므로, 새 상태는 맨 끝에 다음 번호로 추가한다.
    /// </summary>
    public enum UnitAnimState
    {
        Idle = 0,
        IdleAlt = 1,
        Attack = 2,
        Skill1 = 3,
        Skill2 = 4,
        Block = 5,
    }

    /// <summary>
    /// 한 동작 안에서 반대손을 무기에서 떼는 구간. 프레임은 그 상태 클립의 30fps 기준(상태에 들어간 순간 = 0).
    ///   from 에서 떼기 시작해 blend 프레임에 걸쳐 다 떼고, to 의 blend 프레임 앞부터 다시 쥐어 to 에 다 쥔다.
    ///   to 가 음수면 동작이 끝날 때까지 뗀 채로 둔다(동작 전체를 떼려면 from 0, to -1).
    /// </summary>
    [Serializable]
    public struct OffHandRelease
    {
        /// <summary>구간 프레임의 기준 프레임레이트.</summary>
        public const float FrameRate = 30f;

        public UnitAnimState state;
        [Tooltip("떼기 시작하는 프레임.")]
        [Min(0)] public int from;
        [Tooltip("다시 다 쥐는 프레임. 음수면 동작 끝까지 뗀다.")]
        public int to;
        [Tooltip("떼고 쥐는 데 걸리는 프레임.")]
        [Min(0)] public int blend;

        /// <summary>frame 에서 반대손 IK 세기(1 = 쥠, 0 = 뗌).</summary>
        public float Evaluate(float frame)
        {
            if (frame < from)
                return 1f;

            float released = blend > 0 ? Mathf.Clamp01((frame - from) / blend) : 1f;
            if (to >= 0)
                released = Mathf.Min(released, blend > 0 ? Mathf.Clamp01((to - frame) / blend) : frame < to ? 1f : 0f);
            return 1f - released;
        }
    }

    /// <summary>
    /// 캐릭터가 손에 쥐는 무기(무기 프리팹 루트에 붙인다). CharacterHandRig 가 hand 쪽 손 소켓에 붙이고, 반대손은 offHandGrip 을 IK 로 잡는다.
    ///   - 루트 = 쥐는 손의 손잡이 지점(스케일 1). 무기마다 다른 크기/각도/위치는 자식 모델 노드에서만 맞춘다(포인트가 모델 스케일을 타지 않게).
    ///   - 손 지점 축(루트, offHandGrip 공통): +X = 손가락 방향(손목 → 손가락 끝), +Y = 손잡이를 따라 엄지 쪽(칼끝 방향), +Z = X × Y.
    ///     오른손/왼손 같은 규칙이라 양손으로 같은 손잡이를 쥐면 두 지점의 회전이 거의 같다.
    ///   - 반대손은 기본으로 내내 쥐고, offHandReleases 에 적은 동작 구간에서만 뗀다(시전하는 손을 뻗을 때 등).
    /// </summary>
    public class CharacterWeapon : MonoBehaviour
    {
        private const float GizmoSize = 0.05f;

        private static readonly int[] StateHashes = Array.ConvertAll(
            (UnitAnimState[])Enum.GetValues(typeof(UnitAnimState)), state => Animator.StringToHash(state.ToString()));

        [Tooltip("무기를 쥐는 손. 소켓은 이 손에 붙고, IK 는 반대손에 건다.")]
        [SerializeField] private WeaponHand hand = WeaponHand.Right;
        [Tooltip("반대손이 잡을 지점(위 축 규칙). 비우면 한손 무기(반대손 IK 없음).")]
        [SerializeField] private Transform offHandGrip;
        [Tooltip("반대손을 떼는 동작 구간. 목록에 없는 동작은 내내 양손으로 쥔다.")]
        [SerializeField] private OffHandRelease[] offHandReleases = Array.Empty<OffHandRelease>();

        public WeaponHand Hand => hand;
        public WeaponHand OffHand => Opposite(hand);
        public Transform OffHandGrip => offHandGrip;

        public static WeaponHand Opposite(WeaponHand side) => side == WeaponHand.Right ? WeaponHand.Left : WeaponHand.Right;

        /// <summary>Animator 상태(stateHash = shortNameHash)의 진행 frame(30fps)에서 반대손 IK 세기(0~1). 그 상태의 떼는 구간 밖이면 1.</summary>
        public float GetOffHandWeight(int stateHash, float frame)
        {
            float weight = 1f;
            foreach (OffHandRelease release in offHandReleases)
            {
                if (stateHash == StateHashes[(int)release.state])
                    weight = Mathf.Min(weight, release.Evaluate(frame));
            }
            return weight;
        }

        private void OnDrawGizmos()
        {
            DrawGrip(transform, 1f);
            if (offHandGrip != null)
                DrawGrip(offHandGrip, 0.7f);
        }

        /// <summary>손 지점 축을 그린다: 빨강 = 손가락, 초록 = 엄지(칼끝) 쪽, 파랑 = Z.</summary>
        private static void DrawGrip(Transform grip, float scale)
        {
            Vector3 p = grip.position;
            float size = GizmoSize * scale;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(p, p + grip.right * size);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(p, p + grip.up * size);
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(p, p + grip.forward * size);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(p, size * 0.25f);
        }
    }
}
