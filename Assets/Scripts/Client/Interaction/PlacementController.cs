using MiniChess.Client.Board;
using MiniChess.Client.Bootstrap;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 배치(Setup) 단계의 Unity 쪽: 보드 입력(클릭, 취소)을 배치 모델(PlacementDraft)에 넘기고, 모델이 정한 하이라이트를 보드에 그린다.
    /// 편성, 임시 배치, 클릭 판단은 PlacementDraft 가 정한다.
    /// </summary>
    public class PlacementController : MonoBehaviour
    {
        private GameSession _session;
        private BoardInput _input;
        private BoardView _boardView;

        /// <summary>배치 모델. Initialize 전에는 null.</summary>
        public PlacementDraft Model { get; private set; }

        public void Initialize(GameSession session, BoardInput input, BoardView boardView)
        {
            Unbind();

            _session = session;
            _input = input;
            _boardView = boardView;
            Model = new PlacementDraft(session);

            Model.HighlightsChanged += Draw;
            _input.CellClicked += Model.OnCellClicked;
            _input.CancelClicked += Model.OnCancelClicked;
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
            _session.StateChanged -= Model.OnStateChanged;
        }

        private void Draw()
        {
            _boardView.ClearHighlights();
            foreach ((Position cell, CellHighlight kind) in Model.Highlights)
                _boardView.Highlight(cell, kind);
        }
    }
}
