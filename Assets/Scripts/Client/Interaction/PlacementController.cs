using System;
using MiniChess.Client.Board;
using MiniChess.Client.Bootstrap;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 배치(Setup) 단계의 Unity 쪽: 보드 입력(클릭, 취소, 가리키는 칸, 끌기)을 배치 모델(PlacementDraft)에 넘기고, 모델이 정한 하이라이트와 옮길 화살표를 보드에 그린다.
    /// 편성, 임시 배치, 클릭과 끌기 판단은 PlacementDraft 가 정한다.
    /// </summary>
    public class PlacementController : MonoBehaviour
    {
        private GameSession _session;
        private BoardInput _input;
        private BoardView _boardView;
        private PlacementArrowView _arrow;
        private Func<Position, Position, Position> _battleOverlap;

        /// <summary>배치 모델. Initialize 전에는 null.</summary>
        public PlacementDraft Model { get; private set; }

        /// <summary>겹친 탭(BoardInput.ResolveOverlap)은 배치 중에만 이쪽이 정하고, 그 밖에는 먼저 이어 둔 전투 선택이 정한다. 그래서 전투 선택보다 나중에 부른다.</summary>
        public void Initialize(GameSession session, BoardInput input, BoardView boardView, PlacementPreviewView preview)
        {
            Unbind();

            _session = session;
            _input = input;
            _boardView = boardView;
            Model = new PlacementDraft(session);
            if (_arrow == null)
            {
                _arrow = new GameObject("PlacementArrow").AddComponent<PlacementArrowView>();
                _arrow.transform.SetParent(transform, false);
            }

            Model.HighlightsChanged += Draw;
            _input.CellClicked += Model.OnCellClicked;
            _input.CancelClicked += Model.OnCancelClicked;
            _input.HoverChanged += Model.OnHoverChanged;
            _input.DragStarted += Model.BeginDrag;
            _input.DragEnded += Model.EndDrag;
            _input.CanDragFrom = Model.CanDrag;
            _input.PickPreview = preview.Pick;
            _battleOverlap = _input.ResolveOverlap;
            _input.ResolveOverlap = ResolveOverlap;
            _session.StateChanged += Model.OnStateChanged;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (Model == null)
                return;

            Model.HighlightsChanged -= Draw;
            _input.CellClicked -= Model.OnCellClicked;
            _input.CancelClicked -= Model.OnCancelClicked;
            _input.HoverChanged -= Model.OnHoverChanged;
            _input.DragStarted -= Model.BeginDrag;
            _input.DragEnded -= Model.EndDrag;
            _input.CanDragFrom = null;
            _input.PickPreview = null;
            _input.ResolveOverlap = _battleOverlap;
            _session.StateChanged -= Model.OnStateChanged;
        }

        private Position ResolveOverlap(Position unitCell, Position floorCell)
        {
            if (Model.PlacingTeam.HasValue || _battleOverlap == null)
                return Model.ResolveOverlap(unitCell, floorCell);

            return _battleOverlap(unitCell, floorCell);
        }

        private void Draw()
        {
            _boardView.ClearHighlights();
            foreach ((Position cell, CellHighlight kind) in Model.Highlights)
                _boardView.Highlight(cell, kind);

            if (Model.SelectedCell.HasValue && Model.TargetCell.HasValue)
                _arrow.Show(_session.Coordinates.ToWorld(Model.SelectedCell.Value), _session.Coordinates.ToWorld(Model.TargetCell.Value), Model.IsSwapTarget);
            else
                _arrow.Hide();
        }
    }
}
