using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 재봉사 기본 공격: 공격 프레임 launchFrame 에 바늘이 손을 떠나 궤적 점(WhipPoint)을 적힌 프레임에 지나며 날아가고, returnFrame 에 손으로 돌아온다.
    /// 몸체 루트 아래 동반 오브젝트(CharacterVisual.companions)로 붙인다. 바늘은 몸체의 CharacterHandRig 가 쥔 무기, 바늘귀는 무기 아래 eyeName 오브젝트다.
    ///   - 공격 프레임 = Animator 가 attackState 상태일 때 진행도 × attackFrames(30fps). 다른 상태면 바늘은 손에 있다.
    ///   - 궤적: 손을 떠난 자리 → path 아래 점들(하이어라키 순서) → 지금 손 자리. 점 사이는 Catmull-Rom 곡선으로 잇는다. 점은 몸체 기준이라 몸 방향을 따라 돈다.
    ///   - 맞는 점(hitPoint): 기본 공격이 맞는 자리를 받으면(AimAt) 그 점 대신 맞는 칸 쪽으로 hitStandoff 만큼 덜 간 자리(높이는 hitPoint 그대로)를 지난다.
    ///     대상이 1칸이든 2칸 대각선이든 바늘이 대상에 꽂히고, 몸을 돌아오는 나머지 점은 그대로다. 공격이 끝나면 받은 자리를 잊는다.
    ///     맞는 순간은 공격 클립의 Hit 이벤트(hitPoint 의 프레임)에 맞춘다. 피해와 명중 이펙트는 그때 BattlePresenter 가 보인다.
    ///   - 나는 동안 바늘 끝(tipAxis)이 날아가는 방향을 향한다. 떠날 때와 돌아올 때 orientBlendFrames 동안 손에 쥔 방향과 섞는다.
    ///   - 바늘은 손 소켓 아래 그대로 두고, Animator 가 손을 움직인 뒤(LateUpdate) 월드 위치/회전만 덮어쓴다. 손에 있을 때는 쥔 자세로 되돌린다.
    /// threads(MagicThread, 바늘귀에 꿰인 가닥들)의 startAnchor 를 바늘귀로 정한다. 나는 동안 실들이 바늘이 지나간 길을 밟아 따라오고(SetTrailing), 손에 돌아오면 다시 흐느적거린다.
    /// </summary>
    public sealed class NeedleFlight : MonoBehaviour, IAttackAim
    {
        [Tooltip("궤적 점(WhipPoint)들의 부모. 자식 점을 하이어라키 순서대로, 적힌 공격 프레임에 지난다.")]
        [SerializeField] private Transform path;
        [Tooltip("맞는 점(path 아래 점 하나). 기본 공격이 맞는 자리를 받으면 이 점 대신 그 자리 쪽을 지난다.")]
        [SerializeField] private WhipPoint hitPoint;
        [Tooltip("바늘에 달린 실들(바늘귀에 꿰인 가닥들). 바늘귀에서 나오게 하고, 나는 동안 지나간 길을 따라오게 한다. 비우면 손대지 않는다.")]
        [SerializeField] private MagicThread[] threads;
        [Tooltip("바늘 무기 아래 바늘귀 오브젝트 이름(실이 나오는 곳).")]
        [SerializeField] private string eyeName = "NeedleEye";
        [SerializeField] private string attackState = "Attack";
        [Tooltip("공격 클립 전체 프레임 수(30fps).")]
        [SerializeField, Min(1)] private int attackFrames = 33;
        [Tooltip("바늘이 손을 떠나는 공격 프레임.")]
        [SerializeField] private float launchFrame = 8f;
        [Tooltip("바늘이 손에 돌아오는 공격 프레임.")]
        [SerializeField] private float returnFrame = 30f;
        [Tooltip("바늘 루트 기준 바늘귀 → 바늘 끝 방향. 나는 동안 이 축이 날아가는 방향을 향한다.")]
        [SerializeField] private Vector3 tipAxis = Vector3.up;
        [Tooltip("떠날 때와 돌아올 때 쥔 방향과 나는 방향을 섞는 프레임 수.")]
        [SerializeField, Min(0f)] private float orientBlendFrames = 3f;
        [Tooltip("맞는 칸 가운데에서 공격자 쪽으로 덜 가는 거리(m). 바늘이 피격자 몸 겉에 꽂히게 한다.")]
        [SerializeField, Min(0f)] private float hitStandoff = 0.32f;

        private Animator _animator;
        private Transform _needle;
        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private bool _flying;
        private bool _attacking;
        private Vector3? _target;
        private Vector3 _launchPosition;
        private readonly List<WhipPoint> _points = new List<WhipPoint>();
        private readonly List<float> _knotFrames = new List<float>();
        private readonly List<Vector3> _knots = new List<Vector3>();

        private void Awake()
        {
            // 바늘귀는 사본 몸체의 실이 상태를 가져오기(MagicThread.CopyFrom) 전에 정해 둔다.
            Transform body = transform.parent != null ? transform.parent : transform;
            var rig = body.GetComponentInChildren<CharacterHandRig>(true);
            _animator = rig != null ? rig.GetComponent<Animator>() : body.GetComponentInChildren<Animator>(true);
            _needle = rig != null && rig.Weapon != null ? rig.Weapon.transform : null;
            Transform eye = _needle != null ? FindDeep(_needle, eyeName) : null;
            if (eye != null && threads != null)
            {
                foreach (MagicThread thread in threads)
                {
                    if (thread != null)
                        thread.startAnchor = eye;
                }
            }
        }

        private void Start()
        {
            // CharacterHandRig 가 바늘을 손 소켓에 붙인 뒤의 쥔 자세.
            if (_needle == null)
                return;
            _restLocalPosition = _needle.localPosition;
            _restLocalRotation = _needle.localRotation;
        }

        public void AimAt(Vector3 target)
        {
            _target = target;
        }

        private void LateUpdate()
        {
            if (_needle == null)
                return;

            _needle.localPosition = _restLocalPosition;
            _needle.localRotation = _restLocalRotation;
            bool attacking = TryGetAttackFrame(out float frame);
            if (_attacking && !attacking)
                _target = null;
            _attacking = attacking;
            if (!attacking || frame < launchFrame || frame >= returnFrame)
            {
                _flying = false;
                SetTrailing(false);
                return;
            }

            Vector3 hand = _needle.position;
            Quaternion held = _needle.rotation;
            if (!_flying)
            {
                _flying = true;
                _launchPosition = hand;
                SetTrailing(true);
            }

            BuildKnots(_launchPosition, hand);
            Vector3 position = Evaluate(frame);
            Vector3 ahead = Evaluate(frame + 0.5f) - Evaluate(frame - 0.5f);
            Quaternion fly = ahead.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(ahead) * Quaternion.FromToRotation(tipAxis, Vector3.forward) : held;
            float weight = orientBlendFrames > 0f ? Mathf.Clamp01(Mathf.Min(frame - launchFrame, returnFrame - frame) / orientBlendFrames) : 1f;
            _needle.SetPositionAndRotation(position, Quaternion.Slerp(held, fly, weight));
        }

        private void SetTrailing(bool trailing)
        {
            if (threads == null)
                return;
            foreach (MagicThread thread in threads)
            {
                if (thread != null)
                    thread.SetTrailing(trailing);
            }
        }

        /// <summary>Animator 가 공격 상태(attackState)면 지금 공격 프레임(30fps 기준).</summary>
        private bool TryGetAttackFrame(out float frame)
        {
            frame = 0f;
            if (_animator == null || _animator.runtimeAnimatorController == null)
                return false;
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName(attackState))
                return false;
            frame = (state.normalizedTime % 1f) * attackFrames;
            return true;
        }

        /// <summary>궤적 마디: 떠난 자리(launchFrame) → path 아래 점들(맞는 점은 받은 자리로) → 돌아올 손 자리(returnFrame).</summary>
        private void BuildKnots(Vector3 from, Vector3 to)
        {
            _knotFrames.Clear();
            _knots.Clear();
            _knotFrames.Add(launchFrame);
            _knots.Add(from);
            _points.Clear();
            if (path != null)
            {
                foreach (Transform child in path)
                {
                    if (child.gameObject.activeSelf && child.TryGetComponent(out WhipPoint point))
                        _points.Add(point);
                }
            }

            foreach (WhipPoint point in _points)
            {
                _knotFrames.Add(point.Frame);
                _knots.Add(point == hitPoint && _target.HasValue ? AimedHitPosition(point.transform.position) : point.transform.position);
            }

            _knotFrames.Add(returnFrame);
            _knots.Add(to);
        }

        /// <summary>받은 맞는 자리(칸 가운데)에서 공격자 쪽으로 hitStandoff 만큼 덜 간 자리. 높이는 원래 맞는 점 높이.</summary>
        private Vector3 AimedHitPosition(Vector3 authored)
        {
            Vector3 target = _target.Value;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            Vector3 point = flat.sqrMagnitude > hitStandoff * hitStandoff ? target - flat.normalized * hitStandoff : target;
            point.y = authored.y;
            return point;
        }

        /// <summary>프레임에 해당하는 궤적 위치. 마디 사이는 Catmull-Rom 곡선(처음/끝 마디는 한 번 더 쓴다). BuildKnots 를 먼저 부른다.</summary>
        private Vector3 Evaluate(float frame)
        {
            int last = _knots.Count - 1;
            int i = 0;
            while (i < last - 1 && frame >= _knotFrames[i + 1])
                i++;
            float span = _knotFrames[i + 1] - _knotFrames[i];
            float t = span > 1e-4f ? Mathf.Clamp01((frame - _knotFrames[i]) / span) : 1f;
            return CatmullRom(_knots[Mathf.Max(i - 1, 0)], _knots[i], _knots[i + 1], _knots[Mathf.Min(i + 2, last)], t);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }

            return null;
        }

#if UNITY_EDITOR
        /// <summary>씬 뷰에 궤적 점(프레임 표시)과 바늘이 날 곡선을 그린다. 떠나는 자리와 돌아올 자리는 지금 바늘(없으면 이 오브젝트) 위치로 본다.</summary>
        private void OnDrawGizmos()
        {
            if (path == null)
                return;
            Vector3 hand = _needle != null ? (_flying ? _launchPosition : _needle.position) : transform.position + Vector3.up * 0.8f;
            BuildKnots(hand, hand);
            Gizmos.color = new Color(0.3f, 0.7f, 1f);
            foreach (WhipPoint point in _points)
            {
                Vector3 p = point.transform.position;
                Gizmos.DrawWireSphere(p, 0.03f);
                UnityEditor.Handles.Label(p + Vector3.up * 0.05f, $"{point.name}  f{point.Frame:0.#}");
            }

            const int Steps = 64;
            Vector3 prev = Evaluate(launchFrame);
            for (int s = 1; s <= Steps; s++)
            {
                Vector3 p = Evaluate(Mathf.Lerp(launchFrame, returnFrame, s / (float)Steps));
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
        }
#endif
    }
}
