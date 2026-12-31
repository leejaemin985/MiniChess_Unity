using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Spells;

namespace MiniChess.Bot
{
    /// <summary>편성과 배치 도우미. 편성 규칙(팀당 인원, 팀 안 중복 금지)과 배치 규칙(편성 전원, 자기 시작 칸)에 맞는 후보를 만든다.</summary>
    public static class BotPlacement
    {
        /// <summary>필수 수치가 모두 채워져 경기에 쓸 수 있는 캐릭터.</summary>
        public static List<CharacterDefinition> GetPlayableCharacters(GameController game)
        {
            return game.GetCharacters().Where(character => character.GetMissingFields().Count == 0).ToList();
        }

        /// <summary>
        /// 편성과 함께 낼 스펠. preferred 가 이 경기에서 고를 수 있는 스펠이면 그것, 아니면 무작위. 스펠이 없는 경기면 null.
        /// 스펠은 서로 성능이 비슷하게 맞추는 값이라 특정 스펠로 치우치지 않게 고른다.
        /// </summary>
        public static string PickSpell(GameController game, Random random, string preferred = null)
        {
            IReadOnlyList<SpellDefinition> spells = game.GetSpells();
            if (spells.Count == 0)
                return null;

            return spells.Any(spell => spell.Id == preferred) ? preferred : spells[random.Next(spells.Count)].Id;
        }

        /// <summary>무작위 편성.</summary>
        public static List<string> PickRandom(GameController game, Random random)
        {
            int count = game.State.Rules.Match.UnitsPerTeam;
            List<string> lineup = GetPlayableCharacters(game)
                .OrderBy(_ => random.Next())
                .Take(count)
                .Select(character => character.Id)
                .ToList();
            return RequireFull(lineup, count);
        }

        /// <summary>
        /// 역할을 섞은 편성(전투 2, 수호 1, 제어 1 을 우선, 모자라면 아무 역할).
        /// preferred 를 주면 그 편성을 쓴다.
        /// </summary>
        public static List<string> PickByRole(GameController game, Random random, IReadOnlyList<string> preferred = null)
        {
            int count = game.State.Rules.Match.UnitsPerTeam;
            List<CharacterDefinition> playable = GetPlayableCharacters(game);
            List<string> lineup = preferred != null && preferred.Count > 0
                ? preferred.Where(id => playable.Any(character => character.Id == id)).ToList()
                : ChooseByRole(playable, count, random).Select(character => character.Id).ToList();
            return RequireFull(lineup, count);
        }

        /// <summary>확정한 편성을 무작위 시작 칸에 둔다.</summary>
        public static List<UnitPlacement> PlaceRandom(GameController game, Team team, Random random)
        {
            IReadOnlyList<string> lineup = game.State.GetPlayer(team).Lineup;
            List<Position> cells = GetCells(game, team, lineup.Count)
                .OrderBy(_ => random.Next())
                .ToList();
            return lineup.Select((id, i) => new UnitPlacement(id, cells[i])).ToList();
        }

        /// <summary>
        /// 확정한 편성을 역할에 맞는 줄에 둔다. 근접(사거리 1) 유닛은 체력 높은 순으로 상대 쪽 앞줄 가운데에, 원거리 유닛은 뒷줄 가운데에 둔다.
        /// </summary>
        public static List<UnitPlacement> PlaceByRole(GameController game, Team team)
        {
            IReadOnlyList<string> lineup = game.State.GetPlayer(team).Lineup;
            List<CharacterDefinition> chosen = game.GetCharacters().Where(character => lineup.Contains(character.Id)).ToList();
            List<Position> cells = GetCells(game, team, lineup.Count);

            List<Position> enemyCells = game.GetPlacementCells(team == Team.Player1 ? Team.Player2 : Team.Player1).ToList();
            double centerX = (game.State.Board.Width - 1) / 2.0;
            double enemyY = enemyCells.Count > 0 ? enemyCells.Average(cell => cell.Y) : game.State.Board.Height / 2.0;

            // 앞줄 = 상대 시작 위치에 가까운 줄. 같은 줄이면 가운데부터.
            List<Position> front = cells.OrderBy(cell => Math.Abs(cell.Y - enemyY)).ThenBy(cell => Math.Abs(cell.X - centerX)).ToList();
            List<Position> back = cells.OrderByDescending(cell => Math.Abs(cell.Y - enemyY)).ThenBy(cell => Math.Abs(cell.X - centerX)).ToList();

            var used = new HashSet<Position>();
            var placements = new List<UnitPlacement>();
            foreach (CharacterDefinition character in chosen.OrderBy(c => c.AttackRange).ThenByDescending(c => c.MaxHp))
            {
                List<Position> order = character.AttackRange <= 1 ? front : back;
                Position cell = order.First(position => !used.Contains(position));
                used.Add(cell);
                placements.Add(new UnitPlacement(character.Id, cell));
            }

            return placements;
        }

        private static List<string> RequireFull(List<string> lineup, int count)
        {
            if (lineup.Count < count)
                throw new InvalidOperationException($"편성 불가: 캐릭터 {lineup.Count}, 필요 {count}");
            return lineup;
        }

        private static List<Position> GetCells(GameController game, Team team, int count)
        {
            List<Position> cells = game.GetPlacementCells(team).ToList();
            if (cells.Count < count)
                throw new InvalidOperationException($"{team} 배치 불가: 시작 칸 {cells.Count}, 필요 {count}");
            return cells;
        }

        private static List<CharacterDefinition> ChooseByRole(List<CharacterDefinition> playable, int count, Random random)
        {
            var wanted = new List<CharacterRole> { CharacterRole.Combat, CharacterRole.Combat, CharacterRole.Guardian, CharacterRole.Control };
            List<CharacterDefinition> pool = playable.OrderBy(_ => random.Next()).ToList();
            var chosen = new List<CharacterDefinition>();

            foreach (CharacterRole role in wanted.Take(count))
            {
                CharacterDefinition pick = pool.FirstOrDefault(character => character.Role == role);
                if (pick == null)
                    continue;
                chosen.Add(pick);
                pool.Remove(pick);
            }

            chosen.AddRange(pool.Take(count - chosen.Count));
            return chosen;
        }
    }
}
