using MiniChess.Bot;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Channels;
using MiniChess.Client.Network;
using MiniChess.Client.Tests.Support;
using MiniChess.Client.UI;
using MiniChess.Core.Actions;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.Spells;
using MiniChess.Core.State;
using MiniChess.Core.Turns;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 경기 진행: 누가 조작하는 팀인지, 화면을 볼 팀, 배치할 팀, 명령을 누구 이름으로 어디에 보내는지, 경기 번호, 온라인 접속 준비.
    /// 경기 방식과 팀 조작은 GameSession 처럼 함수로 넘긴다(_online, _player1, _player2).
    /// </summary>
    public class MatchSessionTests
    {
        private bool _online;
        private PlayerControl _player1 = PlayerControl.Human;
        private PlayerControl _player2 = PlayerControl.Human;
        private readonly List<string> _rejected = new List<string>();
        private readonly List<GameController> _updated = new List<GameController>();

        private MatchSession Create(OnlineMatchClient online = null)
        {
            online ??= OnlineHarness.CreateUnusedClient();
            var match = new MatchSession(online, () => _online, team => team == Team.Player1 ? _player1 : _player2, new TestLog());
            match.Rejected += _rejected.Add;
            match.Updated += (game, events) => _updated.Add(game);
            return match;
        }

        private MatchSession StartLocal(LocalMatchSettings settings)
        {
            MatchSession match = Create();
            GameController view = match.StartLocal(settings);
            Assert.NotNull(view);
            match.Begin(view);
            return match;
        }

        private static IReadOnlyList<UnitPlacement> RandomPlacement(GameController game, Team team) =>
            OnlineMatch.RandomPlacement(game, team, new SeededRandomSource(5)).Placements;

        private static bool SelectRandomLineup(MatchSession match, GameController game, Team team, string spellId = null) =>
            match.TrySelectLineup(team, OnlineMatch.RandomLineup(game, team, new SeededRandomSource(5)).CharacterIds, spellId);

        [Fact]
        public void HotSeat_SendsForTheTeamWhoseTurnItIs_WithTheVisibleTurnNumber()
        {
            MatchSession match = StartLocal(new LocalMatchSettings { QuickStart = true });
            Team first = match.Game.State.CurrentTeam;

            Assert.Equal(1, match.MatchId);
            Assert.Same(match.Authority, match.Game); // 한 화면 교대는 실제 경기 그대로
            Assert.True(match.IsLocallyControlled(Team.Player1));
            Assert.True(match.IsLocallyControlled(Team.Player2));

            Assert.True(match.TryEndTurn());
            Assert.Equal(TurnSystem.GetOpponent(first), match.Game.State.CurrentTeam);
            Assert.True(match.TryEndTurn());
            Assert.Equal(first, match.Game.State.CurrentTeam);

            Assert.Equal(2, _updated.Count);
            Assert.Empty(_rejected);
        }

        [Fact]
        public void HumanVsBot_ShowsTheHumanTeamsView_AndAppliesNewViews()
        {
            _player2 = PlayerControl.Bot;
            MatchSession match = StartLocal(new LocalMatchSettings { QuickStart = true, Player2IsBot = true });

            Assert.True(match.IsBot(Team.Player2));
            Assert.False(match.IsLocallyControlled(Team.Player2));
            Assert.True(match.IsLocallyControlled(Team.Player1));
            Assert.Equal(Team.Player1, match.ViewTeam);
            Assert.NotSame(match.Authority, match.Game);

            int turn = match.Game.State.TurnNumber;
            Assert.True(match.TryEndTurn());

            // 결과는 새 시점 경기로 온다. 보이는 경기는 ApplyView 로 바꾼다
            GameController view = Assert.Single(_updated);
            Assert.Equal(turn, match.Game.State.TurnNumber);
            Assert.True(match.ApplyView(view));
            Assert.Same(view, match.Game);
            Assert.Equal(turn + 1, match.Game.State.TurnNumber);
            Assert.False(match.ApplyView(view));
        }

        [Theory]
        [InlineData(PlayerControl.Human, PlayerControl.Human, null, Team.Player1, "PLAYER 1", "PLAYER 2")]
        [InlineData(PlayerControl.Bot, PlayerControl.Human, Team.Player2, Team.Player2, "상대", "내")]
        [InlineData(PlayerControl.Human, PlayerControl.Bot, Team.Player1, Team.Player1, "내", "상대")]
        [InlineData(PlayerControl.Bot, PlayerControl.Bot, null, Team.Player1, "PLAYER 1", "PLAYER 2")]
        public void ViewTeam_IsTheOnlyHumanTeam_OtherwisePlayer1_AndTeamsAreNamedFromIt(
            PlayerControl player1, PlayerControl player2, Team? sole, Team view, string player1Name, string player2Name)
        {
            _player1 = player1;
            _player2 = player2;
            MatchSession match = Create();

            Assert.Equal(sole, match.SoleLocalTeam);
            Assert.Equal(view, match.ViewTeam);
            Assert.Equal(player1Name, TeamText.Whose(Team.Player1, match.SoleLocalTeam));
            Assert.Equal(player2Name, TeamText.Whose(Team.Player2, match.SoleLocalTeam));
        }

        [Fact]
        public void LocalLineupAndPlacement_GoFirstTeamThenTheOther()
        {
            MatchSession match = StartLocal(new LocalMatchSettings());
            Team first = match.Game.State.Rules.Match.FirstTeam;
            Team second = TurnSystem.GetOpponent(first);

            Assert.Equal(first, match.GetPickingTeam(match.Game.State));
            Assert.Null(match.GetPlacingTeam(match.Game.State));
            Assert.True(SelectRandomLineup(match, match.Authority, first));
            Assert.Equal(second, match.GetPickingTeam(match.Game.State));
            Assert.True(SelectRandomLineup(match, match.Authority, second));
            Assert.Null(match.GetPickingTeam(match.Game.State));

            Assert.Equal(first, match.GetPlacingTeam(match.Game.State));
            Assert.True(match.TryPlaceUnits(first, RandomPlacement(match.Authority, first)));
            Assert.Equal(second, match.GetPlacingTeam(match.Game.State));
            Assert.True(match.TryPlaceUnits(second, RandomPlacement(match.Authority, second)));

            Assert.Equal(GamePhase.Battle, match.Game.State.Phase);
            Assert.Null(match.GetPlacingTeam(match.Game.State));
        }

        [Fact]
        public void BotActions_AreSentAsTheBotTeamsCommands()
        {
            _player2 = PlayerControl.Bot;
            MatchSession match = StartLocal(new LocalMatchSettings { QuickStart = true, Player2IsBot = true });
            Assert.Equal(Team.Player1, match.Authority.State.CurrentTeam);

            // 봇 팀의 차례가 아니면 코어가 거부한다(요청 팀은 행동의 팀).
            Assert.False(match.TrySubmitBotAction(BotAction.EndTurn(Team.Player2)));
            Assert.True(match.TrySubmitBotAction(BotAction.EndTurn(Team.Player1)));
            Assert.Equal(Team.Player2, match.Authority.State.CurrentTeam);

            // 턴 번호는 보이는 경기의 것이므로 결과를 화면에 반영한 뒤 보낸다(GameSession.ApplyView 와 같은 순서).
            match.ApplyView(_updated.Last());
            Assert.True(match.TrySubmitBotAction(BotAction.EndTurn(Team.Player2)));
            Assert.Equal(Team.Player1, match.Authority.State.CurrentTeam);
        }

        [Fact]
        public void BotSpell_IsPlacedAndCastThroughTheSameCommands()
        {
            _player1 = PlayerControl.Bot;
            _player2 = PlayerControl.Bot;
            MatchSession match = StartLocal(new LocalMatchSettings { Player1IsBot = true, Player2IsBot = true });
            Assert.Null(match.GetPickingTeam(match.Game.State)); // 봇 팀은 이 화면에서 고르지 않는다
            foreach (Team team in new[] { Team.Player1, Team.Player2 })
            {
                Assert.True(SelectRandomLineup(match, match.Authority, team, SpellIds.Phalanx));
                match.ApplyView(_updated.Last());
            }

            foreach (Team team in new[] { match.Authority.State.Rules.Match.FirstTeam, TurnSystem.GetOpponent(match.Authority.State.Rules.Match.FirstTeam) })
            {
                Assert.True(match.TryPlaceUnits(team, RandomPlacement(match.Authority, team)));
                match.ApplyView(_updated.Last());
                Assert.Equal(SpellIds.Phalanx, match.Authority.State.GetPlayer(team).SpellId);
            }

            Team caster = match.Authority.State.CurrentTeam;
            while (match.Authority.GetSpell(caster).Usable == SpellFailReason.SpellLocked || match.Authority.State.CurrentTeam != caster)
            {
                Assert.True(match.TrySubmitBotAction(BotAction.EndTurn(match.Authority.State.CurrentTeam)));
                match.ApplyView(_updated.Last());
            }

            Assert.True(match.TrySubmitBotAction(BotAction.CastSpell(caster, SpellIds.Phalanx, new Position[0])));
            Assert.Equal(SpellFailReason.SpellOnCooldown, match.Authority.GetSpell(caster).Usable);
        }

        // 봇 차례에도 기권하는 쪽은 사람 팀이다.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Surrender_AgainstABot_IsAlwaysTheHumanTeams(bool onBotTurn)
        {
            _player2 = PlayerControl.Bot;
            MatchSession match = StartLocal(new LocalMatchSettings { QuickStart = true, Player2IsBot = true });
            if (onBotTurn)
            {
                Assert.True(match.TryEndTurn());
                match.ApplyView(_updated.Last());
                Assert.Equal(Team.Player2, match.Game.State.CurrentTeam);
            }

            Assert.True(match.TrySurrender());

            GameState shown = _updated.Last().State;
            Assert.Equal((Team.Player2, GameEndReason.Surrender), (shown.Winner!.Value, shown.EndReason!.Value));
            Assert.True(match.Authority.State.IsGameOver);
        }

        [Fact]
        public void Surrender_OnOneScreen_IsTheCurrentTeams_AndBotsNeverSurrender()
        {
            MatchSession hotSeat = StartLocal(new LocalMatchSettings { QuickStart = true });
            Assert.True(hotSeat.TryEndTurn());
            Team current = hotSeat.Game.State.CurrentTeam;
            Assert.True(hotSeat.TrySurrender());
            Assert.Equal(TurnSystem.GetOpponent(current), hotSeat.Game.State.Winner);

            _player1 = _player2 = PlayerControl.Bot;
            MatchSession bots = StartLocal(new LocalMatchSettings { QuickStart = true, Player1IsBot = true, Player2IsBot = true });
            Assert.False(bots.TrySurrender());
            Assert.False(bots.Authority.State.IsGameOver);
            Assert.False(Create().TrySurrender()); // 경기가 없을 때
        }

        [Fact]
        public void Rejection_IsReportedAsScreenText()
        {
            MatchSession match = StartLocal(new LocalMatchSettings());

            Assert.False(match.TryEndTurn()); // 배치 단계

            Assert.Equal(FailReasonText.Describe(EndTurnFailReason.NotBattlePhase), Assert.Single(_rejected));
            Assert.Empty(_updated);
        }

        [Fact]
        public void Commands_NeedAVisibleGame_AndClearDropsTheLocalMatch()
        {
            MatchSession match = Create();
            Assert.False(match.TryEndTurn());

            GameController view = match.StartLocal(new LocalMatchSettings { QuickStart = true });
            Assert.False(match.TryEndTurn()); // 경기 화면을 열기 전
            match.Begin(view);
            Assert.True(match.TryEndTurn());

            match.Clear();

            Assert.Null(match.Game);
            Assert.Null(match.Authority);
            Assert.Equal(2, match.MatchId);
            Assert.False(match.TryEndTurn());
        }

        [Fact]
        public void Online_HasNoBots_ControlsAndViewsOnlyMyTeam_AndPlacesOnlyMyTeam()
        {
            _online = true;
            _player2 = PlayerControl.Bot;
            var h = new OnlineHarness();
            MatchSession match = Create(h.Client);
            h.Client.MatchStarted += (game, team) => match.Begin(game);

            Assert.False(match.IsBot(Team.Player2));
            Assert.False(match.IsLocallyControlled(Team.Player1)); // 아직 팀이 정해지지 않았다
            Assert.Null(match.SoleLocalTeam);
            Assert.False(match.IsInLobby);

            h.JoinRoom();
            Assert.True(match.IsInLobby);
            Assert.Equal(OnlineHarness.RoomId, match.Room.RoomId);

            h.Last.Receive(new GameAssignedMessage { SessionId = OnlineHarness.SessionId, SessionToken = OnlineHarness.SeatToken });
            h.Tick();
            Assert.True(match.IsEnteringGame);

            h.Last.Receive(h.Started());
            h.Tick();
            Assert.False(match.IsInLobby);
            Assert.False(match.IsEnteringGame);
            Assert.True(match.IsLocallyControlled(Team.Player1));
            Assert.False(match.IsLocallyControlled(Team.Player2));
            Assert.Equal(Team.Player1, match.SoleLocalTeam);
            Assert.Equal(Team.Player1, match.ViewTeam);
            Assert.Equal("상대", match.PlayerOf(Team.Player2).Nickname);

            // 온라인은 두 팀이 동시에 고르고 배치한다: 할 팀은 아직 하지 않은 내 팀뿐
            Assert.Equal(Team.Player1, match.GetPickingTeam(match.Game.State));
            foreach (Team team in new[] { Team.Player1, Team.Player2 })
                Assert.True(h.Server.SelectLineup(OnlineMatch.RandomLineup(h.Server, team, new SeededRandomSource(5))).Success);
            h.Last.Receive(h.Update());
            h.Tick();
            match.ApplyView(Assert.Single(_updated));
            _updated.Clear();
            Assert.Null(match.GetPickingTeam(match.Game.State));

            Assert.Equal(Team.Player1, match.GetPlacingTeam(match.Game.State));
            Assert.True(match.TryPlaceUnits(Team.Player1, RandomPlacement(h.Server, Team.Player1)));
            var sent = Assert.IsType<PlaceUnitsMessage>(h.Last.Sent.Last());
            Assert.Equal(match.Game.State.TurnNumber, sent.TurnNumber);
            Assert.True(match.IsAwaitingServer);

            Assert.True(h.Server.PlaceUnits(OnlineMatch.RandomPlacement(h.Server, Team.Player1, new SeededRandomSource(5))).Success);
            h.Last.Receive(h.Update());
            h.Tick();
            match.ApplyView(Assert.Single(_updated));
            Assert.False(match.Game.State.GetPlayer(Team.Player2).HasPlaced);
            Assert.Null(match.GetPlacingTeam(match.Game.State));
        }

        [Fact]
        public void PrepareOnline_ChecksAddressAndNickname_ThenConnectsOnceWithTheChosenRoom()
        {
            _online = true;
            var h = new OnlineHarness();
            MatchSession match = Create(h.Client);

            Assert.False(match.TryPrepareOnline(OnlineHarness.LobbyUrl, "host:port", "테스터", MatchMode.Quick, null, out string error));
            Assert.Equal(ServerAddress.FormatErrorText("host:port"), error);
            Assert.False(match.TryPrepareOnline(OnlineHarness.LobbyUrl, "10.0.0.1:6000", "a", MatchMode.Quick, null, out error));
            Assert.Equal(NicknameInput.Rule, error);

            Assert.True(match.TryPrepareOnline(OnlineHarness.LobbyUrl, "10.0.0.1:6000", "테스터", MatchMode.JoinRoom, "ABC123", out error));
            Assert.Null(error);
            Assert.Equal(MatchMode.JoinRoom, match.OnlineMatchMode);

            string login = "no answer";
            match.LoginFinished += error => login = error;
            match.ConnectLobby(OnlineHarness.LobbyUrl);

            // 그 서버에 먼저 로그인하고(계정이 없으면 닉네임으로 만든다) 받은 토큰으로 참가한다
            Assert.Null(login);
            Assert.Equal("10.0.0.1:6000", Assert.Single(h.AccountServer.Requests).Uri.Authority);
            Assert.Equal("테스터", h.Account.Profile.Nickname);
            Assert.Equal(new Uri("ws://10.0.0.1:6000/ws"), h.Last.Uri);
            var join = Assert.IsType<JoinMatchMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal(MatchMode.JoinRoom, join.Mode);
            Assert.Equal("ABC123", join.RoomId);
            Assert.Equal(h.Account.AccessToken, join.AccessToken);

            // 방 Id 는 한 번만 쓴다: 다시 접속하려 하면 들어갈 방이 없어 접속하지 않는다
            int connections = h.Connections.Count;
            match.ConnectLobby(OnlineHarness.LobbyUrl);
            Assert.Equal(connections, h.Connections.Count);
        }

        [Fact]
        public void LoginFailure_IsReported_AndDoesNotConnect()
        {
            _online = true;
            var h = new OnlineHarness();
            MatchSession match = Create(h.Client);
            h.AccountServer.Hold = true;
            string login = "no answer";
            match.LoginFinished += error => login = error;
            Assert.True(match.TryPrepareOnline(OnlineHarness.LobbyUrl, "10.0.0.1:6000", "테스터", MatchMode.Quick, null, out _));

            match.ConnectLobby(OnlineHarness.LobbyUrl);

            // 로그인하는 동안은 연결이 있는 것으로 본다(접속 화면이 들어가는 중으로 바뀐다)
            Assert.True(match.HasConnection);
            Assert.Empty(h.Connections);

            h.AccountServer.Override = _ => (429, "{\"Code\":\"TooManyRequests\"}");
            h.AccountServer.Release();

            Assert.Equal("요청이 너무 많습니다. 잠시 후 다시 시도하세요", login);
            Assert.False(match.HasConnection);
            Assert.Empty(h.Connections);
        }

        [Fact]
        public void LeavingWhileLoggingIn_CancelsTheLogin_AndDoesNotConnect()
        {
            _online = true;
            var h = new OnlineHarness();
            MatchSession match = Create(h.Client);
            h.AccountServer.Hold = true;
            Assert.True(match.TryPrepareOnline(OnlineHarness.LobbyUrl, "10.0.0.1:6000", "테스터", MatchMode.Quick, null, out _));
            match.ConnectLobby(OnlineHarness.LobbyUrl);

            match.LeaveOnline();
            h.AccountServer.Release();

            Assert.False(match.HasConnection);
            Assert.Empty(h.Connections);
        }
    }
}
