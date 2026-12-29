using System;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 머리카락과 옷자락의 흔들림 뼈(Animator 와 같은 오브젝트). 애니메이션에 없는 뼈 줄기를 몸 움직임에 늦게 따라오게 돌린다.
    ///   - 뼈마다 끝점 하나를 스프링으로 움직이고, 뼈 길이와 최대 각도, 다리·몸통 충돌, 바닥을 지키며 회전만 바꾼다.
    ///   - 늘어짐과 바람은 뼈 길이에 대한 비율이라 몸 크기가 달라도 같은 모양이다. 뼈가 심긴 모양(바인드 포즈)이 쉬는 모양이다.
    ///   - 충돌 반지름은 심긴 자리까지의 거리로 줄여 쓴다(처음부터 몸에 닿아 있는 뿌리 쪽이 밀려나지 않게).
    ///   - 애니메이션이 멈춘 동안(봉인 등, Animator 속도 0)에는 같이 굳고, 화면 밖이면 계산하지 않는다.
    ///   - 한 프레임에 크게 옮겨지면(칸 바로 옮기기) 순간이동으로 보고 모양을 그대로 옮긴다.
    /// 뼈 묶음은 몸체 프리팹 메뉴(CharacterBodyPrefabMenu)가 뼈 이름으로 찾아 넣고, 값은 프리팹에서 조정한다.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Animator))]
    public class SpringBones : MonoBehaviour, IWorldSpacePart
    {
        [Serializable]
        public struct Settings
        {
            [Tooltip("제자리로 돌아오는 빠르기(초당 흔들림 횟수). 크면 뻣뻣하고 작으면 느리게 출렁인다.")]
            [Range(0.5f, 8f)] public float frequency;
            [Tooltip("흔들림이 잦아드는 정도. 1 이면 출렁임 없이 돌아온다.")]
            [Range(0.05f, 1.5f)] public float damping;
            [Tooltip("아래로 늘어지는 정도(뼈 길이 대비).")]
            [Range(0f, 1.5f)] public float droop;
            [Tooltip("가만히 있을 때 바람에 살랑이는 정도(뼈 길이 대비).")]
            [Range(0f, 1f)] public float wind;
            [Tooltip("몸이 이동할 때 바로 따라가는 비율. 0 이면 크게 끌리고 1 이면 이동에는 흔들리지 않는다.")]
            [Range(0f, 1f)] public float moveFollow;
            [Tooltip("뼈 하나가 심긴 방향에서 꺾일 수 있는 최대 각도.")]
            [Range(0f, 90f)] public float maxAngle;
        }

        /// <summary>두 뼈 사이의 캡슐. 반지름은 모델 크기 1 기준.</summary>
        [Serializable]
        public struct Capsule
        {
            public Transform from;
            public Transform to;
            [Min(0f)] public float radius;
        }

        [Serializable]
        public class Group
        {
            public string name;
            public Settings settings;
            [Tooltip("뼈 줄기의 첫 뼈들. 첫 자식을 따라 끝까지 한 줄기로 본다.")]
            public Transform[] roots = Array.Empty<Transform>();
            public Capsule[] colliders = Array.Empty<Capsule>();
        }

        private struct Segment
        {
            public Vector3 From;
            public Vector3 Line;
        }

        private sealed class Joint
        {
            public Transform Bone;
            public Quaternion RestRotation;
            public Vector3 Axis;
            public float Length;
            public float[] Radii;
            public Vector3 Tail;
            public Vector3 Velocity;
            public Quaternion Rotation;
        }

        private const float StepTime = 1f / 60f;
        private const float MaxFrameTime = 0.05f;
        /// <summary>한 프레임에 이만큼(칸) 넘게 옮겨지면 순간이동이다.</summary>
        private const float TeleportDistance = 1f;
        /// <summary>바닥에서 띄우는 높이(모델 크기 1 기준).</summary>
        private const float FloorGap = 0.01f;
        private static readonly Vector3 WindDirection = new Vector3(0.9f, 0.1f, 0.42f);

        [SerializeField] private Group[] groups = Array.Empty<Group>();

        private Animator _animator;
        private Renderer _renderer;
        /// <summary>묶음 → 줄기 → 뼈.</summary>
        private Joint[][][] _chains;
        /// <summary>묶음마다 이번 프레임의 충돌 캡슐 자리(월드). 뼈 자리를 마디마다 다시 읽지 않게 프레임에 한 번 읽는다.</summary>
        private Segment[][] _segments;
        private Vector3 _lastPosition;
        private float _windTime;
        /// <summary>끝점이 지금 뼈 모양과 다를 수 있어 다시 읽어야 하는지(켜진 직후, 멈춤이나 화면 밖에서 돌아왔을 때).</summary>
        private bool _stale = true;

        public Group[] Groups => groups;

        /// <summary>에디터(프리팹 생성 메뉴)에서 뼈 묶음을 넣는다.</summary>
        public void Setup(Group[] springGroups) => groups = springGroups;

        /// <summary>몸체 프리팹이 막 만들어져 아직 바인드 포즈일 때 쉬는 모양을 기억한다.</summary>
        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _renderer = GetComponentInChildren<SkinnedMeshRenderer>();
            _windTime = UnityEngine.Random.value * 100f;
            float scale = Mathf.Max(transform.lossyScale.y, 0.0001f);
            _chains = new Joint[groups.Length][][];
            _segments = new Segment[groups.Length][];
            for (int g = 0; g < groups.Length; g++)
            {
                Group group = groups[g];
                _segments[g] = new Segment[group.colliders.Length];
                ReadSegments(g);
                _chains[g] = new Joint[group.roots.Length][];
                for (int c = 0; c < group.roots.Length; c++)
                    _chains[g][c] = BuildChain(group.roots[c], group.colliders, _segments[g], scale);
            }
        }

        private static Joint[] BuildChain(Transform root, Capsule[] colliders, Segment[] segments, float scale)
        {
            int count = 0;
            for (Transform bone = root; bone != null && bone.childCount > 0; bone = bone.GetChild(0))
                count++;

            var chain = new Joint[count];
            Transform current = root;
            for (int i = 0; i < count; i++)
            {
                Transform child = current.GetChild(0);
                var joint = new Joint
                {
                    Bone = current,
                    RestRotation = current.localRotation,
                    Axis = child.localPosition.normalized,
                    Length = child.localPosition.magnitude,
                    Radii = new float[colliders.Length],
                };
                for (int k = 0; k < colliders.Length; k++)
                {
                    float distance = (child.position - ClosestPoint(segments[k], child.position)).magnitude / scale;
                    joint.Radii[k] = Mathf.Min(colliders[k].radius, distance);
                }

                chain[i] = joint;
                current = child;
            }

            return chain;
        }

        private void OnEnable() => _stale = true;

        private void LateUpdate()
        {
            if (_animator.speed == 0f || (_renderer != null && !_renderer.isVisible))
            {
                _stale = true;
                return;
            }

            if (_stale)
                ReadPose();

            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            bool teleported = moved.sqrMagnitude > TeleportDistance * TeleportDistance;
            float time = Mathf.Min(Time.deltaTime, MaxFrameTime);
            int steps = Mathf.CeilToInt(time / StepTime);
            _windTime += time;
            for (int g = 0; g < groups.Length; g++)
            {
                ReadSegments(g);
                MoveTails(_chains[g], teleported ? moved : moved * groups[g].settings.moveFollow);
                for (int c = 0; c < _chains[g].Length; c++)
                {
                    for (int i = 0; i < steps; i++)
                        Simulate(_chains[g][c], groups[g].settings, _segments[g], time / steps, c);
                    if (steps > 0)
                        Apply(_chains[g][c]);
                }
            }
        }

        /// <summary>한 줄기를 뿌리부터 한 걸음 움직인다. 앞 뼈의 끝점이 다음 뼈의 시작점이다.</summary>
        private void Simulate(Joint[] chain, Settings settings, Segment[] segments, float time, int chainIndex)
        {
            if (chain.Length == 0)
                return;

            float omega = settings.frequency * 2f * Mathf.PI;
            float stiffness = omega * omega;
            float decay = Mathf.Exp(-2f * settings.damping * omega * time);
            float scale = transform.lossyScale.y;
            float floor = transform.position.y + FloorGap * scale;
            Vector3 head = chain[0].Bone.position;
            Quaternion parent = chain[0].Bone.parent.rotation;

            for (int i = 0; i < chain.Length; i++)
            {
                Joint joint = chain[i];
                Quaternion rest = parent * joint.RestRotation;
                Vector3 restDirection = rest * joint.Axis;
                float length = joint.Length * scale;

                Vector3 pull = Vector3.down * settings.droop + WindDirection * (settings.wind * Gust(chainIndex, i));
                Vector3 target = head + (restDirection + pull) * length;
                joint.Velocity = (joint.Velocity + (target - joint.Tail) * (stiffness * time)) * decay;
                Vector3 previous = joint.Tail;
                Vector3 tail = Constrain(previous + joint.Velocity * time, head, restDirection, length, settings.maxAngle);
                tail = PushOut(tail, joint, segments, scale);
                tail.y = Mathf.Max(tail.y, floor);
                Vector3 direction = (tail - head).normalized;
                joint.Tail = head + direction * length;
                joint.Velocity = (joint.Tail - previous) / time;
                joint.Rotation = Quaternion.FromToRotation(restDirection, direction) * rest;

                head = joint.Tail;
                parent = joint.Rotation;
            }
        }

        /// <summary>바람 세기(-0.4~1). 줄기와 마디마다 때가 어긋나 물결처럼 지나간다.</summary>
        private float Gust(int chain, int joint)
        {
            float phase = _windTime * 2.6f - joint * 0.9f + chain * 1.3f;
            return 0.3f + 0.45f * Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 1.73f + 0.8f);
        }

        /// <summary>끝점을 뼈 길이에 맞추고, 심긴 방향에서 maxAngle 넘게 꺾이지 않게 한다.</summary>
        private static Vector3 Constrain(Vector3 tail, Vector3 head, Vector3 restDirection, float length, float maxAngle)
        {
            Vector3 direction = Vector3.RotateTowards(restDirection, (tail - head).normalized, maxAngle * Mathf.Deg2Rad, 0f);
            return head + direction * length;
        }

        private static Vector3 PushOut(Vector3 tail, Joint joint, Segment[] segments, float scale)
        {
            for (int k = 0; k < segments.Length; k++)
            {
                Vector3 closest = ClosestPoint(segments[k], tail);
                Vector3 away = tail - closest;
                float radius = joint.Radii[k] * scale;
                if (away.sqrMagnitude < radius * radius && away.sqrMagnitude > 0f)
                    tail = closest + away.normalized * radius;
            }

            return tail;
        }

        private void ReadSegments(int group)
        {
            Capsule[] colliders = groups[group].colliders;
            for (int k = 0; k < colliders.Length; k++)
            {
                Vector3 from = colliders[k].from.position;
                _segments[group][k] = new Segment { From = from, Line = colliders[k].to.position - from };
            }
        }

        private static Vector3 ClosestPoint(Segment segment, Vector3 point)
        {
            float square = segment.Line.sqrMagnitude;
            float t = square > 0f ? Mathf.Clamp01(Vector3.Dot(point - segment.From, segment.Line) / square) : 0f;
            return segment.From + segment.Line * t;
        }

        private static void Apply(Joint[] chain)
        {
            foreach (Joint joint in chain)
                joint.Bone.rotation = joint.Rotation;
        }

        /// <summary>지금 뼈 모양에서 끝점을 다시 읽고 속도를 지운다.</summary>
        private void ReadPose()
        {
            _stale = false;
            _lastPosition = transform.position;
            foreach (Joint[][] group in _chains)
            {
                foreach (Joint[] chain in group)
                {
                    foreach (Joint joint in chain)
                    {
                        joint.Tail = joint.Bone.TransformPoint(joint.Axis * joint.Length);
                        joint.Velocity = Vector3.zero;
                    }
                }
            }
        }

        private static void MoveTails(Joint[][] chains, Vector3 offset)
        {
            foreach (Joint[] chain in chains)
            {
                foreach (Joint joint in chain)
                    joint.Tail += offset;
            }
        }

        void IWorldSpacePart.Shift(Vector3 offset)
        {
            _lastPosition += offset;
            foreach (Joint[][] group in _chains)
                MoveTails(group, offset);
        }

        void IWorldSpacePart.CopyStateFrom(IWorldSpacePart source)
        {
            if (!(source is SpringBones other) || other._chains.Length != _chains.Length)
                return;

            _stale = other._stale;
            _lastPosition = other._lastPosition;
            _windTime = other._windTime;
            for (int g = 0; g < _chains.Length; g++)
            {
                for (int c = 0; c < _chains[g].Length; c++)
                {
                    for (int i = 0; i < _chains[g][c].Length; i++)
                    {
                        Joint mine = _chains[g][c][i];
                        Joint theirs = other._chains[g][c][i];
                        mine.Bone.localRotation = theirs.Bone.localRotation;
                        mine.Tail = theirs.Tail;
                        mine.Velocity = theirs.Velocity;
                    }
                }
            }
        }
    }
}
