using System;
using MiniChess.Client.Common;
using MiniChess.Client.Units;
using MiniChess.Core.Common;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 탭/클릭을 보드 칸 좌표로 바꿔 알린다. 게임 규칙은 모른다.
    /// 칸은 콜라이더가 아니라 레이와 판 평면(칸 윗면 높이)의 교차점으로 정한다. 그래서 비스듬히 볼 때 벽 같은 높은 것에 가려진 칸도 눌린다.
    /// 유닛 몸통(UnitsView.TryPickUnit)도 함께 검사해, 캐릭터 상반신/얼굴을 누르면 그 뒤 칸이 아니라 그 유닛의 칸으로 본다.
    /// 유닛과 그 뒤 바닥 칸이 함께 걸리면 어느 쪽을 쓸지는 ResolveOverlap(BattleSelection)이 지금 할 수 있는 행동을 보고 정한다.
    /// 누른 뒤 거의 움직이지 않고 뗐을 때만 탭으로 본다(DragThreshold 이상 끌면 카메라 조작이라 BoardCameraInput 이 처리).
    /// 끌 수 있는 칸(CanDragFrom)에서 누르고 끌면 유닛 끌기다(DragStarted, DragEnded). 카메라는 그동안 돌지 않는다(IsHoldingUnit).
    /// 모바일은 첫 손가락 하나만 탭이 되고, 두 손가락이 닿은 터치는 탭이 아니다.
    /// </summary>
    public class BoardInput : MonoBehaviour
    {
        [SerializeField] private float maxRayDistance = 200f;

        [Tooltip("판 바깥 빈 곳을 두 번 탭한 것으로 보는 최대 간격(초).")]
        [SerializeField] private float doubleTapTime = 0.3f;

        private Camera _camera;
        private BoardCoordinates _coordinates;
        private UnitsView _units;
        private Press _left;
        private Press _right;
        private Press _touch;
        private float _lastEmptyTapTime = float.NegativeInfinity;
        private Vector2 _lastEmptyTapPosition;

        private struct Press
        {
            public bool Active;
            public bool Moved;
            public Vector2 Start;

            /// <summary>끌 수 있는 유닛을 눌렀으면 그 칸.</summary>
            public Position? Unit;
            public bool Dragging;

            /// <summary>누른 점에서 그 칸 중심까지(픽셀). 몸이나 얼굴 가장자리를 잡고 끌어도 칸 중심이 놓일 칸으로 판정하게 더한다.</summary>
            public Vector2 Grab;
        }

        /// <summary>누른 뒤 이만큼(픽셀) 움직이면 탭이 아니라 드래그(카메라 조작)로 본다. 화면 밀도에 맞춰 약 2mm.</summary>
        public static float DragThreshold => Mathf.Max(10f, Screen.dpi > 0f ? Screen.dpi * 0.08f : 10f);

        /// <summary>탭/좌클릭한 칸. 보드 밖 탭은 null.</summary>
        public event Action<Position?> CellClicked;

        /// <summary>우클릭(선택 취소용).</summary>
        public event Action CancelClicked;

        /// <summary>판 바깥 빈 곳을 두 번 탭했다(카메라를 기본 시점으로 돌릴 때 쓴다).</summary>
        public event Action EmptyDoubleTapped;

        /// <summary>마우스(또는 마지막으로 누른 손가락)가 가리키는 칸이 바뀌었다. 보드 밖이나 UI 위면 null.</summary>
        public event Action<Position?> HoverChanged;

        /// <summary>끌 수 있는 유닛을 끌기 시작했다(그 유닛의 칸).</summary>
        public event Action<Position> DragStarted;

        /// <summary>끌던 유닛을 놓았다(놓은 칸). 보드 밖이거나 끌기가 취소되면(두 번째 손가락, 입력 꺼짐) null.</summary>
        public event Action<Position?> DragEnded;

        public bool InputEnabled { get; set; } = true;

        /// <summary>그 칸의 유닛을 끌 수 있는지. 비워 두면 끌기가 없다.</summary>
        public Predicate<Position> CanDragFrom { get; set; }

        /// <summary>유닛 뷰(UnitsView)가 아닌 것(배치 중의 얼굴 토큰)에 레이가 맞았는지. 맞으면 그 칸, 아니면 null. 비워 두면 보지 않는다.</summary>
        public Func<Ray, Position?> PickPreview { get; set; }

        /// <summary>첫 손가락이 끌 수 있는 유닛을 누르고 있는지(끌기 전 포함). 한 손가락 회전을 막는 데 쓴다.</summary>
        public bool IsHoldingUnit => _touch.Active && _touch.Unit.HasValue;

        /// <summary>
        /// 탭이 유닛 몸통(첫 인자: 그 유닛의 칸)과 그 뒤 바닥 칸(둘째 인자)에 함께 걸렸을 때 쓸 칸을 고른다(게임 규칙을 아는 쪽이 정한다).
        /// 비워 두면 유닛 칸.
        /// </summary>
        public Func<Position, Position, Position> ResolveOverlap { get; set; }

        public Position? HoveredCell { get; private set; }

        /// <param name="units">탭으로 유닛 몸통을 고를 유닛 뷰들. null 이면 칸(판 평면)만 판정한다.</param>
        public void Initialize(Camera targetCamera, BoardCoordinates coordinates, UnitsView units = null)
        {
            _camera = targetCamera;
            _coordinates = coordinates;
            _units = units;
            HoveredCell = null;
        }

        private void Awake()
        {
            // 터치는 터치로만 처리한다(마우스 흉내로 같은 탭이 두 번 들어오지 않게)
            Input.simulateMouseWithTouches = false;
        }

        private void Update()
        {
            if (!InputEnabled || _camera == null || _coordinates == null)
            {
                Release(ref _left, null);
                Release(ref _touch, null);
                _right = default;
                return;
            }

            if (Input.touchCount > 0 || _touch.Active)
                UpdateTouch();
            else
                UpdateMouse();
        }

        private void UpdateMouse()
        {
            Vector2 position = Input.mousePosition;
            bool overUi = IsPointerOverUi(-1);
            if (Input.GetMouseButtonDown(0))
                _left = BeginPress(position, overUi);
            if (_left.Active)
                TrackMove(ref _left, position);

            Position? pointed = overUi ? null : _left.Dragging ? RaycastDrop(_left, position) : RaycastCell(position);
            SetHovered(pointed);

            if (_left.Active && Input.GetMouseButtonUp(0) && Release(ref _left, pointed))
                Tap(position);
            if (Input.GetMouseButtonDown(1))
                _right = new Press { Active = !overUi, Start = position };
            if (_right.Active)
                TrackMove(ref _right, position);
            if (_right.Active && Input.GetMouseButtonUp(1) && Release(ref _right, null))
                CancelClicked?.Invoke();
        }

        /// <summary>누르기 시작. 끌 수 있는 유닛을 눌렀으면 함께 기억한다.</summary>
        private Press BeginPress(Vector2 position, bool overUi)
        {
            var press = new Press { Active = !overUi, Start = position };
            if (overUi || CanDragFrom == null)
                return press;

            Position? cell = RaycastCell(position);
            if (cell.HasValue && CanDragFrom(cell.Value))
            {
                press.Unit = cell;
                press.Grab = (Vector2)_camera.WorldToScreenPoint(_coordinates.ToWorld(cell.Value)) - position;
            }

            return press;
        }

        /// <summary>DragThreshold 넘게 움직였으면 탭이 아니다. 끌 수 있는 유닛을 눌렀으면 그때 끌기를 시작한다.</summary>
        private void TrackMove(ref Press press, Vector2 position)
        {
            if (press.Moved || (position - press.Start).sqrMagnitude <= DragThreshold * DragThreshold)
                return;

            press.Moved = true;
            if (!press.Unit.HasValue)
                return;

            press.Dragging = true;
            DragStarted?.Invoke(press.Unit.Value);
        }

        /// <summary>누르기를 끝낸다. 끌던 중이면 dropped 에 놓은 것으로 알린다. 거의 움직이지 않고 뗐으면(탭) true.</summary>
        private bool Release(ref Press press, Position? dropped)
        {
            Press ended = press;
            press = default;
            if (ended.Dragging)
                DragEnded?.Invoke(dropped);
            return ended.Active && !ended.Moved;
        }

        private void UpdateTouch()
        {
            if (Input.touchCount == 0)
            {
                Release(ref _touch, null);
                return;
            }

            Touch finger = Input.GetTouch(0);
            if (finger.phase == TouchPhase.Began)
                _touch = BeginPress(finger.position, IsPointerOverUi(finger.fingerId));

            if (!_touch.Active)
                return;

            // 두 손가락(확대/이동)이 닿으면 탭도 끌기도 아니다
            if (Input.touchCount > 1)
            {
                Release(ref _touch, null);
                _touch = new Press { Active = true, Moved = true };
            }

            TrackMove(ref _touch, finger.position);
            Position? pointed = _touch.Dragging ? RaycastDrop(_touch, finger.position) : RaycastCell(finger.position);
            SetHovered(pointed);

            if (finger.phase == TouchPhase.Canceled)
            {
                Release(ref _touch, null);
            }
            else if (finger.phase == TouchPhase.Ended)
            {
                if (Release(ref _touch, pointed))
                    Tap(finger.position);
            }
        }

        private void Tap(Vector2 screenPosition)
        {
            Position? cell = RaycastCell(screenPosition);
            CellClicked?.Invoke(cell);
            if (cell.HasValue)
                return;

            // 판 바깥 빈 곳 두 번 탭
            float now = Time.unscaledTime;
            bool near = (screenPosition - _lastEmptyTapPosition).sqrMagnitude < DragThreshold * DragThreshold * 9f;
            if (now - _lastEmptyTapTime <= doubleTapTime && near)
            {
                _lastEmptyTapTime = float.NegativeInfinity;
                EmptyDoubleTapped?.Invoke();
                return;
            }

            _lastEmptyTapTime = now;
            _lastEmptyTapPosition = screenPosition;
        }

        private void SetHovered(Position? cell)
        {
            if (HoveredCell == cell)
                return;

            HoveredCell = cell;
            HoverChanged?.Invoke(cell);
        }

        /// <summary>
        /// 화면 점이 가리키는 칸: 유닛 몸통에 맞은 칸과 판 평면과 만나는 칸 중 하나. 둘이 다르면 ResolveOverlap 이 고르고(없으면 유닛), 보드 밖이면 null.
        /// </summary>
        private Position? RaycastCell(Vector2 screenPosition)
        {
            Ray ray = _camera.ScreenPointToRay(screenPosition);
            Position? unitCell = _units != null && _units.TryPickUnit(ray, out Position picked) ? picked : PickPreview?.Invoke(ray);
            Position? floorCell = RaycastFloor(ray);

            if (unitCell.HasValue && floorCell.HasValue && !unitCell.Value.Equals(floorCell.Value) && ResolveOverlap != null)
                return ResolveOverlap(unitCell.Value, floorCell.Value);

            return unitCell ?? floorCell;
        }

        /// <summary>끄는 유닛을 지금 놓으면 들어갈 칸(다른 유닛의 몸은 보지 않는다). 보드 밖이면 null.</summary>
        private Position? RaycastDrop(Press press, Vector2 position) => RaycastFloor(_camera.ScreenPointToRay(position + press.Grab));

        /// <summary>레이와 판 평면(칸 윗면 높이)이 만나는 칸. 보드 밖이면 null.</summary>
        private Position? RaycastFloor(Ray ray)
        {
            var board = new Plane(Vector3.up, _coordinates.Center);
            if (!board.Raycast(ray, out float enter) || enter > maxRayDistance)
                return null;

            return _coordinates.TryGetPosition(ray.GetPoint(enter), out Position position) ? position : (Position?)null;
        }

        /// <summary>pointerId 가 UI 위인지. 마우스는 -1, 터치는 손가락 번호.</summary>
        private static bool IsPointerOverUi(int pointerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId);
        }
    }
}
