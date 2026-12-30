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
    /// 배치(Setup) 단계의 편성과 확정 전 배치. 한 화면 교대 플레이라 선공 팀부터 한 팀씩 배치한다. 봇 팀은 BotDriver 가 배치한다.
    ///   1) 편성: 캐릭터 선택 화면에서 팀 인원만큼 골라(LineupDraft, ToggleLineup) 스펠 하나와 함께(SelectSpell) 확정한다(ConfirmLineup). 확정 전에는 배치 입력을 받지 않는다.
    ///   2) 배치: 편성한 캐릭터 선택 → 자기 시작 칸 클릭 → 배치. 놓인 칸을 다시 클릭하면 빼고 그 캐릭터를 다시 고른 상태가 된다.
    ///   팀 인원을 다 놓으면 확정할 수 있고, 확정은 코어 배치 요청으로 보낸다(규칙 검사는 코어가 한다).
    /// 편성과 확정 전 배치는 클라이언트에만 있는 임시 목록이다(코어는 배치 요청의 캐릭터로 편성을 안다).
    /// 어떤 칸을 칠할지(Highlights)까지 정하고, 입력을 받아 넘기고 보드에 그리는 일은 Unity 쪽(PlacementController)이 한다.
    /// </summary>
    public sealed class PlacementDraft
    {
        private readonly IPlacementHost _host;

        private readonly Dictionary<Position, string> _pending = new Dictionary<Position, string>();
        private readonly List<string> _lineup = new List<string>();
        private readonly List<string> _lineupDraft = new List<string>();
        private string _selectedCharacterId;

        /// <summary>임시 배치가 속한 경기(IPlacementHost.MatchId). 온라인은 상태가 바뀔 때마다 Game 객체가 새로 만들어지므로 번호로 비교한다.</summary>
        private int _matchId = -1;

        public PlacementDraft(IPlacementHost host)
        {
            _host = host;
        }

        /// <summary>지금 이 화면에서 배치 중인 팀. 배치 단계가 아니거나 이 화면이 조작하지 않는 팀(봇, 온라인 상대)이면 null.</summary>
        public Team? PlacingTeam { get; private set; }

        /// <summary>확정 전 배치(칸 → 캐릭터 Id).</summary>
        public IReadOnlyDictionary<Position, string> Pending => _pending;

        /// <summary>다음에 놓을 캐릭터. 없으면 null.</summary>
        public string SelectedCharacterId => _selectedCharacterId;

        /// <summary>확정한 편성(고른 순서). 확정 전이면 마지막으로 확정했던 편성(다시 고를 때 처음 값)이고, 없으면 비어 있다.</summary>
        public IReadOnlyList<string> Lineup => _lineup;

        /// <summary>캐릭터 선택 화면에서 고르는 중인 편성(고른 순서). StartLineupEdit 로 시작한다.</summary>
        public IReadOnlyList<string> LineupDraft => _lineupDraft;

        /// <summary>배치 중인 팀이 편성을 확정했는지. 확정 전에는 캐릭터 선택 화면, 확정 뒤에는 배치 패널이 보인다.</summary>
        public bool IsLineupConfirmed { get; private set; }

        /// <summary>이 팀이 고른 스펠. 고르기 전이면 null. 편성 변경으로 돌아와도 남고, 다음 팀이나 새 경기면 비운다.</summary>
        public string SpellId { get; private set; }

        /// <summary>스펠을 골라야 하는데 아직 고르지 않았는지. 코어는 스펠 없는 배치도 받지만 이 화면은 고르게 한다.</summary>
        public bool NeedsSpell => SpellId == null && _host.Game != null && _host.Game.GetSpells().Count > 0;

        /// <summary>고르는 중인 편성이 팀 인원을 다 채웠는지.</summary>
        public bool IsLineupFull => PlacingTeam.HasValue && _lineupDraft.Count == RequiredCount;

        public int RequiredCount => _host.Game?.State.Rules.Match.UnitsPerTeam ?? 0;

        /// <summary>팀 인원과 스펠을 다 골랐는지(배치 시작 버튼).</summary>
        public bool CanConfirmLineup => IsLineupFull && !NeedsSpell;

        public bool CanConfirm => PlacingTeam.HasValue && IsLineupConfirmed && _pending.Count == RequiredCount;

        /// <summary>배치 중인 팀, 편성, 스펠, 임시 배치, 선택 캐릭터가 바뀌었다.</summary>
        public event Action Changed;

        /// <summary>
        /// 칠할 칸(Highlights)이 바뀌었다. 배치 중이었거나 배치 중일 때만 알린다(전투 중의 하이라이트는 전투 선택 몫이라 지우지 않는다).
        /// </summary>
        public event Action HighlightsChanged;

        /// <summary>자기 시작 칸은 이동 색, 이미 놓은 칸은 선택 색. 편성 중(선택 화면)이거나 배치 중이 아니면 비어 있다.</summary>
        public IEnumerable<(Position Cell, CellHighlight Kind)> Highlights
        {
            get
            {
                if (!PlacingTeam.HasValue || !IsLineupConfirmed || _host.Game == null)
                    yield break;

                foreach (Position cell in _host.Game.GetPlacementCells(PlacingTeam.Value))
                    yield return (cell, _pending.ContainsKey(cell) ? CellHighlight.Selected : CellHighlight.Move);
            }
        }

        /// <summary>캐릭터를 배치에 쓸 수 있는지(필수 수치가 채워졌는지).</summary>
        public static bool IsConfigured(CharacterDefinition character)
        {
            return character.GetMissingFields().Count == 0;
        }

        /// <summary>
        /// 캐릭터 선택 화면을 열 때 고르는 중인 편성을 지난 편성(편성 변경으로 돌아왔으면)으로 채운다. 이번 경기에 없는 캐릭터는 뺀다.
        /// </summary>
        public void StartLineupEdit(IEnumerable<string> availableCharacterIds)
        {
            var available = new HashSet<string>(availableCharacterIds);
            _lineupDraft.Clear();
            _lineupDraft.AddRange(_lineup.Where(available.Contains));
        }

        /// <summary>편성에 넣거나 뺄 수 있는지. 빼기는 늘 되고, 넣기는 자리가 남았고 배치에 쓸 수 있는 캐릭터만.</summary>
        public bool CanToggleLineup(CharacterDefinition character)
        {
            if (character == null)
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
            if (!PlacingTeam.HasValue || IsLineupConfirmed || _host.Game.GetSpells().All(spell => spell.Id != spellId))
                return;

            SpellId = spellId;
            Changed?.Invoke();
        }

        /// <summary>고르는 중인 편성을 확정하고 배치로 넘어간다. 팀 인원만큼 겹치지 않게 고르고 스펠도 골라야 한다.</summary>
        public void ConfirmLineup()
        {
            if (!CanConfirmLineup || _lineupDraft.Distinct().Count() != _lineupDraft.Count)
                return;

            _lineup.Clear();
            _lineup.AddRange(_lineupDraft);
            IsLineupConfirmed = true;
            _pending.Clear();
            _selectedCharacterId = null;
            HighlightsChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>배치를 비우고 캐릭터 선택 화면으로 돌아간다(편성 변경). 지난 편성은 Lineup 에 남아 다시 고를 때 처음 값이 된다.</summary>
        public void ReopenLineup()
        {
            if (!PlacingTeam.HasValue)
                return;

            IsLineupConfirmed = false;
            _pending.Clear();
            _selectedCharacterId = null;
            HighlightsChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>다음에 놓을 캐릭터를 고른다(편성한 캐릭터만). 같은 캐릭터를 다시 고르면 선택을 푼다.</summary>
        public void SelectCharacter(string characterId)
        {
            if (!PlacingTeam.HasValue || !IsLineupConfirmed || !_lineup.Contains(characterId))
                return;

            _selectedCharacterId = _selectedCharacterId == characterId ? null : characterId;
            Changed?.Invoke();
        }

        public bool IsPlaced(string characterId)
        {
            return _pending.ContainsValue(characterId);
        }

        /// <summary>임시 배치와 스펠을 코어에 확정 요청한다. 성공하면 다음 팀 배치 또는 Battle 로 넘어간다(OnStateChanged).</summary>
        public void Confirm()
        {
            if (!PlacingTeam.HasValue)
                return;

            List<UnitPlacement> placements = _pending
                .Select(pair => new UnitPlacement(pair.Value, pair.Key))
                .ToList();

            _host.TryPlaceUnits(PlacingTeam.Value, placements, SpellId);
        }

        /// <summary>경기 상태가 바뀌었다: 배치할 팀을 다시 정하고, 다음 팀으로 넘어가거나 새 경기면 임시 배치를 비운다.</summary>
        public void OnStateChanged()
        {
            Team? team = _host.GetPlacingTeam(_host.Game?.State);

            // 봇 팀의 배치는 BotDriver 가 한다. 이 화면에서 조작하지 않는 팀이면 사람 배치 입력은 받지 않는다.
            if (team.HasValue && !_host.IsLocallyControlled(team.Value))
                team = null;

            // 다음 팀으로 넘어가거나 새 경기가 시작되면 임시 배치를 비운다.
            // (상대가 먼저 배치를 확정해 상태가 바뀐 것만으로는 비우지 않는다.)
            if (team != PlacingTeam || _host.MatchId != _matchId)
            {
                _pending.Clear();
                _lineup.Clear();
                SpellId = null;
                IsLineupConfirmed = false;
                _selectedCharacterId = null;
            }

            bool wasPlacing = PlacingTeam.HasValue;
            PlacingTeam = team;
            _matchId = _host.MatchId;
            if (wasPlacing || team.HasValue)
                HighlightsChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>
        /// 칸을 눌렀다. 놓인 칸이면 빼고 그 캐릭터를 다시 고른 상태로, 아니면 고른 캐릭터를 놓는다(이미 놓인 캐릭터면 자리를 옮긴다).
        /// 시작 칸이 아니거나, 고른 캐릭터가 없거나, 인원이 다 찼으면 안내만 한다.
        /// </summary>
        public void OnCellClicked(Position? clicked)
        {
            if (!PlacingTeam.HasValue || !IsLineupConfirmed || !clicked.HasValue)
                return;

            Position cell = clicked.Value;
            if (_pending.TryGetValue(cell, out string placedId))
            {
                _pending.Remove(cell);
                _selectedCharacterId = placedId;
                HighlightsChanged?.Invoke();
                Changed?.Invoke();
                return;
            }

            string failure = GetPlaceFailure(cell);
            if (failure != null)
            {
                _host.ReportFailure(failure);
                return;
            }

            foreach (Position previous in _pending.Where(pair => pair.Value == _selectedCharacterId).Select(pair => pair.Key).ToList())
                _pending.Remove(previous);

            _pending[cell] = _selectedCharacterId;
            _selectedCharacterId = null;
            HighlightsChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>취소(우클릭, 빈 곳): 고른 캐릭터를 푼다.</summary>
        public void OnCancelClicked()
        {
            if (!PlacingTeam.HasValue || _selectedCharacterId == null)
                return;

            _selectedCharacterId = null;
            Changed?.Invoke();
        }

        /// <summary>빈 칸 cell 에 고른 캐릭터를 놓을 수 없는 이유(화면 문구). 놓을 수 있으면 null.</summary>
        private string GetPlaceFailure(Position cell)
        {
            if (!_host.Game.GetPlacementCells(PlacingTeam.Value).Contains(cell))
                return "자기 영역(시작 칸)에만 배치할 수 있습니다";
            if (_selectedCharacterId == null)
                return "배치할 캐릭터를 먼저 고르세요";
            if (!_pending.ContainsValue(_selectedCharacterId) && _pending.Count >= RequiredCount)
                return $"팀당 {RequiredCount}명까지 배치할 수 있습니다";
            return null;
        }
    }
}
