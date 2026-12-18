using System.Collections.Generic;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 연속 베기 순간이동 연출 타이밍(초). 출발(MoveStart)에 노이즈로 사라지고, 대상마다 그 대상 위로 순간이동해 잠깐 보였다가 다시 사라지고,
    /// 마지막에 착지 칸으로 순간이동해 착지(Land)에 맞춰 나타난다. 대상 위 등장은 사라진 뒤 ~ 착지 등장 전 구간에 고르게 나눈다.
    /// </summary>
    [System.Serializable]
    public class ChainBlinkTiming
    {
        [Tooltip("끄면 노이즈 없이 보인 채로 순간이동만 한다.")]
        public bool enabled = true;

        [Tooltip("출발(MoveStart)에서 사라지기 시작하는 시점 차이. 음수면 출발 전부터.")]
        public float vanishOffset = 0f;
        [Tooltip("사라지거나 나타나는 데 걸리는 시간. 출발·대상 위·착지 모두 같다(착지 시점에 다 나타난다).")]
        [Min(0.01f)] public float blinkTime = 0.2f;

        [Tooltip("대상 위에서 다 나타난 채로 머무는 시간. 대상 간격에 안 들어가면 겹치지 않게 줄인다.")]
        [Min(0.01f)] public float flashHoldTime = 0.15f;
        [Tooltip("대상 위로 나타날 때 대상 칸 윗면에서 띄우는 높이.")]
        public float targetHeight = 0f;

        [Tooltip("착지(Land) 뒤에도 몸 연기를 뿜는 시간(초). 연속 베기 연출(chainStrikeEffect)이 있을 때만.")]
        [Min(0f)] public float smokeTail = 0.3f;
    }

    // 연속 베기 연출: 대상 위들을 거쳐 착지 칸으로 순간이동하며 사라졌다 나타나기(타이밍은 ChainBlinkTiming).
    public partial class UnitsView
    {
        /// <summary>순간이동 경로를 찍는 시간 간격(초). 자리는 이 간격 안에서 넘어간다(그동안은 숨어 있다).</summary>
        private const float BlinkPathStep = 0.01f;

        /// <summary>진행 중인 연속 베기 연출(Clear 때 끝낸다).</summary>
        private readonly List<ChainStrikeEffect> _chainEffects = new List<ChainStrikeEffect>();

        /// <summary>
        /// 연속 베기 순간이동 연출(chainBlink 타이밍). Sync 전에 호출한다. 시간은 모두 지금부터(초).
        /// start(MoveStart)에 노이즈로 사라지고, targets 마다 그 칸 위로 순간이동해 잠깐 보였다가 다시 사라지고,
        /// landing 칸으로 순간이동해 land(Land)에 다 나타난다. 몸 방향과 모션은 그대로다.
        /// 자리는 숨어 있는 동안에만 바꾼다(BeginMove 경로를 일정한 간격으로 찍고, 바뀌는 곳은 한 간격 안에서 넘어간다).
        /// 대상마다 보이는 구간의 가운데 시간(피해 숫자 시점)을 돌려준다. 뷰가 없으면 빈 목록.
        /// effect(연속 베기 연출)가 있으면 사라질 때/나타날 때 펑을 터뜨리고, 보이는 동안만 몸 연기를 뿜고, 대상 위에 나타날 때 베기를 그린다.
        /// 착지로 다 나타난 뒤 chainBlink.smokeTail 만큼 지나면 끝낸다.
        /// </summary>
        public List<float> PlayChainBlinkStrike(int unitId, IReadOnlyList<Position> targets, Position landing, float start, float land, ChainStrikeEffect effect = null)
        {
            var flashTimes = new List<float>();
            if (_coordinates == null || !TryGetView(unitId, out UnitView view))
            {
                if (effect != null)
                    effect.Finish();
                return flashTimes;
            }

            // 다 사라진 뒤 ~ 착지 등장 전 구간을 대상 수 + 1 로 나눠 대상 위 등장을 고르게 놓는다.
            // 머무는 시간은 나타남 + 머묾 + 사라짐이 대상 간격 안에 들어가게 줄인다.
            float blink = chainBlink.blinkTime;
            float vanishStart = start + chainBlink.vanishOffset;
            float hidden = vanishStart + blink;
            float landAppear = Mathf.Max(hidden, land - blink);
            float spacing = (landAppear - hidden) / (targets.Count + 1);
            float hold = Mathf.Max(0.01f, Mathf.Min(chainBlink.flashHoldTime, spacing - blink * 2f));
            float visible = blink + hold;

            // Cut: 대상 위에 나타날 때 베기를 그릴 대상 칸(뷰 부모 기준). 착지 등장은 없음.
            var steps = new List<BlinkStep> { new BlinkStep(vanishStart, true, blink, null) };
            var spots = new List<(float Time, Vector3 Position)>();
            Vector3 lift = Vector3.up * chainBlink.targetHeight;
            for (int i = 0; i < targets.Count; i++)
            {
                float center = hidden + spacing * (i + 1);
                float appear = center - (visible + blink) * 0.5f;
                Vector3 cell = _coordinates.ToWorld(targets[i]);
                flashTimes.Add(center);
                spots.Add((appear, cell + lift));
                steps.Add(new BlinkStep(appear, false, blink, cell));
                steps.Add(new BlinkStep(appear + visible, true, blink, null));
            }
            spots.Add((landAppear, _coordinates.ToWorld(landing)));
            steps.Add(new BlinkStep(landAppear, false, blink, null));

            float duration = Mathf.Max(land, BlinkPathStep);
            int count = Mathf.CeilToInt(duration / BlinkPathStep);
            Vector3 current = view.transform.localPosition;
            int next = 0;
            _movePoints.Clear();
            for (int k = 1; k <= count; k++)
            {
                float time = duration * k / count;
                while (next < spots.Count && spots[next].Time <= time)
                    current = spots[next++].Position;
                _movePoints.Add(current);
            }

            view.BeginMove(_movePoints, duration, easeOut: false);
            if (chainBlink.enabled || effect != null)
            {
                if (effect != null)
                    _chainEffects.Add(effect);
                StartCoroutine(RunBlinkSteps(view, steps, effect, land + chainBlink.smokeTail));
            }
            return flashTimes;
        }

        /// <summary>순간이동 한 단계: 시간(지금부터), 사라짐/나타남, 걸리는 시간, 나타날 때 베기를 그릴 대상 칸(뷰 부모 기준, 없으면 null).</summary>
        private readonly struct BlinkStep
        {
            public readonly float Time;
            public readonly bool Vanish;
            public readonly float Duration;
            public readonly Vector3? Cut;

            public BlinkStep(float time, bool vanish, float duration, Vector3? cut)
            {
                Time = time;
                Vanish = vanish;
                Duration = duration;
                Cut = cut;
            }
        }

        /// <summary>
        /// 사라짐/나타남을 차례로 건다(chainBlink.enabled 일 때). 사라지기 시작하면 다음에 나타날 때까지 무기 궤적을 끈다
        /// (궤적은 몸과 따로 그려져 숨어 있는 동안의 휘두름과 순간이동 자리 바뀜이 허공에 남는다).
        /// effect 가 있으면 단계마다 펑/몸 연기/베기를 부르고, end 에 끝낸다.
        /// </summary>
        private System.Collections.IEnumerator RunBlinkSteps(UnitView view, List<BlinkStep> steps, ChainStrikeEffect effect, float end)
        {
            float elapsed = 0f;
            for (int i = 0; i < steps.Count; i++)
            {
                BlinkStep step = steps[i];
                while (elapsed < step.Time)
                {
                    yield return null;
                    elapsed += Time.deltaTime;
                }

                if (view == null)
                    break;
                if (step.Vanish)
                {
                    if (effect != null)
                    {
                        effect.Puff();
                        effect.SetSmoke(false);
                    }
                    if (chainBlink.enabled)
                        view.BlinkOut(step.Duration);
                    float appear = i + 1 < steps.Count ? steps[i + 1].Time : step.Time + step.Duration;
                    view.SuppressWeaponTrails(appear - step.Time + BlinkPathStep * 2f);
                }
                else
                {
                    if (chainBlink.enabled)
                        view.BlinkIn(step.Duration);
                    if (effect != null)
                    {
                        effect.Puff();
                        effect.SetSmoke(true);
                        if (step.Cut.HasValue)
                        {
                            Transform space = view.transform.parent;
                            effect.Cut(space != null ? space.TransformPoint(step.Cut.Value) : step.Cut.Value);
                        }
                    }
                }
            }

            if (effect != null)
            {
                while (elapsed < end && view != null)
                {
                    yield return null;
                    elapsed += Time.deltaTime;
                }
                effect.Finish();
                _chainEffects.Remove(effect);
            }
        }
    }
}
