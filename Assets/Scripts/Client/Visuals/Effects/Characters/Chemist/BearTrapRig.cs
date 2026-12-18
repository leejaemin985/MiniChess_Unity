using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 곰덫 모델(BearTrap_Model)의 자세: 두 턱의 닫힘 각도, 몸체 튀어 오름, 크기, 가장자리 발광 세기.
    /// 시간에 따른 연출은 덫 이펙트들(설치 BearTrapInstallEffect, 깔린 덫 BearTrapEffect, 발동 BearTrapSnapEffect)이 정하고 이 자세로 놓는다.
    ///   - 턱(BearTrap_Jaw, 원점 = 귀 경첩축, +Z = 이빨 쪽)은 귀가 띠 아래쪽이라 귀를 축으로 닫으면 이빨이 바깥을 본다. 그래서 이빨 중간 높이(hingeHeight, 귀 기준)를 축으로 세우고,
    ///     그만큼 뜨는 높이를 내려(lowerDistance × (1 - cos 각도)) 닫힌 턱이 바닥에 서게 한다(실제 경첩은 아니지만 순간이라 보이지 않는다).
    ///   - 이빨이 좌우 대칭이라 그대로 닫으면 이빨끼리 겹친다(겹쳐도 똑바로 닫히게 기본 0). slideDistance 를 주면 닫히면서 두 턱을 경첩축 방향으로 반대로 밀어 엇갈리게 문다.
    ///   - jawA 는 +Z 쪽, jawB 는 Y 180도로 돌린 -Z 쪽. 각 턱: 루트(yaw, 위치) → pivot(축 높이, 회전) → mesh(-축 높이).
    ///   - 가장자리 발광: 렌더러에 덧씌운 rimMaterial(가산 프레넬, MiniChess/WeaponGhostRim) 슬롯의 세기(_Alpha)만 MaterialPropertyBlock 으로 바꾼다.
    ///   - 편집 중에는 closed 값으로 놓는다.
    /// </summary>
    [ExecuteAlways]
    public sealed class BearTrapRig : MonoBehaviour
    {
        /// <summary>다 닫힌 턱 각도(도).</summary>
        public const float ClosedAngle = 90f;

        [Serializable]
        private struct Jaw
        {
            public Transform root;
            public Transform pivot;
            public Transform mesh;
        }

        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        [SerializeField] private Jaw jawA;
        [SerializeField] private Jaw jawB;
        [Tooltip("바닥에서 귀 경첩축까지 높이(모델 단위).")]
        [SerializeField] private float earHeight = 0.13f;
        [Tooltip("턱이 도는 축 높이(귀 경첩축 기준). 이빨 중간쯤이면 닫힐 때 이빨이 상대 띠 윗면까지 들어간다.")]
        [SerializeField] private float hingeHeight = 0.3f;
        [Tooltip("다 닫혔을 때 내리는 거리(축을 올려 뜨는 만큼).")]
        [SerializeField] private float lowerDistance = 0.39f;
        [Tooltip("다 닫혔을 때 각 턱을 경첩축 방향으로 미는 거리(이빨을 엇갈리게 물릴 때 0.085). 0 이면 똑바로 닫힌다.")]
        [SerializeField] private float slideDistance;
        [Tooltip("편집 중 보이는 닫힘 정도(0 = 열림, 1 = 닫힘).")]
        [Range(0f, 1f)]
        [SerializeField] private float closed;
        [Tooltip("튀어 오를 때 들어 올리는 덫 몸체(Model).")]
        [SerializeField] private Transform hopRoot;
        [Tooltip("렌더러에 덧씌운 가장자리 발광 재질. 이 재질 슬롯의 세기만 바꾼다.")]
        [SerializeField] private Material rimMaterial;

        private readonly List<(Renderer Renderer, int Index)> _rimSlots = new List<(Renderer, int)>();
        private MaterialPropertyBlock _rimBlock;
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _hopRest;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (hopRoot != null)
                _hopRest = hopRoot.localPosition;
            if (rimMaterial == null)
                return;

            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == rimMaterial)
                        _rimSlots.Add((r, i));
                }
            }
        }

        private void OnValidate() => SetJawAngle(ClosedAngle * closed);

        /// <summary>턱 각도(도). 0 = 열림(바닥에 펼침), ClosedAngle = 닫힘(세워 맞물림). 조금 넘거나 모자라면 튕기는 모습이 된다.</summary>
        public void SetJawAngle(float angle)
        {
            float u = Mathf.Clamp01(angle / ClosedAngle);
            float lower = lowerDistance * (1f - Mathf.Cos(angle * Mathf.Deg2Rad));
            Place(jawA, angle, lower, -slideDistance * u);
            Place(jawB, angle, lower, slideDistance * u);
        }

        /// <summary>덫 몸체를 제자리에서 height 만큼 들어 올린다(덫 루트 단위).</summary>
        public void SetHop(float height)
        {
            if (hopRoot != null)
                hopRoot.localPosition = _hopRest + Vector3.up * height;
        }

        /// <summary>처음 크기의 scale 배로 놓는다(0 이면 보이지 않는다).</summary>
        public void SetScale(float scale)
        {
            transform.localScale = _baseScale * scale;
        }

        /// <summary>가장자리 발광 세기(0 = 꺼짐, 1 = 재질에서 정한 세기).</summary>
        public void SetGlow(float alpha)
        {
            if (_rimSlots.Count == 0)
                return;

            _rimBlock ??= new MaterialPropertyBlock();
            foreach ((Renderer r, int index) in _rimSlots)
            {
                r.GetPropertyBlock(_rimBlock, index);
                _rimBlock.SetFloat(AlphaId, alpha);
                r.SetPropertyBlock(_rimBlock, index);
            }
        }

        private void Place(Jaw jaw, float angle, float lower, float slide)
        {
            if (jaw.root == null || jaw.pivot == null || jaw.mesh == null)
                return;

            jaw.root.localPosition = new Vector3(slide, earHeight - lower, 0f);
            jaw.pivot.localPosition = new Vector3(0f, hingeHeight, 0f);
            jaw.pivot.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            jaw.mesh.localPosition = new Vector3(0f, -hingeHeight, 0f);
        }
    }
}
