using MiniChess.Client.Network;
using MiniChess.Protocol;
using MiniChess.Protocol.Accounts;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>
    /// 계정 HTTP API 의 가짜 서버(IHttpTransport). 아이디/비밀번호와 게스트의 계정 만들기와 로그인, 닉네임 바꾸기를 서버 계약대로 답한다
    /// (성공 200, 실패는 상태와 AccountFailure). 계정은 게스트 키(아이디 계정은 "login:아이디")로 찾는다.
    /// 기본은 바로 답한다. Hold 를 켜면 답을 쌓아 두고 Release 로 보낸다(답이 늦게 오는 경우). Override 가 답을 돌려주면 그것을 대신 보낸다.
    /// </summary>
    internal sealed class FakeAccountServer : IHttpTransport
    {
        private readonly Dictionary<string, AccountProfile> _accounts = new Dictionary<string, AccountProfile>();
        private readonly Dictionary<string, string> _passwords = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _tokens = new Dictionary<string, string>();
        private readonly HashSet<string> _replaced = new HashSet<string>();
        private readonly Queue<Action> _held = new Queue<Action>();
        private int _created;
        private int _issued;

        /// <summary>받은 요청(차례대로).</summary>
        public List<FakeHttpRequest> Requests { get; } = new List<FakeHttpRequest>();

        /// <summary>켜면 답을 쌓아 두고 Release 로 보낸다.</summary>
        public bool Hold { get; set; }

        /// <summary>요청에 대신 보낼 답(상태, 본문). null 을 돌려주면 서버처럼 답한다.</summary>
        public Func<FakeHttpRequest, (int Status, string Body)?> Override { get; set; }

        /// <summary>로그인으로 주는 토큰의 남은 시간(초).</summary>
        public int ExpiresInSeconds { get; set; } = 86400;

        /// <summary>로그인의 답에 싣는 진행 중인 경기의 남은 시간(초). null 이면 진행 중인 경기가 없다.</summary>
        public int? RejoinSecondsLeft { get; set; }

        /// <summary>만든 계정 수(게스트와 아이디 계정).</summary>
        public int AccountCount => _accounts.Count;

        public void Send(string method, Uri uri, string body, string accessToken, Action<int, string> done)
        {
            var request = new FakeHttpRequest(method, uri, body, accessToken);
            Requests.Add(request);
            Action answer = () =>
            {
                (int status, string text) = Override?.Invoke(request) ?? Answer(request);
                done(status, text);
            };

            if (Hold)
                _held.Enqueue(answer);
            else
                answer();
        }

        /// <summary>쌓아 둔 답을 차례로 보낸다.</summary>
        public void Release()
        {
            while (_held.Count > 0)
                _held.Dequeue()();
        }

        /// <summary>발급한 접속 토큰을 모두 무효로 한다(만료, 서버의 토큰이 지워짐).</summary>
        public void ExpireTokens() => _tokens.Clear();

        /// <summary>발급한 접속 토큰을 모두 다른 곳의 로그인으로 무효가 된 것으로 한다(쓰면 LoggedInElsewhere).</summary>
        public void LogInElsewhere()
        {
            foreach (string token in _tokens.Keys)
                _replaced.Add(token);
            _tokens.Clear();
        }

        /// <summary>계정을 모두 지운다(가진 게스트 키는 UnknownGuestKey 가 된다).</summary>
        public void ForgetAccounts()
        {
            _accounts.Clear();
            _tokens.Clear();
        }

        private (int, string) Answer(FakeHttpRequest request)
        {
            switch ($"{request.Method} {request.Path}")
            {
                case "POST /" + ProtocolInfo.PasswordSignUpPath:
                    return PasswordSignUp(ProtocolJson.DecodeBody<PasswordSignUpRequest>(request.Body));
                case "POST /" + ProtocolInfo.PasswordLoginPath:
                    PasswordLoginRequest login = ProtocolJson.DecodeBody<PasswordLoginRequest>(request.Body);
                    string key = "login:" + LoginIds.Normalize(login?.LoginId);
                    return _passwords.TryGetValue(key, out string password) && password == login?.Password ? Ok(Login(key)) : Fail(AccountErrors.WrongCredentials);
                case "POST /" + ProtocolInfo.GuestSignUpPath:
                    return SignUp(ProtocolJson.DecodeBody<GuestSignUpRequest>(request.Body));
                case "POST /" + ProtocolInfo.GuestLoginPath:
                    string guestKey = ProtocolJson.DecodeBody<GuestLoginRequest>(request.Body)?.GuestKey;
                    return guestKey != null && _accounts.ContainsKey(guestKey) ? Ok(Login(guestKey)) : Fail(AccountErrors.UnknownGuestKey);
                case "PUT /" + ProtocolInfo.NicknamePath:
                    return ChangeNickname(request.AccessToken, ProtocolJson.DecodeBody<NicknameChangeRequest>(request.Body));
                default:
                    return (404, null);
            }
        }

        private (int, string) SignUp(GuestSignUpRequest request)
        {
            string nickname = Nicknames.Normalize(request?.Nickname);
            if (!Nicknames.IsValid(nickname))
                return Fail(AccountErrors.InvalidNickname);

            _created++;
            string guestKey = $"guest-key-{_created}";
            _accounts[guestKey] = new AccountProfile { PlayerId = $"PLAYER{_created:00}", Nickname = nickname };
            LoginResponse login = Login(guestKey);
            return Ok(new GuestSignUpResponse
            {
                PlayerId = login.PlayerId, Nickname = login.Nickname, AccessToken = login.AccessToken, ExpiresInSeconds = login.ExpiresInSeconds, GuestKey = guestKey,
            });
        }

        private (int, string) PasswordSignUp(PasswordSignUpRequest request)
        {
            string loginId = LoginIds.Normalize(request?.LoginId);
            if (!LoginIds.IsValid(loginId))
                return Fail(AccountErrors.InvalidLoginId);
            if (!Passwords.IsValid(request.Password))
                return Fail(AccountErrors.InvalidPassword);

            string key = "login:" + loginId;
            if (_accounts.ContainsKey(key))
                return Fail(AccountErrors.LoginIdTaken);

            _created++;
            _accounts[key] = new AccountProfile { PlayerId = $"PLAYER{_created:00}", Nickname = loginId };
            _passwords[key] = request.Password;
            return Ok(Login(key));
        }

        private (int, string) ChangeNickname(string accessToken, NicknameChangeRequest request)
        {
            if (accessToken != null && _replaced.Contains(accessToken))
                return Fail(AccountErrors.LoggedInElsewhere);
            if (accessToken == null || !_tokens.TryGetValue(accessToken, out string guestKey))
                return Fail(AccountErrors.LoginRequired);

            string nickname = Nicknames.Normalize(request?.Nickname);
            if (!Nicknames.IsValid(nickname))
                return Fail(AccountErrors.InvalidNickname);

            AccountProfile account = _accounts[guestKey];
            account.Nickname = nickname;
            return Ok(new AccountProfile { PlayerId = account.PlayerId, Nickname = nickname });
        }

        private LoginResponse Login(string guestKey)
        {
            _issued++;
            string accessToken = $"access-token-{_issued}";
            _tokens[accessToken] = guestKey;
            AccountProfile account = _accounts[guestKey];
            return new LoginResponse
            {
                PlayerId = account.PlayerId, Nickname = account.Nickname, AccessToken = accessToken, ExpiresInSeconds = ExpiresInSeconds, RejoinSecondsLeft = RejoinSecondsLeft,
            };
        }

        private static (int, string) Ok(object body) => (200, ProtocolJson.EncodeBody(body));

        private static (int, string) Fail(string code) => (AccountErrors.StatusOf(code), ProtocolJson.EncodeBody(new AccountFailure { Code = code }));
    }

    /// <summary>가짜 계정 서버가 받은 요청 하나.</summary>
    internal sealed class FakeHttpRequest
    {
        public FakeHttpRequest(string method, Uri uri, string body, string accessToken)
        {
            Method = method;
            Uri = uri;
            Body = body;
            AccessToken = accessToken;
        }

        public string Method { get; }
        public Uri Uri { get; }
        public string Path => Uri.AbsolutePath;
        public string Body { get; }
        public string AccessToken { get; }
    }
}
