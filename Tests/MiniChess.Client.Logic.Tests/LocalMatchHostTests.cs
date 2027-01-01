using MiniChess.Client.Channels;
using MiniChess.Client.Tests.Support;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.State;
using MiniChess.Protocol;
using MiniChess.Protocol.Requests;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>로컬 경기의 진행 쪽: 사람 vs 봇이면 사람 팀 시점(숨김 규칙 적용), 그 밖에는 실제 경기를 그대로 화면에 넘긴다.</summary>
    public class LocalMatchHostTests
    {
        [Fact]
        public void HumanVsBot_ViewIsRestoredForHumanTeam_AndHidesBotLineupAndPlacementUntilRevealed()
        {
            LocalMatchHost host = LocalMatchHost.Create(new LocalMatchSettings { Player2IsBot = true }, new TestLog());
            GameController view = host.CreateView();
            Assert.NotSame(host.Authority, view);
            Assert.True(view.IsReadOnly);

            GameController updated = null;
            host.Updated += (game, events) => updated = game;
            Assert.True(host.Submit(Team.Player2, RandomLineup(host, Team.Player2)));
            Assert.True(updated.State.GetPlayer(Team.Player2).HasLineup);
            Assert.Empty(updated.State.GetPlayer(Team.Player2).Lineup);
            Assert.True(host.Submit(Team.Player1, RandomLineup(host, Team.Player1)));
            Assert.Equal(host.Authority.State.GetPlayer(Team.Player2).Lineup, updated.State.GetPlayer(Team.Player2).Lineup);

            Assert.True(host.Submit(Team.Player2, RandomPlacement(host, Team.Player2)));

            Assert.Contains(host.Authority.State.AllUnits(), unit => unit.Team == Team.Player2 && unit.IsPlaced);
            Assert.True(updated.State.GetPlayer(Team.Player2).HasPlaced);
            Assert.DoesNotContain(updated.State.AllUnits(), unit => unit.Team == Team.Player2 && unit.IsPlaced);

            // 두 팀이 모두 배치해 전투가 시작되면 공개된다
            Assert.True(host.Submit(Team.Player1, RandomPlacement(host, Team.Player1)));
            Assert.Equal(GamePhase.Battle, updated.State.Phase);
            Assert.Contains(updated.State.AllUnits(), unit => unit.Team == Team.Player2 && unit.IsPlaced);
        }

        [Fact]
        public void HotSeatAndBotMatch_ShowTheRealGame()
        {
            LocalMatchHost hotSeat = Host(new LocalMatchSettings());
            Assert.Same(hotSeat.Authority, hotSeat.CreateView());

            LocalMatchHost bots = Host(new LocalMatchSettings { Player1IsBot = true, Player2IsBot = true });
            Assert.Same(bots.Authority, bots.CreateView());
        }

        [Fact]
        public void RejectedCommand_ReportsReason_AndLeavesTheGame()
        {
            LocalMatchHost host = Host(new LocalMatchSettings());
            var rejected = new List<string>();
            int updates = 0;
            host.Rejected += (command, reason) => rejected.Add(reason);
            host.Updated += (game, events) => updates++;
            int eventsBefore = host.Authority.State.Events.Count;

            Assert.False(host.Submit(Team.Player1, new EndTurnMessage { TurnNumber = host.Authority.State.TurnNumber }));
            Assert.False(host.Submit(Team.Player1, new EndTurnMessage { TurnNumber = host.Authority.State.TurnNumber + 1 }));

            Assert.Equal(new[] { "NotBattlePhase", RequestFailures.StaleTurn }, rejected);
            Assert.Equal(0, updates);
            Assert.Equal(eventsBefore, host.Authority.State.Events.Count);
        }

        [Fact]
        public void TestMode_AppliesOnlyToHumanTeams()
        {
            LocalMatchHost host = Host(new LocalMatchSettings { Player2IsBot = true, TestFreeAp = true });

            Assert.Equal(new[] { Team.Player1 }, host.Authority.State.Rules.Test.Teams);
            Assert.True(host.Authority.State.Rules.Test.FreeAp);
        }

        [Fact]
        public void QuickStart_StartsInBattle()
        {
            LocalMatchHost host = Host(new LocalMatchSettings { QuickStart = true, Player2IsBot = true });

            Assert.Equal(GamePhase.Battle, host.Authority.State.Phase);
            Assert.Equal(GamePhase.Battle, host.CreateView().State.Phase);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DisabledContent_IsNotInTheGameOrTheView(bool quickStart)
        {
            ContentRelease content = ContentRelease.All();
            string character = Core.Presets.PrototypeTestPreset.CreateStartingLineup()[0];
            string spell = content.Spells[0];
            content.Characters.Remove(character);
            content.Spells.Remove(spell);

            LocalMatchHost host = Host(new LocalMatchSettings { Content = content, QuickStart = quickStart, Player2IsBot = true });

            GameController view = host.CreateView();
            Assert.DoesNotContain(host.Authority.GetCharacters(), entry => entry.Id == character);
            Assert.DoesNotContain(view.GetCharacters(), entry => entry.Id == character);
            Assert.DoesNotContain(view.GetSpells(), entry => entry.Id == spell);
            Assert.DoesNotContain(host.Authority.State.AllUnits(), unit => unit.Stats.Base.Id == character);
        }

        private static LocalMatchHost Host(LocalMatchSettings settings) => LocalMatchHost.Create(settings, new TestLog());

        private static SelectLineupMessage RandomLineup(LocalMatchHost host, Team team)
        {
            SelectLineupRequest request = OnlineMatch.RandomLineup(host.Authority, team, new SeededRandomSource(5));
            return new SelectLineupMessage
            {
                TurnNumber = host.Authority.State.TurnNumber,
                CharacterIds = request.CharacterIds.ToList(),
                SpellId = request.SpellId,
            };
        }

        private static PlaceUnitsMessage RandomPlacement(LocalMatchHost host, Team team)
        {
            PlaceUnitsRequest request = OnlineMatch.RandomPlacement(host.Authority, team, new SeededRandomSource(5));
            return new PlaceUnitsMessage
            {
                TurnNumber = host.Authority.State.TurnNumber,
                Placements = request.Placements.Select(p => new PlacementEntry { CharacterId = p.CharacterId, Position = p.Position }).ToList(),
            };
        }
    }
}
