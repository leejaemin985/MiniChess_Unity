using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using UnityEngine;
using CoreBoard = MiniChess.Core.State.Board;

namespace MiniChess.Client.Board
{
    /// <summary>
    /// 맵 씬(판/섬/석조물을 손으로 배치해 둔 씬)의 등록표. 맵 씬 루트에 하나 둔다.
    /// 판의 칸 오브젝트를 칸 좌표와 함께 등록해 두고, 게임을 불러올 때 코어 보드와 좌표로 연결한다.
    /// 규칙/판정은 코어가 하고 이 씬은 보이는 것만 담으므로, 불러올 때 Validate 로 코어 보드와 어긋나지 않는지 확인한다.
    /// 좌표: 칸 오브젝트가 놓인 자리가 그 칸의 바닥면 중심이다(BoardCoordinates 가 그대로 읽는다). 맵을 옮기거나 키워도 되지만,
    /// 칸은 월드 +x, +z 로 같은 간격이어야 한다(사거리 표시와 이펙트가 정사각형 칸을 전제로 한다).
    /// 돌 셰이더도 월드 위치로 칸을 가리므로, 첫 칸 위치와 간격을 셰이더 전역 값(_BoardGrid)으로 넣는다(편집 화면에서도).
    /// </summary>
    [ExecuteAlways]
    public class MapSceneSettings : MonoBehaviour
    {
        [Serializable]
        public struct CellEntry
        {
            [Tooltip("칸 좌표(코어 Position 의 X, Y).")]
            public Vector2Int position;

            [Tooltip("칸 오브젝트(판석/벽과 클릭 판정 상자를 가진다).")]
            public Transform cell;

            [Tooltip("벽 칸으로 꾸몄는지. 코어 보드의 벽 칸과 같아야 한다.")]
            public bool isWall;
        }

        [Tooltip("코어 맵과 짝을 맞추는 이름.")]
        [SerializeField] private string mapId = "RuinsMap";

        [Tooltip("판 크기(칸 수). 코어 보드의 Width / Height 와 같아야 한다.")]
        [SerializeField] private Vector2Int boardSize = new Vector2Int(7, 7);

        [Header("Scene Objects")]
        [Tooltip("칸 오브젝트들의 부모. Collect Cells 가 이 아래에서 \"Cell (x, y)\" 이름의 칸을 찾아 등록한다.")]
        [SerializeField] private Transform cellsRoot;

        [Tooltip("판석 사이 줄눈 바닥.")]
        [SerializeField] private Transform floorBed;

        [Tooltip("줄눈 풀, 벽 칸 잔해 등 판 장식.")]
        [SerializeField] private Transform decoration;

        [Tooltip("보드를 띄우는 섬.")]
        [SerializeField] private Transform island;

        [Tooltip("둘레 장벽과 석조물.")]
        [SerializeField] private Transform props;

        [Header("Cells")]
        [SerializeField] private CellEntry[] cells = Array.Empty<CellEntry>();

        public string MapId => mapId;
        public Vector2Int BoardSize => boardSize;
        public Transform CellsRoot => cellsRoot;
        public Transform FloorBed => floorBed;
        public Transform Decoration => decoration;
        public Transform Island => island;
        public Transform Props => props;
        public IReadOnlyList<CellEntry> Cells => cells;

        private static readonly int GridId = Shader.PropertyToID("_BoardGrid");

        /// <summary>칸이 제자리에서 벗어나도 되는 정도(칸 간격 대비). 넘으면 유닛이 칸 가운데에 서지 않아 보인다.</summary>
        private const float CellTolerance = 0.05f;

        private void OnEnable()
        {
            PublishGrid();
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector(GridId, Vector4.zero);
        }

#if UNITY_EDITOR
        /// <summary>에디터에서 맵을 옮기거나 키우는 동안 돌 무늬가 타일을 따라가게 한다.</summary>
        private void Update()
        {
            PublishGrid();
        }
#endif

        /// <summary>칸별 돌 무늬와 칸 색이 타일과 맞도록 (첫 칸 x, 첫 칸 z, 칸 간격)을 셰이더에 알린다.</summary>
        private void PublishGrid()
        {
            Transform first = FindTile(0, 0);
            Transform last = FindTile(boardSize.x - 1, boardSize.y - 1);
            float size = first != null && last != null
                ? BoardCoordinates.MeasureCellSize(first.position, last.position, boardSize.x, boardSize.y)
                : 0f;
            Shader.SetGlobalVector(GridId, size > 0f ? new Vector4(first.position.x, first.position.z, size, 0f) : Vector4.zero);
        }

