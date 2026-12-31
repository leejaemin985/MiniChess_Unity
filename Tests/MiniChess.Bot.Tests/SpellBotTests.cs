using MiniChess.Bot.Eval;
using MiniChess.Bot.Rules;
using MiniChess.Bot.Search;
using MiniChess.Core.Actions;
using MiniChess.Core.Characters.Pieces;
using MiniChess.Core.Combat;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Data;
using MiniChess.Core.Presets;
using MiniChess.Core.Setup;
using MiniChess.Core.Spells;
using MiniChess.Core.State;
using MiniChess.Core.Turns;
using Xunit;

namespace MiniChess.Bot.Tests
{
    /// <summary>봇이 스펠을 고르고, 쓸 때와 아낄 때를 가리는지.</summary>
    public class SpellBotTests
    {
        private static readonly string[] Row4 = { "2..2", "....", "....", "1..1" };

        /// <summary>1 라운드부터 스펠을 쓸 수 있고 AP 가 가득한 작은 경기(1팀 선공).</summary>
        private static GameController Battle(string[] rows, string[] p1, string[] p2, string spell1, string spell2 = null, Action<GameRuleData> change = null)
        {
            GameRuleData rules = PrototypeTestPreset.CreateRules();
            rules.Match.UnitsPerTeam = p1.Length;
            rules.Spell.UnlockRound = 1;
            rules.Ap.StartAp = rules.Ap.MaxAp;
            change?.Invoke(rules);
            return QuickBattleFactory.Create(rules, new MapData { Name = "SpellBotTest", Rows = rows }, PrototypeTestPreset.CreateCharacters(),
                p1, p2, PrototypeTestPreset.CreateSkills(), spell1, spell2);
        }

        private static BotPlayer Bot(string kind) => kind == "Rule" ? new RuleBot(1) : new SearchBot(1);

        private static void AssertCasts(string kind, GameController game, string spellId)
        {
            List<BotAction> played = BotMatch.PlayTurn(game, Bot(kind));
            Assert.True(played.Any(action => action.Kind == BotActionKind.CastSpell && action.SpellId == spellId), string.Join(" / ", played));
        }

        public static TheoryData<string> AllSpells()
        {
            var data = new TheoryData<string>();
            foreach (SpellDefinition spell in BotMatchTests.CreatePresetGame(1).GetSpells())
                data.Add(spell.Id);
            return data;
        }

        [Theory]
        [InlineData(BotDifficulty.Easy)]
        [InlineData(BotDifficulty.Normal)]
        [InlineData(BotDifficulty.Hard)]
        public void Every_difficulty_picks_a_spell(BotDifficulty difficulty)
        {
            var picked = new HashSet<string>();
            for (int seed = 1; seed <= 20; seed++)
            {
                GameController game = BotMatchTests.CreatePresetGame(seed);
                BotMatch.SelectLineup(game, Team.Player1, BotFactory.Create(difficulty, seed));
                picked.Add(game.State.GetPlayer(Team.Player1).SpellId);
            }

            Assert.DoesNotContain(null, picked);
            Assert.True(picked.Count > 1, "항상 같은 스펠만 고름");
        }

        [Fact]
        public void Places_without_a_spell_when_the_match_has_none()
        {
            GameRuleData rules = PrototypeTestPreset.CreateRules();
            rules.Spell = null;
            GameController game = GameController.Create(new GameConfig
            {
                Rules = rules,
                Map = PrototypeTestPreset.CreateTestMap(),
                Characters = PrototypeTestPreset.CreateCharacters(),
                Skills = PrototypeTestPreset.CreateSkills(),
                Seed = 1,
            });

            BotMatch.Run(game, new RuleBot(1), new SearchBot(2));

            Assert.True(game.State.IsGameOver);
        }

