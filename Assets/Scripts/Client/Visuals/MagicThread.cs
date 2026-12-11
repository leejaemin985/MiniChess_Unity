using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 재봉사의 마법 실. 점 nodeCount 개를 간단한 물리(Verlet)로 움직이고(ChainWeapon 과 같은 방식), 점 사이를 부드러운 곡선(Catmull-Rom)으로 잘게 나눠 LineRenderer 로 그린다.
    ///   - 물리 점은 사슬 정도로 적게 두고 그릴 때만 subdivisions 배로 나눈다. 매끈하게 보이면서 계산은 사슬과 같다.
    ///   - 사슬보다 중력은 아주 작게(거의 떠 있게), 감쇠는 크게(가벼워서 공기에 금방 멈추게) 둔다.
    ///   - startAnchor: 실이 나오는 곳(바늘 끝). 반드시 지정. endAnchor: 반대 끝을 고정할 곳. 비우면 끝이 자유롭다.
    ///   - path 아래 궤적 점(WhipPoint)이 있으면 그 점들을 loopFrames 동안 곡선으로 돌고, 실은 손에서 그 위치를 향해 뻗는다.
    ///     손 위치와 궤적 방향을 30fps 프레임마다 월드 좌표로 기록하고, 끝으로 갈수록 tipLag 프레임까지 오래전 기록을 따라가서
    ///     방향이 바뀔 때마다 물결이 실 끝으로 흘러간다(흐느적거림). 기록 뒤에 몸이 움직이거나 돈 만큼은 반영되지 않으므로
    ///     끝으로 갈수록 몸 움직임에 뒤처져 끌려온다(월드 공간 관성). 가만히 있으면 늦은 기록 = 늦은 궤적 시간이다.
    ///   - SetTrailing(true) 동안은 흐느적거리기를 끄고 바늘귀가 지나간 자리를 기록해, 점들이 그 길을 그대로 밟아 따라온다(바늘이 나는 동안).
    ///   - 노이즈(noiseStrength 등): 물리와 상관없이 그리는 위치에만 펄린 노이즈 흔들림을 더한다(파티클 Noise 모듈의 Position Amount 처럼).
    ///     흐느적거림, 지나간 길 따라오기, 관성 위에 그대로 얹혀 어느 상태에서든 설정한 만큼 보인다. 실마다 난수를 따로 써서 가닥끼리 다르게 흔들린다.
    ///   - startAnchor 가 바뀌면(실행 중에 바늘귀를 찾아 넣는 경우 등) 새 바늘귀에서 실을 다시 놓는다.
    ///   - 관문 통과(UnitView.BeginPortalWalk): 사본 몸체의 실은 CopyFrom 으로 같은 상태를 가져오고, 순간이동한 실은 Shift 로 통째로 옮긴다(끌려가지 않게).
    /// 바늘 위치를 덮어쓰는 NeedleFlight 등이 끝난 뒤의 바늘귀를 읽도록 늦게 돈다. 점은 월드 좌표라 실 오브젝트는 몸체 어디에 두어도 된다.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    [DefaultExecutionOrder(1000)]
    public sealed class MagicThread : MonoBehaviour
    {
        public Transform startAnchor;
        public Transform endAnchor;
        [Tooltip("물리 점 수. 그릴 때는 점 사이를 subdivisions 배로 나눈다.")]
        [Min(3)] public int nodeCount = 20;
        [Tooltip("실 길이(월드 단위).")]
        [Min(0.05f)] public float length = 1f;
        [Tooltip("사슬(-25)의 5% 남짓. 0 이면 느슨한 실이 마지막 모양 그대로 떠 있어 물속처럼 보인다.")]
        public Vector3 gravity = new Vector3(0f, -1.2f, 0f);
        [Tooltip("매 프레임 속도를 줄이는 비율. 사슬(0.08)보다 크게 해서 가벼운 실이 금방 멈추게 한다.")]
        [Range(0f, 1f)] public float damping = 0.2f;
        [Tooltip("손이 움직인 만큼 실 전체를 함께 옮기는 비율. 작을수록 손을 늦게 따라온다.")]
        [Range(0f, 1f)] public float follow = 0.3f;
        [Range(1, 30)] public int iterations = 12;

        [Header("Flow (궤적을 따라 흐느적거림)")]
        [Tooltip("궤적 점(WhipPoint)들의 부모. 자식 점을 하이어라키 순서대로, 적힌 프레임에 곡선으로 돈다. 비우면 물리만.")]
        public Transform path;
        [Tooltip("궤적 한 바퀴 프레임 수(30fps). 마지막 점 다음은 첫 점으로 돌아간다.")]
        [Min(1f)] public float loopFrames = 90f;
        [Tooltip("실 끝이 손 쪽보다 이만큼 프레임(30fps) 오래전 기록(손 위치, 궤적 방향)을 따라간다. 클수록 물결이 길고 느리고, 몸 움직임에 더 뒤처진다.")]
        [Min(0f)] public float tipLag = 36f;
        [Tooltip("매 프레임 궤적 쪽으로 끌어당기는 세기. 낮을수록 물리(관성)가 더 남는다.")]
        [Range(0f, 1f)] public float pull = 0.1f;
        [Tooltip("끝으로 갈수록 끌어당기는 힘을 이만큼 줄인다(0 = 고르게, 1 = 끝은 물리만). 클수록 끝이 흐느적거린다.")]
        [Range(0f, 1f)] public float tipFreedom = 0.75f;
        [Tooltip("SetTrailing 을 끈 뒤 흐느적거리기가 다시 켜지고 지나간 길로 끌어당기는 힘이 빠지는 데 걸리는 시간(초).")]
        [Min(0f)] public float flowFadeTime = 0.3f;

        [Header("Trail (지나간 길 따라오기)")]
        [Tooltip("SetTrailing(true) 동안 점들을 바늘귀가 지나간 길 위, 자기 순번만큼 뒤 자리로 끌어당기는 세기. 1 = 지나간 길을 그대로 밟는다. 낮을수록 물리(관성)가 남는다.")]
        [Range(0f, 1f)] public float trailPull = 0.35f;
        [Tooltip("끝으로 갈수록 끌어당기는 힘을 이만큼 줄인다(0 = 고르게). 클수록 끝이 지나간 길에서 벗어나 출렁인다.")]
        [Range(0f, 1f)] public float trailFreedom = 0.5f;

        [Header("Drift (떠 있는 느낌)")]
        [Tooltip("실 끝 쪽일수록 세지는 느린 흔들림(가속도). 중력이 작아도 실이 멈춰 굳지 않게 한다.")]
        [Min(0f)] public float drift = 2f;
        [Min(0f)] public float driftSpeed = 0.6f;

        [Header("Noise (그리는 위치에 더하는 흔들림)")]
        [Tooltip("흔들림 세기 범위(m, 최소/최대). 세기가 시간에 따라 이 범위 안에서 천천히 오르내린다. 둘 다 0 이면 끈다.")]
        public Vector2 noiseStrength = Vector2.zero;
        [Tooltip("세기가 최소~최대 사이를 오르내리는 빠르기.")]
        [Min(0f)] public float noiseStrengthSpeed = 0.4f;
        [Tooltip("실 전체에 생기는 굽이 수 정도. 높을수록 잔물결, 낮을수록 큰 굽이.")]
        [Min(0f)] public float noiseFrequency = 2.5f;
        [Tooltip("흔들림이 바뀌는 빠르기.")]
        [Min(0f)] public float noiseSpeed = 1.2f;
        [Tooltip("축별 세기(월드 X, Y, Z). 예: (0, 1, 0) 이면 위아래로만 흔들린다.")]
        public Vector3 noiseAxes = Vector3.one;
        [Tooltip("실을 따라 세기(가로 0 = 바늘귀, 1 = 실 끝). 바늘귀 자리는 곡선과 상관없이 늘 0 이라 실이 바늘에서 떨어지지 않는다.")]
        public AnimationCurve noiseAlong = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Render")]
        [Tooltip("물리 점 사이를 나누는 수. 클수록 곡선이 매끈하다.")]
        [Range(1, 12)] public int subdivisions = 5;

        private LineRenderer _line;
        private Vector3[] _nodes;
        private Vector3[] _prev;
        private Vector3[] _render;
        private float _spacing;
        private float _frame;
        private float _time;
        private float _flowWeight = 1f;
        private float _noiseSeed;
        private bool _trailing;
        private float _trailWeight;
        private readonly List<Vector3> _trail = new List<Vector3>();
        private readonly List<WhipPoint> _points = new List<WhipPoint>();

        // 흐느적거림 기록(원형 버퍼): 30fps 프레임마다 손 위치와 궤적 방향(월드 좌표). _flowHead 가 최신.
        private Vector3[] _flowAnchors;
        private Vector3[] _flowDirs;
        private int _flowHead;
        private int _flowCount;
        private float _flowSinceSample; // 최신 기록 뒤 지난 프레임(30fps 기준, 0 ~ 1)

        /// <summary>지금 점들을 놓을 때의 startAnchor. 바뀌면 다시 놓는다.</summary>
        private Transform _builtAnchor;

        public IReadOnlyList<Vector3> Nodes => _nodes;

        /// <summary>
        /// 켜면 흐느적거리기를 끄고 실이 바늘귀가 지나간 길을 그대로 밟아 따라오게 한다(바늘이 나는 동안). 지나간 길은 지금 실 모양에서 시작한다.
        /// 끄면 지나간 길 기록을 멈추고(손 떨림이 실에 남지 않게), flowFadeTime 동안 지나간 길로 끌어당기는 힘이 빠지며 흐느적거리기가 서서히 다시 켜진다.
        /// </summary>
        public void SetTrailing(bool trailing)
        {
            if (trailing == _trailing)
                return;
            _trailing = trailing;
            if (trailing)
                SeedTrail();
        }

        /// <summary>
        /// source 의 지금 상태(점과 속도, 흐느적거림/지나간 길 기록, 시간, 노이즈 난수)를 offset 만큼 옮겨 그대로 가져온다.
        /// 관문 사본처럼 같은 실이 다른 자리에 하나 더 보여야 할 때 쓴다. 점 수가 다르면 가져오지 않는다.
        /// </summary>
        public void CopyFrom(MagicThread source, Vector3 offset)
        {
            if (source == null || source._nodes == null)
                return;
            if (_nodes == null || _nodes.Length != source._nodes.Length)
            {
                if (nodeCount != source._nodes.Length)
                    return;
                Build();
            }

            for (int i = 0; i < _nodes.Length; i++)
            {
                _nodes[i] = source._nodes[i] + offset;
                _prev[i] = source._prev[i] + offset;
            }

            _spacing = source._spacing;
            _frame = source._frame;
            _time = source._time;
            _noiseSeed = source._noiseSeed;
            _flowWeight = source._flowWeight;
            _trailing = source._trailing;
            _trailWeight = source._trailWeight;
            _trail.Clear();
            foreach (Vector3 point in source._trail)
                _trail.Add(point + offset);

            _flowAnchors = source._flowAnchors != null ? (Vector3[])source._flowAnchors.Clone() : null;
            _flowDirs = source._flowDirs != null ? (Vector3[])source._flowDirs.Clone() : null;
            if (_flowAnchors != null)
            {
                for (int i = 0; i < _flowAnchors.Length; i++)
                    _flowAnchors[i] += offset;
            }

            _flowHead = source._flowHead;
            _flowCount = source._flowCount;
            _flowSinceSample = source._flowSinceSample;
            _builtAnchor = startAnchor;
        }

        /// <summary>실 전체(점, 지나간 길, 흐느적거림 기록)를 offset 만큼 옮긴다. 유닛을 순간이동시킬 때 실이 끌려가지 않게 한다.</summary>
        public void Shift(Vector3 offset)
        {
            if (_nodes == null)
                return;

            for (int i = 0; i < _nodes.Length; i++)
            {
                _nodes[i] += offset;
                _prev[i] += offset;
            }

            for (int i = 0; i < _trail.Count; i++)
                _trail[i] += offset;
            if (_flowAnchors != null)
            {
                for (int i = 0; i < _flowAnchors.Length; i++)
                    _flowAnchors[i] += offset;
            }
        }

        private void OnEnable()
        {
            _line = GetComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _noiseSeed = Random.Range(0f, 1000f);
            Build();
        }

        private void Build()
        {
            _nodes = new Vector3[nodeCount];
            _prev = new Vector3[nodeCount];
            _spacing = length / (nodeCount - 1);
            Vector3 origin = startAnchor != null ? startAnchor.position : transform.position;
            Vector3 dir = Vector3.down;
            if (CollectPath() >= 2)
                dir = (EvaluatePath(0f) - origin).normalized;
            for (int i = 0; i < nodeCount; i++)
            {
                _nodes[i] = origin + dir * _spacing * i;
                _prev[i] = _nodes[i];
            }
            _flowCount = 0;
            _flowSinceSample = 0f;
            _builtAnchor = startAnchor;
            if (_trailing)
                SeedTrail();
        }

        private void LateUpdate()
        {
            if (startAnchor == null)
                return;
            if (_nodes == null || _nodes.Length != nodeCount || !Mathf.Approximately(_spacing, length / (nodeCount - 1)) || _builtAnchor != startAnchor)
                Build();

            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            _time += dt;
            _frame = Mathf.Repeat(_frame + dt * 30f, loopFrames);
            float fadeStep = flowFadeTime > 0f ? dt / flowFadeTime : 1f;
            _flowWeight = Mathf.MoveTowards(_flowWeight, _trailing ? 0f : 1f, fadeStep);
            _trailWeight = _trailing ? 1f : Mathf.MoveTowards(_trailWeight, 0f, fadeStep);            if (_trailing)
                RecordTrail();
            else if (_trailWeight <= 0f)
                _trail.Clear();

            // 손 이동의 일부를 실 전체에 그대로 옮긴다(속도로 남기지 않게 이전 위치도 같이). 나머지만 출렁임이 된다.
            Vector3 carry = (startAnchor.position - _nodes[0]) * follow;
            for (int i = 1; i < nodeCount; i++)
            {
                _nodes[i] += carry;
                _prev[i] += carry;
            }

            float driftTime = _time * driftSpeed;
            for (int i = 1; i < nodeCount; i++)
            {
                float t = i / (float)(nodeCount - 1);
                Vector3 wander = new Vector3(
                    Mathf.PerlinNoise(i * 0.37f, driftTime) - 0.5f,
                    Mathf.PerlinNoise(i * 0.37f + 11.3f, driftTime) - 0.5f,
                    Mathf.PerlinNoise(i * 0.37f + 23.7f, driftTime) - 0.5f) * (2f * drift * t);
                Vector3 velocity = (_nodes[i] - _prev[i]) * (1f - damping);
                _prev[i] = _nodes[i];
                _nodes[i] += velocity + (gravity + wander) * (dt * dt);
            }

            ApplyFlow(dt);
            ApplyTrail();

            for (int k = 0; k < iterations; k++)
            {
                _nodes[0] = startAnchor.position;
                if (endAnchor != null)
                    _nodes[nodeCount - 1] = endAnchor.position;

                for (int i = 0; i < nodeCount - 1; i++)
                {
                    // 실은 당길 때만 버티고 밀리면 느슨해진다. 줄어든 간격까지 벌리면 눌린 실이 지그재그로 접힌다.
                    Vector3 delta = _nodes[i + 1] - _nodes[i];
                    float distance = delta.magnitude;
                    if (distance <= _spacing)
                        continue;
                    Vector3 fix = delta * ((distance - _spacing) / distance);
                    bool pinA = i == 0;
                    bool pinB = endAnchor != null && i + 1 == nodeCount - 1;
                    if (pinA && pinB) continue;
                    if (pinA) _nodes[i + 1] -= fix;
                    else if (pinB) _nodes[i] += fix;
                    else { _nodes[i] += fix * 0.5f; _nodes[i + 1] -= fix * 0.5f; }
                }
            }
            _prev[0] = _nodes[0];

            Render();
        }

        /// <summary>
        /// 궤적이 있으면 점들을 손에서 궤적 방향으로 곧게 뻗은 선 쪽으로 끌어당긴다(ChainWeapon 의 채찍과 같은 방식).
        /// 지금 손 위치와 궤적 방향을 기록하고, 점 i 는 tipLag × (i 의 비율) 프레임 전 기록의 손 위치에서 그때 방향으로 뻗은 선 위 자리로 끌려간다.
        /// 기록은 월드 좌표라 그 뒤의 몸 이동/회전이 반영되지 않아, 끝으로 갈수록 몸 움직임에 뒤처진다. 끌어당기는 힘도 tipFreedom 만큼 줄인다.
        /// 위치를 직접 옮기므로 Verlet 속도로 남아 관성이 생긴다. 끌어당기는 힘에 흐느적거리기 세기(_flowWeight, SetTrailing 동안 0)를 곱한다.
        /// 다시 켜질 때 처음엔 약하게 시작하도록(SmoothStep) 곱해서, 바늘이 돌아온 뒤 실이 한 번에 휙 돌지 않게 한다.
        /// </summary>
        private void ApplyFlow(float dt)
        {
            if (CollectPath() < 2)
                return;

            Vector3 anchor = startAnchor.position;
            Vector3 dir = EvaluatePath(_frame) - anchor;
            if (dir.sqrMagnitude < 1e-6f)
                return;
            dir.Normalize();
            RecordFlow(anchor, dir, dt);

            float strength = pull * Mathf.SmoothStep(0f, 1f, _flowWeight);
            if (strength <= 0f)
                return;

            int last = endAnchor != null ? nodeCount - 1 : nodeCount;
            for (int i = 1; i < last; i++)
            {
                float t = i / (float)(nodeCount - 1);
                SampleFlow(tipLag * t, anchor, dir, out Vector3 pastAnchor, out Vector3 pastDir);
                Vector3 target = pastAnchor + pastDir * (_spacing * i);
                _nodes[i] = Vector3.Lerp(_nodes[i], target, strength * (1f - tipFreedom * t));
            }
        }

        /// <summary>
        /// 30fps 프레임마다 손 위치와 궤적 방향을 기록한다(tipLag 프레임 + 여유만큼만 남긴다).
        /// 바늘이 나는 동안(SetTrailing)은 기록을 비워, 날아간 길이 흐느적거림 목표로 남지 않게 한다. 다시 켜지면 그때부터 쌓는다.
        /// </summary>
        private void RecordFlow(Vector3 anchor, Vector3 dir, float dt)
        {
            int capacity = Mathf.CeilToInt(tipLag) + 2;
            if (_flowAnchors == null || _flowAnchors.Length != capacity)
            {
                _flowAnchors = new Vector3[capacity];
                _flowDirs = new Vector3[capacity];
                _flowCount = 0;
            }

            if (_trailing)
            {
                _flowCount = 0;
                _flowSinceSample = 0f;
                return;
            }

            if (_flowCount == 0)
            {
                PushFlow(anchor, dir);
                _flowSinceSample = 0f;
                return;
            }

            _flowSinceSample += dt * 30f;
            while (_flowSinceSample >= 1f)
            {
                _flowSinceSample -= 1f;
                PushFlow(anchor, dir);
            }
        }

        private void PushFlow(Vector3 anchor, Vector3 dir)
        {
            _flowHead = (_flowHead + 1) % _flowAnchors.Length;
            _flowAnchors[_flowHead] = anchor;
            _flowDirs[_flowHead] = dir;
            _flowCount = Mathf.Min(_flowCount + 1, _flowAnchors.Length);
        }

        /// <summary>
        /// lag 프레임(30fps) 전의 손 위치와 궤적 방향. 지금(나이 0)과 최신 기록 사이, 기록끼리는 선형으로 잇는다.
        /// 기록보다 오래된 때를 물으면 가장 옛 기록을 쓴다(기록이 막 쌓이기 시작했을 때).
        /// </summary>
        private void SampleFlow(float lag, Vector3 anchor, Vector3 dir, out Vector3 pastAnchor, out Vector3 pastDir)
        {
            pastAnchor = anchor;
            pastDir = dir;
            if (_flowCount == 0 || lag <= 0f)
                return;

            int length = _flowAnchors.Length;
            Vector3 fromAnchor, fromDir, toAnchor, toDir;
            float w;
            float age = lag - _flowSinceSample; // 최신 기록 기준 나이
            if (age <= 0f)
            {
                fromAnchor = anchor;
                fromDir = dir;
                toAnchor = _flowAnchors[_flowHead];
                toDir = _flowDirs[_flowHead];
                w = _flowSinceSample > 1e-4f ? lag / _flowSinceSample : 1f;
            }
            else
            {
                int j = (int)age;
                if (j >= _flowCount - 1)
                {
                    int oldest = (_flowHead - (_flowCount - 1) + length) % length;
                    pastAnchor = _flowAnchors[oldest];
                    pastDir = _flowDirs[oldest];
                    return;
                }
                int newer = (_flowHead - j + length) % length;
                int older = (newer - 1 + length) % length;
                fromAnchor = _flowAnchors[newer];
                fromDir = _flowDirs[newer];
                toAnchor = _flowAnchors[older];
                toDir = _flowDirs[older];
                w = age - j;
            }

            pastAnchor = Vector3.Lerp(fromAnchor, toAnchor, w);
            Vector3 blended = Vector3.Lerp(fromDir, toDir, w);
            pastDir = blended.sqrMagnitude > 1e-6f ? blended.normalized : fromDir;
        }

        /// <summary>지나간 길을 지금 실 모양으로 시작한다(실 끝 → 바늘귀 순서). 바늘귀가 움직이면 그 뒤에 이어 붙는다.</summary>
        private void SeedTrail()
        {
            _trail.Clear();
            if (_nodes == null)
                return;
            for (int i = _nodes.Length - 1; i >= 0; i--)
                _trail.Add(_nodes[i]);
        }

        /// <summary>바늘귀 자리를 지나간 길 끝에 붙이고(거의 안 움직였으면 건너뛴다), 실 길이보다 먼 옛 자리는 버린다.</summary>
        private void RecordTrail()
        {
            Vector3 anchor = startAnchor.position;
            float minStep = _spacing * 0.1f;
            if (_trail.Count == 0 || (anchor - _trail[_trail.Count - 1]).sqrMagnitude > minStep * minStep)
                _trail.Add(anchor);

            float walked = 0f;
            for (int k = _trail.Count - 1; k > 0; k--)
            {
                walked += Vector3.Distance(_trail[k], _trail[k - 1]);
                if (walked > length + _spacing)
                {
                    _trail.RemoveRange(0, k - 1);
                    break;
                }
            }
        }

        /// <summary>
        /// 점 i 를 바늘귀에서 지나간 길을 거슬러 _spacing × i 만큼 간 자리로 끌어당긴다(뱀처럼 앞이 지나간 길을 뒤가 밟는다).
        /// 그 자리로 바로 옮기지 않고 trailPull 만큼만 다가간다(lerp). 끝으로 갈수록 trailFreedom 만큼 더 적게 다가간다.
        /// 지나간 길이 모자라면 가장 옛 자리로 끌어당긴다.
        /// </summary>
        private void ApplyTrail()
        {
            float strength = trailPull * _trailWeight;
            if (strength <= 0f || _trail.Count == 0)
                return;

            int last = endAnchor != null ? nodeCount - 1 : nodeCount;
            Vector3 from = startAnchor.position; // 지금 거슬러 가는 구간의 바늘귀 쪽 끝
            float fromDistance = 0f;             // 바늘귀에서 from 까지 지나간 길 거리
            int k = _trail.Count - 1;            // 구간의 옛 쪽 끝 = _trail[k]
            for (int i = 1; i < last; i++)
            {
                float want = _spacing * i;
                Vector3 target = from;
                while (k >= 0)
                {
                    Vector3 to = _trail[k];
                    float step = Vector3.Distance(from, to);
                    if (fromDistance + step >= want)
                    {
                        target = step > 1e-6f ? Vector3.Lerp(from, to, (want - fromDistance) / step) : to;
                        break;
                    }
                    fromDistance += step;
                    from = to;
                    target = to;
                    k--;
                }
                float t = i / (float)(nodeCount - 1);
                _nodes[i] = Vector3.Lerp(_nodes[i], target, strength * (1f - trailFreedom * t));
            }
        }

        /// <summary>물리 점 사이를 Catmull-Rom 곡선으로 subdivisions 배 나눠 LineRenderer 에 넘긴다(배열은 다시 만들지 않는다).</summary>
        private void Render()
        {
            int count = (nodeCount - 1) * subdivisions + 1;
            if (_render == null || _render.Length != count)
                _render = new Vector3[count];
            if (_line.positionCount != count)
                _line.positionCount = count;

            int k = 0;
            for (int i = 0; i < nodeCount - 1; i++)
            {
                Vector3 p0 = _nodes[Mathf.Max(i - 1, 0)], p1 = _nodes[i], p2 = _nodes[i + 1], p3 = _nodes[Mathf.Min(i + 2, nodeCount - 1)];
                for (int s = 0; s < subdivisions; s++)
                    _render[k++] = CatmullRom(p0, p1, p2, p3, s / (float)subdivisions);
            }
            _render[k] = _nodes[nodeCount - 1];
            AddNoise();
            _line.SetPositions(_render);
        }

        /// <summary>
        /// 그리는 점마다 펄린 노이즈 흔들림을 더한다. 실을 따라(u) 굽이가 noiseFrequency 개쯤 생기고 시간에 따라 noiseSpeed 로 바뀐다.
        /// 세기는 noiseStrength 범위 안에서 noiseStrengthSpeed 로 오르내리고, 축별(noiseAxes)과 실을 따라(noiseAlong) 곱한다. 바늘귀(첫 점)는 그대로 둔다.
        /// </summary>
        private void AddNoise()
        {
            if (noiseStrength.x <= 0f && noiseStrength.y <= 0f)
                return;

            float strength = Mathf.Lerp(noiseStrength.x, noiseStrength.y, Mathf.Clamp01(Mathf.PerlinNoise(_noiseSeed, _time * noiseStrengthSpeed)));
            float scroll = _time * noiseSpeed;
            int last = _render.Length - 1;
            for (int k = 1; k <= last; k++)
            {
                float u = k / (float)last;
                float x = u * noiseFrequency + _noiseSeed;
                var offset = new Vector3(
                    (Mathf.PerlinNoise(x, scroll) - 0.5f) * noiseAxes.x,
                    (Mathf.PerlinNoise(x + 31.7f, scroll + 17.3f) - 0.5f) * noiseAxes.y,
                    (Mathf.PerlinNoise(x + 63.1f, scroll + 41.9f) - 0.5f) * noiseAxes.z);
                _render[k] += offset * (2f * strength * noiseAlong.Evaluate(u));
            }
        }

        /// <summary>path 바로 아래의 WhipPoint 를 하이어라키 순서대로 모은다(꺼진 점 제외). 모은 수를 돌려준다.</summary>
        private int CollectPath()
        {
            _points.Clear();
            if (path == null)
                return 0;
            foreach (Transform child in path)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent(out WhipPoint point))
                    _points.Add(point);
            }
            return _points.Count;
        }

        /// <summary>
        /// 프레임에 해당하는 궤적 위치(닫힌 곡선). 점의 프레임은 하이어라키 순서대로 커지고, 마지막 점 다음은 loopFrames 뒤의 첫 점이다.
        /// 점 사이는 Catmull-Rom 곡선으로 이어 방향이 꺾이지 않게 한다. CollectPath 를 먼저 부른다.
        /// </summary>
        private Vector3 EvaluatePath(float frame)
        {
            int n = _points.Count;
            frame = Mathf.Repeat(frame, loopFrames);
            int k = n - 1;
            for (int i = 0; i < n; i++)
            {
                if (frame < _points[i].Frame)
                {
                    k = i - 1;
                    break;
                }
            }

            if (k < 0)
            {
                k = n - 1;
                frame += loopFrames;
            }

            float from = _points[k].Frame;
            float to = k + 1 < n ? _points[k + 1].Frame : _points[0].Frame + loopFrames;
            float span = to - from;
            float t = span > 1e-4f ? Mathf.Clamp01((frame - from) / span) : 0f;
            return CatmullRom(PathPoint(k - 1), PathPoint(k), PathPoint(k + 1), PathPoint(k + 2), t);
        }

        private Vector3 PathPoint(int index)
        {
            int n = _points.Count;
            return _points[((index % n) + n) % n].transform.position;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

#if UNITY_EDITOR
        /// <summary>씬 뷰에 궤적 점과 잇는 곡선, 점마다 프레임을 그린다.</summary>
        private void OnDrawGizmos()
        {
            if (CollectPath() == 0)
                return;
            Gizmos.color = new Color(0.3f, 0.7f, 1f);
            for (int i = 0; i < _points.Count; i++)
            {
                Vector3 p = _points[i].transform.position;
                Gizmos.DrawWireSphere(p, 0.03f);
                UnityEditor.Handles.Label(p + Vector3.up * 0.05f, $"{_points[i].name}  f{_points[i].Frame:0.#}");
            }
            if (_points.Count >= 2)
            {
                const int Steps = 64;
                Vector3 prev = EvaluatePath(0f);
                for (int s = 1; s <= Steps; s++)
                {
                    Vector3 p = EvaluatePath(loopFrames * s / Steps);
                    Gizmos.DrawLine(prev, p);
                    prev = p;
                }
            }
        }
#endif
    }
}
