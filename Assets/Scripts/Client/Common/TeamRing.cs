using UnityEngine;
using UnityEngine.Rendering;

namespace MiniChess.Client.Common
{
    /// <summary>유닛 발밑의 팀 색 고리(Resources 의 MiniChess/GlowMarker 머티리얼). 유닛 뷰와 배치 미리보기가 같은 모양을 쓴다.</summary>
    public static class TeamRing
    {
        private const string MaterialPath = "Materials/TeamRing";

        /// <summary>고리 지름(월드).</summary>
        private const float Size = 0.8f;

        /// <summary>parent 바닥에 눕힌 고리를 만든다. 색은 부르는 쪽이 RendererColor 로 칠한다. 머티리얼이 없으면 null.</summary>
        public static Renderer Create(Transform parent)
        {
            Material material = Resources.Load<Material>(MaterialPath);
            if (material == null)
                return null;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "Team Ring";
            Object.Destroy(ring.GetComponent<Collider>()); // 클릭은 칸이 받는다
            ring.transform.SetParent(parent, false);
            ring.transform.localPosition = Vector3.up * 0.015f;
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // 바닥에 눕힌다
            ring.transform.localScale = Vector3.one * Size;
            var renderer = ring.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }
    }
}
