using System;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// 코어 Position 과 월드 좌표 사이의 변환. 맵 씬에 놓인 칸 오브젝트(타일)의 지금 위치를 그대로 읽는다.
    /// 어느 칸인지는 코어가 정하고(이동, 사거리, 범위는 모두 칸 번호로 판정), 그 칸이 월드 어디인지만 타일이 정한다.
    /// 그래서 맵을 옮기거나 키워도 유닛, 이펙트, 탭 판정, 카메라가 타일을 따라간다.
    /// 타일은 Position.X → 월드 +x, Position.Y → 월드 +z 로 같은 간격으로 놓여 있어야 한다(MapSceneSettings.Validate 가 확인한다).
    /// </summary>
    public class BoardCoordinates
    {
        /// <summary>칸 오브젝트. 순서는 y * Width + x.</summary>
        private readonly Transform[] _tiles;

        public int Width { get; }
        public int Height { get; }

        /// <param name="tiles">칸 오브젝트 Width × Height 개. 순서는 y * width + x.</param>
        public BoardCoordinates(int width, int height, Transform[] tiles)
        {
            if (tiles == null || tiles.Length != width * height)
                throw new ArgumentException($"칸 오브젝트 수가 판 크기 {width}x{height} 와 다름", nameof(tiles));

            Width = width;
            Height = height;
            _tiles = tiles;
        }

        private Vector3 First => _tiles[0].position;
        private Vector3 Last => _tiles[_tiles.Length - 1].position;

        /// <summary>타일 사이 간격(월드 단위).</summary>
        public float CellSize => MeasureCellSize(First, Last, Width, Height);

        /// <summary>보드 중앙의 월드 좌표.</summary>
        public Vector3 Center => (First + Last) * 0.5f;

        /// <summary>보드 전체의 가로/세로 길이(월드 단위).</summary>
        public Vector2 Size => new Vector2(Width, Height) * CellSize;

        /// <summary>칸 (0, 0) 과 맨 끝 칸의 위치로 잰 타일 간격.</summary>
        public static float MeasureCellSize(Vector3 first, Vector3 last, int width, int height)
        {
            int steps = width - 1 + (height - 1);
            return steps > 0 ? (last.x - first.x + (last.z - first.z)) / steps : 1f;
        }

        /// <summary>그 칸 타일의 위치(바닥면 중심).</summary>
        public Vector3 ToWorld(Position position)
        {
            return _tiles[position.Y * Width + position.X].position;
        }

        /// <summary>월드 좌표가 속한 칸. 보드 밖이면 false.</summary>
        public bool TryGetPosition(Vector3 world, out Position position)
        {
            Vector3 offset = (world - First) / CellSize;
            int x = Mathf.RoundToInt(offset.x);
            int y = Mathf.RoundToInt(offset.z);
            position = new Position(x, y);

            return x >= 0 && x < Width && y >= 0 && y < Height;
        }
    }
}
