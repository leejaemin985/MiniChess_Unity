using MiniChess.Client.Board;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Units;
using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 전투 단계 선택의 Unity 쪽: 보드 입력(클릭, 취소, 마우스를 올린 칸, 겹친 탭)을 선택 모델(BattleSelection)에 넘기고,
    /// 모델이 만든 하이라이트를 보드에 그린다. 무엇을 고르고 어떤 칸을 칠할지는 BattleSelection 이 정한다.
    /// </summary>
    public class SelectionController : MonoBehaviour
    {
        private GameSession _session;
        private BoardInput _input;
        private BoardView _boardView;
        private UnitsView _units;

        /// <summary>선택 모델. Initialize 전에는 null.</summary>
        public BattleSelection Model { get; private set; }

        public void Initialize(GameSession session, BoardInput input, BoardView boardView, UnitsView units)
        {
            Unbind();

            _session = session;
            _input = input;
            _boardView = boardView;
            _units = units;
            Model = new BattleSelection(session, () => _input.HoveredCell);

            Model.PreviewChanged += Draw;
            _input.CellClicked += OnTap;
            _input.CancelClicked += Model.OnCancelClicked;
            _input.HoverChanged += Model.OnHoverChanged;
            _input.ResolveOverlap = Model.ResolveOverlap;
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

            Model.PreviewChanged -= Draw;
            _input.CellClicked -= OnTap;
            _input.CancelClicked -= Model.OnCancelClicked;
            _input.HoverChanged -= Model.OnHoverChanged;
            _input.ResolveOverlap = null;
            _session.StateChanged -= Model.OnStateChanged;
        }

        private void OnTap(Position? cell)
        {
            if (!_session.IsBusy)
                _boardView.ResumeHighlights();
            Model.OnCellClicked(cell);
        }

        private void Draw()
        {
            if (!_session.IsBusy && (Model.PendingSkillId != null || Model.IsAttackPending))
                _boardView.ResumeHighlights();
            _units.PreviewDamage(Model.PreviewEnemies, _session.IsBusy ? 0 : Model.PreviewDamagePerEnemy);
            _boardView.ClearHighlights();
            foreach ((Position cell, CellHighlight kind) in Model.Highlights)
                _boardView.Highlight(cell, kind);
        }
    }
}
