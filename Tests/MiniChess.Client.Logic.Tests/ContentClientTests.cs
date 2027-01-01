using MiniChess.Client.Network;
using MiniChess.Client.Tests.Support;
using MiniChess.Protocol;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>게시된 콘텐츠 받기: 받으면 바뀌고 간직한다. 받지 못했거나 쓸 수 없으면 지금 것을 그대로 쓴다.</summary>
    public class ContentClientTests
    {
        private const string LobbyUrl = "ws://test.local:5055/ws";

        private readonly FakeAccountServer _server = new FakeAccountServer();
        private readonly MemoryContent _store = new MemoryContent();
        private readonly MemoryContent _balanceStore = new MemoryContent();
        private readonly TestLog _log = new TestLog();

        [Fact]
        public void NothingReceivedYet_UsesEverythingInTheBuild()
        {
            Assert.True(Client().Current.HasSameContent(ContentRelease.All()));
        }

        [Fact]
        public void Refresh_TakesTheServersContent_AndKeepsItForTheNextStart()
        {
            ContentClient client = Client();
            int received = 0;
            client.Received += () => received++;
            ContentRelease published = Without("WARRIOR", 7);
            Answer(200, Json(published));

            client.Refresh(LobbyUrl);
            client.Refresh(LobbyUrl);

            Assert.Equal(new Uri("http://test.local:5055/content"), _server.Requests[0].Uri);
            Assert.Equal("GET", _server.Requests[0].Method);
            Assert.Equal(7, client.Current.Number);
            Assert.DoesNotContain("WARRIOR", client.Current.Characters);
            Assert.Equal(2, received);
            Assert.Equal(7, Client().Current.Number);
        }

        [Theory]
        [InlineData(0, null)]
        [InlineData(404, null)]
        [InlineData(200, null)]
        [InlineData(200, "not json")]
        [InlineData(200, "{\"Number\":9,\"Characters\":[\"NO_SUCH\"],\"Spells\":[]}")]
        public void UnusableAnswer_KeepsTheCurrentContent(int status, string body)
        {
            _store.Json = Json(Without("WARRIOR", 7));
            ContentClient client = Client();
            client.Received += () => Assert.Fail("쓸 수 없는 것을 알리지 않아야 한다");
            Answer(status, body);

            client.Refresh(LobbyUrl);

            Assert.Equal(7, client.Current.Number);
            Assert.Equal(Json(Without("WARRIOR", 7)), _store.Json);
            Assert.Single(_log.Warnings);
        }

        [Fact]
        public void UnusableStoredContent_UsesEverythingInTheBuild()
        {
            _store.Json = "{\"Number\":3,\"Characters\":[\"REMOVED\"],\"Spells\":[]}";

            Assert.True(Client().Current.HasSameContent(ContentRelease.All()));
        }

        [Fact]
        public void LateAnswerOfAnEarlierRequest_IsDropped()
        {
            ContentClient client = Client();
            _server.Hold = true;
            int answers = 0;
            _server.Override = _ => (200, Json(++answers == 1 ? Without("WARRIOR", 1) : Without("ARCHER", 2)));

            client.Refresh(LobbyUrl);
            client.Refresh("ws://other.local:5055/ws");
            _server.Release();

            Assert.Equal(2, client.Current.Number);
            Assert.Contains("WARRIOR", client.Current.Characters);
        }

        [Fact]
        public void KnownBalance_IsNotFetched()
        {
            Answer(200, Json(Without("WARRIOR", 7)));
            ContentClient client = Client();

            client.Refresh(LobbyUrl);

            Assert.Single(_server.Requests);
            Assert.Same(GameBalance.Preset, client.Current.Balance);
            Assert.Null(_balanceStore.Json);
        }

        [Fact]
        public void NewBalance_IsFetchedOnce_AndKeptForTheNextStart()
        {
            GameBalance balance = Balance(77);
            Publish(balance, balance.Text);
            ContentClient client = Client();

            client.Refresh(LobbyUrl);
            client.Refresh(LobbyUrl);

            Assert.Equal($"/content/balance/{balance.Hash}", Assert.Single(_server.Requests, request => request.Path != "/content").Path);
            Assert.Equal("77", client.Current.Balance.Find("Characters.WARRIOR.MaxHp"));
            _server.Requests.Clear();
            ContentClient next = Client();
            Assert.Equal("77", next.Current.Balance.Find("Characters.WARRIOR.MaxHp"));
            next.Refresh(LobbyUrl);
            Assert.Single(_server.Requests);
        }

        [Fact]
        public void BalanceThatCannotBeTaken_KeepsTheCurrentContent()
        {
            ContentClient client = Client();
            client.Received += () => Assert.Fail("수치 없이 바꾸지 않아야 한다");

            Publish(Balance(77), null);
            client.Refresh(LobbyUrl);
            Publish(Balance(77), Balance(78).Text);
            client.Refresh(LobbyUrl);

            Assert.Equal(0, client.Current.Number);
            Assert.Null(_store.Json);
            Assert.Equal(2, _log.Warnings.Count);
        }

        private static GameBalance Balance(int warriorHp)
        {
            Assert.True(GameBalance.Preset.TryChange(new JObject { ["Characters.WARRIOR.MaxHp"] = warriorHp }, out GameBalance balance, out _));
            return balance;
        }

        /// <summary>서버가 balance 의 해시를 알리고, 그 수치를 달라고 하면 text 로 답한다(null 이면 404).</summary>
        private void Publish(GameBalance balance, string text)
        {
            ContentRelease release = Without("ARCHER", 9);
            release.Balance = balance;
            _server.Override = request => request.Path == "/content" ? (200, Json(release)) : (text == null ? 404 : 200, text);
        }

        private ContentClient Client() => new ContentClient(_server, _store, new BalanceClient(_server, _balanceStore, _log), _log);

        private void Answer(int status, string body) => _server.Override = _ => (status, body);

        private static ContentRelease Without(string characterId, int number)
        {
            ContentRelease release = ContentRelease.All();
            release.Number = number;
            release.Characters.Remove(characterId);
            return release;
        }

        private static string Json(ContentRelease release) => ProtocolJson.EncodeBody(release);
    }
}
