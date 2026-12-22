using MiniChess.Client.Network;
using MiniChess.Client.Tests.Support;
using MiniChess.Protocol;
using MiniChess.Protocol.Accounts;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>계정 로그인(게스트): 계정 만들기, 간직한 키로 로그인, 닉네임 맞추기, 토큰 재사용과 만료, 다시 로그인, 서버마다 키, 실패 문구. 서버 대신 가짜 계정 서버를 쓴다.</summary>
    public class AccountClientTests
    {
        private const string LobbyUrl = "ws://test.local:5055/ws";
        private const string Server = "test.local:5055";

        private readonly FakeAccountServer _server = new FakeAccountServer();
        private readonly MemoryGuestKeys _keys = new MemoryGuestKeys();
        private readonly TestLog _log = new TestLog();
        private float _now;

        /// <summary>같은 키 저장소를 쓰는 새 클라이언트(앱을 다시 켠 것과 같다).</summary>
        private AccountClient Create() => new AccountClient(() => true, _log, () => _now, _server, _keys);

        /// <summary>로그인하고 결과(실패 안내, 성공이면 null)를 돌려준다. 답이 아직 없으면 "pending".</summary>
        private static string LogIn(AccountClient account, string nickname, string lobbyUrl = LobbyUrl)
        {
            string result = "pending";
            account.LogIn(lobbyUrl, nickname, error => result = error);
            return result;
        }

        private string[] Calls() => _server.Requests.Select(r => $"{r.Method} {r.Path}").ToArray();

        [Fact]
        public void FirstLogin_CreatesAGuestAccount_AndKeepsItsKeyForThatServer()
        {
            AccountClient account = Create();

            Assert.Null(LogIn(account, " 테스터 "));

            Assert.Equal(new[] { "POST /" + ProtocolInfo.GuestSignUpPath }, Calls());
            FakeHttpRequest signUp = _server.Requests[0];
            Assert.Equal(new Uri("http://test.local:5055/" + ProtocolInfo.GuestSignUpPath), signUp.Uri);
            Assert.Equal("테스터", ProtocolJson.DecodeBody<GuestSignUpRequest>(signUp.Body).Nickname);
            Assert.Equal("guest-key-1", _keys.Get(Server));
            Assert.Equal("테스터", account.Profile.Nickname);
            Assert.NotNull(account.AccessToken);
            Assert.False(account.IsBusy);
        }

        [Fact]
        public void NextAppRun_LogsInWithTheKeptKey_AndChangesTheNicknameOnlyWhenItDiffers()
        {
            LogIn(Create(), "테스터");

            AccountClient again = Create();
            Assert.Null(LogIn(again, "새이름"));

            Assert.Equal(new[]
            {
                "POST /" + ProtocolInfo.GuestSignUpPath, "POST /" + ProtocolInfo.GuestLoginPath, "PUT /" + ProtocolInfo.NicknamePath,
            }, Calls());
            Assert.Equal(again.AccessToken, _server.Requests[2].AccessToken);
            Assert.Equal("PLAYER01", again.Profile.PlayerId);
            Assert.Equal("새이름", again.Profile.Nickname);
            Assert.Equal(1, _server.AccountCount);

            // 같은 닉네임이면 바꾸지 않는다(토큰도 그대로 쓴다)
            Assert.Null(LogIn(again, "새이름"));
            Assert.Equal(3, _server.Requests.Count);
        }

        [Fact]
        public void Token_IsReusedUntilShortlyBeforeItExpires()
        {
            AccountClient account = Create();
            LogIn(account, "테스터");
            string token = account.AccessToken;

            _now = _server.ExpiresInSeconds - 61;
            Assert.Equal(token, account.AccessToken);
            Assert.Null(LogIn(account, "테스터"));
            Assert.Single(_server.Requests);

            // 만료 직전부터는 쓰지 않고 새로 로그인한다(보내는 사이 만료되지 않게)
            _now = _server.ExpiresInSeconds - 59;
            Assert.Null(account.AccessToken);
            Assert.Null(LogIn(account, "테스터"));
            Assert.Equal("POST /" + ProtocolInfo.GuestLoginPath, Calls().Last());
            Assert.NotEqual(token, account.AccessToken);
        }

        [Fact]
        public void UnknownKey_IsDiscarded_AndANewAccountIsCreated()
        {
            LogIn(Create(), "테스터");
            _server.ForgetAccounts();

            AccountClient account = Create();
            Assert.Null(LogIn(account, "테스터"));

            Assert.Equal(new[]
            {
                "POST /" + ProtocolInfo.GuestSignUpPath, "POST /" + ProtocolInfo.GuestLoginPath, "POST /" + ProtocolInfo.GuestSignUpPath,
            }, Calls());
            Assert.Equal("guest-key-2", _keys.Get(Server));
            Assert.Equal("PLAYER02", account.Profile.PlayerId);
        }

        [Fact]
        public void Keys_AreKeptPerServer()
        {
            AccountClient account = Create();
            LogIn(account, "테스터", "ws://a.local:5055/ws");
            LogIn(account, "테스터", "ws://b.local:5055/ws");

            Assert.Equal("guest-key-1", _keys.Get("a.local:5055"));
            Assert.Equal("guest-key-2", _keys.Get("b.local:5055"));
            Assert.Equal("PLAYER02", account.Profile.PlayerId);

            // 앞 서버로 돌아가면 그 서버의 키로 로그인한다(새 계정을 만들지 않는다)
            Assert.Null(LogIn(account, "테스터", "ws://a.local:5055/ws"));
            Assert.Equal("POST /" + ProtocolInfo.GuestLoginPath, Calls().Last());
            Assert.Equal("a.local:5055", _server.Requests.Last().Uri.Authority);
            Assert.Equal("PLAYER01", account.Profile.PlayerId);
            Assert.Equal(2, _server.AccountCount);
        }

        [Fact]
        public void Relogin_GetsANewTokenWithTheKeptKey()
        {
            AccountClient account = Create();
            LogIn(account, "테스터");
            string token = account.AccessToken;
            _server.ExpireTokens();

            string result = "pending";
            account.Relogin(error => result = error);

            Assert.Null(result);
            Assert.Equal("POST /" + ProtocolInfo.GuestLoginPath, Calls().Last());
            Assert.NotNull(account.AccessToken);
            Assert.NotEqual(token, account.AccessToken);
        }

        [Fact]
        public void RefusedTokenWhileChangingTheNickname_LogsInAgainAndRetriesOnce()
        {
            AccountClient account = Create();
            LogIn(account, "테스터");
            _server.ExpireTokens();

            Assert.Null(LogIn(account, "새이름"));

            Assert.Equal(new[]
            {
                "POST /" + ProtocolInfo.GuestSignUpPath, "PUT /" + ProtocolInfo.NicknamePath,
                "POST /" + ProtocolInfo.GuestLoginPath, "PUT /" + ProtocolInfo.NicknamePath,
            }, Calls());
            Assert.Equal("새이름", account.Profile.Nickname);
        }

        // 다른 곳에서 로그인해 토큰이 무효가 됐으면(LoggedInElsewhere) 다시 로그인하지 않고(그러면 그쪽을 밀어낸다) 토큰을 버린다.
        // 다음 로그인(사용자가 다시 접속)은 게스트 키로 새로 로그인한다.
        [Fact]
        public void TokenReplacedByALoginElsewhere_IsDropped_WithoutLoggingInAgain()
        {
            AccountClient account = Create();
            LogIn(account, "테스터");
            _server.LogInElsewhere();

            Assert.Equal("다른 곳에서 로그인되어 접속이 끊겼습니다", LogIn(account, "새이름"));
            Assert.Equal(new[] { "POST /" + ProtocolInfo.GuestSignUpPath, "PUT /" + ProtocolInfo.NicknamePath }, Calls());
            Assert.Null(account.AccessToken);

            Assert.Null(LogIn(account, "새이름"));
            Assert.Equal("POST /" + ProtocolInfo.GuestLoginPath, Calls()[2]);
        }

        // 로비 연결이 다른 곳의 로그인을 알리면(OnlineMatchClient) 토큰만 버린다.
        [Fact]
        public void DiscardToken_DropsOnlyTheToken()
        {
            AccountClient account = Create();
            LogIn(account, "테스터");

            account.DiscardToken();

            Assert.Null(account.AccessToken);
            Assert.Equal("테스터", account.Profile.Nickname);
            Assert.Single(_keys.Keys);
        }

        [Fact]
        public void InvalidNickname_IsCheckedBeforeSending()
        {
            Assert.Equal(NicknameInput.Rule, LogIn(Create(), "a"));
            Assert.Empty(_server.Requests);
        }

        [Theory]
        [InlineData(429, "{\"Code\":\"TooManyRequests\"}", "요청이 너무 많습니다. 잠시 후 다시 시도하세요")]
        [InlineData(400, "{\"Code\":\"InvalidNickname\"}", null)]
        [InlineData(0, null, "서버에 접속하지 못했습니다")]
        [InlineData(404, null, "이 서버는 계정을 지원하지 않습니다 (서버 업데이트 필요)")]
        [InlineData(500, null, "로그인하지 못했습니다 (HTTP 500)")]
        [InlineData(200, "{\"PlayerId\":\"P\"}", "로그인하지 못했습니다 (HTTP 200)")]
        public void Failures_AreShownByCode_ThenByStatus(int status, string body, string text)
        {
            _server.Override = _ => (status, body);
            AccountClient account = Create();

            Assert.Equal(text ?? NicknameInput.Rule, LogIn(account, "테스터"));
            Assert.Null(account.AccessToken);
            Assert.Null(_keys.Get(Server));
            Assert.False(account.IsBusy);
        }

        [Fact]
        public void CancelledOrSupersededLogin_DropsTheLateAnswer()
        {
            // 답이 늦게 오므로 결과는 콜백으로 받는다(LogIn 도우미는 바로 오는 답만 돌려준다)
            _server.Hold = true;
            AccountClient account = Create();
            string first = "pending", second = "pending", third = "pending";
            account.LogIn(LobbyUrl, "테스터", error => first = error);
            Assert.True(account.IsBusy);

            account.Cancel();
            _server.Release();

            Assert.Equal("pending", first);
            Assert.False(account.IsBusy);
            Assert.Null(account.AccessToken);

            // 새로 로그인하면 앞 요청의 답은 버리고 새 요청의 답만 쓴다
            account.LogIn(LobbyUrl, "테스터", error => second = error);
            account.LogIn(LobbyUrl, "다른이름", error => third = error);
            _server.Release();
            Assert.Equal("pending", second);
            Assert.Null(third);
            Assert.Equal("다른이름", account.Profile.Nickname);
        }

        [Fact]
        public void Secrets_AreNotLogged()
        {
            AccountClient account = Create();
            LogIn(account, "테스터");
            _server.ExpireTokens();
            LogIn(account, "새이름");

            string guestKey = _keys.Get(Server);
            Assert.NotEmpty(_log.Infos);
            Assert.DoesNotContain(_log.Infos, line => line.Contains(guestKey) || line.Contains("access-token"));
        }
    }
}
