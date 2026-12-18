using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 조각가 기본 공격의 공간 균열: 망치가 끌을 치는 순간(FloatingChisel.Struck) 끌 자리에서 충격파(strikeRing)가 터지고,
    /// 맞는 칸 허공에 방사형 금(판)이 번졌다가 잠시 뒤 흐려져 사라진다. 같은 오브젝트의 FloatingChisel 과 같이 몸체 동반 오브젝트로 붙인다.
    ///   - 끌 자리 = 맞는 순간의 FloatingChisel.FloatPoint 에서 날 방향으로 plateOffset 만큼 띄운 곳.
    ///   - 금 판은 맞는 칸(AimAt, 칸 윗면 중심) 가운데의 끌 높이에서 공격자 쪽으로 targetStandoff 만큼 당긴 자리에, 정면을 공격자 쪽으로 두고 선다(맞는 대상을 등진다).
    ///     유리를 친 것처럼 그릇 모양으로 휜다(가운데는 공격자 쪽, 가장자리는 대상 쪽). 맞는 칸을 받지 못했으면 끌 자리에 캐릭터 정면을 보고 선다.
    ///     카메라에서 판이 minViewAngle 보다 비스듬해지면(옆에서 보면) 그 각도까지만 카메라 쪽으로 돌린다. 0 이면 돌리지 않는다. 자리는 맞은 뒤 월드에 그대로 둔다.
    ///   - 적이 맞는 연출(피해, 명중 이펙트)은 공격 클립의 Hit 이벤트에 BattlePresenter 가 보인다.
    ///   - 판 렌더러와 충격파는 시작할 때 자식으로 만든다(몸체가 렌더러를 모은 뒤라 몸체 색/사라짐/관문 자르기를 받지 않는다).
    ///     휜 판 메쉬는 맞을 때 plateCurve 가 바뀌었으면 다시 만든다. _Reveal, _Fade 는 MaterialPropertyBlock 으로 넣는다(CrackReveal 셰이더).
    /// </summary>
    [RequireComponent(typeof(FloatingChisel))]
    public sealed class ChiselCrack : MonoBehaviour, IAttackAim
    {
        private const int PlateSegments = 8;
        private static readonly int RevealId = Shader.PropertyToID("_Reveal");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        [Tooltip("방사형 금 판 머티리얼(CrackReveal, Mode = Radial).")]
        [SerializeField] private Material plateMaterial;
        [Tooltip("끌이 맞는 순간 끌 자리에서 터지는 충격파(빌보드 왜곡 파티클 프리팹). 시작할 때 자식으로 만든다. 비우면 재생하지 않는다.")]
        [SerializeField] private ParticleSystem strikeRing;

        [Header("Plate (맞는 칸 방사형 금)")]
        [Tooltip("금 판 한 변 길이.")]
        [SerializeField, Min(0.01f)] private float plateSize = 1.5f;
        [Tooltip("끌 자리를 날 방향으로 띄우는 거리(충격파 자리, 맞는 칸을 받지 못했을 때의 판 자리).")]
        [SerializeField] private float plateOffset = 0.02f;
        [Tooltip("맞는 칸 가운데에서 공격자 쪽으로 판을 당기는 거리(m).")]
        [SerializeField, Min(0f)] private float targetStandoff;
        [Tooltip("금 판이 가운데에서 끝까지 번지는 시간(초).")]
        [SerializeField, Min(0.01f)] private float plateGrowTime = 0.08f;
        [Tooltip("판을 그릇 모양으로 휘는 깊이(판 한 변 대비, 변 가운데 기준). 가운데는 판 정면 쪽으로, 가장자리는 뒤쪽(맞는 대상 쪽)으로 휜다. 0 이면 평평하다.")]
        [SerializeField, Range(0f, 0.5f)] private float plateCurve = 0.25f;
        [Tooltip("판과 카메라 시선 사이 최소 각도(도). 판은 정해진 방향을 보되, 카메라에서 이보다 비스듬해지면 이 각도까지만 카메라 쪽으로 돌린다. 0 이면 돌리지 않는다.")]
        [SerializeField, Range(0f, 90f)] private float minViewAngle;

        [Header("Fade")]
        [Tooltip("맞은 뒤 흐려지기 시작할 때까지(초).")]
        [SerializeField, Min(0f)] private float fadeStart = 0.35f;
        [Tooltip("흐려져 사라지는 데 걸리는 시간(초).")]
        [SerializeField, Min(0.01f)] private float fadeTime = 0.3f;

        private FloatingChisel _floating;
        private Transform _plate;
        private MeshRenderer _plateRenderer;
        private Mesh _plateMesh;
        private float _builtCurve = float.NaN;
        private ParticleSystem _ring;
        private MaterialPropertyBlock _block;
        private Vector3? _target;
        private bool _active;
        private float _time;
        private Vector3 _start;
        private Vector3 _facing;
        private Vector3 _facingUp;

        private void Awake()
        {
            _floating = GetComponent<FloatingChisel>();
            _floating.Struck += Begin;
        }

        private void OnDestroy()
        {
            if (_floating != null)
                _floating.Struck -= Begin;
            if (_plateMesh != null)
                Destroy(_plateMesh);
        }

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _plateMesh = new Mesh { name = "CrackPlate" };
            var go = new GameObject("CrackPlate");
            _plate = go.transform;
            _plate.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _plateMesh;
            _plateRenderer = go.AddComponent<MeshRenderer>();
            _plateRenderer.sharedMaterial = plateMaterial;
            _plateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _plateRenderer.receiveShadows = false;
            _plateRenderer.enabled = false;

            if (strikeRing != null)
            {
                _ring = Instantiate(strikeRing, transform);
                _ring.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void AimAt(Vector3 target)
        {
            _target = target;
        }

        private void LateUpdate()
        {
            if (!_active || _plateRenderer == null)
                return;

            _time += Time.deltaTime;
            float fade = 1f - Mathf.Clamp01((_time - fadeStart) / fadeTime);
            if (fade <= 0f)
            {
                _active = false;
                _plateRenderer.enabled = false;
                return;
            }

            Camera cam = Camera.main;
            _plate.SetPositionAndRotation(_start, PlateRotation(cam != null ? cam.transform.position : _start));
            _plate.localScale = Vector3.one * plateSize;
            _plateRenderer.GetPropertyBlock(_block);
            _block.SetFloat(RevealId, EaseOut(_time / plateGrowTime));
            _block.SetFloat(FadeId, fade);
            _plateRenderer.SetPropertyBlock(_block);
        }

        /// <summary>
        /// 맞는 순간: 끌 자리에서 충격파를 터뜨리고, 맞는 칸(받았으면)에서 금 판 자리와 방향을 정해 연출을 처음부터 시작한다. 받은 칸은 한 번 쓰고 잊는다.
        /// </summary>
        private void Begin()
        {
            Transform point = _floating.FloatPoint;
            if (point == null || _plateRenderer == null)
                return;
            Vector3 blade = (point.rotation * _floating.BladeAxis).normalized;
            Vector3 chiselPoint = point.position + blade * plateOffset;
            Transform body = _floating.Body;
            if (_ring != null)
            {
                _ring.transform.position = chiselPoint;
                _ring.Clear(true);
                _ring.Play(true);
            }

            _start = chiselPoint;
            _facing = body.forward;
            _facingUp = body.up;
            if (_target.HasValue)
            {
                // 맞는 칸 가운데(끌 높이)에서 공격자 쪽으로 당기고, 판 정면을 공격자 쪽으로 돌려 대상을 등지게 한다.
                Vector3 toTarget = _target.Value - chiselPoint;
                toTarget.y = 0f;
                Vector3 forward = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
                _start = new Vector3(_target.Value.x, chiselPoint.y, _target.Value.z) - forward * targetStandoff;
                _facing = -forward;
                _facingUp = Vector3.up;
                _target = null;
            }

            if (plateCurve != _builtCurve)
                BuildPlate(plateCurve);
            _time = 0f;
            _active = true;
            _plateRenderer.enabled = true;
        }

        /// <summary>
        /// 판 회전: +Z(판 정면)를 맞는 순간 정한 방향(맞는 칸을 받았으면 공격자 쪽, 아니면 캐릭터 정면)으로 둔다. 판과 카메라 시선 사이 각도가 minViewAngle 보다 작으면
        /// 판 정면을 시선 쪽으로 그 각도가 될 때까지만 돌린다(지금 카메라를 보는 면은 그대로).
        /// </summary>
        private Quaternion PlateRotation(Vector3 cameraPosition)
        {
            Vector3 normal = _facing;
            Vector3 toCamera = cameraPosition - _start;
            if (minViewAngle > 0f && toCamera.sqrMagnitude > 1e-8f)
            {
                Vector3 view = toCamera.normalized;
                float along = Vector3.Dot(normal, view);
                float minSin = Mathf.Sin(minViewAngle * Mathf.Deg2Rad);
                Vector3 across = normal - along * view;
                if (Mathf.Abs(along) < minSin && across.sqrMagnitude > 1e-8f)
                    normal = (along >= 0f ? minSin : -minSin) * view + Mathf.Cos(minViewAngle * Mathf.Deg2Rad) * across.normalized;
            }

            return Quaternion.LookRotation(normal, _facingUp);
        }

        /// <summary>
        /// 가운데가 원점인 한 변 1 짜리 그릇 모양 판(PlateSegments × PlateSegments 격자). UV 는 평평한 사각형과 같다.
        /// 가운데에서 멀수록 -Z(판 뒤쪽)로 휜다: z = -curve × (r / 0.5)², 변 가운데에서 -curve.
        /// </summary>
        private void BuildPlate(float curve)
        {
            _builtCurve = curve;
            int n = PlateSegments + 1;
            var vertices = new Vector3[n * n];
            var uv = new Vector2[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / PlateSegments;
                    float v = (float)y / PlateSegments;
                    float px = u - 0.5f;
                    float py = v - 0.5f;
                    vertices[y * n + x] = new Vector3(px, py, -curve * (px * px + py * py) * 4f);
                    uv[y * n + x] = new Vector2(u, v);
                }
            }

            var triangles = new int[PlateSegments * PlateSegments * 6];
            int t = 0;
            for (int y = 0; y < PlateSegments; y++)
            {
                for (int x = 0; x < PlateSegments; x++)
                {
                    int i = y * n + x;
                    triangles[t++] = i;
                    triangles[t++] = i + n;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + n;
                    triangles[t++] = i + n + 1;
                }
            }

            _plateMesh.Clear();
            _plateMesh.vertices = vertices;
            _plateMesh.uv = uv;
            _plateMesh.triangles = triangles;
            _plateMesh.RecalculateBounds();
        }

        private static float EaseOut(float x)
        {
            x = Mathf.Clamp01(x);
            return Ease.OutQuad(x);
        }
    }
}
