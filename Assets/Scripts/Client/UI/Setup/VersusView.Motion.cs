using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    // 등장 연출: 띠와 카드가 양옆에서 들어오고(위는 왼쪽, 아래는 오른쪽) → VS 가 번쩍이며 찍히고 → 스펠이 드러나고 → 넘어가기 버튼이 나온다.
    // 프리팹의 자리가 도착한 자리다. 시간이 다 되기 전에 넘어가도 된다.
    public partial class VersusView
    {
        [Serializable]
        private struct Motion
        {
            [Tooltip("띠와 카드가 옆에서 들어오는 거리(UI 단위).")]
            public float slideDistance;
            [Tooltip("띠나 카드 하나가 들어오는 시간(초).")]
            public float slideTime;
            [Tooltip("첫 카드가 출발하는 때(초).")]
            public float cardStart;
            [Tooltip("다음 카드가 출발하는 간격(초).")]
            public float cardInterval;
            [Tooltip("VS 가 찍히는 때(초).")]
            public float markStart;
            public float markTime;
            [Tooltip("VS 가 찍히기 전 크기(배).")]
            public float markScale;
            [Tooltip("번쩍임의 가장 밝은 불투명도와 사라지는 시간(초).")]
            [Range(0f, 1f)] public float flashAlpha;
            public float flashTime;
            [Tooltip("스펠이 드러나는 때(초).")]
            public float spellStart;
            public float spellTime;
            [Tooltip("넘어가기 버튼이 나오는 때(초).")]
            public float nextStart;
        }

        [Header("Motion")]
        [SerializeField] private RectTransform mark;
        [Tooltip("VS 양옆의 선 등 VS 와 함께 나타나는 것.")]
        [SerializeField] private RectTransform[] markLines;
        [Tooltip("VS 가 찍힐 때 화면을 덮는 번쩍임.")]
        [SerializeField] private Graphic flash;
        [SerializeField] private Motion motion = new Motion
        {
            slideDistance = 900f, slideTime = 0.38f, cardStart = 0.12f, cardInterval = 0.12f,
            markStart = 0.92f, markTime = 0.2f, markScale = 2.4f, flashAlpha = 0.14f, flashTime = 0.35f,
            spellStart = 1.35f, spellTime = 0.3f, nextStart = 1.75f,
        };

        /// <summary>움직이는 것 하나: 시작 때의 어긋남과 크기에서 프리팹의 자리와 크기로 돌아온다.</summary>
        private sealed class Entrance
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Vector2 Rest;
            public Vector2 Offset;
            public float FromScale;
            public float Start;
            public float Duration;

            public void Apply(float time)
            {
                float progress = Duration > 0f ? Mathf.Clamp01((time - Start) / Duration) : 1f;
                float eased = Ease.OutCubic(progress);
                Rect.anchoredPosition = Rest + Offset * (1f - eased);
                Rect.localScale = Vector3.one * Mathf.Lerp(FromScale, 1f, eased);
                Group.alpha = Mathf.Clamp01(progress * 2f);
            }
        }

        private readonly List<Entrance> _entrances = new List<Entrance>();

        private void BuildMotion()
        {
            AddSquad(top, -1f);
            AddSquad(bottom, 1f);

            Add(mark, Vector2.zero, motion.markScale, motion.markStart, motion.markTime);
            foreach (RectTransform line in markLines)
                Add(line, Vector2.zero, 1f, motion.markStart + motion.markTime, motion.markTime);
            Add((RectTransform)nextButton.transform, Vector2.zero, 1f, motion.nextStart, motion.slideTime);
        }

        /// <param name="side">들어오는 쪽(-1 왼쪽, 1 오른쪽).</param>
        private void AddSquad(SquadPanel squad, float side)
        {
            Vector2 offset = new Vector2(side * motion.slideDistance, 0f);
            Add(squad.banner, offset, 1f, 0f, motion.slideTime);
            for (int i = 0; i < squad.cards.Length; i++)
            {
                // 들어온 쪽에서 먼 카드부터 와야 이미 선 카드를 지나치지 않는다.
                int order = side < 0f ? squad.cards.Length - 1 - i : i;
                Add((RectTransform)squad.cards[i].transform, offset, 1f, motion.cardStart + order * motion.cardInterval, motion.slideTime);
            }

            Add((RectTransform)squad.spell.transform, Vector2.zero, 1.35f, motion.spellStart, motion.spellTime);
        }

        private void Add(RectTransform target, Vector2 offset, float fromScale, float start, float duration)
        {
            if (!target.TryGetComponent(out CanvasGroup group))
                group = target.gameObject.AddComponent<CanvasGroup>();
            _entrances.Add(new Entrance
            {
                Rect = target, Group = group, Rest = target.anchoredPosition, Offset = offset,
                FromScale = fromScale, Start = start, Duration = duration,
            });
        }

        /// <summary>화면이 열리고 time 초가 지난 모습으로 맞춘다.</summary>
        private void ApplyMotion(float time)
        {
            foreach (Entrance entrance in _entrances)
                entrance.Apply(time);

            // VS 가 다 찍힌 순간 가장 밝고 바로 사라진다.
            float since = time - motion.markStart - motion.markTime;
            float left = since < 0f || motion.flashTime <= 0f ? 0f : Mathf.Clamp01(1f - since / motion.flashTime);
            Color color = flash.color;
            color.a = motion.flashAlpha * left * left;
            flash.color = color;
            flash.enabled = color.a > 0f;
        }
    }
}
