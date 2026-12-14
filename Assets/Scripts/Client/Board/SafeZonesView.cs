using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniChess.Client.Board
{
    /// <summary>
    /// 이번 턴 팀의 피로도 안전지대 칸을 바닥에 빛나는 판으로 표시한다(턴 종료에 이 칸 위의 그 팀 유닛은 피로도를 받지 않는다).
    /// 안전지대는 언제나 지금 턴 팀의 것이라 그 팀 색(유닛 발밑 고리와 같은 색)으로 칠해 누구 것인지 보이게 한다.
    /// 판은 예약 포격 조준점의 머티리얼(MiniChess/GlowMarker)을 복사해 모양 텍스처 대신 흰 텍스처로 칸 전체를 칠한다.
    /// </summary>
    public class SafeZonesView : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        [Tooltip("팀 색을 모를 때의 판 색. 팀 색으로 칠할 때도 투명도는 이 값을 쓴다.")]
        [SerializeField] private Color color = new Color(0.45f, 0.85f, 1f, 0.35f);
        [SerializeField, Min(0f)] private float intensity = 1.6f;
        [Tooltip("판 크기(칸 대비).")]
        [SerializeField, Range(0.1f, 1f)] private float size = 0.9f;
        [Tooltip("칸 윗면에서 띄우는 높이. 포격 조준점보다 아래에 두어 조준점이 위에 보이게 한다.")]
        [SerializeField, Min(0f)] private float lift = 0.012f;

        private readonly List<GameObject> _markers = new List<GameObject>();
        private readonly List<Position> _shown = new List<Position>();
        private readonly Dictionary<Team, Material> _materials = new Dictionary<Team, Material>();
        private Team? _shownTeam;
        private BoardView _board;
        private float _cellSize;
        private Func<Team, Color> _teamColor;

        /// <param name="teamColor">팀 색. 없으면 모든 판을 color 로 칠한다.</param>
        public void Build(BoardView board, float cellSize, Func<Team, Color> teamColor = null)
        {
            Clear();
            _board = board;
            _cellSize = cellSize;
            _teamColor = teamColor;
        }

        /// <summary>온라인에서는 상태 객체가 매번 바뀌므로 칸 값과 팀으로 비교한다.</summary>
        public void Sync(GameState state)
        {
            List<Position> cells = state == null
                ? new List<Position>()
                : state.SafeZones.SelectMany(zone => zone.Cells).Distinct().ToList();
            Team team = state?.CurrentTeam ?? Team.Player1;
            if (cells.SequenceEqual(_shown) && team == _shownTeam)
                return;

            Clear();
            Material material = GetMaterial(team);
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
            _shownTeam = team;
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
            _shownTeam = null;
        }

        private Material GetMaterial(Team team)
        {
            if (_materials.TryGetValue(team, out Material cached) && cached != null)
                return cached;

            var source = Resources.Load<Material>(BoardView.StrikeReticlePath);
            if (source == null)
            {
                Debug.LogError($"[SafeZonesView] Resources/{BoardView.StrikeReticlePath} 머티리얼이 없음", this);
                return null;
            }

            Color tint = color;
            if (_teamColor != null)
            {
                tint = _teamColor(team);
                tint.a = color.a;
            }

            var material = new Material(source) { name = $"SafeZone {team}" };
            material.SetTexture(BaseMapId, Texture2D.whiteTexture);
            material.SetColor(BaseColorId, tint);
            material.SetFloat(IntensityId, intensity);
            _materials[team] = material;
            return material;
        }

        private void OnDestroy()
        {
            foreach (Material material in _materials.Values)
            {
                if (material != null)
                    Destroy(material);
            }
        }
    }
}
