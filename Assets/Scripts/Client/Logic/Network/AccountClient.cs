using System;
using MiniChess.Client.Common;
using MiniChess.Protocol;
using MiniChess.Protocol.Accounts;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 계정 로그인. 서버의 계정 HTTP API(ProtocolInfo 의 계정 경로)로 접속 토큰을 받아 두고 로비 참가(OnlineMatchClient)에 준다.
    /// 아이디/비밀번호 로그인은 부분 파일 AccountClient.Password 에 있다. 그쪽으로 로그인했으면 아래 게스트 로그인은 하지 않는다.
    ///   - 로그인(LogIn): 같은 서버의 토큰을 아직 쓸 수 있으면 그대로 쓴다. 아니면 그 서버용으로 간직한 게스트 키로 로그인하고,
    ///     키가 없거나 서버가 모르는 키(UnknownGuestKey)면 닉네임으로 새 게스트 계정을 만들어 받은 키를 간직한다(IGuestKeyStore).
    ///     로그인한 계정의 닉네임이 접속 패널의 닉네임과 다르면 서버에서 바꾼다.
    ///     아이디/비밀번호로 로그인했으면 그 서버의 받은 토큰만 쓰고, 토큰이 없으면 실패한다(NeedsLogin).
    ///   - 다시 로그인(Relogin): 서버가 토큰을 거절하면(LoginRequired) 간직한 게스트 키로 새 토큰을 받는다. 아이디/비밀번호로 로그인했으면 실패한다.
    ///   - 다른 곳에서 로그인(LoggedInElsewhere): 같은 계정이 다른 곳에서 로그인해 서버가 이 토큰을 무효로 했다. 토큰을 버리고 저절로 다시 로그인하지 않는다
    ///     (다시 로그인하면 다른 곳의 로그인을 밀어내 둘이 서로를 계속 밀어낸다). 아이디/비밀번호 로그인은 NeedsLogin 이 되고, 게스트는 다음에 접속할 때 다시 로그인한다.
    ///   - 진행 중인 경기(RejoinTimeLeft): 로그인할 때 이 계정의 경기가 진행 중이었으면 서버가 그 경기에 다시 들어갈 수 있는 남은 시간을 알려 준다.
    /// 토큰은 받은 때부터 ExpiresInSeconds 동안 쓴다(기기 시계가 아니라 clock 으로 잰다). 비밀번호, 게스트 키, 접속 토큰은 로그에 남기지 않는다.
    /// 결과는 done(실패 안내, 성공이면 null)으로 알린다. 끝나기 전에 새로 로그인하거나 그만두면(Cancel) 앞 요청의 결과는 버린다.
    /// </summary>
    public sealed partial class AccountClient
    {
        /// <summary>토큰이 만료되기 이만큼(초) 전부터는 쓰지 않고 새로 로그인한다(보내는 사이 만료되지 않게).</summary>
        private const int ExpiryMarginSeconds = 60;

        private readonly Func<bool> _logEnabled;
        private readonly IClientLog _log;
        private readonly Func<float> _clock;
        private readonly IHttpTransport _http;
        private readonly IGuestKeyStore _keys;

        /// <summary>로그인하는 서버의 로비 주소와, 게스트 키를 나누는 서버 이름(host:port). 로그인한 적이 없으면 null.</summary>
        private Uri _lobby;
        private string _server;

        /// <summary>접속 토큰과 만료 시각(_clock 기준). 로그인하지 않았으면 null.</summary>
        private string _accessToken;
        private float _expiresAt;

        /// <summary>마지막 로그인 때 진행 중이던 경기에 다시 들어갈 수 있는 마감 시각(_clock 기준). 없었으면 null.</summary>
        private float? _rejoinBy;

        /// <summary>요청 차례. 새로 로그인하거나 그만두면 늘어, 끝나지 않은 앞 요청의 결과를 버린다.</summary>
        private int _attempt;

        /// <param name="logEnabled">요청과 답의 요약을 로그에 남길지(본문은 남기지 않는다).</param>
        /// <param name="clock">지금 시각(초). 앱이 멈춰도 흐르는 시계여야 한다(Unity 는 Time.realtimeSinceStartup). 토큰 만료에 쓴다.</param>
        /// <param name="http">HTTP 요청을 보내는 곳(Unity 는 UnityHttpTransport).</param>
        /// <param name="keys">게스트 키를 서버마다 간직하는 곳(Unity 는 PlayerPrefsGuestKeys).</param>
        public AccountClient(Func<bool> logEnabled, IClientLog log, Func<float> clock, IHttpTransport http, IGuestKeyStore keys)
        {
            _logEnabled = logEnabled;
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        }

        /// <summary>로그인한 계정(PlayerId, 닉네임). 로그인하지 않았으면 null.</summary>
        public AccountProfile Profile { get; private set; }

        /// <summary>로그인(계정 만들기, 닉네임 바꾸기 포함)의 답을 기다리는 중인지.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>로비 참가에 쓸 접속 토큰. 로그인하지 않았거나 만료됐으면 null.</summary>
        public string AccessToken => _accessToken != null && _clock() < _expiresAt ? _accessToken : null;

        /// <summary>
        /// 마지막 로그인 때 이 계정의 경기가 진행 중이었으면(다른 곳에서 하던 경기, 앱을 껐다 켬) 그 경기에 다시 들어갈 수 있는 남은 시간(초, 0 까지 줄어든다).
        /// 없었으면 null. 그 안에 대기방 참가를 MatchMode.Rejoin 으로 하면 그 경기를 이어서 한다.
        /// </summary>
        public float? RejoinTimeLeft => _rejoinBy.HasValue ? Math.Max(0f, _rejoinBy.Value - _clock()) : (float?)null;

        /// <summary>
        /// lobbyUrl 서버에 로그인한다(차례는 클래스 설명). nickname 은 계정을 만들 때와 계정 닉네임을 맞출 때 쓴다(Nicknames 규칙).
        /// 다른 서버로 바뀌면 앞 서버의 로그인은 버린다.
        /// </summary>
        public void LogIn(string lobbyUrl, string nickname, Action<string> done)
        {
            int attempt = Begin();
            if (!ServerAddress.TryGetLobbyUri(lobbyUrl, out Uri lobby))
            {
                Finish(attempt, done, ServerAddress.InvalidUrlText(lobbyUrl));
                return;
            }

            if (!NicknameInput.TryNormalize(nickname, out nickname))
            {
                Finish(attempt, done, NicknameInput.Rule);
                return;
            }

            if (_password)
            {
                // 아이디/비밀번호로 로그인했으면 비밀번호를 간직하지 않으므로 그 서버의 받은 토큰만 쓴다.
                if (lobby.Authority != _server)
                    Finish(attempt, done, OtherServerText);
                else if (AccessToken == null)
                    Finish(attempt, done, FailureText(401, AccountErrors.LoginRequired));
                else
                    MatchNickname(attempt, nickname, false, done);
                return;
            }

            if (lobby.Authority != _server)
                Forget();
            _lobby = lobby;
            _server = lobby.Authority;

            if (AccessToken != null)
                MatchNickname(attempt, nickname, false, done);
            else
                LogInWithKey(attempt, nickname, done);
        }

        /// <summary>
        /// 서버가 토큰을 거절했다(LoginRequired). 로그인한 서버에 간직한 게스트 키로 새 토큰을 받는다.
        /// 아이디/비밀번호로 로그인했으면 다시 로그인할 수 없어 실패한다(NeedsLogin 이 참이 된다).
        /// </summary>
        public void Relogin(Action<string> done)
        {
            int attempt = Begin();
            _accessToken = null;
            if (_server == null || _password)
            {
                Finish(attempt, done, FailureText(401, AccountErrors.LoginRequired));
                return;
            }

            LogInWithKey(attempt, null, done);
        }

        /// <summary>기다리던 요청을 그만둔다(그 결과는 넘기지 않는다). 이미 로그인한 것은 그대로 둔다.</summary>
        public void Cancel()
        {
            _attempt++;
            IsBusy = false;
        }

        /// <summary>
        /// 서버가 이 토큰을 무효로 했다(LoggedInElsewhere: 같은 계정이 다른 곳에서 로그인함). 토큰을 버리고 다시 로그인하지 않는다.
        /// 아이디/비밀번호로 로그인했으면 NeedsLogin 이 참이 된다. 간직한 게스트 키는 그대로 둔다.
        /// </summary>
        public void DiscardToken()
        {
            _accessToken = null;
        }

        /// <summary>
        /// 간직한 게스트 키로 로그인한다. 키가 없거나 서버가 모르는 키면 nickname 으로 새 계정을 만든다
        /// (nickname 이 null 이면 다시 로그인이라 만들지 않고 실패한다. 모르는 키는 버렸으므로 다음 로그인이 새로 만든다).
        /// </summary>
        private void LogInWithKey(int attempt, string nickname, Action<string> done)
        {
            string guestKey = _keys.Get(_server);
            if (guestKey == null)
            {
                if (nickname != null)
                    SignUp(attempt, nickname, done);
                else
                    Finish(attempt, done, FailureText(401, AccountErrors.UnknownGuestKey));
                return;
            }

            Send(attempt, "POST", ProtocolInfo.GuestLoginPath, new GuestLoginRequest { GuestKey = guestKey }, null, (status, body) =>
            {
                LoginResponse login = Read<LoginResponse>(status, body, out string code);
                if (code == AccountErrors.UnknownGuestKey)
                {
                    // 서버에 그 계정이 없다(지워짐 등). 그 키로는 다시 들어갈 수 없으니 버린다.
                    Log("guest key unknown to the server, discarding it");
                    _keys.Delete(_server);
                    if (nickname != null)
                    {
                        SignUp(attempt, nickname, done);
                        return;
                    }
                }

                if (login?.AccessToken == null)
                {
                    Finish(attempt, done, FailureText(status, code));
                    return;
                }

                Accept(login);
                if (nickname != null)
                    MatchNickname(attempt, nickname, true, done);
                else
                    Finish(attempt, done, null);
            });
        }

        /// <summary>nickname 으로 새 게스트 계정을 만든다. 만들면서 로그인까지 되고, 받은 게스트 키를 그 서버용으로 간직한다.</summary>
        private void SignUp(int attempt, string nickname, Action<string> done)
        {
            Send(attempt, "POST", ProtocolInfo.GuestSignUpPath, new GuestSignUpRequest { Nickname = nickname }, null, (status, body) =>
            {
                GuestSignUpResponse signUp = Read<GuestSignUpResponse>(status, body, out string code);
                if (signUp?.GuestKey == null || signUp.AccessToken == null)
                {
                    Finish(attempt, done, FailureText(status, code));
                    return;
                }

                _keys.Set(_server, signUp.GuestKey);
                Accept(signUp);
                Log($"signed up as {signUp.Nickname}#{signUp.PlayerId}");
                Finish(attempt, done, null);
            });
        }

        /// <summary>
        /// 계정 닉네임이 nickname 과 다르면 서버에서 바꾼다. 토큰이 거절되면(서버의 토큰이 지워짐 등) 게스트는 한 번 다시 로그인해서 맞춘다.
        /// 다른 곳에서 로그인해 무효가 된 토큰이면(LoggedInElsewhere) 토큰을 버리고 다시 로그인하지 않는다.
        /// freshLogin: 방금 로그인해 받은 토큰이면 다시 로그인하지 않는다.
        /// </summary>
        private void MatchNickname(int attempt, string nickname, bool freshLogin, Action<string> done)
        {
            if (Profile.Nickname == nickname)
            {
                Finish(attempt, done, null);
                return;
            }

            Send(attempt, "PUT", ProtocolInfo.NicknamePath, new NicknameChangeRequest { Nickname = nickname }, _accessToken, (status, body) =>
            {
                AccountProfile profile = Read<AccountProfile>(status, body, out string code);
                if (code == AccountErrors.LoginRequired || code == AccountErrors.LoggedInElsewhere)
                    _accessToken = null;
                if (code == AccountErrors.LoginRequired && !freshLogin && !_password)
                {
                    LogInWithKey(attempt, nickname, done);
                    return;
                }

                if (profile?.Nickname == null)
                {
                    Finish(attempt, done, FailureText(status, code));
                    return;
                }

                Profile = profile;
                Finish(attempt, done, null);
            });
        }

        private int Begin()
        {
            IsBusy = true;
            return ++_attempt;
        }

        private void Finish(int attempt, Action<string> done, string error)
        {
            if (attempt != _attempt)
                return;

            IsBusy = false;
            if (error != null)
                Log($"login failed: {error}");
            done(error);
        }

        /// <summary>로그인 답(계정, 토큰, 진행 중인 경기의 남은 시간)을 받아 둔다.</summary>
        private void Accept(LoginResponse login)
        {
            _accessToken = login.AccessToken;
            _expiresAt = _clock() + Math.Max(0, login.ExpiresInSeconds - ExpiryMarginSeconds);
            _rejoinBy = login.RejoinSecondsLeft.HasValue ? _clock() + Math.Max(0, login.RejoinSecondsLeft.Value) : (float?)null;
            Profile = new AccountProfile { PlayerId = login.PlayerId, Nickname = login.Nickname };
        }

        /// <summary>로그인한 것(토큰, 계정, 로그인 수단, 진행 중인 경기)을 버린다. 간직한 게스트 키는 그대로 둔다.</summary>
        private void Forget()
        {
            _accessToken = null;
            _rejoinBy = null;
            Profile = null;
            _password = false;
        }

        /// <summary>로그인한 서버의 계정 경로로 요청을 보낸다. 답이 오기 전에 새로 로그인했거나 그만두었으면 그 답은 버린다.</summary>
        private void Send(int attempt, string method, string path, object body, string accessToken, Action<int, string> handle)
        {
            Log($"=> {method} {path}");
            _http.Send(method, ServerAddress.HttpUri(_lobby, path), ProtocolJson.EncodeBody(body), accessToken, (status, text) =>
            {
                if (attempt != _attempt)
                    return;

                Log($"<= {status} {path}");
                handle(status, text);
            });
        }

        /// <summary>답을 읽는다. 성공(2xx)이면 그 본문(읽지 못하면 null), 실패면 null 과 실패 코드(AccountFailure.Code. 본문이 없거나 읽지 못하면 null).</summary>
        private static T Read<T>(int status, string body, out string code) where T : class
        {
            code = null;
            if (body == null)
                return null;
            if (status >= 200 && status < 300)
                return ProtocolJson.DecodeBody<T>(body);

            code = ProtocolJson.DecodeBody<AccountFailure>(body)?.Code;
            return null;
        }

        /// <summary>실패를 화면에 띄울 문구로 바꾼다. 코드로 정하고, 코드가 없으면 HTTP 상태로 정한다.</summary>
        internal static string FailureText(int status, string code)
        {
            switch (code)
            {
                case AccountErrors.InvalidNickname: return NicknameInput.Rule;
                case AccountErrors.InvalidLoginId: return LoginInput.IdRule;
                case AccountErrors.InvalidPassword: return LoginInput.PasswordRule;
                case AccountErrors.LoginIdTaken: return "이미 사용 중인 아이디입니다";
                case AccountErrors.WrongCredentials: return "아이디 또는 비밀번호가 맞지 않습니다";
                case AccountErrors.TooManyRequests: return "요청이 너무 많습니다. 잠시 후 다시 시도하세요";
                case AccountErrors.LoginRequired: return "로그인이 만료되었습니다. 다시 로그인하세요";
                case AccountErrors.LoggedInElsewhere: return "다른 곳에서 로그인되어 접속이 끊겼습니다";
                case AccountErrors.UnknownGuestKey: return "계정을 찾을 수 없습니다. 다시 접속하세요";
                case AccountErrors.InvalidRequest: return "서버가 로그인 요청을 처리하지 못했습니다";
            }

            if (status == 0)
                return "서버에 접속하지 못했습니다";
            if (status == 404)
                return "이 서버는 계정을 지원하지 않습니다 (서버 업데이트 필요)";
            return $"로그인하지 못했습니다 (HTTP {status})";
        }

        private void Log(string text)
        {
            if (_logEnabled == null || _logEnabled())
                _log.Info($"[Account] {text}");
        }
    }
}
