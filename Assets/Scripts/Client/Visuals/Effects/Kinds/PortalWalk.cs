using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>워프 문을 걸어서 지나는 길과 시간(WarpEffect.BeginWalk). 유닛 뷰가 이것대로 입구로 걸어 들어가 출구에서 걸어 나온다.</summary>
    public readonly struct PortalWalk
    {
        public PortalWalk(Vector3 entry, Vector3 exit, float delay, float speed, float duration, Color clipGlowColor, float clipGlowWidth)
        {
            Entry = entry;
            Exit = exit;
            Delay = delay;
            Speed = speed;
            Duration = duration;
            ClipGlowColor = clipGlowColor;
            ClipGlowWidth = clipGlowWidth;
        }

        /// <summary>입구 문 위치(월드).</summary>
        public Vector3 Entry { get; }

        /// <summary>출구 문 위치(월드).</summary>
        public Vector3 Exit { get; }

        /// <summary>걷기 시작까지 기다리는 시간(초).</summary>
        public float Delay { get; }

        /// <summary>걷는 속도(m/초).</summary>
        public float Speed { get; }

        /// <summary>기다림을 포함해 다 걸어 나오기까지의 시간(초).</summary>
        public float Duration { get; }

        /// <summary>문을 지나는 동안 몸을 자르는 면의 빛 색과 두께.</summary>
        public Color ClipGlowColor { get; }

        public float ClipGlowWidth { get; }
    }
}
