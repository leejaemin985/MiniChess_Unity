using System.Reflection;
using MiniChess.Client.Network;
using MiniChess.Client.Tests.Support;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.State;
using MiniChess.Protocol;
using MiniChess.Protocol.Connection;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>온라인 창구의 흐름: 대기방 → 경기 → 명령 결과 → 끊김과 재접속 → 경기 뒤 방 복귀. 서버 대신 가짜 연결에 메시지를 넣는다.</summary>
    public class OnlineMatchClientTests
    {
        [Fact]
        public void Connect_JoinsRoom_ThenEntersAssignedGame_AndStartsMatch()
        {
            var h = new OnlineHarness();

            h.JoinRoom();
            FakeServerConnection lobby = h.Last;
            var join = Assert.IsType<JoinMatchMessage>(Assert.Single(lobby.Sent));
            Assert.Equal(new Uri(OnlineHarness.LobbyUrl), lobby.Uri);
            Assert.Equal(MatchMode.Quick, join.Mode);
            Assert.Equal(ProtocolInfo.Version, join.ProtocolVersion);
            Assert.Equal(OnlineMatch.ConfigHash(), join.ConfigHash);
            Assert.NotNull(join.AccessToken);
            Assert.Equal(h.Account.AccessToken, join.AccessToken);
            Assert.Equal(OnlineHarness.RoomId, h.Client.Room.RoomId);

            lobby.Receive(new GameAssignedMessage { SessionId = OnlineHarness.SessionId, SessionToken = OnlineHarness.SeatToken });
            h.Tick();

            Assert.True(lobby.IsDisposed);
            Assert.Null(h.Client.Room);
            Assert.True(h.Client.IsInGame);
            Assert.Equal(new Uri(OnlineHarness.GameUrl), h.Last.Uri);
            var enter = Assert.IsType<EnterGameMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal(OnlineHarness.SessionId, enter.SessionId);
            Assert.Equal(OnlineHarness.SeatToken, enter.SessionToken);

            h.Last.Receive(h.Started());
            h.Tick();

            Assert.Equal(Team.Player1, Assert.Single(h.Starts).Team);
            Assert.Equal(Team.Player1, h.Client.LocalTeam);
            Assert.Equal("상대", h.Client.PlayerOf(Team.Player2).Nickname);
        }

        [Fact]
        public void MatchStarted_UsesTheContentOfThatMatch()
        {
            var h = new OnlineHarness();
            h.JoinRoom();
            h.Last.Receive(new GameAssignedMessage { SessionId = OnlineHarness.SessionId, SessionToken = OnlineHarness.SeatToken });
            h.Tick();
            ContentRelease content = ContentRelease.All();
            content.Characters.Remove("WARRIOR");
            content.Spells.RemoveAt(0);
            MatchStartedMessage started = h.Started();
            started.Content = content;

            h.Last.Receive(started);
            h.Last.Receive(h.Update());
            h.Tick();

            foreach (GameController game in new[] { Assert.Single(h.Starts).Game, Assert.Single(h.Updates).Game })
            {
                Assert.Equal(content.Characters.OrderBy(id => id), game.GetCharacters().Select(character => character.Id).OrderBy(id => id));
                Assert.Equal(content.Spells.OrderBy(id => id), game.GetSpells().Select(spell => spell.Id).OrderBy(id => id));
            }
        }

        // 로비에 있는 사이 수치가 바뀌었다: 받은 뒤에 시작하고, 그사이 온 상태 갱신은 시작한 뒤에 차례로 읽는다.
        [Fact]
        public void MatchStarted_WithAnUnknownBalance_WaitsUntilItIsTaken()
        {
            var h = new OnlineHarness();
            h.JoinRoom();
            h.Last.Receive(new GameAssignedMessage { SessionId = OnlineHarness.SessionId, SessionToken = OnlineHarness.SeatToken });
            h.Tick();
            Assert.True(GameBalance.Preset.TryChange(new Newtonsoft.Json.Linq.JObject { ["Characters.WARRIOR.MaxHp"] = 77 }, out GameBalance balance, out _));
            MatchStartedMessage started = h.Started(turnTimeLeftMs: 60000);
            started.Content = ContentRelease.All();
            started.Content.BalanceHash = balance.Hash;
            started.Content = ProtocolJson.DecodeBody<ContentRelease>(ProtocolJson.EncodeBody(started.Content));
            bool served = false;
            h.AccountServer.Override = request => request.Path.StartsWith("/content/balance/") ? (served ? 200 : 503, served ? balance.Text : null) : ((int, string)?)null;

            h.Last.Receive(started);
            StateUpdateMessage update = h.Update();
            update.TurnTimeLeftMs = null;
            h.Tick();
            Assert.Empty(h.Starts);

            served = true;
            h.Advance(1f);
            Assert.Empty(h.Starts);
            h.Advance(4f);

            GameController game = Assert.Single(h.Starts).Game;
            Assert.Equal(77, game.GetCharacters().Single(character => character.Id == "WARRIOR").MaxHp);
            Assert.Equal(balance.Hash, h.Client.MatchBalance.Hash);
            Assert.Equal(55f, h.Client.TurnTimeLeft.Value, 1);
            h.Last.Receive(update);
            h.Tick();
            Assert.Equal(77, Assert.Single(h.Updates).Game.GetCharacters().Single(character => character.Id == "WARRIOR").MaxHp);
        }

        [Fact]
        public void JoinRefusedForTheToken_LogsInAgain_AndRejoinsOnceWithTheNewToken()
        {
            var h = new OnlineHarness();
            h.LogIn();
            h.Client.Connect(OnlineHarness.LobbyUrl, MatchMode.JoinRoom, OnlineHarness.RoomId);
            string oldToken = Assert.IsType<JoinMatchMessage>(Assert.Single(h.Last.Sent)).AccessToken;

            // 서버가 토큰을 거절하고 닫는다(만료 등): 다시 로그인해 같은 참가를 새 토큰으로 한다
            h.AccountServer.ExpireTokens();
            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.LoginRequired });
            h.Tick();
            h.Last.Close();
            h.Tick();

            Assert.Equal(2, h.Connections.Count);
            var rejoin = Assert.IsType<JoinMatchMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal(MatchMode.JoinRoom, rejoin.Mode);
            Assert.Equal(OnlineHarness.RoomId, rejoin.RoomId);
            Assert.NotEqual(oldToken, rejoin.AccessToken);
            Assert.Equal(h.Account.AccessToken, rejoin.AccessToken);
            Assert.Empty(h.ClosedNotices);
            Assert.DoesNotContain(h.Notices, notice => notice.Contains("로그인이 만료"));

            // 새 토큰도 거절되면 더 하지 않고 닫혔다고 알린다
            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.LoginRequired });
            h.Tick();
            h.Last.Close();
            h.Tick();

            Assert.Equal(2, h.Connections.Count);
            Assert.Equal("로그인이 만료되었습니다. 다시 로그인하세요", Assert.Single(h.ClosedNotices));
            Assert.False(h.Client.HasConnection);
        }

        [Fact]
        public void ReturnToRoomRefusedForTheToken_LogsInAgain_AndReturnsWithTheRoomToken()
        {
            var h = new OnlineHarness();
            h.StartMatch();
            h.Last.Receive(h.Update(h.Server.Abort()));
            h.Tick();
            h.Last.Close();
            h.Tick();

            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.LoginRequired });
            h.Tick();
            h.Last.Close();
            h.Tick();

            var join = Assert.IsType<JoinMatchMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal(MatchMode.ReturnToRoom, join.Mode);
            Assert.Equal(OnlineHarness.RoomToken, join.RoomToken);
            Assert.Equal(h.Account.AccessToken, join.AccessToken);
            Assert.Empty(h.ClosedNotices);
        }

        [Fact]
        public void ReloginFailure_ClosesWithTheReason()
        {
            var h = new OnlineHarness();
            h.LogIn();
            h.Client.Connect(OnlineHarness.LobbyUrl, MatchMode.Quick);

            // 서버에서 계정이 지워졌다: 다시 로그인하지 못하고, 그 키는 버린다(다음 접속이 새 계정을 만든다)
            h.AccountServer.ForgetAccounts();
            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.LoginRequired });
            h.Tick();
            h.Last.Close();
            h.Tick();

            Assert.Equal("계정을 찾을 수 없습니다. 다시 접속하세요", Assert.Single(h.ClosedNotices));
            Assert.False(h.Client.HasConnection);
            Assert.Empty(h.Keys.Keys);
        }

        // 같은 계정이 다른 곳에서 로그인해 참가가 거절되면(LoggedInElsewhere) 다시 로그인하지 않고(그쪽을 밀어내게 된다) 토큰을 버린 채 닫혔다고 알린다.
        [Fact]
        public void JoinRefusedForALoginElsewhere_DoesNotLogInAgain_AndDropsTheToken()
        {
            var h = new OnlineHarness();
            h.LogIn();
            h.Client.Connect(OnlineHarness.LobbyUrl, MatchMode.Quick);
            int requests = h.AccountServer.Requests.Count;

            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.LoggedInElsewhere });
            h.Tick();
            h.Last.Close();
            h.Tick();

            Assert.Single(h.Connections);
            Assert.Equal(requests, h.AccountServer.Requests.Count);
            Assert.Equal("다른 곳에서 로그인되어 접속이 끊겼습니다", Assert.Single(h.ClosedNotices));
            Assert.Null(h.Account.AccessToken);
            Assert.False(h.Client.HasConnection);
        }

        // 대기방에 있는 동안 다른 곳에서 로그인하면 서버가 알리고 닫는다. 다시 로그인하지 않고 닫혔다고 알린다.
        [Fact]
        public void SignedOutOfTheRoomByALoginElsewhere_ClosesWithoutLoggingInAgain()
        {
            var h = new OnlineHarness();
            h.JoinRoom();
            int requests = h.AccountServer.Requests.Count;

            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.LoggedInElsewhere });
            h.Tick();
            h.Last.Close();
            h.Tick();

            Assert.Single(h.Connections);
            Assert.Equal(requests, h.AccountServer.Requests.Count);
            Assert.Equal("다른 곳에서 로그인되어 접속이 끊겼습니다", Assert.Single(h.ClosedNotices));
            Assert.Null(h.Account.AccessToken);
        }

        // 경기 중에 다른 곳에서 로그인하면 경기는 그쪽이 이어받으므로 재접속도 방 복귀도 하지 않고, 토큰을 버린 채 닫혔다고 알린다.
        [Fact]
        public void SignedOutOfTheMatchByALoginElsewhere_NeitherReconnectsNorReturnsToTheRoom()
        {
            var h = new OnlineHarness();
            h.StartMatch();
            int connections = h.Connections.Count;

            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.LoggedInElsewhere });
            h.Tick();
            h.Last.Close();
            h.Tick();
            h.Advance(5f);

            Assert.Equal(connections, h.Connections.Count);
            Assert.False(h.Client.IsReconnecting);
            Assert.False(h.Client.HasConnection);
            Assert.Equal("다른 곳에서 로그인되어 접속이 끊겼습니다", Assert.Single(h.ClosedNotices));
            Assert.Null(h.Account.AccessToken);
        }

        // 경기 다시 들어가기: 참가 메시지는 방 없이 Rejoin 이고, 서버가 방 상태와 경기 배정을 이어서 보내면 인게임 연결로 옮겨 가 그때의 상태로 시작한다.
        // 경기가 끝나면 받은 방 토큰으로 그 방에 돌아간다.
        [Fact]
        public void Rejoin_EntersTheMatchInProgress_AndReturnsToItsRoomAfterwards()
        {
            var h = new OnlineHarness();
            h.LogIn();
            h.Client.Connect(OnlineHarness.LobbyUrl, MatchMode.Rejoin);
            var join = Assert.IsType<JoinMatchMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal((MatchMode.Rejoin, null, null, h.Account.AccessToken), (join.Mode, join.RoomId, join.RoomToken, join.AccessToken));

            h.Last.Receive(new RoomStateMessage
            {
                RoomId = OnlineHarness.RoomId, RoomToken = OnlineHarness.RoomToken, YourIndex = 0,
                Members = new List<RoomMember>
                {
                    new RoomMember { Nickname = "테스터", PlayerId = "P1", InRoom = true },
                    new RoomMember { Nickname = "상대", PlayerId = "P2", InRoom = false },
                },
            });
            h.Last.Receive(new GameAssignedMessage { SessionId = OnlineHarness.SessionId, SessionToken = "new-seat-token" });
            h.Tick();

            Assert.Equal(new Uri(OnlineHarness.GameUrl), h.Last.Uri);
            Assert.Equal("new-seat-token", Assert.IsType<EnterGameMessage>(Assert.Single(h.Last.Sent)).SessionToken);
            h.Last.Receive(h.Started());
            h.Tick();
            Assert.Equal(Team.Player1, Assert.Single(h.Starts).Team);

            h.Last.Receive(h.Update(h.Server.Abort()));
            h.Tick();
            h.Last.Close();
            h.Tick();

            var back = Assert.IsType<JoinMatchMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal((MatchMode.ReturnToRoom, OnlineHarness.RoomId, OnlineHarness.RoomToken), (back.Mode, back.RoomId, back.RoomToken));
        }

        // 경기 다시 들어가기가 거절되면(그사이 경기가 끝남) 끝났다고 알리고 닫는다.
        [Fact]
        public void Rejoin_AfterTheMatchEnded_SaysItIsOver()
        {
            var h = new OnlineHarness();
            h.LogIn();
            h.Client.Connect(OnlineHarness.LobbyUrl, MatchMode.Rejoin);

            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.RoomNotFound });
            h.Tick();
            h.Last.Close();
            h.Tick();

            Assert.Equal("진행 중이던 경기가 이미 끝났습니다", Assert.Single(h.ClosedNotices));
            Assert.False(h.Client.HasConnection);
            Assert.NotNull(h.Account.AccessToken);
        }

        [Fact]
        public void Command_WaitsForOneResultAtATime_AndGivesUpAfterTimeout()
        {
            var h = new OnlineHarness();
            h.StartMatch();

            Assert.True(h.Client.Submit(h.Team, new EndTurnMessage()));
            var sent = Assert.IsType<EndTurnMessage>(h.Last.Sent.Last());
            Assert.Equal(1, sent.RequestId);
            Assert.True(h.Client.IsAwaitingResult);

            Assert.False(h.Client.Submit(h.Team, new EndTurnMessage()));
            Assert.Equal("이전 요청을 처리하는 중입니다", h.Notices.Last());

            h.Last.Receive(new CommandResultMessage { RequestId = 1, Success = false, Reason = "NotBattlePhase" });
            h.Tick();
            Assert.False(h.Client.IsAwaitingResult);
            Assert.Equal("NotBattlePhase", Assert.Single(h.Rejections).Reason);

            Assert.True(h.Client.Submit(h.Team, new EndTurnMessage()));
            h.Advance(10.5f);
            Assert.False(h.Client.IsAwaitingResult);
            Assert.Equal("서버 응답이 없습니다", h.Notices.Last());

            // 시간이 지난 뒤에 온 결과는 무시한다
            h.Last.Receive(new CommandResultMessage { RequestId = 2, Success = false, Reason = "NotBattlePhase" });
            h.Tick();
            Assert.Single(h.Rejections);
        }

        // 앞 명령의 결과를 기다리는 동안 누른 기권은 버리지 않고, 결과가 오거나 시간이 지나면 바로 보낸다.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Surrender_WhileWaitingForAResult_IsSentRightAfterIt(bool resultArrives)
        {
            var h = new OnlineHarness();
            h.StartMatch();
            Assert.True(h.Client.Submit(h.Team, new EndTurnMessage()));

            Assert.True(h.Client.Submit(h.Team, new SurrenderMessage()));
            Assert.IsType<EndTurnMessage>(h.Last.Sent.Last());

            if (resultArrives)
            {
                h.Last.Receive(new CommandResultMessage { RequestId = 1, Success = true });
                h.Tick();
            }
            else
            {
                h.Advance(10.5f);
            }

            Assert.Equal(2, Assert.IsType<SurrenderMessage>(h.Last.Sent.Last()).RequestId);
            Assert.True(h.Client.IsAwaitingResult);
        }

        // 기다리던 결과와 함께 경기가 끝났거나 연결이 끊겼으면 미뤄 둔 기권은 보내지 않는다.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void QueuedSurrender_IsDropped_WhenTheMatchEndsOrTheConnectionIsLost(bool matchEnds)
        {
            var h = new OnlineHarness();
            h.StartMatch();
            Assert.True(h.Client.Submit(h.Team, new EndTurnMessage()));
            Assert.True(h.Client.Submit(h.Team, new SurrenderMessage()));

            if (matchEnds)
            {
                h.Last.Receive(h.Update(h.Server.Abort()));
                h.Last.Receive(new CommandResultMessage { RequestId = 1, Success = true });
                h.Tick();
            }
            else
            {
                h.Last.Close("connection reset");
                h.Tick();
                h.Tick();
                h.Last.Receive(h.Started());
                h.Tick();
                Assert.True(h.Client.Submit(h.Team, new EndTurnMessage()));
                h.Last.Receive(new CommandResultMessage { RequestId = h.Last.Sent.OfType<EndTurnMessage>().Last().RequestId, Success = true });
                h.Tick();
            }

            Assert.DoesNotContain(h.Connections, connection => connection.Sent.OfType<SurrenderMessage>().Any());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SurrenderEnd_EndsTheMatchWithoutANotice(bool opponentSurrenders)
        {
            var h = new OnlineHarness();
            var random = new SeededRandomSource(1);
            foreach (Team team in new[] { Team.Player1, Team.Player2 })
                Assert.True(h.Server.SelectLineup(OnlineMatch.RandomLineup(h.Server, team, random)).Success);
            foreach (Team team in new[] { Team.Player1, Team.Player2 })
                Assert.True(h.Server.PlaceUnits(OnlineMatch.RandomPlacement(h.Server, team, random)).Success);
            h.StartMatch();

            Team loser = opponentSurrenders ? Team.Player2 : Team.Player1;
            h.Last.Receive(h.Update(h.Server.Surrender(new SurrenderRequest(loser)).Events));
            h.Tick();

            Assert.True(h.Client.IsMatchOver);
            Assert.DoesNotContain(h.Notices, notice => notice.Contains("기권"));
        }

        [Fact]
        public void Disconnect_InMatch_ReconnectsToSameSeat_AndResumesWithoutStartingAgain()
        {
            var h = new OnlineHarness();
            h.StartMatch();
            int before = h.Connections.Count;

            h.Last.Close("connection reset");
            h.Tick();

            Assert.True(h.Client.IsReconnecting);
            Assert.True(h.Client.HasConnection);
            Assert.Equal("연결이 끊겨 다시 접속하는 중...", h.Notices.Last());
            Assert.False(h.Client.Submit(h.Team, new EndTurnMessage()));
            Assert.Empty(h.ClosedNotices);

            h.Tick();
            Assert.Equal(before + 1, h.Connections.Count);
            Assert.Equal(new Uri(OnlineHarness.GameUrl), h.Last.Uri);
            var enter = Assert.IsType<EnterGameMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal(OnlineHarness.SessionId, enter.SessionId);
            Assert.Equal(OnlineHarness.SeatToken, enter.SessionToken);

            h.Last.Receive(h.Started());
            h.Tick();

            Assert.False(h.Client.IsReconnecting);
            Assert.Single(h.Starts);
            Assert.Empty(Assert.Single(h.Updates).Events);
            Assert.Equal("경기에 다시 접속했습니다", h.Notices.Last());
        }

        [Fact]
        public void Reconnect_BacksOff_AndGivesUpAfterTheWindow()
        {
            var h = new OnlineHarness();
            h.StartMatch();
            int firstAttempt = h.Connections.Count;

            h.Last.Close("connection reset");
            for (int i = 0; i < 2000 && h.ClosedNotices.Count == 0; i++)
            {
                h.Advance(0.05f);
                if (h.Connections.Count > firstAttempt && !h.Last.IsClosed)
                    h.Last.Close("refused");
            }

            Assert.Equal("서버에 다시 접속하지 못했습니다", Assert.Single(h.ClosedNotices));
            Assert.False(h.Client.IsReconnecting);
            Assert.False(h.Client.HasConnection);
            Assert.InRange(h.Now, NetworkSettings.ReconnectWindowSeconds, NetworkSettings.ReconnectWindowSeconds + 10f);

            // 시도 간격: 0, 1, 2, 4, 5, 5 ... 초(실패를 알아채는 데 한 프레임이 더 든다)
            float[] attempts = h.Connections.Skip(firstAttempt).Select(connection => connection.OpenedAt).ToArray();
            float[] expected = { 1f, 2f, 4f, 5f, 5f };
            for (int k = 0; k < expected.Length; k++)
                Assert.InRange(attempts[k + 1] - attempts[k], expected[k], expected[k] + 0.2f);
        }

        [Fact]
        public void ServerClosingError_StopsReconnect_AndMaintenanceDoesNotReturnToRoom()
        {
            var h = new OnlineHarness();
            h.StartMatch();
            int before = h.Connections.Count;

            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.Maintenance });
            h.Tick();
            h.Last.Close();
            h.Tick();
            h.Advance(5f);

            Assert.Equal(before, h.Connections.Count);
            Assert.False(h.Client.IsReconnecting);
            Assert.Equal("서버 점검으로 경기가 무효 처리되었습니다", Assert.Single(h.ClosedNotices));
        }

        [Fact]
        public void MatchOver_ReturnsToSameRoomWithRoomToken()
        {
            var h = new OnlineHarness();
            h.StartMatch();

            IReadOnlyList<GameEvent> ended = h.Server.Abort();
            h.Last.Receive(h.Update(ended));
            h.Tick();
            Assert.True(h.Client.IsMatchOver);
            Assert.Contains(h.Updates.Last().Events, gameEvent => gameEvent is GameEndedEvent);

            h.Last.Close();
            h.Tick();

            Assert.Empty(h.ClosedNotices);
            Assert.False(h.Client.IsInGame);
            Assert.Equal(new Uri(OnlineHarness.LobbyUrl), h.Last.Uri);
            var join = Assert.IsType<JoinMatchMessage>(Assert.Single(h.Last.Sent));
            Assert.Equal(MatchMode.ReturnToRoom, join.Mode);
            Assert.Equal(OnlineHarness.RoomId, join.RoomId);
            Assert.Equal(OnlineHarness.RoomToken, join.RoomToken);

            // 돌아갈 자리가 없어졌으면 그렇게 알린다
            h.Last.Receive(new ErrorMessage { Code = ConnectionErrors.RoomNotFound });
            h.Tick();
            Assert.Equal("대기방이 사라졌습니다. 다시 접속하세요", h.Notices.Last());
        }

        [Fact]
        public void StateUpdate_AppliesChanges_AndAsksForFullStateOnceWhenOutOfSync()
        {
            var h = new OnlineHarness();
            h.StartMatch();

            foreach (Team team in new[] { Team.Player1, Team.Player2 })
                Assert.True(h.Server.SelectLineup(OnlineMatch.RandomLineup(h.Server, team, new SeededRandomSource(3))).Success);
            PlaceRandomly(h, Team.Player1, seed: 3);
            h.Last.Receive(h.Update());
            h.Tick();
            Assert.True(h.Updates.Last().Game.State.GetPlayer(Team.Player1).HasPlaced);

            // 해시가 맞지 않는 차이: 전체 상태를 한 번 요청하고, 전체가 올 때까지 차이는 버린다
            int updates = h.Updates.Count;
            PlaceRandomly(h, Team.Player2, seed: 4);
            StateUpdateMessage broken = h.Update();
            broken.SnapshotHash = "0000000000000000";
            h.Last.Receive(broken);
            h.Last.Receive(h.Update());
            h.Tick();
            Assert.Equal(updates, h.Updates.Count);
            Assert.Single(h.Last.Sent.OfType<ResyncMessage>());
            Assert.Single(h.Log.Warnings);

            h.Last.Receive(new StateUpdateMessage { Snapshot = h.Server.GetSnapshot(h.Team), Events = new List<EventEnvelope>() });
            h.Tick();
            Assert.Equal(updates + 1, h.Updates.Count);
            Assert.Equal(GamePhase.Battle, h.Updates.Last().Game.State.Phase);
        }

        [Fact]
        public void OpponentDisconnect_ShowsSecondsLeftRoundedUp()
        {
            var h = new OnlineHarness();
            h.StartMatch();

            h.Last.Receive(new OpponentConnectionMessage { Connected = false, ReconnectTimeLeftMs = 19500 });
            h.Tick();
            Assert.Equal("상대의 연결이 끊겼습니다. 20초 동안 기다립니다", h.Notices.Last());

            h.Last.Receive(new OpponentConnectionMessage { Connected = true });
            h.Tick();
            Assert.Equal("상대가 다시 접속했습니다", h.Notices.Last());
        }

        [Fact]
        public void TurnTimeLeft_CountsDownWithTheClock()
        {
            var h = new OnlineHarness();
            h.StartMatch();

            Assert.Equal(60f, h.Client.TurnTimeLeft.Value, 3);
            h.Advance(15f);
            Assert.Equal(45f, h.Client.TurnTimeLeft.Value, 3);
            h.Advance(100f);
            Assert.Equal(0f, h.Client.TurnTimeLeft.Value);
        }

        public static IEnumerable<object[]> ConnectionErrorCodes() =>
            typeof(ConnectionErrors).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => new object[] { (string)field.GetRawConstantValue() });

        [Theory]
        [MemberData(nameof(ConnectionErrorCodes))]
        public void EveryConnectionError_HasItsOwnText(string code)
        {
            var h = new OnlineHarness();
            h.JoinRoom();

            h.Last.Receive(new ErrorMessage { Code = code });
            h.Tick();

            Assert.DoesNotContain("알 수 없는 오류", h.Notices.Last());
        }

        private static void PlaceRandomly(OnlineHarness h, Team team, long seed)
        {
            Assert.True(h.Server.PlaceUnits(OnlineMatch.RandomPlacement(h.Server, team, new SeededRandomSource(seed))).Success);
        }
    }
}
