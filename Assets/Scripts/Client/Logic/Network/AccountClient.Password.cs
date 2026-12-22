using System;
using MiniChess.Protocol;
using MiniChess.Protocol.Accounts;

namespace MiniChess.Client.Network
{
    // 아이디/비밀번호 로그인: 계정 만들기(SignUpWithPassword)와 로그인(LogInWithPassword). 둘 다 성공하면 접속 토큰을 받아 둔다.
    // 비밀번호는 간직하지도 로그에 남기지도 않는다. 그래서 토큰이 만료되거나 서버가 거절하면 게스트 키로 다시 로그인하지 않고(NeedsLogin),
    // 화면이 로그인 화면으로 돌아가 다시 로그인하게 한다. 로그인한 것은 Session 으로 꺼내 다른 씬의 AccountClient 에 Resume 으로 넘긴다.
    public sealed partial class AccountClient
    {
        /// <summary>아이디/비밀번호로 로그인한 뒤 다른 서버로 들어가려 할 때의 안내(토큰은 로그인한 서버에서만 쓴다).</summary>
        internal const string OtherServerText = "로그인한 서버와 다른 서버입니다. 다시 로그인하세요";

        /// <summary>로그인한 수단이 아이디/비밀번호인지. 그러면 그 서버에서만, 받은 토큰으로만 들어간다(게스트 키로 다시 로그인하지 않는다).</summary>
        private bool _password;

        /// <summary>아이디/비밀번호로 로그인했는데 쓸 토큰이 없다(만료, 서버가 거절, 다른 곳에서 로그인). 로그인 화면에서 다시 로그인해야 한다.</summary>
        public bool NeedsLogin => _password && AccessToken == null;

        /// <summary>아이디/비밀번호로 로그인한 것(서버, 토큰, 계정). 게스트로 로그인했거나 로그인하지 않았으면 null.</summary>
        public AccountSession Session => _password ? new AccountSession(_lobby.AbsoluteUri, AccessToken, _expiresAt, Profile) : null;

        /// <summary>lobbyUrl 서버에 아이디/비밀번호 계정을 만든다. 만들면서 로그인까지 된다(첫 닉네임은 아이디). 결과는 done(실패 안내, 성공이면 null).</summary>
        public void SignUpWithPassword(string lobbyUrl, string loginId, string password, Action<string> done)
        {
            int attempt = Begin();
            if (!TryUsePasswordServer(attempt, lobbyUrl, loginId, done, out loginId))
                return;
            if (!Passwords.IsValid(password))
            {
                Finish(attempt, done, LoginInput.PasswordRule);
                return;
            }

            Send(attempt, "POST", ProtocolInfo.PasswordSignUpPath, new PasswordSignUpRequest { LoginId = loginId, Password = password }, null,
                (status, body) => AcceptPasswordLogin(attempt, status, body, done));
        }

        /// <summary>lobbyUrl 서버에 아이디/비밀번호로 로그인한다. 결과는 done(실패 안내, 성공이면 null).</summary>
        public void LogInWithPassword(string lobbyUrl, string loginId, string password, Action<string> done)
        {
            int attempt = Begin();
            if (!TryUsePasswordServer(attempt, lobbyUrl, loginId, done, out loginId))
                return;
            if (string.IsNullOrEmpty(password))
            {
                Finish(attempt, done, LoginInput.PasswordMissing);
                return;
            }

            Send(attempt, "POST", ProtocolInfo.PasswordLoginPath, new PasswordLoginRequest { LoginId = loginId, Password = password }, null,
                (status, body) => AcceptPasswordLogin(attempt, status, body, done));
        }

        /// <summary>다른 AccountClient 가 아이디/비밀번호로 로그인한 것을 이어받는다(로그인 씬 → 경기 씬). 기다리던 요청은 그만둔다.</summary>
        public void Resume(AccountSession session)
        {
            Cancel();
            if (session == null || !ServerAddress.TryGetLobbyUri(session.LobbyUrl, out Uri lobby))
                return;

            _lobby = lobby;
            _server = lobby.Authority;
            _accessToken = session.AccessToken;
            _expiresAt = session.ExpiresAt;
            Profile = session.Profile;
            _password = true;
        }

        /// <summary>
        /// 주소와 아이디를 검사하고, 맞으면 앞의 로그인을 버리고 그 서버를 로그인할 곳으로 정한다(loginId 는 다듬은 값).
        /// 맞지 않으면 안내와 함께 끝내고 false.
        /// </summary>
        private bool TryUsePasswordServer(int attempt, string lobbyUrl, string input, Action<string> done, out string loginId)
        {
            loginId = null;
            if (!ServerAddress.TryGetLobbyUri(lobbyUrl, out Uri lobby))
            {
                Finish(attempt, done, ServerAddress.InvalidUrlText(lobbyUrl));
                return false;
            }

            if (!LoginInput.TryNormalizeId(input, out loginId))
            {
                Finish(attempt, done, LoginInput.IdRule);
                return false;
            }

            Forget();
            _lobby = lobby;
            _server = lobby.Authority;
            return true;
        }

        /// <summary>아이디/비밀번호 로그인(계정 만들기 포함)의 답을 받아 둔다.</summary>
        private void AcceptPasswordLogin(int attempt, int status, string body, Action<string> done)
        {
            LoginResponse login = Read<LoginResponse>(status, body, out string code);
            if (login?.AccessToken == null)
            {
                Finish(attempt, done, FailureText(status, code));
                return;
            }

            Accept(login);
            _password = true;
            Log($"logged in as {login.Nickname}#{login.PlayerId} with a password");
            Finish(attempt, done, null);
        }
    }
}
