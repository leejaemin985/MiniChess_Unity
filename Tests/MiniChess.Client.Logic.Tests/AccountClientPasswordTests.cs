using MiniChess.Client.Network;
using MiniChess.Client.Tests.Support;
using MiniChess.Protocol;
using MiniChess.Protocol.Accounts;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 계정 로그인(아이디/비밀번호): 계정 만들기와 로그인, 입력 검사, 다른 씬으로 넘기기(Session, Resume), 토큰이 끝나면 게스트로 넘어가지 않고 다시 로그인을 요구하기.
    /// 서버 대신 가짜 계정 서버를 쓴다.
    /// </summary>
    public class AccountClientPasswordTests
    {
        private const string LobbyUrl = "ws://test.local:5055/ws";

        private readonly FakeAccountServer _server = new FakeAccountServer();
        private readonly MemoryGuestKeys _keys = new MemoryGuestKeys();
        private readonly TestLog _log = new TestLog();
        private float _now;

        private AccountClient Create() => new AccountClient(() => true, _log, () => _now, _server, _keys);

        /// <summary>계정을 만들고 결과(실패 안내, 성공이면 null)를 돌려준다.</summary>
        private static string SignUp(AccountClient account, string loginId, string password)
        {
            string result = "pending";
            account.SignUpWithPassword(LobbyUrl, loginId, password, error => result = error);
            return result;
        }

        private static string LogIn(AccountClient account, string loginId, string password)
        {
            string result = "pending";
            account.LogInWithPassword(LobbyUrl, loginId, password, error => result = error);
            return result;
        }

        /// <summary>대기방에 들어가기 전의 로그인(MatchSession 이 부르는 것)과 같은 결과.</summary>
        private static string LogInForLobby(AccountClient account, string nickname, string lobbyUrl = LobbyUrl)
        {
            string result = "pending";
            account.LogIn(lobbyUrl, nickname, error => result = error);
            return result;
        }

        private string[] Calls() => _server.Requests.Select(r => $"{r.Method} {r.Path}").ToArray();

        // 계정을 만들면 로그인까지 된다. 아이디는 다듬어(소문자) 보내고, 첫 닉네임은 아이디다. 게스트 키는 만들지 않는다.
        [Fact]
        public void SignUp_SendsTheTrimmedLowercaseId_AndLogsIn()
        {
            AccountClient account = Create();

            Assert.Null(SignUp(account, " Hong12 ", "secret pass"));

            Assert.Equal(new[] { "POST /" + ProtocolInfo.PasswordSignUpPath }, Calls());
            PasswordSignUpRequest sent = ProtocolJson.DecodeBody<PasswordSignUpRequest>(_server.Requests[0].Body);
            Assert.Equal(("hong12", "secret pass"), (sent.LoginId, sent.Password));
            Assert.Equal("hong12", account.Profile.Nickname);
            Assert.NotNull(account.AccessToken);
            Assert.False(account.NeedsLogin);
            Assert.Empty(_keys.Keys);
            Assert.DoesNotContain(_log.Infos, line => line.Contains("secret pass") || line.Contains(account.AccessToken));
        }

        // 맞는 비밀번호로만 로그인된다. 실패하면 토큰이 없다. 이미 쓰는 아이디는 그 안내가 나온다.
        [Fact]
        public void LogIn_OnlyWithTheRightPassword_AndTakenIdsAreReported()
        {
            SignUp(Create(), "hong12", "secret pass");
            AccountClient account = Create();

            Assert.Equal("아이디 또는 비밀번호가 맞지 않습니다", LogIn(account, "hong12", "wrong pass"));
            Assert.Null(account.AccessToken);
            Assert.Null(account.Session);
            Assert.Equal("아이디 또는 비밀번호가 맞지 않습니다", LogIn(account, "nobody12", "secret pass"));

            Assert.Null(LogIn(account, "HONG12", "secret pass"));
            Assert.Equal("PLAYER01", account.Profile.PlayerId);
            Assert.Equal("이미 사용 중인 아이디입니다", SignUp(Create(), "Hong12", "other pass"));
        }

        // 규칙에 맞지 않는 입력은 보내지 않고 안내한다. 로그인은 비밀번호 규칙을 보지 않고 비어 있는지만 본다.
        [Fact]
        public void Inputs_AreCheckedBeforeSending()
        {
            Assert.Equal(LoginInput.IdRule, SignUp(Create(), "abc", "secret pass"));
            Assert.Equal(LoginInput.IdRule, SignUp(Create(), "홍길동님", "secret pass"));
            Assert.Equal(LoginInput.PasswordRule, SignUp(Create(), "hong12", "short"));
            Assert.Equal(LoginInput.IdRule, LogIn(Create(), "ab", "secret pass"));
            Assert.Equal(LoginInput.PasswordMissing, LogIn(Create(), "hong12", ""));
            Assert.Empty(_server.Requests);
        }

        // 로그인한 것을 다른 클라이언트(경기 씬)가 이어받으면, 대기방에 들어가기 전의 로그인은 그 토큰을 그대로 쓴다(게스트 키를 쓰지 않는다).
        [Fact]
        public void Session_IsResumedElsewhere_AndTheLobbyLoginUsesItsToken()
        {
            AccountClient login = Create();
            SignUp(login, "hong12", "secret pass");
            AccountSession session = login.Session;
            Assert.Equal(LobbyUrl, session.LobbyUrl);
            Assert.DoesNotContain(session.AccessToken, session.ToString());
            int sent = _server.Requests.Count;

            AccountClient battle = Create();
            battle.Resume(session);

            Assert.Null(LogInForLobby(battle, "hong12"));
            Assert.Equal(sent, _server.Requests.Count);
            Assert.Equal(session.AccessToken, battle.AccessToken);
            Assert.Equal(("PLAYER01", "hong12"), (battle.Profile.PlayerId, battle.Profile.Nickname));
            Assert.Empty(_keys.Keys);
        }

        // 토큰이 만료되면 게스트 계정으로 넘어가지 않고 다시 로그인을 요구한다(NeedsLogin). 다른 서버로는 들어가지 않는다.
        [Fact]
        public void ExpiredPasswordLogin_NeedsLogin_InsteadOfFallingBackToAGuest()
        {
            AccountClient account = Create();
            SignUp(account, "hong12", "secret pass");

            Assert.Equal(AccountClient.OtherServerText, LogInForLobby(account, "hong12", "ws://other.local:5055/ws"));

            _now = _server.ExpiresInSeconds;
            Assert.True(account.NeedsLogin);
            Assert.Equal("로그인이 만료되었습니다. 다시 로그인하세요", LogInForLobby(account, "hong12"));
            Assert.Equal(new[] { "POST /" + ProtocolInfo.PasswordSignUpPath }, Calls());
            Assert.Empty(_keys.Keys);
        }

        // 서버가 토큰을 거절하면(LoginRequired) 다시 로그인하지 못하고 NeedsLogin 이 된다.
        [Fact]
        public void RefusedToken_CannotBeRenewedWithoutThePassword()
        {
            AccountClient account = Create();
            SignUp(account, "hong12", "secret pass");

            string relogin = "pending";
            account.Relogin(error => relogin = error);

            Assert.Equal("로그인이 만료되었습니다. 다시 로그인하세요", relogin);
            Assert.True(account.NeedsLogin);
            Assert.Single(_server.Requests);
        }

        // 닉네임을 맞추다 토큰이 거절되면 게스트로 다시 로그인하지 않고 실패한다.
        [Fact]
        public void RefusedTokenWhileMatchingTheNickname_Fails_AndNeedsLogin()
        {
            AccountClient account = Create();
            SignUp(account, "hong12", "secret pass");
            _server.ExpireTokens();

            Assert.Equal("로그인이 만료되었습니다. 다시 로그인하세요", LogInForLobby(account, "새이름"));

            Assert.True(account.NeedsLogin);
            Assert.Equal(new[] { "POST /" + ProtocolInfo.PasswordSignUpPath, "PUT /" + ProtocolInfo.NicknamePath }, Calls());
        }

        // 다른 곳에서 로그인해 토큰이 무효가 됐으면 실패하고 로그인 화면으로 돌아가게 한다(NeedsLogin). 안내는 다른 곳의 로그인이다.
        [Fact]
        public void TokenReplacedByALoginElsewhere_NeedsLogin()
        {
            AccountClient account = Create();
            SignUp(account, "hong12", "secret pass");
            _server.LogInElsewhere();

            Assert.Equal("다른 곳에서 로그인되어 접속이 끊겼습니다", LogInForLobby(account, "새이름"));

            Assert.True(account.NeedsLogin);
            Assert.Equal(new[] { "POST /" + ProtocolInfo.PasswordSignUpPath, "PUT /" + ProtocolInfo.NicknamePath }, Calls());
        }

        // 로그인할 때 이 계정의 경기가 진행 중이었으면 다시 들어갈 수 있는 남은 시간을 받아 시계로 줄여 간다(0 에서 멈춘다). 없었으면 null 이다.
        [Fact]
        public void LogIn_WithAMatchInProgress_CountsDownTheTimeLeftToRejoin()
        {
            SignUp(Create(), "hong12", "secret pass");
            AccountClient account = Create();
            Assert.Null(LogIn(account, "hong12", "secret pass"));
            Assert.Null(account.RejoinTimeLeft);

            _server.RejoinSecondsLeft = 18;
            Assert.Null(LogIn(account, "hong12", "secret pass"));

            Assert.Equal(18f, account.RejoinTimeLeft);
            _now += 5f;
            Assert.Equal(13f, account.RejoinTimeLeft);
            _now += 20f;
            Assert.Equal(0f, account.RejoinTimeLeft);
        }

        // 게스트로 로그인했으면 넘길 아이디 로그인이 없고(Session 이 null), 다시 로그인을 요구하지도 않는다(게스트 키로 다시 로그인한다).
        [Fact]
        public void Session_IsNullForGuests()
        {
            AccountClient account = Create();
            Assert.Null(LogInForLobby(account, "게스트"));

            Assert.Null(account.Session);
            Assert.False(account.NeedsLogin);
        }
    }
}
