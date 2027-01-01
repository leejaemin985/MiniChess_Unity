using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Board;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Data;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 전투 전 두 단계의 확정 전 입력. 한 화면 교대 플레이라 선공 팀부터 한 팀씩 한다. 봇 팀은 BotDriver 가 한다.
    ///   1) 편성(Lineup): 캐릭터 선택 화면에서 팀 인원만큼 골라(LineupDraft, ToggleLineup) 스펠 하나와 함께(SelectSpell) 확정한다(ConfirmLineup). 상대가 아직이면 기다린다(IsWaitingForLineup).
    ///   2) 배치(Setup): 편성한 캐릭터 선택 → 자기 시작 칸 클릭 → 배치. 놓은 캐릭터는 칸을 눌러 고른 뒤 다른 칸을 누르거나, 그대로 끌어(BeginDrag, EndDrag) 옮긴다. 옮길 칸에 다른 캐릭터가 있으면 자리를 맞바꾼다.
    ///   팀 인원을 다 놓으면 확정할 수 있다. 확정은 둘 다 코어 요청으로 보낸다(규칙 검사는 코어가 한다).
    /// 확정 전에 고른 것은 클라이언트에만 있는 임시 목록이고, 확정한 편성은 경기 상태에서 읽는다.
    /// 어떤 칸을 칠할지(Highlights)까지 정하고, 입력을 받아 넘기고 보드에 그리는 일은 Unity 쪽(PlacementController)이 한다.
    /// </summary>
    public sealed class PlacementDraft
    {
        private readonly IPlacementHost _host;

        private readonly Dictionary<Position, string> _pending = new Dictionary<Position, string>();
        private readonly List<string> _lineupDraft = new List<string>();
        private string _selectedCharacterId;

        /// <summary>지금 가리키는 칸(OnHoverChanged). 고르거나 놓으면 비워, 손가락을 뗀 뒤에 남은 칸이 옮길 칸으로 보이지 않게 한다.</summary>
        private Position? _hovered;

        /// <summary>임시 배치가 속한 경기(IPlacementHost.MatchId). 온라인은 상태가 바뀔 때마다 Game 객체가 새로 만들어지므로 번호로 비교한다.</summary>
        private int _matchId = -1;

        public PlacementDraft(IPlacementHost host)
        {
            _host = host;
        }

        /// <summary>지금 이 화면에서 편성을 고르는 팀. 편성 단계가 아니거나 이 화면의 팀이 모두 골랐으면 null.</summary>
        public Team? PickingTeam { get; private set; }

        /// <summary>이 화면의 팀은 편성을 확정했고 상대가 고르기를 기다리는지. 확정한 편성과 스펠은 LineupDraft, SpellId 에 남는다.</summary>
        public bool IsWaitingForLineup { get; private set; }

        /// <summary>지금 이 화면에서 배치 중인 팀. 배치 단계가 아니거나 이 화면이 조작하지 않는 팀(봇, 온라인 상대)이면 null.</summary>
        public Team? PlacingTeam { get; private set; }

        /// <summary>확정 전 배치(칸 → 캐릭터 Id).</summary>
        public IReadOnlyDictionary<Position, string> Pending => _pending;

        /// <summary>고른 캐릭터(다음에 놓거나 옮길 캐릭터). 없으면 null.</summary>
        public string SelectedCharacterId => _selectedCharacterId;

        /// <summary>고른 캐릭터가 지금 놓인 칸. 고르지 않았거나 아직 놓지 않았으면 null.</summary>
        public Position? SelectedCell => FindCell(_selectedCharacterId);

        /// <summary>고른 캐릭터를 놓거나 옮길 칸의 미리보기(지금 가리키는 시작 칸). 없으면 null.</summary>
        public Position? TargetCell => _selectedCharacterId != null && _hovered.HasValue && _hovered != SelectedCell && IsStartCell(_hovered.Value)
            ? _hovered
            : null;

        /// <summary>미리보기대로 놓으면 두 캐릭터가 자리를 맞바꾸는지.</summary>
        public bool IsSwapTarget => SelectedCell.HasValue && TargetCell.HasValue && _pending.ContainsKey(TargetCell.Value);

        /// <summary>배치 중인 팀이 확정한 편성(고른 순서). 배치 중이 아니면 비어 있다.</summary>
        public IReadOnlyList<string> Lineup { get; private set; } = Array.Empty<string>();

        /// <summary>캐릭터 선택 화면에서 고르는 중인 편성(고른 순서).</summary>
        public IReadOnlyList<string> LineupDraft => _lineupDraft;

        /// <summary>편성과 함께 고른 스펠. 고르기 전이면 null. 다음 팀이나 새 경기면 비운다.</summary>
        public string SpellId { get; private set; }

        /// <summary>스펠을 골라야 하는데 아직 고르지 않았는지. 코어는 스펠 없는 편성도 받지만 이 화면은 고르게 한다.</summary>
        public bool NeedsSpell => SpellId == null && _host.Game != null && _host.Game.GetSpells().Count > 0;

        /// <summary>고르는 중인 편성이 팀 인원을 다 채웠는지.</summary>
        public bool IsLineupFull => PickingTeam.HasValue && _lineupDraft.Count == RequiredCount;

        public int RequiredCount => _host.Game?.State.Rules.Match.UnitsPerTeam ?? 0;

        /// <summary>팀 인원과 스펠을 다 골랐는지(편성 확정 버튼).</summary>
        public bool CanConfirmLineup => IsLineupFull && !NeedsSpell;

        public bool CanConfirm => PlacingTeam.HasValue && _pending.Count == RequiredCount;

        /// <summary>편성하거나 배치 중인 팀, 편성, 스펠, 임시 배치, 선택 캐릭터가 바뀌었다.</summary>
        public event Action Changed;

        /// <summary>
        /// 칠할 칸(Highlights)이 바뀌었다. 배치 중이었거나 배치 중일 때만 알린다(전투 중의 하이라이트는 전투 선택 몫이라 지우지 않는다).
        /// </summary>
        public event Action HighlightsChanged;

        /// <summary>자기 시작 칸. 빈 칸, 놓은 칸, 고른 캐릭터의 칸, 놓을 칸을 나눈다. 배치 중이 아니면 비어 있다.</summary>
        public IEnumerable<(Position Cell, CellHighlight Kind)> Highlights
        {
            get
            {
                if (!PlacingTeam.HasValue || _host.Game == null)
                    yield break;

                foreach (Position cell in _host.Game.GetPlacementCells(PlacingTeam.Value))
                    yield return (cell, GetHighlight(cell));
            }
        }

        private CellHighlight GetHighlight(Position cell)
        {
            if (cell == SelectedCell)
                return CellHighlight.PlaceSelected;
            if (cell == TargetCell)
                return CellHighlight.PlaceTarget;
            return _pending.ContainsKey(cell) ? CellHighlight.Placed : CellHighlight.PlaceCell;
        }

        /// <summary>캐릭터를 편성할 수 있는지(필수 수치가 채워졌는지).</summary>
        public static bool IsConfigured(CharacterDefinition character)
        {
            return character.GetMissingFields().Count == 0;
        }

        /// <summary>편성에 넣거나 뺄 수 있는지. 빼기는 늘 되고, 넣기는 자리가 남았고 쓸 수 있는 캐릭터만. 고르는 팀이 없으면(확정 뒤) 안 된다.</summary>
        public bool CanToggleLineup(CharacterDefinition character)
        {
            if (character == null || !PickingTeam.HasValue)
                return false;

            return _lineupDraft.Contains(character.Id) || (_lineupDraft.Count < RequiredCount && IsConfigured(character));
        }

        /// <summary>고르는 중인 편성에 넣거나(없으면) 뺀다(있으면).</summary>
        public void ToggleLineup(CharacterDefinition character)
        {
            if (!CanToggleLineup(character))
                return;

            if (!_lineupDraft.Remove(character.Id))
                _lineupDraft.Add(character.Id);
            Changed?.Invoke();
        }

        /// <summary>스펠을 고른다(이번 경기에 있는 스펠만). 편성을 확정하기 전에만 바꿀 수 있다.</summary>
        public void SelectSpell(string spellId)
        {
            if (!PickingTeam.HasValue || _host.Game.GetSpells().All(spell => spell.Id != spellId))
                return;

            SpellId = spellId;
            Changed?.Invoke();
        }

        /// <summary>고르는 중인 편성과 스펠을 코어에 확정 요청한다. 성공하면 다음 팀, 상대 기다리기, 배치 가운데 하나로 넘어간다(OnStateChanged).</summary>
        public void ConfirmLineup()
        {
            if (CanConfirmLineup)
                _host.TrySelectLineup(PickingTeam.Value, _lineupDraft.ToList(), SpellId);
        }

        /// <summary>놓거나 옮길 캐릭터를 고른다(편성한 캐릭터만). 같은 캐릭터를 다시 고르면 선택을 푼다.</summary>
        public void SelectCharacter(string characterId)
        {
            if (!PlacingTeam.HasValue || !Lineup.Contains(characterId))
                return;

            Select(_selectedCharacterId == characterId ? null : characterId);
        }

        public bool IsPlaced(string characterId)
        {
            return _pending.ContainsValue(characterId);
        }

        /// <summary>임시 배치를 코어에 확정 요청한다. 성공하면 다음 팀 배치 또는 Battle 로 넘어간다(OnStateChanged).</summary>
        public void Confirm()
        {
            if (!PlacingTeam.HasValue)
                return;

            List<UnitPlacement> placements = _pending
                .Select(pair => new UnitPlacement(pair.Value, pair.Key))
                .ToList();

            _host.TryPlaceUnits(PlacingTeam.Value, placements);
        }

        /// <summary>경기 상태가 바뀌었다: 편성하거나 배치할 팀을 다시 정하고, 다음 팀으로 넘어가거나 새 경기면 확정 전에 고른 것을 비운다.</summary>
        public void OnStateChanged()
        {
            bool newMatch = _host.MatchId != _matchId;
            _matchId = _host.MatchId;

            RefreshLineupStep(newMatch);
            RefreshPlacementStep(newMatch);
            Changed?.Invoke();
        }

        private void RefreshLineupStep(bool newMatch)
        {
            GameState state = _host.Game?.State;
            Team? team = _host.GetPickingTeam(state);
            Team? waiting = team.HasValue ? null : FindWaitingTeam(state);

            // 상대가 먼저 확정해 상태가 바뀐 것만으로는 고르던 것을 비우지 않는다.
            if (newMatch || team != PickingTeam)
            {
                _lineupDraft.Clear();
                SpellId = null;
            }

            if (waiting.HasValue)
            {
                PlayerState player = state.GetPlayer(waiting.Value);
                _lineupDraft.Clear();
                _lineupDraft.AddRange(player.Lineup);
                SpellId = player.SpellId;
            }

            PickingTeam = team;
            IsWaitingForLineup = waiting.HasValue;
        }

        /// <summary>편성 단계에서 이미 확정한 이 화면의 팀. 없으면(편성 단계가 아니거나 조작하는 팀이 없음) null.</summary>
        private Team? FindWaitingTeam(GameState state)
        {
            if (state == null || state.Phase != GamePhase.Lineup)
                return null;

            foreach (Team team in new[] { Team.Player1, Team.Player2 })
            {
                if (_host.IsLocallyControlled(team) && state.GetPlayer(team).HasLineup)
                    return team;
            }

            return null;
        }

        private void RefreshPlacementStep(bool newMatch)
        {
            Team? team = _host.GetPlacingTeam(_host.Game?.State);

            // 봇 팀의 배치는 BotDriver 가 한다. 이 화면에서 조작하지 않는 팀이면 사람 배치 입력은 받지 않는다.
            if (team.HasValue && !_host.IsLocallyControlled(team.Value))
                team = null;

            // 다음 팀으로 넘어가거나 새 경기가 시작되면 임시 배치를 비운다.
            // (상대가 먼저 배치를 확정해 상태가 바뀐 것만으로는 비우지 않는다.)
            if (newMatch || team != PlacingTeam)
            {
                _pending.Clear();
                _selectedCharacterId = null;
                _hovered = null;
            }

            bool wasPlacing = PlacingTeam.HasValue;
            PlacingTeam = team;
            Lineup = team.HasValue ? _host.Game.State.GetPlayer(team.Value).Lineup : Array.Empty<string>();
            if (wasPlacing || team.HasValue)
                HighlightsChanged?.Invoke();
        }

        /// <summary>
        /// 칸을 눌렀다. 고른 캐릭터가 있으면 그 칸에 놓고(MoveSelectedTo), 없으면 그 칸에 놓인 캐릭터를 고른다. 고른 캐릭터의 칸을 다시 누르면 선택을 푼다.
        /// 시작 칸이 아니거나, 빈 칸인데 고른 캐릭터가 없거나, 인원이 다 찼으면 안내만 한다.
        /// </summary>
        public void OnCellClicked(Position? clicked)
        {
            if (!PlacingTeam.HasValue || !clicked.HasValue)
                return;

            Position cell = clicked.Value;
            if (_selectedCharacterId == null && _pending.TryGetValue(cell, out string placedId))
            {
                Select(placedId);
                return;
            }

            if (cell == SelectedCell)
            {
                Select(null);
                return;
            }

            string failure = GetPlaceFailure(cell);
            if (failure != null)
            {
                _host.ReportFailure(failure);
                return;
            }

            MoveSelectedTo(cell);
        }

        /// <summary>가리키는 칸이 바뀌었다(끄는 중에는 끌고 온 칸). 놓을 칸의 미리보기가 바뀌면 다시 그린다.</summary>
        public void OnHoverChanged(Position? hovered)
        {
            Position? before = TargetCell;
            _hovered = hovered;
            if (PlacingTeam.HasValue && before != TargetCell)
                HighlightsChanged?.Invoke();
        }

        /// <summary>그 칸에서 끌기를 시작할 수 있는지(내가 놓은 캐릭터가 있는 칸).</summary>
        public bool CanDrag(Position cell) => PlacingTeam.HasValue && _pending.ContainsKey(cell);

        /// <summary>놓은 캐릭터를 끌기 시작했다. 그 캐릭터를 고른다.</summary>
        public void BeginDrag(Position cell)
        {
            if (CanDrag(cell))
                Select(_pending[cell]);
        }

        /// <summary>끌던 캐릭터를 놓았다. 다른 시작 칸이면 옮기고(있던 캐릭터와는 맞바꾼다), 아니면(밖이나 제자리, 끌기 취소) 고른 채로 제자리에 둔다.</summary>
        public void EndDrag(Position? dropped)
        {
            if (!SelectedCell.HasValue)
                return;

            if (dropped.HasValue && dropped != SelectedCell && IsStartCell(dropped.Value))
                MoveSelectedTo(dropped.Value);
            else
                Select(_selectedCharacterId);
        }

        /// <summary>
        /// 누른 곳이 놓인 캐릭터의 몸(unitCell)과 그 뒤 바닥 칸(floorCell)에 함께 걸렸을 때 쓸 칸(BoardInput.ResolveOverlap).
        /// 몸이 먼저이고, 고른 캐릭터 자신의 몸이 시작 칸을 가리면 그 칸(옮길 칸)이다.
        /// </summary>
        public Position ResolveOverlap(Position unitCell, Position floorCell) =>
            unitCell == SelectedCell && IsStartCell(floorCell) ? floorCell : unitCell;

        /// <summary>
        /// 고른 캐릭터를 시작 칸 cell 에 놓고 선택을 푼다. 그 칸에 다른 캐릭터가 있으면 자리를 맞바꾸고,
        /// 고른 캐릭터가 아직 놓이지 않았으면 있던 캐릭터가 빠지면서 고른 상태가 된다(이어서 놓을 수 있게).
        /// </summary>
        private void MoveSelectedTo(Position cell)
        {
            Position? from = SelectedCell;
            _pending.TryGetValue(cell, out string other);
            if (from.HasValue)
                _pending.Remove(from.Value);

            _pending[cell] = _selectedCharacterId;
            if (from.HasValue && other != null)
            {
                _pending[from.Value] = other;
                other = null;
            }

            Select(other);
        }

        /// <summary>고른 캐릭터를 바꾸고 알린다. null 이면 선택을 푼다.</summary>
        private void Select(string characterId)
        {
            _selectedCharacterId = characterId;
            _hovered = null;
            HighlightsChanged?.Invoke();
            Changed?.Invoke();
        }

        private Position? FindCell(string characterId)
        {
            foreach (KeyValuePair<Position, string> pair in _pending)
            {
                if (pair.Value == characterId)
                    return pair.Key;
            }

            return null;
        }

        private bool IsStartCell(Position cell) =>
            PlacingTeam.HasValue && _host.Game != null && _host.Game.GetPlacementCells(PlacingTeam.Value).Contains(cell);

        /// <summary>취소(우클릭, 빈 곳): 고른 캐릭터를 푼다.</summary>
        public void OnCancelClicked()
        {
            if (!PlacingTeam.HasValue || _selectedCharacterId == null)
                return;

            Select(null);
        }

        /// <summary>칸 cell 에 고른 캐릭터를 놓을 수 없는 이유(화면 문구). 놓을 수 있으면 null.</summary>
        private string GetPlaceFailure(Position cell)
        {
            if (!IsStartCell(cell))
                return "자기 영역(시작 칸)에만 배치할 수 있습니다";
            if (_selectedCharacterId == null)
                return "배치할 캐릭터를 먼저 고르세요";
            if (!_pending.ContainsKey(cell) && !IsPlaced(_selectedCharacterId) && _pending.Count >= RequiredCount)
                return $"팀당 {RequiredCount}명까지 배치할 수 있습니다";
            return null;
        }
    }
}
