using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 스폰 빛줄기: 가는 흰 줄기 몇 개가 몸체의 뼈 마디와 무기 위로 내리꽂힌다. 줄기는 메시 하나이고 움직임은 셰이더(MiniChess/SpawnStreak)가 한다.
    /// 몸체가 빛나는 모습은 Body 값을 받아 UnitBody.Spawn 이 그린다. 시간 기준은 둘 다 스폰 시작이다.
    /// </summary>
    public sealed class SpawnLightEffect : EffectBase
    {
        private static readonly int ElapsedId = Shader.PropertyToID("_Elapsed");
        private static readonly int FallTimeId = Shader.PropertyToID("_FallTime");
        private static readonly int MeltDelayId = Shader.PropertyToID("_MeltDelay");
        private static readonly int MeltTimeId = Shader.PropertyToID("_MeltTime");

        /// <summary>줄기마다 떨어지는 시간과 높이를 흩뜨리는 배율 범위.</summary>
        private static readonly Vector2 FallTimeScale = new Vector2(0.7f, 1.45f);
        private static readonly Vector2 HeightScale = new Vector2(0.7f, 1.3f);

        [SerializeField] private MeshFilter filter;
        [SerializeField] private MeshRenderer streakRenderer;
        [SerializeField, Range(1, 60)] private int streaks = 7;
        [Tooltip("첫 줄기부터 마지막 줄기까지 떨어지기 시작하는 시간 차(초).")]
        [SerializeField, Min(0f)] private float spread = 0.07f;
        [Tooltip("줄기 굵기(반지름, m) 범위.")]
        [SerializeField] private Vector2 radius = new Vector2(0.014f, 0.03f);
        [SerializeField] private SpawnLightStyle body = new SpawnLightStyle();

        private readonly List<(Vector3 From, Vector3 To)> _segments = new List<(Vector3, Vector3)>();
        private Mesh _mesh;
        private MaterialPropertyBlock _block;
        private float _elapsed;
        private float _duration;

        /// <summary>몸체가 빛나는 모습과 시간.</summary>
        public SpawnLightStyle Body => body;

        protected override bool ReleaseWhenFinished => true;

        protected override bool IsFinished => _elapsed >= _duration;

        /// <summary>target 몸체의 지금 자세에 맞춰 줄기를 내리꽂는다.</summary>
        public void Play(GameObject target, Vector3 position)
        {
            transform.SetPositionAndRotation(position, Quaternion.identity);
            CollectSegments(target);
            BuildMesh();

            Material material = streakRenderer.sharedMaterial;
            _duration = spread + material.GetFloat(FallTimeId) * FallTimeScale.y + material.GetFloat(MeltDelayId) + material.GetFloat(MeltTimeId);
            _elapsed = 0f;
            ApplyTime();
        }

        protected override void Update()
        {
            _elapsed += Time.deltaTime;
            ApplyTime();
            base.Update();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_mesh != null)
                Destroy(_mesh);
        }

        private void ApplyTime()
        {
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(ElapsedId, _elapsed);
            streakRenderer.SetPropertyBlock(_block);
        }

        /// <summary>줄기가 꽂힐 수 있는 선분: 스킨 메시의 뼈 마디와, 뼈 없는 메시(무기)의 가장 긴 축. 꺼 둔 무기는 뺀다.</summary>
        private void CollectSegments(GameObject target)
        {
            _segments.Clear();
            foreach (Renderer part in target.GetComponentsInChildren<Renderer>())
            {
                if (!part.enabled)
                    continue;

                if (part is SkinnedMeshRenderer skinned)
                {
                    var bones = new HashSet<Transform>(skinned.bones);
                    foreach (Transform bone in skinned.bones)
                    {
                        if (bone != null && bone.parent != null && bones.Contains(bone.parent))
                            _segments.Add((bone.parent.position, bone.position));
                    }
                }
                else if (part is MeshRenderer)
                {
                    Bounds bounds = part.localBounds;
                    Vector3 size = Vector3.Scale(bounds.size, part.transform.lossyScale);
                    size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                    int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                    Vector3 half = Vector3.zero;
                    half[axis] = bounds.extents[axis];
                    _segments.Add((part.transform.TransformPoint(bounds.center - half), part.transform.TransformPoint(bounds.center + half)));
                }
            }

            // 마디가 없는 몸체(캡슐도 메시라 보통은 있다)면 발밑에 꽂는다.
            if (_segments.Count == 0)
                _segments.Add((target.transform.position, target.transform.position + Vector3.up));
        }

        /// <summary>전체 길이를 줄기 수로 고르게 나눈 구간마다 꽂힐 자리를 하나씩 뽑아, 한곳에 몰리지 않고 온몸에 놓이게 한다.</summary>
        private Vector3 PickStop(int index, float total)
        {
            float pick = (index + Random.value) / streaks * total;
            Vector3 stop = _segments[0].From;
            foreach ((Vector3 from, Vector3 to) in _segments)
            {
                float length = Vector3.Distance(from, to);
                stop = Vector3.Lerp(from, to, length > 0f ? pick / length : 0f);
                if (pick <= length)
                    break;
                pick -= length;
            }

            return stop;
        }

        /// <summary>줄기마다 사각형 하나. 모서리는 모두 꽂힐 자리에 두고 셰이더가 펼친다. 출발 시각, 속도, 높이는 줄기마다 달리해 줄 맞춰 내려오지 않게 한다.</summary>
        private void BuildMesh()
        {
            float total = 0f;
            foreach ((Vector3 from, Vector3 to) in _segments)
                total += Vector3.Distance(from, to);

            var vertices = new Vector3[streaks * 4];
            var uvs = new Vector2[streaks * 4];
            var data = new Vector4[streaks * 4];
            var triangles = new int[streaks * 6];
            for (int streak = 0; streak < streaks; streak++)
            {
                Vector3 stop = transform.InverseTransformPoint(PickStop(streak, total));
                var info = new Vector4(
                    Random.value * spread, Random.Range(radius.x, radius.y),
                    Random.Range(FallTimeScale.x, FallTimeScale.y), Random.Range(HeightScale.x, HeightScale.y));
                int v = streak * 4;
                int i = streak * 6;
                for (int corner = 0; corner < 4; corner++)
                {
                    vertices[v + corner] = stop;
                    uvs[v + corner] = new Vector2(corner % 2 == 0 ? -1f : 1f, corner / 2);
                    data[v + corner] = info;
                }

                triangles[i] = v;
                triangles[i + 1] = v + 2;
                triangles[i + 2] = v + 1;
                triangles[i + 3] = v + 1;
                triangles[i + 4] = v + 2;
                triangles[i + 5] = v + 3;
            }

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "SpawnStreaks" };
                filter.sharedMesh = _mesh;
            }

            _mesh.Clear();
            _mesh.vertices = vertices;
            _mesh.uv = uvs;
            _mesh.SetUVs(1, data);
            _mesh.triangles = triangles;
            // 셰이더가 위로 옮겨 그리므로 떨어지는 높이까지 넉넉히 잡는다.
            _mesh.bounds = new Bounds(new Vector3(0f, 3f, 0f), new Vector3(4f, 8f, 4f));
        }
    }
}
