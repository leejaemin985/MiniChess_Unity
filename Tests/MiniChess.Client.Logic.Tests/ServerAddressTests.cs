using MiniChess.Client.Network;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>입력한 서버 주소를 로비 주소로 바꾸기, 로비 주소에서 방 목록 주소 만들기, 닉네임 입력 검사.</summary>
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
