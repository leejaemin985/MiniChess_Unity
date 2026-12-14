using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniChess.Client.Board
{
    /// <summary>
    /// 이번 라운드의 피로도 안전지대 칸을 바닥에 빛나는 판으로 표시한다(턴 종료에 이 칸 위의 유닛은 피로도를 받지 않는다).
    /// 판은 예약 포격 조준점의 머티리얼(MiniChess/GlowMarker)을 복사해 모양 텍스처 대신 흰 텍스처로 칸 전체를 칠한다.
    /// </summary>
    public class SafeZonesView : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        [SerializeField] private Color color = new Color(0.45f, 0.85f, 1f, 0.35f);
        [SerializeField, Min(0f)] private float intensity = 1.6f;
        [Tooltip("판 크기(칸 대비).")]
        [SerializeField, Range(0.1f, 1f)] private float size = 0.9f;
        [Tooltip("칸 윗면에서 띄우는 높이. 포격 조준점보다 아래에 두어 조준점이 위에 보이게 한다.")]
        [SerializeField, Min(0f)] private float lift = 0.012f;

        private readonly List<GameObject> _markers = new List<GameObject>();
        private readonly List<Position> _shown = new List<Position>();
        private BoardView _board;
        private float _cellSize;
        private Material _material;

        public void Build(BoardView board, float cellSize)
        {
            Clear();
            _board = board;
            _cellSize = cellSize;
        }

        /// <summary>온라인에서는 상태 객체가 매번 바뀌므로 칸 값으로 비교한다.</summary>
        public void Sync(GameState state)
        {
            List<Position> cells = state == null
                ? new List<Position>()
                : state.SafeZones.SelectMany(zone => zone.Cells).Distinct().ToList();
            if (cells.SequenceEqual(_shown))
                return;

            Clear();
            Material material = GetMaterial();
            if (_board == null || material == null)
                return;

            foreach (Position cell in cells)
            {
                if (!_board.Cells.TryGetValue(cell, out CellView view))
                    continue;

                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
                marker.name = $"SafeZone {cell}";
                Destroy(marker.GetComponent<Collider>()); // 클릭은 칸이 받는다
                marker.transform.SetParent(transform, false);
                marker.transform.SetPositionAndRotation(view.Top + Vector3.up * lift, Quaternion.Euler(90f, 0f, 0f)); // 바닥에 눕힌다
                marker.transform.localScale = Vector3.one * (size * _cellSize);

                var renderer = marker.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _markers.Add(marker);
            }

            _shown.AddRange(cells);
        }

        public void Clear()
        {
            foreach (GameObject marker in _markers)
            {
                if (marker != null)
                    Destroy(marker);
            }

            _markers.Clear();
            _shown.Clear();
        }

        private Material GetMaterial()
        {
            if (_material != null)
                return _material;

            var source = Resources.Load<Material>(BoardView.StrikeReticlePath);
            if (source == null)
            {
                Debug.LogError($"[SafeZonesView] Resources/{BoardView.StrikeReticlePath} 머티리얼이 없음", this);
                return null;
            }

            _material = new Material(source) { name = "SafeZone" };
            _material.SetTexture(BaseMapId, Texture2D.whiteTexture);
            _material.SetColor(BaseColorId, color);
            _material.SetFloat(IntensityId, intensity);
            return _material;
        }

        private void OnDestroy()
        {
            if (_material != null)
                Destroy(_material);
        }
    }
}
