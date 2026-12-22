using System;
using System.Collections.Generic;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Board
{
    /// <summary>공유 바닥 메시와 칸별 속성으로 이어진 범위와 선택 표식을 그린다.</summary>
    internal sealed class CellHighlightRenderer : IDisposable
    {
        public const string MaterialPath = "Materials/CellHighlight";

        // CellHighlight.shader의 _Marker 값. 게임의 CellHighlight 종류와 표식의 모양은 독립적이다.
        public enum Marker
        {
            None = 0,
            Dot = 1,
            Diamond = 2,
            Corners = 3,
            Target = 4,
            Path = 5,
            Destination = 6,
            Push = 7,
            Blocked = 8,
            Footprints = 9,
            WarpEntry = 10,
            WarpExit = 11,
            WarpThread = 12,
        }

        public readonly struct Style
        {
            public readonly CellHighlight Group;
            public readonly Color Color;
            public readonly Marker Symbol;
            public readonly float Border;
            public readonly float Fill;
            public readonly Vector2 Direction;

            public Style(CellHighlight group, Color color, Marker symbol, float border, float fill, Vector2 direction = default)
            {
                Group = group;
                Color = color;
                Symbol = symbol;
                Border = border;
                Fill = fill;
                Direction = direction;
            }
        }

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BorderId = Shader.PropertyToID("_Border");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int EdgesId = Shader.PropertyToID("_Edges");
        private static readonly int MarkerId = Shader.PropertyToID("_Marker");
        private static readonly int DirectionId = Shader.PropertyToID("_Direction");

        private readonly Material _material;
        private readonly Mesh _floor;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public CellHighlightRenderer(Material material)
        {
            _material = material;
            _floor = new Mesh
            {
                name = "CellHighlightFloor",
                vertices = new[]
                {
                    new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                    new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f),
                },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
        }

        public void Draw(Dictionary<Position, Style> cells, Func<Position, Vector3> top, float cellSize, Quaternion boardRotation, int layer)
        {
            if (_material == null || cells.Count == 0)
                return;

            Vector3 scale = new Vector3(cellSize, 1f, cellSize);
            (Vector3 Center, Color Color)? entry = null;
            Vector3? exit = null;
            foreach (KeyValuePair<Position, Style> pair in cells)
            {
                Position cell = pair.Key;
                Style style = pair.Value;
                Vector3 center = top(cell);
                if (style.Symbol == Marker.WarpEntry)
                    entry = (center, style.Color);
                else if (style.Symbol == Marker.WarpExit)
                    exit = center;

                // 같은 영역이라도 높이가 다르면(벽 칸) 경계를 남긴다.
                float Edge(int x, int y)
                {
                    Position other = cell.Offset(x, y);
                    return cells.TryGetValue(other, out Style adjacent) && adjacent.Group == style.Group
                        && Mathf.Abs(top(other).y - center.y) < 0.05f * cellSize ? 0f : 1f;
                }

                _block.SetVector(EdgesId, new Vector4(Edge(-1, 0), Edge(1, 0), Edge(0, -1), Edge(0, 1)));
                _block.SetColor(ColorId, style.Color);
                _block.SetFloat(BorderId, style.Border);
                _block.SetFloat(FillId, style.Fill);
                _block.SetFloat(MarkerId, (float)style.Symbol);
                _block.SetVector(DirectionId, new Vector4(style.Direction.x, style.Direction.y, 0f, 0f));

                // 기울어진 판석에 묻히지 않도록 살짝 띄운다.
                Matrix4x4 matrix = Matrix4x4.TRS(center + Vector3.up * 0.025f, boardRotation, scale);
                Graphics.DrawMesh(_floor, matrix, _material, layer, null, 0, _block, false, false);
            }

            if (entry.HasValue && exit.HasValue)
                DrawWarpThread(entry.Value.Center, exit.Value, entry.Value.Color, cellSize, layer);
        }

        // 기존 바닥 메시를 두 고리 사이에만 늘인다. 방향은 고른 칸의 순서로 정하므로 시점 회전에도 고정된다.
        private void DrawWarpThread(Vector3 from, Vector3 to, Color color, float cellSize, int layer)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude - 0.8f * cellSize;
            if (length <= 0f)
                return;

            _block.SetFloat(MarkerId, (float)Marker.WarpThread);
            _block.SetColor(ColorId, color);
            Vector3 center = (from + to) * 0.5f + Vector3.up * 0.03f;
            Matrix4x4 matrix = Matrix4x4.TRS(center, Quaternion.LookRotation(delta), new Vector3(cellSize * 0.14f, 1f, length));
            Graphics.DrawMesh(_floor, matrix, _material, layer, null, 0, _block, false, false);
        }

        public void Dispose() => UnityEngine.Object.Destroy(_floor);
    }
}
