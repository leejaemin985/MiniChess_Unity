using MiniChess.Client.Network;
using MiniChess.Protocol;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>입력한 서버 주소를 로비 주소로 바꾸기, 로비 주소에서 방 목록 주소 만들기, 기본 서버 주소(NetworkSettings), 닉네임 입력 검사.</summary>
    public class ServerAddressTests
    {
        private const string BaseUrl = "ws://localhost:5055/ws";

        [Theory]
        [InlineData("192.168.100.23:5055", "ws://192.168.100.23:5055/ws")]
        [InlineData("192.168.100.23:6000", "ws://192.168.100.23:6000/ws")]
        [InlineData("192.168.100.23", "ws://192.168.100.23:5055/ws")]
        [InlineData("wss://abc.trycloudflare.com/ws", "wss://abc.trycloudflare.com/ws")]
        public void TryResolve_UsesBaseSchemeAndPath(string address, string expected)
        {
            Assert.True(ServerAddress.TryResolve(BaseUrl, address, out string url));
            Assert.Equal(expected, url);
        }

        [Theory]
        [InlineData("a:b:c")]
        [InlineData(":5055")]
        [InlineData("host:0")]
        [InlineData("host:70000")]
        [InlineData("host:port")]
        public void TryResolve_RejectsMalformedAddresses(string address)
        {
            Assert.False(ServerAddress.TryResolve(BaseUrl, address, out _));
        }

        [Theory]
        [InlineData("ws://192.168.100.23:5055/ws", "http://192.168.100.23:5055/rooms")]
        [InlineData("wss://abc.trycloudflare.com/ws", "https://abc.trycloudflare.com/rooms")]
        [InlineData("http://192.168.100.23:5055/ws", null)]
        [InlineData("192.168.100.23:5055", null)]
        public void RoomListUri_IsTheSameServersRoomsPath_OnlyForLobbyUrls(string lobbyUrl, string expected)
        {
            Assert.Equal(expected, ServerAddress.RoomListUri(lobbyUrl)?.ToString());
            Assert.Equal(expected != null, ServerAddress.TryGetLobbyUri(lobbyUrl, out _));
        }

        // 기본 서버(NetworkSettings)는 설정의 호스트, 포트와 서버의 로비 경로로 만든 로비 주소이고, 같은 서버의 HTTP 주소와 "IP" 입력의 기준이 된다.
        [Fact]
        public void DefaultServer_IsTheLobbyUrlOfTheSettings()
        {
            string http = NetworkSettings.Scheme == "wss" ? "https" : "http";

            Assert.True(ServerAddress.TryGetLobbyUri(NetworkSettings.ServerUrl, out Uri lobby));
            Assert.Equal((NetworkSettings.Host, NetworkSettings.Port, "/" + ProtocolInfo.LobbyPath), (lobby.Host, lobby.Port, lobby.AbsolutePath));
            // 기본 포트(443)는 주소 문자열에서 빠지므로 Uri 로 비교한다.
            Assert.Equal(new Uri($"{http}://{NetworkSettings.Host}:{NetworkSettings.Port}/{ProtocolInfo.PasswordLoginPath}"),
                ServerAddress.HttpUri(lobby, ProtocolInfo.PasswordLoginPath));

            Assert.True(ServerAddress.TryResolve(NetworkSettings.ServerUrl, "192.168.100.23", out string lan));
            Assert.Equal(new Uri($"{NetworkSettings.Scheme}://192.168.100.23:{NetworkSettings.Port}/{ProtocolInfo.LobbyPath}"), new Uri(lan));
        }

        [Theory]
        [InlineData("  테스터 ", true, "테스터")]
        [InlineData("a", false, "a")]
        [InlineData("nick!", false, "nick!")]
        public void NicknameInput_TrimsAndChecksTheRule(string input, bool valid, string nickname)
        {
            Assert.Equal(valid, NicknameInput.TryNormalize(input, out string normalized));
            Assert.Equal(nickname, normalized);
        }
    }
}
