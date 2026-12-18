using MiniChess.Client.Network;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.Snapshots;
using MiniChess.Protocol;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>
    /// OnlineMatchClient 를 가짜 연결과 테스트 시계로 돌린다. 서버 쪽 경기(Server)는 실제 온라인 설정으로 만들어 스냅샷을 보낸다.
    /// 만든 연결은 Connections 에 차례로 쌓이고, 알림(Notice, Closed, MatchStarted, Updated, Rejected)은 목록에 모인다.
    /// </summary>
    internal sealed class OnlineHarness
    {
        public const string LobbyUrl = "ws://test.local:5055/ws";
        public const string GameUrl = "ws://test.local:5055/game";
        public const string RoomId = "ROOM01";
        public const string RoomToken = "room-token";
        public const string SessionId = "session-1";
        public const string SeatToken = "seat-token";

        public OnlineHarness()
        {
            Client = new OnlineMatchClient(() => true, Log, () => Now, () =>
            {
                var connection = new FakeServerConnection(Now);
                Connections.Add(connection);
                return connection;
            });
            Client.Notice += Notices.Add;
            Client.Closed += ClosedNotices.Add;
            Client.MatchStarted += (game, team) => Starts.Add((game, team));
            Client.Updated += (game, events) => Updates.Add((game, events));
            Client.Rejected += (command, reason) => Rejections.Add((command, reason));
        }

        /// <summary>테스트 시계(초). Advance 로 흐르게 한다.</summary>
        public float Now { get; private set; }

        public OnlineMatchClient Client { get; }
        public TestLog Log { get; } = new TestLog();
        public List<FakeServerConnection> Connections { get; } = new List<FakeServerConnection>();
        public List<string> Notices { get; } = new List<string>();
        public List<string> ClosedNotices { get; } = new List<string>();
        public List<(GameController Game, Team Team)> Starts { get; } = new List<(GameController, Team)>();
        public List<(GameController Game, IReadOnlyList<GameEvent> Events)> Updates { get; } = new List<(GameController, IReadOnlyList<GameEvent>)>();
        public List<(CommandMessage Command, string Reason)> Rejections { get; } = new List<(CommandMessage, string)>();

        /// <summary>지금 연결(마지막으로 만든 연결).</summary>
        public FakeServerConnection Last => Connections[Connections.Count - 1];

        /// <summary>서버 쪽 경기(온라인 설정, 배치 단계부터). 경기 시작과 상태 갱신의 스냅샷을 여기서 만든다.</summary>
        public GameController Server { get; } = OnlineMatch.Create(1);

        /// <summary>이 클라이언트의 팀.</summary>
        public Team Team => Team.Player1;

        /// <summary>서버가 이 클라이언트에 상태를 보내는 쪽(마지막으로 보낸 스냅샷 기준의 차이).</summary>
        public SnapshotSender Sender { get; } = new SnapshotSender();

        public void Tick() => Client.Tick();

        public void Advance(float seconds)
        {
            Now += seconds;
            Client.Tick();
        }

        /// <summary>로비에 접속해 대기방에 들어간다(서버가 방 상태를 보냄).</summary>
        public void JoinRoom()
        {
            Client.Connect(LobbyUrl, MatchMode.Quick, "테스터");
            Last.Receive(new RoomStateMessage
            {
                RoomId = RoomId,
                RoomToken = RoomToken,
                YourIndex = 0,
                Members = new List<RoomMember> { new RoomMember { Nickname = "테스터", PlayerId = "P1", InRoom = true } },
            });
            Tick();
        }

        /// <summary>대기방에 들어가 경기를 배정받고, 인게임 연결에서 경기 시작(배치 단계)을 받는다.</summary>
        public void StartMatch()
        {
            JoinRoom();
            Last.Receive(new GameAssignedMessage { SessionId = SessionId, SessionToken = SeatToken });
            Tick();
            Last.Receive(Started());
            Tick();
        }

        /// <summary>서버 쪽 경기의 지금 상태로 만든 경기 시작(다시 입장 포함) 메시지.</summary>
        public MatchStartedMessage Started(int? turnTimeLeftMs = 60000)
        {
            GameSnapshot snapshot = Server.GetSnapshot(Team);
            Sender.SentFull(snapshot);
            return new MatchStartedMessage
            {
                YourTeam = Team,
                Snapshot = snapshot,
                TurnTimeLeftMs = turnTimeLeftMs,
                Players = new List<MatchPlayer>
                {
                    new MatchPlayer { Team = Team.Player1, Nickname = "테스터", PlayerId = "P1" },
                    new MatchPlayer { Team = Team.Player2, Nickname = "상대", PlayerId = "P2" },
                },
            };
        }

        /// <summary>서버 쪽 경기의 지금 상태를 마지막으로 보낸 상태와의 차이로 담은 상태 갱신(events 는 이번 변화의 이벤트).</summary>
        public StateUpdateMessage Update(IReadOnlyList<GameEvent> events = null)
        {
            var update = new StateUpdateMessage
            {
                Events = (events ?? Array.Empty<GameEvent>()).Select(ProtocolJson.Wrap).ToList(),
                TurnTimeLeftMs = 60000,
            };
            Sender.Fill(update, Server.GetSnapshot(Team));
            return update;
        }
    }
}
