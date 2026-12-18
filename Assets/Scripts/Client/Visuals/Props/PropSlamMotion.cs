using System;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 소품을 들어 올렸다가 내려찍는 움직임(석상의 창 등): target 의 로컬 Y 만 restY → raisedY → (멈춤) → restY 로 옮긴다.
    ///   - 팔은 TwoBoneHandIK 가 소품의 손잡이 지점을 따라가게 해서 같이 움직인다.
    ///   - Play(onImpact): 내려찍어 restY 에 닿는 순간 onImpact 를 부른다(이펙트/흔들림 연결용).
    ///   - 에디터에서는 컨텍스트 메뉴 Play 로 플레이 모드 없이 미리 본다(자식 TwoBoneHandIK 도 같이 푼다).
    ///   - loop 를 켜면 확인용으로 계속 반복한다(플레이 모드, 에디터 둘 다). 끄면 평소 높이에서 멈춘다.
    /// </summary>
    public class PropSlamMotion : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [Tooltip("확인용 반복. 켜 두면 플레이 모드와 에디터에서 계속 반복한다(에디터에서 켠 채로 씬을 저장하면 그 순간 높이가 저장되니 끄고 저장).")]
        [SerializeField] private bool loop;
        [Tooltip("반복할 때 내려찍은 뒤 다시 올리기까지 쉬는 시간(초).")]
        [SerializeField, Min(0f)] private float loopInterval = 0.6f;
        [Tooltip("평소이자 내려찍은 높이(target 로컬 Y).")]
        [SerializeField] private float restY = -0.123f;
        [Tooltip("들어 올린 높이(target 로컬 Y).")]
        [SerializeField] private float raisedY = 0.045f;
        [SerializeField, Min(0.01f)] private float raiseDuration = 0.5f;
        [SerializeField, Min(0f)] private float holdDuration = 0.15f;
        [SerializeField, Min(0.01f)] private float slamDuration = 0.1f;
        [Tooltip("올리기 진행(0~1) → 올라간 비율(0~1).")]
        [SerializeField] private AnimationCurve raiseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("찍기 진행(0~1) → 내려간 비율(0~1). 끝으로 갈수록 빨라지게 둔다.")]
        [SerializeField] private AnimationCurve slamCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2.5f, 0f));

        private float _elapsed = -1f;
        private float _idle;
        private Action _onImpact;

        /// <summary>재생 길이 = 내려찍어 닿는 시점.</summary>
        public float Duration => raiseDuration + holdDuration + slamDuration;
        public bool IsPlaying => _elapsed >= 0f;

        /// <summary>처음(restY)부터 다시 재생한다. 내려찍어 닿는 순간 onImpact 를 부른다.</summary>
        public void Play(Action onImpact = null)
        {
            _onImpact = onImpact;
            _elapsed = 0f;
            Apply(0f);
        }

        /// <summary>재생 시작부터 time 초 지난 시점의 높이(target 로컬 Y).</summary>
        public float Evaluate(float time)
        {
            if (time < raiseDuration)
                return Mathf.LerpUnclamped(restY, raisedY, raiseCurve.Evaluate(time / raiseDuration));
            time -= raiseDuration;
            if (time < holdDuration)
                return raisedY;
            time -= holdDuration;
            return Mathf.LerpUnclamped(raisedY, restY, slamCurve.Evaluate(Mathf.Clamp01(time / slamDuration)));
        }

        private void Update()
        {
            if (_elapsed < 0f)
            {
                if (!loop)
                    return;
                _idle += Time.deltaTime;
                if (_idle >= loopInterval)
                    Play();
                return;
            }

            _elapsed += Time.deltaTime;
            if (_elapsed < Duration)
            {
                Apply(_elapsed);
                return;
            }

            Apply(Duration);
            _elapsed = -1f;
            _idle = 0f;
            Action onImpact = _onImpact;
            _onImpact = null;
            onImpact?.Invoke();
        }

        private void Apply(float time)
        {
            if (target == null)
                return;
            Vector3 position = target.localPosition;
            position.y = Evaluate(time);
            target.localPosition = position;
        }

#if UNITY_EDITOR
        private double _previewStart;
        private bool _previewing;

        [ContextMenu("Play")]
        private void PlayFromMenu()
        {
            if (Application.isPlaying)
            {
                Play();
                return;
            }
            StartPreview();
        }

        /// <summary>에디터에서 loop 를 켜면(씬을 열 때 켜져 있어도) 미리보기 반복을 시작한다.</summary>
        private void OnValidate()
        {
            if (loop && !_previewing && !Application.isPlaying)
                StartPreview();
        }

        private void StartPreview()
        {
            _previewStart = UnityEditor.EditorApplication.timeSinceStartup;
            _previewing = true;
            UnityEditor.EditorApplication.update -= PreviewTick;
            UnityEditor.EditorApplication.update += PreviewTick;
        }

        /// <summary>
        /// 에디터 미리보기: 시간에 맞춰 높이를 옮기고 자식 TwoBoneHandIK 를 바로 풀어 팔이 따라오게 한다.
        /// 에디터가 백그라운드에 있으면 플레이어 루프(LateUpdate)가 돌지 않아서 직접 부른다.
        /// loop 가 켜져 있으면 반복하고, 꺼지면 평소 높이에 두고 멈춘다.
        /// </summary>
        private void PreviewTick()
        {
            if (this == null || target == null || Application.isPlaying)
            {
                UnityEditor.EditorApplication.update -= PreviewTick;
                _previewing = false;
                return;
            }
            float time = (float)(UnityEditor.EditorApplication.timeSinceStartup - _previewStart);
            if (loop)
                time %= Duration + loopInterval;
            Apply(Mathf.Min(time, Duration));
            foreach (TwoBoneHandIK ik in GetComponentsInChildren<TwoBoneHandIK>())
            {
                if (ik.isActiveAndEnabled)
                    ik.Apply();
            }
            UnityEditor.SceneView.RepaintAll();
            if (!loop && time >= Duration)
            {
                UnityEditor.EditorApplication.update -= PreviewTick;
                _previewing = false;
            }
        }
#endif
    }
}