        [Theory]
        [MemberData(nameof(AllSpells))]
        public void Every_generated_cast_succeeds(string spellId)
        {
            GameController game = Battle(Row4, new[] { WarriorPiece.PieceId, ArcherPiece.PieceId }, new[] { WarriorPiece.PieceId, ArcherPiece.PieceId }, spellId);

            List<BotAction> casts = BotActionGenerator.Generate(game, Team.Player1).Where(action => action.Kind == BotActionKind.CastSpell).ToList();

            Assert.NotEmpty(casts);
            foreach (BotAction cast in casts)
            {
                GameController copy = game.Fork();
                Assert.True(cast.Execute(copy), $"실패: {cast}");
                Assert.DoesNotContain(BotActionGenerator.Generate(copy, Team.Player1), action => action.Kind == BotActionKind.CastSpell);
            }
        }

        // 두 봇이 같은 스펠을 들고 끝까지 둔다. 후보 생성과 판 평가가 실제 경기에서 거부되는 행동을 내지 않는다(거부되면 예외).
        [Theory]
        [MemberData(nameof(AllSpells))]
        public void Bots_finish_a_match_with_each_spell(string spellId)
        {
            GameController game = BotMatchTests.CreatePresetGame(3);

            BotMatch.Run(game, new SearchBot(1) { SpellId = spellId }, new RuleBot(2) { SpellId = spellId });

            Assert.True(game.State.IsGameOver);
            Assert.Equal(spellId, game.State.GetPlayer(Team.Player1).SpellId);
        }

        [Theory]
        [InlineData("Rule")]
        [InlineData("Search")]
        public void Stuns_the_last_enemy_that_threatens_my_unit(string kind)
        {
            AssertCasts(kind, Battle(new[] { ".2.", ".1.", "..." }, new[] { ArcherPiece.PieceId }, new[] { WarriorPiece.PieceId }, SpellIds.Stun), SpellIds.Stun);
        }

        // 피로도로 양쪽이 모두 죽는 턴이다. 불굴을 쓰면 살아남아 이긴다.
        [Theory]
        [InlineData("Rule")]
        [InlineData("Search")]
        public void Endures_a_lethal_fatigue(string kind)
        {
            GameController game = Battle(new[] { "2......", ".......", "......1" }, new[] { ArcherPiece.PieceId }, new[] { ArcherPiece.PieceId }, SpellIds.Endure,
                change: rules => rules.Fatigue = new FatigueRuleData { StartRound = 1, InitialDamage = 100, DamageIncreasePerRound = 0 });

            AssertCasts(kind, game, SpellIds.Endure);
            Assert.Equal(Team.Player1, game.State.Winner);
        }

        [Theory]
        [InlineData("Rule")]
        [InlineData("Search")]
        public void Recovers_only_after_losing_hp(string kind)
        {
            GameController game = Battle(new[] { "2......", ".......", "......1" }, new[] { ArcherPiece.PieceId }, new[] { ArcherPiece.PieceId }, SpellIds.Recover,
                change: rules => rules.Fatigue = new FatigueRuleData { StartRound = 1, InitialDamage = 5, DamageIncreasePerRound = 0 });

            BotAction full = BotActionGenerator.Generate(game, Team.Player1).Single(action => action.Kind == BotActionKind.CastSpell);
            Assert.True(new ActionScorer(new BoardAnalysis(game, Team.Player1, new BotWeights())).Score(full) < 0, "체력이 가득한데 회복이 이득으로 나옴");

            Assert.True(game.EndTurn(new EndTurnRequest(Team.Player1)).Success);
            Assert.True(game.EndTurn(new EndTurnRequest(Team.Player2)).Success);
            AssertCasts(kind, game, SpellIds.Recover);
        }

        [Theory]
        [InlineData("Rule")]
        [InlineData("Search")]
        public void Teleports_a_far_unit_into_the_fight(string kind)
        {
            var rows = new[] { "2......", ".......", ".......", ".......", ".......", ".......", "......1" };
            AssertCasts(kind, Battle(rows, new[] { WarriorPiece.PieceId }, new[] { ArcherPiece.PieceId }, SpellIds.Teleport), SpellIds.Teleport);
        }

        [Theory]
        [InlineData("Rule")]
        [InlineData("Search")]
        public void Shields_the_team_under_threat(string kind)
        {
            AssertCasts(kind, Battle(new[] { "2.2", "...", "1.1" }, new[] { WarriorPiece.PieceId, ArcherPiece.PieceId }, new[] { WarriorPiece.PieceId, ArcherPiece.PieceId },
                SpellIds.Phalanx), SpellIds.Phalanx);
        }

