using MiniChess.Protocol.Accounts;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 아이디/비밀번호로 로그인한 결과: 로그인한 서버(로비 주소), 접속 토큰과 만료 시각(AccountClient 의 시계 기준), 계정.
    /// 로그인 씬에서 로그인한 것을 경기 씬의 AccountClient 로 넘길 때 쓴다(AccountClient.Session, Resume). 토큰이 있으므로 ToString 은 토큰을 숨긴다.
    /// </summary>
    public sealed class AccountSession
    {
        public AccountSession(string lobbyUrl, string accessToken, float expiresAt, AccountProfile profile)
        {
            LobbyUrl = lobbyUrl;
            AccessToken = accessToken;
            ExpiresAt = expiresAt;
            Profile = profile;
        }

        /// <summary>로그인한 서버의 로비 주소. 대기방도 이 서버에 들어간다(토큰은 그 서버에서만 쓴다).</summary>
        public string LobbyUrl { get; }

        /// <summary>접속 토큰. 만료됐거나 서버가 거절해 버렸으면 null.</summary>
        public string AccessToken { get; }

        public float ExpiresAt { get; }

        public AccountProfile Profile { get; }

        public override string ToString() => $"{Profile?.Nickname}#{Profile?.PlayerId} at {LobbyUrl}";
    }
}
