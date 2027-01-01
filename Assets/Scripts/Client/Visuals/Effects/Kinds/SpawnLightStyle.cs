using System;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 스폰할 때 몸체가 빛나는 모습과 시간(초, 스폰 시작부터). 값은 FX_SpawnLight 프리팹에서 조정하고, 몸체(UnitBody.Spawn)가 그대로 따른다.
    /// 순서: fillStart 까지 숨음 → fillTime 동안 흰 조각이 몸을 채움 → holdTime 동안 온몸이 빛남 → revealTime 동안 세로줄로 걷히며 원래 모습.
    /// </summary>
    [Serializable]
    public class SpawnLightStyle
    {
        [Header("Time (s)")]
        [Tooltip("흰 조각이 몸을 채우기 시작하는 시각. 줄기가 대부분 꽂힌 뒤.")]
        [Min(0f)] public float fillStart = 0.17f;
        [Min(0.01f)] public float fillTime = 0.11f;
        [Min(0f)] public float holdTime = 0.15f;
        [Min(0.01f)] public float revealTime = 0.12f;

        [Header("Look")]
        public Color lightColor = new Color(0.9f, 0.95f, 1f);
        [Tooltip("빛이 생기는 순간의 밝기. 1 을 넘는 만큼 번진다(게임 번짐 세기 1 기준).")]
        [Min(0f)] public float startIntensity = 7f;
        [Tooltip("걷히기 직전의 밝기. 생긴 뒤 여기까지 가라앉는다.")]
        [Min(0f)] public float endIntensity = 3.8f;
        [Tooltip("빛 형체를 부풀리는 굵기(툰 셰이더의 외곽선 굵기 단위, 카메라가 멀면 같이 가늘어진다). 생기는 순간 가장 두껍고 걷히며 원래 굵기로 줄어든다.")]
        [Min(0f)] public float swellWidth = 3f;
        [Tooltip("세로줄 폭과 토막 길이(m). 카메라가 멀어도 몸 크기에 비례해 보인다.")]
        [Min(0.001f)] public float stripeWidth = 0.025f;
        [Min(0.001f)] public float stripeSegment = 0.16f;

        /// <summary>온몸이 빛으로 채워지는 시각.</summary>
        public float FillEnd => fillStart + fillTime;

        /// <summary>원래 모습이 다 드러나는 시각(스폰 길이).</summary>
        public float Duration => FillEnd + holdTime + revealTime;
    }
}
