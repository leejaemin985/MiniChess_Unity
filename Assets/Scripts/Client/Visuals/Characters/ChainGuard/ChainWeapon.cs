using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 손에 쥐고 늘어뜨리는 사슬 무기(사슬방패 등). 같은 오브젝트의 CharacterWeapon 과 함께 무기 프리팹 루트에 붙인다.
    ///   - 늘어진 사슬: dangleStart 에서 점 nodeCount 개를 간단한 물리(Verlet)로 늘어뜨리고, 점 사이마다 고리를 하나씩 놓는다(뼈 없이).
    ///   - 팔에 감긴 사슬: 쥐는 손(CharacterWeapon.Hand) 쪽 아래팔 뼈를 부모 Animator 에서 찾아 나선으로 고리를 붙인다. 뼈를 따라다니고 계산은 없다.
    ///   - 고리는 하나 걸러 90° 돌려 맞물리게 한다. 고리 오브젝트는 실행 중에 만든다(프리팹에 두지 않는다).
    ///   - 채찍: 부모 Animator 가 whipState(기본 공격)를 재생하는 동안 공격 프레임에 맞춰 사슬을 궤적 점(WhipPoint) 쪽으로 끌어당기고, 끝 트레일을 켠다.
    /// 나중에 리깅할 때 늘어진 사슬의 점이 그대로 뼈 자리가 된다.
    /// 부분 파일: 아래팔에 감은 사슬 고리는 ChainWeapon.Coil, 공격 클립의 채찍 궤적(WhipPoint)은 ChainWeapon.Whip.
    /// </summary>
    [RequireComponent(typeof(CharacterWeapon))]
    public sealed partial class ChainWeapon : MonoBehaviour
    {
        /// <summary>한 프레임에 이만큼 넘게 움직이면(순간이동 등) 사슬을 새 자리에 다시 늘어뜨린다.</summary>
        private const float TeleportDistance = 0.5f;

        [Tooltip("사슬이 늘어지기 시작하는 지점. 비우면 무기 루트(손 소켓).")]
        [SerializeField] private Transform dangleStart;
        [SerializeField] private Mesh linkMesh;
        [SerializeField] private Material linkMaterial;
        [Tooltip("고리 크기 배율(고리 메시 기준).")]
        [SerializeField, Min(0.01f)] private float linkScale = 0.3f;
        [Tooltip("점 사이 간격 = 고리 하나가 차지하는 길이(월드 단위).")]
        [SerializeField, Min(0.001f)] private float linkSpacing = 0.036f;
        [SerializeField] private bool castShadows = true;

        [Header("Dangle")]
        [Tooltip("늘어진 사슬의 점 개수(고리 = 점 - 1).")]
        [SerializeField, Min(2)] private int nodeCount = 12;
        [Tooltip("클수록 빨리 아래로 돌아와 무겁게 보인다(출렁임 속도는 그대로 자연스럽다).")]
        [SerializeField] private Vector3 gravity = new Vector3(0f, -25f, 0f);
        [Tooltip("매 프레임 속도를 줄이는 비율. 크면 슬로우 모션처럼 굼떠지니 낮게 둔다.")]
        [SerializeField, Range(0f, 1f)] private float damping = 0.08f;
        [Tooltip("손이 움직인 만큼 사슬 전체를 함께 옮기는 비율. 클수록 이동할 때 덜 휘날리고 아래에서만 출렁인다.")]
        [SerializeField, Range(0f, 1f)] private float follow = 0.6f;
        [SerializeField, Range(1, 20)] private int iterations = 8;

        [Header("Arm Coil")]
        [Tooltip("팔에 감긴 사슬을 넣는다(쥐는 손 쪽 아래팔).")]
        [SerializeField] private bool armCoil = true;
        [Tooltip("아래팔 축을 따라 감는 구간(0 = 팔꿈치, 1 = 손목).")]
        [SerializeField] private Vector2 coilRange = new Vector2(0.35f, 0.95f);
        [SerializeField, Min(0.1f)] private float coilTurns = 3f;
        [Tooltip("팔 축에서 사슬까지 거리(팔 두께 + 고리 두께).")]
        [SerializeField, Min(0.001f)] private float coilRadius = 0.032f;
        [Tooltip("팔에 감긴 고리 크기 배율(늘어진 사슬 linkScale 과 따로 정한다). 고리 간격도 linkSpacing 을 linkScale 대비 이 비율로 맞춰 쓴다.")]
        [SerializeField, Min(0.01f)] private float coilLinkScale = 0.3f;

        [Header("Whip")]
        [Tooltip("이 Animator 상태를 재생하는 동안 사슬을 채찍 모양으로 끌어당긴다(기본 공격 등).")]
        [SerializeField] private string whipState = "Attack";
        [Tooltip("아래 프레임 값들을 잡은 기준 클립의 전체 프레임 수(30fps). 진행도(0~1) × 이 값으로 프레임을 정해, 클립 속도를 바꿔도 같은 자세에 맞는다.")]
        [SerializeField, Min(1f)] private float whipFrames = 45f;
        [Tooltip("공격 프레임(30fps) → 채찍 모양을 섞는 비율(0 = 물리만, 1 = 채찍 모양).")]
        [SerializeField] private AnimationCurve whipWeight = new AnimationCurve(
            new Keyframe(5f, 0f), new Keyframe(8f, 1f), new Keyframe(28f, 1f), new Keyframe(30f, 0f));
        [Tooltip("채찍 궤적 점(WhipPoint)들의 부모(몸체 루트 아래). 점이 둘 이상이면 프레임 순서대로 Lerp 해 그 위치를 향해 뻗는다.")]
        [SerializeField] private Transform whipPath;
        [Tooltip("점이 없을 때: 공격 프레임 → 뻗는 좌우 각도(몸 기준, + = 오른쪽).")]
        [SerializeField] private AnimationCurve whipYaw = new AnimationCurve(new Keyframe(12f, 80f), new Keyframe(19f, -15f), new Keyframe(23f, -45f));
        [Tooltip("점이 없을 때: 공격 프레임 → 뻗는 위아래 각도(+ = 위).")]
        [SerializeField] private AnimationCurve whipPitch = new AnimationCurve(new Keyframe(12f, 12f), new Keyframe(32f, 12f));
        [Tooltip("끝으로 갈수록 이만큼 프레임 늦게 따라온다(끝이 뒤늦게 휘어 튕기는 맛).")]
        [SerializeField, Min(0f)] private float whipTipLag = 3f;
        [Tooltip("매 프레임 채찍 모양 쪽으로 끌어당기는 세기. 낮으면 물리가 더 남는다.")]
        [SerializeField, Range(0f, 1f)] private float whipPull = 0.65f;

        [Header("Tip Trail")]
        [Tooltip("사슬 끝 궤적(WeaponTrail, 수동 모드). 공격 프레임이 trailFrames 안일 때만 켠다.")]
        [SerializeField] private WeaponTrail tipTrail;
        [Tooltip("트레일 날 안쪽 점. 매 프레임 끝에서 trailSpan 번째 점으로 옮긴다.")]
        [SerializeField] private Transform trailBase;
        [Tooltip("트레일 날 끝 점. 매 프레임 사슬 마지막 점으로 옮긴다.")]
        [SerializeField] private Transform trailTip;
        [Tooltip("트레일 폭: 끝에서 몇 칸 안쪽까지 띠를 그릴지(1 칸 = linkSpacing).")]
        [SerializeField, Min(1)] private int trailSpan = 11;
        [Tooltip("트레일을 켜는 공격 프레임 구간(시작, 끝).")]
        [SerializeField] private Vector2 trailFrames = new Vector2(13f, 22f);

        private Vector3[] _nodes;
        private Vector3[] _prev;
        private readonly List<Transform> _links = new List<Transform>();
        private readonly List<Transform> _coilLinks = new List<Transform>();
        private readonly List<WhipPoint> _pathPoints = new List<WhipPoint>();
        private Animator _animator;

        /// <summary>늘어진 사슬이 시작되는 지점(손). 사슬을 던지는 연출(사슬 속박)이 여기서 출발한다.</summary>
        public Transform Anchor => dangleStart != null ? dangleStart : transform;

        /// <summary>
        /// 늘어진 사슬을 숨기거나 다시 보인다(팔에 감긴 사슬은 그대로). 던진 사슬이 손 사슬을 대신하는 동안 숨긴다.
        /// 다시 보일 때는 손 아래로 곧게 늘어뜨린 자리에서 시작한다(숨긴 동안의 출렁임을 남기지 않게).
        /// </summary>
        public void SetDangleVisible(bool visible)
        {
            if (visible && _nodes != null)
                ResetNodes();
            foreach (Transform link in _links)
                link.GetComponent<MeshRenderer>().enabled = visible;
        }

        private void OnEnable()
        {
            _animator = GetComponentInParent<Animator>();
            BuildDangle();
            if (armCoil)
                BuildCoil();
        }

        private void OnDisable()
        {
            DestroyLinks(_links);
            DestroyLinks(_coilLinks);
        }

        private void BuildDangle()
        {
            _nodes = new Vector3[nodeCount];
            _prev = new Vector3[nodeCount];
            ResetNodes();

            for (int i = 0; i < nodeCount - 1; i++)
                _links.Add(CreateLink("Link" + i, transform));
        }

        private void ResetNodes()
        {
            Vector3 origin = Anchor.position;
            for (int i = 0; i < nodeCount; i++)
            {
                _nodes[i] = origin + Vector3.down * linkSpacing * i;
                _prev[i] = _nodes[i];
            }
        }

        private void LateUpdate()
        {
            if (_nodes == null)
                return;

            Vector3 anchor = Anchor.position;
            FollowAnchor(anchor);
            Integrate();

            bool attacking = TryGetAttackFrame(out float attackFrame);
            if (attacking)
                ApplyWhip(anchor, attackFrame);

            SolveLinks(anchor);
            UpdateTrail(attacking, attackFrame);
            PlaceLinks();
        }

        /// <summary>손이 순간이동했으면 사슬을 다시 늘어뜨리고, 아니면 손 이동의 일부를 사슬 전체에 옮긴다.</summary>
        private void FollowAnchor(Vector3 anchor)
        {
            Vector3 moved = anchor - _nodes[0];
            if (moved.sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                ResetNodes();
            }
            else
            {
                // 손 이동의 일부를 사슬 전체에 그대로 옮긴다(속도로 남기지 않게 이전 위치도 같이). 나머지만 출렁임이 된다.
                Vector3 carry = moved * follow;
                for (int i = 1; i < nodeCount; i++)
                {
                    _nodes[i] += carry;
                    _prev[i] += carry;
                }
            }
        }

        /// <summary>점마다 이전 위치와의 차이(감쇠)와 중력으로 한 걸음 움직인다(Verlet). 첫 점(손)은 움직이지 않는다.</summary>
        private void Integrate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            Vector3 accel = gravity * dt * dt;
            for (int i = 1; i < nodeCount; i++)
            {
                Vector3 velocity = (_nodes[i] - _prev[i]) * (1f - damping);
                _prev[i] = _nodes[i];
                _nodes[i] += velocity + accel;
            }
        }

        /// <summary>점 사이 거리를 고리 간격(linkSpacing)으로 맞춘다. 첫 점은 손에 고정한다.</summary>
        private void SolveLinks(Vector3 anchor)
        {
            for (int k = 0; k < iterations; k++)
            {
                _nodes[0] = anchor;
                for (int i = 0; i < nodeCount - 1; i++)
                {
                    Vector3 delta = _nodes[i + 1] - _nodes[i];
                    float length = delta.magnitude;
                    if (length < 1e-5f)
                        continue;
                    Vector3 fix = delta * ((length - linkSpacing) / length);
                    if (i == 0)
                    {
                        _nodes[i + 1] -= fix;
                    }
                    else
                    {
                        _nodes[i] += fix * 0.5f;
                        _nodes[i + 1] -= fix * 0.5f;
                    }
                }
            }
            _prev[0] = _nodes[0];
        }

        /// <summary>사슬 끝 트레일: WeaponTrail 이 이 뒤(LateUpdate 실행 순서 1000)에 두 점을 기록한다. 공격 클립의 trailFrames 구간에만 남긴다.</summary>
        private void UpdateTrail(bool attacking, float attackFrame)
        {
            if (trailTip != null)
                trailTip.position = _nodes[nodeCount - 1];
            if (trailBase != null)
                trailBase.position = _nodes[Mathf.Max(0, nodeCount - 1 - trailSpan)];
            if (tipTrail != null)
                tipTrail.Emitting = attacking && attackFrame >= trailFrames.x && attackFrame <= trailFrames.y;
        }

        /// <summary>고리: 점 사이 가운데, 긴 축(Z)을 사슬 방향으로. 앞 고리의 옆 방향을 이어받아 꼬이지 않게 하고, 맞물림 회전은 그 위에만 얹는다.</summary>
        private void PlaceLinks()
        {
            Vector3 side = Anchor.right;
            for (int i = 0; i < _links.Count; i++)
            {
                Vector3 a = _nodes[i], b = _nodes[i + 1];
                Vector3 dir = b - a;
                if (dir.sqrMagnitude < 1e-8f)
                    dir = Vector3.down;
                Quaternion look = Quaternion.LookRotation(dir, Vector3.ProjectOnPlane(side, dir).sqrMagnitude > 1e-6f ? Vector3.Cross(dir, side) : Vector3.up);
                side = look * Vector3.right;
                if ((i & 1) == 1)
                    look *= Quaternion.AngleAxis(90f, Vector3.forward);

                Transform link = _links[i];
                link.SetPositionAndRotation((a + b) * 0.5f, look);
                link.localScale = Vector3.one * (linkScale / transform.lossyScale.x);
            }
        }

        private Transform CreateLink(string linkName, Transform parent)
        {
            var link = new GameObject(linkName);
            link.transform.SetParent(parent, false);
            link.AddComponent<MeshFilter>().sharedMesh = linkMesh;
            var meshRenderer = link.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = linkMaterial;
            meshRenderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return link.transform;
        }

        private static void DestroyLinks(List<Transform> links)
        {
            foreach (Transform link in links)
            {
                if (link != null)
                    Destroy(link.gameObject);
            }
            links.Clear();
        }
    }
}
