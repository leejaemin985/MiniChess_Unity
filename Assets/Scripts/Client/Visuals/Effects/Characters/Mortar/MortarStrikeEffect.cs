using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 박격포 착탄(FX_MortarStrike). 범위 중심 위 shellHeight 에서 포탄(shell)이 shellSpeed 로 곧장 떨어지고, 바닥에 닿는 순간 중심 큰 폭발 + 범위 각 칸 작은 불꽃이 터진다.
    /// 포탄은 발사(MortarLaunchEffect)와 같은 모양과 속도로 둬서 쏘아 올린 탄이 그대로 떨어지는 것처럼 보이게 한다. 포탄이 없으면 꺼내자마자 터진다.
    /// </summary>
    public sealed class MortarStrikeEffect : StrikeEffect
    {
        [Tooltip("떨어지는 포탄(하위 파티클과 궤적). +Z 가 날아가는 방향이고, 떨어뜨릴 때 아래를 보게 돌린다. 비우면 바로 터진다.")]
        [SerializeField] private Transform shell;
        [Tooltip("포탄이 떨어지기 시작하는 높이(범위 중심 위, 월드 단위).")]
        [SerializeField, Min(0f)] private float shellHeight = 8f;
        [Tooltip("포탄이 떨어지는 속도(월드 단위/초). 발사 포탄과 같게 둔다.")]
        [SerializeField, Min(0.1f)] private float shellSpeed = 30f;
        [Tooltip("중심 큰 폭발의 루트(하위 파티클 포함). 착탄 때 재생한다.")]
        [SerializeField] private ParticleSystem explosion;
        [Tooltip("칸별 작은 불꽃. World 시뮬레이션, 자체 방출 없음. 착탄 때 각 칸 위치에서 직접 방출한다.")]
        [SerializeField] private ParticleSystem cellBurst;
        [Tooltip("칸 하나에서 방출하는 불꽃 입자 수.")]
        [SerializeField, Min(1)] private int cellBurstCount = 14;

        private readonly List<Vector3> _cells = new List<Vector3>();
        private ParticleSystem[] _shellParticles;
        private TrailRenderer[] _shellTrails;
        private float _shellLeft = -1f;
        private bool _impactPending;

        /// <summary>포탄이 바닥에 닿기까지(높이 ÷ 속도). 포탄이 없으면 바로 터진다.</summary>
        public override float ImpactDelay => shell != null ? shellHeight / shellSpeed : 0f;

        protected override bool PlayParticlesOnSpawn => false;

        protected override bool IsFinished => !_impactPending && !IsAnyParticleAlive();

        private void Awake()
        {
            if (shell == null)
                return;

            _shellParticles = shell.GetComponentsInChildren<ParticleSystem>(true);
            _shellTrails = shell.GetComponentsInChildren<TrailRenderer>(true);
        }

        protected override void OnSpawned()
        {
            _impactPending = true;
            _shellLeft = -1f;
            SetTrailsEmitting(false);
        }

        protected override void OnPlaced(IReadOnlyList<Vector3> cells)
        {
            _cells.Clear();
            if (cells != null)
                _cells.AddRange(cells);

            if (shell != null)
                DropShell();
        }

        protected override void OnReleased()
        {
            _impactPending = false;
            _shellLeft = -1f;
            SetTrailsEmitting(false);
        }

        protected override void Update()
        {
            if (_impactPending)
            {
                if (_shellLeft >= 0f)
                    FallShell();
                else
                    Impact();
            }

            base.Update();
        }

        /// <summary>포탄을 범위 중심 위 shellHeight 로 옮겨 아래를 보게 하고 떨어뜨리기 시작한다.</summary>
        private void DropShell()
        {
            // 끈 채로 옮겨야 거리 비례 방출과 궤적이 이전 자리부터 선을 긋지 않는다.
            shell.gameObject.SetActive(false);
            shell.SetPositionAndRotation(transform.position + Vector3.up * shellHeight, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            shell.gameObject.SetActive(true);
            foreach (TrailRenderer trail in _shellTrails)
                trail.Clear();
            SetTrailsEmitting(true);
            foreach (ParticleSystem particle in _shellParticles)
            {
                particle.Clear(false);
                particle.Play(false);
            }

            _shellLeft = shellHeight;
        }

        /// <summary>포탄을 아래로 옮기고, 바닥(범위 중심 높이)에 닿으면 방출과 궤적을 멈추고 터뜨린다.</summary>
        private void FallShell()
        {
            float step = Mathf.Min(shellSpeed * Time.deltaTime, _shellLeft);
            shell.position += shell.forward * step;
            _shellLeft -= step;
            if (_shellLeft > 0f)
                return;

            _shellLeft = -1f;
            foreach (ParticleSystem particle in _shellParticles)
                particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            SetTrailsEmitting(false);
            Impact();
        }

        private void Impact()
        {
            _impactPending = false;
            if (explosion != null)
                explosion.Play(true);

            if (cellBurst == null)
                return;

            cellBurst.Play(false);
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            foreach (Vector3 cell in _cells)
            {
                emit.position = cell;
                cellBurst.Emit(emit, cellBurstCount);
            }
        }

        private void SetTrailsEmitting(bool emitting)
        {
            if (_shellTrails == null)
                return;

            foreach (TrailRenderer trail in _shellTrails)
                trail.emitting = emitting;
        }
    }
}