        private Transform FindTile(int x, int y)
        {
            foreach (CellEntry entry in cells)
            {
                if (entry.position.x == x && entry.position.y == y)
                    return entry.cell;
            }

            return null;
        }

        /// <summary>등록된 타일을 읽는 좌표 변환을 만든다. Validate 를 통과한 뒤에 부른다.</summary>
        public BoardCoordinates CreateCoordinates()
        {
            var tiles = new Transform[boardSize.x * boardSize.y];
            foreach (CellEntry entry in cells)
                tiles[entry.position.y * boardSize.x + entry.position.x] = entry.cell;
            return new BoardCoordinates(boardSize.x, boardSize.y, tiles);
        }

        /// <summary>코어 보드와 어긋난 점들(판 크기, 빠진/겹친/판 밖 칸, 벽 칸 차이, 고르지 않은 칸 간격). 비어 있으면 그대로 연결해도 된다.</summary>
        public List<string> Validate(CoreBoard board)
        {
            var issues = new List<string>();
            if (board.Width != boardSize.x || board.Height != boardSize.y)
                issues.Add($"판 크기가 다름: 씬 {boardSize.x}x{boardSize.y}, 코어 {board.Width}x{board.Height}");

            var registered = new HashSet<Vector2Int>();
            foreach (CellEntry entry in cells)
            {
                Vector2Int p = entry.position;
                if (entry.cell == null)
                    issues.Add($"칸 {p} 의 오브젝트가 비어 있음");
                if (!registered.Add(p))
                    issues.Add($"칸 {p} 이 두 번 등록됨");
                if (p.x < 0 || p.x >= board.Width || p.y < 0 || p.y >= board.Height)
                {
                    issues.Add($"칸 {p} 이 코어 보드 밖");
                    continue;
                }

                bool coreWall = board.GetCell(new Position(p.x, p.y)).IsWall;
                if (coreWall != entry.isWall)
                    issues.Add($"칸 {p} 벽 여부가 다름: 씬 {(entry.isWall ? "벽" : "바닥")}, 코어 {(coreWall ? "벽" : "바닥")}");
            }

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    if (!registered.Contains(new Vector2Int(x, y)))
                        issues.Add($"칸 ({x}, {y}) 이 등록되지 않음");
                }
            }

            // 빠지거나 어긋난 칸이 있으면 간격을 잴 수 없다.
            if (issues.Count == 0)
                CheckSpacing(issues);

            return issues;
        }

        /// <summary>칸이 월드 +x, +z 로 같은 간격인지. 맵의 위치와 크기는 자유지만, 돌리거나 한쪽만 늘리면 안 된다.</summary>
        private void CheckSpacing(List<string> issues)
        {
            Vector3 first = FindTile(0, 0).position;
            Vector3 last = FindTile(boardSize.x - 1, boardSize.y - 1).position;
            float size = BoardCoordinates.MeasureCellSize(first, last, boardSize.x, boardSize.y);
            if (size <= 0f)
            {
                issues.Add($"칸이 월드 +x, +z 방향으로 놓여 있지 않음(첫 칸 {first}, 끝 칸 {last})");
                return;
            }

            foreach (CellEntry entry in cells)
            {
                Vector3 expected = first + new Vector3(entry.position.x, 0f, entry.position.y) * size;
                Vector3 actual = entry.cell.position;
                if ((actual - expected).magnitude > size * CellTolerance)
                    issues.Add($"칸 {entry.position} 간격이 고르지 않음: {actual} (기대 {expected}, 칸 간격 {size:0.###})");
            }
        }

        private static readonly Regex CellName = new Regex(@"^Cell \((-?\d+),\s*(-?\d+)\)$");

        /// <summary>cellsRoot 아래 "Cell (x, y)" 칸들을 좌표 순으로 등록한다. 자식 "Wall" 이 있으면 벽 칸이다.</summary>
        [ContextMenu("Collect Cells")]
        public void CollectCells()
        {
            if (cellsRoot == null)
            {
                Debug.LogWarning("[MapSceneSettings] cellsRoot 를 먼저 지정하세요", this);
                return;
            }

            var list = new List<CellEntry>();
            foreach (Transform child in cellsRoot)
            {
                Match match = CellName.Match(child.name);
                if (!match.Success)
                    continue;

                list.Add(new CellEntry
                {
                    position = new Vector2Int(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value)),
                    cell = child,
                    isWall = child.Find("Wall") != null,
                });
            }

            list.Sort((a, b) => a.position.y != b.position.y ? a.position.y.CompareTo(b.position.y) : a.position.x.CompareTo(b.position.x));
            cells = list.ToArray();
            Debug.Log($"[MapSceneSettings] 칸 {cells.Length}개 등록", this);
        }
    }
}
