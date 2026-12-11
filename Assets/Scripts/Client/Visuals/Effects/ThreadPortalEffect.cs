using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 실 관문(FX_ThreadPortal). 옮겨지는 유닛의 출발 칸과 도착 칸에 차원문(실타래 테두리 PortalRim + 반대쪽 너머를 비추는 창)을 하나씩 세운다.
    /// 유닛은 가라앉지 않고 입구로 걸어 들어가 출구에서 걸어 나온다(UnitView.BeginPortalWalk, 이 이펙트의 값을 쓴다).
    ///   - 세우는 자리: 두 문 모두 출발 → 도착 방향(+Z)을 본다. 입구는 출발 칸 안에서 도착 칸 쪽 가장자리, 출구는 도착 칸 안에서 출발 칸 쪽 가장자리다.
    ///     문(테두리 포함)이 칸 밖으로 나가지 않는 가장 바깥 자리다(edgeMargin 만큼 띄움). 방향마다 따로 처리하지 않고 한 계산으로 정해
    ///     직선은 경계 가까이, 대각선은 꼭짓점 쪽에서 문 폭만큼 안으로 들어온다. 바로 옆 칸이어도 두 문이 각자 칸 안에 선다.
    ///   - 창: 세우는 순간 한 번만 찍는다(실시간 아님). 입구 창은 출구 너머(+Z), 출구 창은 입구 뒤(-Z, 유닛이 오는 쪽)를 비춘다.
    ///     맵 씬(활성 씬)만 찍도록 다른 씬(경기 화면: 유닛, 이펙트, 칸 표시, 이 문)의 렌더러는 찍는 동안만 끈다.
    ///     카메라(snapshotCamera)는 프리팹에 꺼 둔 채로 두고(그림자/후처리/안티에일리어싱 끔), 찍을 때만 직접 렌더한다.
    ///     그림은 임시 렌더텍스처(세로 snapshotResolution, 가로는 창 비율만큼)에 찍어 렌더러별 프로퍼티(_PortalTex)로 넘기고 닫힐 때 돌려준다.
    ///   - 열고 닫기(opening, PortalOpening): 세우자마자 두 문이 동시에 열린다(솔기가 그어지고 → 벌어지며 테두리가 감기고 → 번쩍임).
    ///     유닛은 walkDelay 뒤 일반 이동 속도(BeginWalk 로 받음) × walkSpeedScale 로 걷고, 다 걸어 나온 뒤 closeHold 동안 열어 두었다가 열림을 거꾸로 돌려 닫고, 다 닫히면 문을 끈다.
    /// 상속한 가라앉기 시간(SinkDelay/SinkTime/RiseTime)은 쓰지 않는다.
    /// </summary>
    public sealed class ThreadPortalEffect : WarpEffect
    {
        private static readonly int PortalTexId = Shader.PropertyToID("_PortalTex");

        [Tooltip("입구 문(창, 테두리의 부모). 자리와 방향은 Place 가 정한다.")]
        [SerializeField] private Transform entry;
        [SerializeField] private Renderer entryView;
        [SerializeField] private PortalRim entryRim;
        [Tooltip("출구 문(창, 테두리의 부모). 창은 뒤에서 보므로 가로를 뒤집어(-X) 둔다.")]
        [SerializeField] private Transform exit;
        [SerializeField] private Renderer exitView;
        [Tooltip("창 그림을 찍는 카메라(꺼 둔 채). 그림자/후처리/안티에일리어싱은 카메라 설정에서 끈다.")]
        [SerializeField] private Camera snapshotCamera;

        [Tooltip("문 중심의 높이(칸 윗면 기준, m).")]
        [SerializeField] private float portalHeight = 0.6f;
        [Tooltip("문(테두리 포함)을 칸 경계에서 안으로 띄우는 거리(m).")]
        [SerializeField, Min(0f)] private float edgeMargin = 0.03f;
        [Tooltip("두 문을 열고 닫는 연출. 비우면 바로 보였다가 바로 사라진다.")]
        [SerializeField] private PortalOpening opening;
        [Tooltip("문이 선 뒤 유닛이 걷기 시작할 때까지의 시간(초). 열리는 연출(opening)이 끝난 뒤가 되게 한다.")]
        [SerializeField, Min(0f)] private float walkDelay = 1f;
        [Tooltip("문을 지나는 걷기 속도의 일반 이동 속도 대비 배율. 0.5 면 절반 속도.")]
        [SerializeField, Min(0.01f)] private float walkSpeedScale = 0.5f;
        [Tooltip("유닛이 다 걸어 나온 뒤 문을 닫기 시작할 때까지의 시간(초).")]
        [SerializeField, Min(0f)] private float closeHold = 0.5f;
        [Tooltip("문에 닿는 몸 자리의 발광 색(HDR).")]
        [SerializeField, ColorUsage(false, true)] private Color clipGlowColor = new Color(0.45f, 0.9f, 1.5f);
        [Tooltip("문에 닿는 몸 자리의 발광 폭(m).")]
        [SerializeField, Min(0f)] private float clipGlowWidth = 0.06f;
        [Tooltip("창 그림의 세로 픽셀 수. 가로는 창의 가로세로 비율만큼.")]
        [SerializeField, Min(16)] private int snapshotResolution = 256;

        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<Renderer> _found = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private RenderTexture _entryTexture;
        private RenderTexture _exitTexture;
        private float _elapsed;
        /// <summary>유닛이 걷는 거리(출구 뒤 → 도착 칸, m). Place 가 정한다.</summary>
        private float _walkDistance;
        private float _closeTime;
        private bool _closing;
        private bool _playing;

        public Vector3 EntryPosition => entry.position;
        public Vector3 ExitPosition => exit.position;
        public float WalkDelay => walkDelay;
        /// <summary>유닛이 문을 지나며 걷는 속도(m/초, 일반 이동 속도 × walkSpeedScale). BeginWalk 가 정한다.</summary>
        public float WalkSpeed { get; private set; }
        /// <summary>문이 선 뒤 유닛이 다 걸어 나올 때까지의 시간(초, walkDelay + 걷는 시간). BeginWalk 가 정한다(그 전에는 walkDelay).</summary>
        public float WalkTime { get; private set; }
        public Color ClipGlowColor => clipGlowColor;
        public float ClipGlowWidth => clipGlowWidth;

        protected override bool PlayParticlesOnSpawn => false;

        protected override bool IsFinished => !_playing;

        private void Awake()
        {
            if (snapshotCamera != null)
                snapshotCamera.enabled = false;
            SetOpen(false);
        }

        public override void Place(Vector3 caster, Vector3 from, Vector3 to)
        {
            Vector3 direction = to - from;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
                direction = Vector3.forward;
            direction.Normalize();

            Quaternion facing = Quaternion.LookRotation(direction);
            float inset = InsideEdge(direction, HalfWidth(), CellSize * 0.5f - edgeMargin);
            Vector3 lift = Vector3.up * portalHeight;
            transform.SetPositionAndRotation(from, facing);
            entry.SetPositionAndRotation(from + direction * inset + lift, facing);
            exit.SetPositionAndRotation(to - direction * inset + lift, facing);

            // 유닛은 출구 뒤(출발 자리 + 입구 → 출구)에서 도착 칸까지 걷는다(UnitView.BeginPortalWalk 와 같은 계산).
            Vector3 start = from + (exit.position - entry.position);
            _walkDistance = Mathf.Max(0f, Vector3.Dot(to - start, direction));
            WalkTime = walkDelay;
            _closeTime = WalkTime + closeHold;
            _elapsed = 0f;
            _closing = false;
            _playing = true;

            Capture();
            SetOpen(true);
            if (opening != null)
                opening.Play();
        }

        /// <summary>일반 이동 속도(moveSpeed, m/초)를 받아 걷는 속도(WalkSpeed)와 걷기 끝(WalkTime), 닫기 시작 시각을 정한다. Place 다음에 부른다.</summary>
        public void BeginWalk(float moveSpeed)
        {
            WalkSpeed = Mathf.Max(0.01f, moveSpeed * walkSpeedScale);
            WalkTime = walkDelay + _walkDistance / WalkSpeed;
            _closeTime = WalkTime + closeHold;
        }

        protected override void Update()
        {
            base.Update();
            if (!_playing)
                return;

            _elapsed += Time.deltaTime;
            if (!_closing && _elapsed >= _closeTime)
            {
                _closing = true;
                if (opening != null)
                    opening.Close();
            }

            if (_elapsed >= _closeTime + (opening != null ? opening.Duration : 0f))
                Close();
        }

        protected override void OnReleased()
        {
            Close();
        }

        private void OnDisable()
        {
            Close();
        }

        private void Close()
        {
            _playing = false;
            SetOpen(false);
            ReleaseTextures();
        }

        private void SetOpen(bool open)
        {
            if (entry != null)
                entry.gameObject.SetActive(open);
            if (exit != null)
                exit.gameObject.SetActive(open);
        }

        /// <summary>문의 가로 반폭(테두리가 가장 부풀었을 때 + 선 굵기 절반). 테두리가 없으면 창 가로 반폭.</summary>
        private float HalfWidth()
        {
            if (entryRim != null)
            {
                float line = entryRim.TryGetComponent(out LineRenderer renderer) ? renderer.widthMultiplier * 0.5f : 0f;
                return entryRim.MaxHalfWidth + line;
            }

            return entryView != null ? Mathf.Abs(entryView.transform.lossyScale.x) * 0.5f : 0f;
        }

        /// <summary>
        /// 칸 중심에서 direction 쪽으로 문을 얼마나 내보낼 수 있는지(m). 문은 direction 을 보고 서므로 가로(오른쪽 = direction 을 왼쪽으로 돌린 방향)로 halfWidth 만큼 퍼진다.
        /// 문 양 끝이 칸 중심에서 half 거리 안(정사각형)에 남는 가장 먼 자리다. 축마다 양 끝이 경계에 닿는 거리 중 가장 가까운 것.
        /// </summary>
        private static float InsideEdge(Vector3 direction, float halfWidth, float half)
        {
            Vector3 right = new Vector3(direction.z, 0f, -direction.x);
            float best = float.MaxValue;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 end = right * (halfWidth * side);
                best = Mathf.Min(best, AxisLimit(direction.x, end.x, half));
                best = Mathf.Min(best, AxisLimit(direction.z, end.z, half));
            }

            return Mathf.Max(0f, best);
        }

        /// <summary>한 축에서: offset + t × along 이 ±half 를 넘지 않는 가장 큰 t. 그 축으로 나아가지 않으면 제한 없음.</summary>
        private static float AxisLimit(float along, float offset, float half)
        {
            if (Mathf.Abs(along) < 1e-4f)
                return float.MaxValue;
            return (half - Mathf.Sign(along) * offset) / Mathf.Abs(along);
        }

        /// <summary>
        /// 두 창을 지금 모습으로 찍는다. 입구 창은 출구 자리에서 출구 앞(+Z)을, 출구 창은 입구 자리에서 입구 뒤(-Z)를 본다.
        /// 찍는 동안 맵 씬(활성 씬) 밖의 렌더러를 끈다(유닛, 이펙트, 칸 표시, 이 문).
        /// </summary>
        private void Capture()
        {
            ReleaseTextures();
            if (snapshotCamera == null)
                return;

            Camera main = Camera.main;
            if (main != null)
            {
                snapshotCamera.clearFlags = main.clearFlags;
                snapshotCamera.backgroundColor = main.backgroundColor;
                snapshotCamera.farClipPlane = main.farClipPlane;
            }

            HideOtherScenes();
            snapshotCamera.transform.SetPositionAndRotation(exit.position, Quaternion.LookRotation(exit.forward));
            _entryTexture = Shoot(entryView);
            snapshotCamera.transform.SetPositionAndRotation(entry.position, Quaternion.LookRotation(-entry.forward));
            _exitTexture = Shoot(exitView);
            RestoreHidden();
        }

        private RenderTexture Shoot(Renderer view)
        {
            if (view == null)
                return null;

            Vector3 size = view.transform.lossyScale;
            float aspect = Mathf.Abs(size.y) > 1e-4f ? Mathf.Abs(size.x / size.y) : 1f;
            int width = Mathf.Max(16, Mathf.RoundToInt(snapshotResolution * aspect));
            RenderTexture texture = RenderTexture.GetTemporary(width, snapshotResolution, 16, RenderTextureFormat.ARGB32);
            snapshotCamera.aspect = width / (float)snapshotResolution;
            snapshotCamera.targetTexture = texture;
            snapshotCamera.Render();
            snapshotCamera.targetTexture = null;

            _block ??= new MaterialPropertyBlock();
            view.GetPropertyBlock(_block);
            _block.SetTexture(PortalTexId, texture);
            view.SetPropertyBlock(_block);
            return texture;
        }

        private void HideOtherScenes()
        {
            _hidden.Clear();
            Scene map = SceneManager.GetActiveScene();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene == map || !scene.isLoaded)
                    continue;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    root.GetComponentsInChildren(false, _found);
                    foreach (Renderer renderer in _found)
                    {
                        if (!renderer.enabled)
                            continue;
                        renderer.enabled = false;
                        _hidden.Add(renderer);
                    }
                }
            }
        }

        private void RestoreHidden()
        {
            foreach (Renderer renderer in _hidden)
            {
                if (renderer != null)
                    renderer.enabled = true;
            }

            _hidden.Clear();
            _found.Clear();
        }

        private void ReleaseTextures()
        {
            if (_entryTexture != null)
                RenderTexture.ReleaseTemporary(_entryTexture);
            if (_exitTexture != null)
                RenderTexture.ReleaseTemporary(_exitTexture);
            _entryTexture = null;
            _exitTexture = null;
            if (entryView != null)
                entryView.SetPropertyBlock(null);
            if (exitView != null)
                exitView.SetPropertyBlock(null);
        }
    }
}
