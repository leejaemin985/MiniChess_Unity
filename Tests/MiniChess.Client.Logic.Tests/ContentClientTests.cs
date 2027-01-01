using MiniChess.Client.Network;
using MiniChess.Client.Tests.Support;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>게시된 콘텐츠 받기: 받으면 바뀌고 간직한다. 받지 못했거나 쓸 수 없으면 지금 것을 그대로 쓴다.</summary>
    public class ContentClientTests
    {
        private const string LobbyUrl = "ws://test.local:5055/ws";

        private readonly FakeAccountServer _server = new FakeAccountServer();
        private readonly MemoryContent _store = new MemoryContent();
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

        private ContentClient Client() => new ContentClient(_server, _store, _log);

        private void Answer(int status, string body) => _server.Override = _ => (status, body);

        private static ContentRelease Without(string characterId, int number)
        {
            ContentRelease release = ContentRelease.All();
            release.Number = number;
            release.Characters.Remove(characterId);
            return release;
        }

        private static string Json(ContentRelease release) => ProtocolJson.EncodeBody(release);

        private sealed class MemoryContent : IContentStore
        {
            public string Json { get; set; }

            public string Load() => Json;

            public void Save(string json) => Json = json;
        }
    }
}