        [Fact]
        public void Focus_mark_prefers_an_enemy_that_can_be_hit_this_turn()
        {
            GameController game = Battle(new[] { ".2.....", ".1.....", ".1.....", ".......", ".......", ".......", "......2" },
                new[] { WarriorPiece.PieceId, ArcherPiece.PieceId }, new[] { WarriorPiece.PieceId, ArcherPiece.PieceId }, SpellIds.FocusMark);
            var scorer = new ActionScorer(new BoardAnalysis(game, Team.Player1, new BotWeights()));

            BotAction best = BotActionGenerator.Generate(game, Team.Player1).Where(action => action.Kind == BotActionKind.CastSpell).OrderByDescending(scorer.Score).First();

            Assert.Equal(1, best.Targets[0].X);
            AssertCasts("Search", game, SpellIds.FocusMark);
        }

        [Fact]
        public void Damage_value_counts_the_focus_mark_once_per_hit()
        {
            GameController game = Battle(new[] { ".2.", ".1.", "..." }, new[] { ArcherPiece.PieceId }, new[] { WarriorPiece.PieceId }, SpellIds.FocusMark);
            Unit attacker = game.State.GetPlayer(Team.Player1).Units[0];
            Unit target = game.State.GetPlayer(Team.Player2).Units[0];
            int bonus = game.State.Rules.Spell.FocusMark.BonusDamage;
            Assert.True(game.CastSpell(new CastSpellRequest(Team.Player1, new[] { target.Position.Value })).Success);

            var a = new BoardAnalysis(game, Team.Player1, new BotWeights());

            Assert.Equal(2 + bonus, a.DamageValue(attacker, target, 2, DamageType.Direct), 3);
            Assert.Equal(2 + bonus, a.DamageValue(attacker, target, 2, DamageType.Direct, dealtBefore: 2 + bonus), 3);
            Assert.Equal(2, a.DamageValue(attacker, target, 2, DamageType.Area), 3);
        }

        [Fact]
        public void Damage_value_does_not_expect_a_kill_on_an_enduring_enemy()
        {
            GameController game = Battle(new[] { ".2.", ".1.", "..." }, new[] { WarriorPiece.PieceId }, new[] { WarriorPiece.PieceId }, SpellIds.Endure);
            Unit enduring = game.State.GetPlayer(Team.Player1).Units[0];
            Assert.True(game.CastSpell(new CastSpellRequest(Team.Player1, new[] { enduring.Position.Value })).Success);
            Assert.True(game.EndTurn(new EndTurnRequest(Team.Player1)).Success);

            var a = new BoardAnalysis(game, Team.Player2, new BotWeights());

            Assert.Equal(enduring.Stats.CurrentHp - 1, a.DamageValue(game.State.GetPlayer(Team.Player2).Units[0], enduring, 1000, DamageType.Direct), 3);
        }

        // 스펠을 쓰면 준비 상태만큼 판 점수가 내려가고, 쿨타임이 끝나면 돌아온다.
        [Fact]
        public void Ready_term_drops_after_casting_and_comes_back()
        {
            GameController game = Battle(new[] { "2......", ".......", "......1" }, new[] { ArcherPiece.PieceId }, new[] { ArcherPiece.PieceId }, SpellIds.Phalanx);
            var weights = new BotWeights();
            double Ready() => Evaluator.CreateDefault().Explain(game, Team.Player1, weights, stalled: false).Single(part => part.Name == "SpellReady").Score;
            Assert.Equal(weights.SpellReady, Ready(), 3);

            Assert.True(game.CastSpell(new CastSpellRequest(Team.Player1, new Position[0])).Success);
            Assert.Equal(0, Ready(), 3);

            for (int i = 0; i < game.State.Rules.Spell.CooldownTurns * 2; i++)
                Assert.True(game.EndTurn(new EndTurnRequest(game.State.CurrentTeam)).Success);
            Assert.Equal(weights.SpellReady, Ready(), 3);
        }
    }
}
