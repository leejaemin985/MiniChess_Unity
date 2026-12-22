using System;
using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 접속 패널에 입력한 서버 주소를 로비 주소(ws, wss)로 바꾸고, 로비 주소에서 같은 서버의 HTTP 주소(http, https. 방 목록, 계정 API)를 만든다.
    /// 주소가 잘못되었을 때의 안내 문구도 여기서 정한다.
    /// </summary>
    public static class ServerAddress
    {
        /// <summary>서버 주소를 입력하지 않았을 때의 안내.</summary>
        public static string MissingText => $"서버 주소를 입력하세요 (예: {NetworkSettings.AddressExample})";

        /// <summary>입력한 주소의 형식이 잘못되었을 때의 안내.</summary>
        public static string FormatErrorText(string address) => $"주소 형식이 잘못되었습니다: {address} (예: {NetworkSettings.AddressExample})";

        /// <summary>만든 주소가 로비 주소가 아닐 때의 안내.</summary>
        public static string InvalidUrlText(string url) => $"서버 주소가 잘못되었습니다: {url}";

        /// <summary>
        /// 입력한 서버 주소를 로비 주소로 바꾼다. "IP:포트"(예: 192.168.100.23:5055) 또는 "IP"(포트는 baseUrl 의 것).
        /// 경로(/ws)와 스킴은 baseUrl 을 따른다. "ws://" / "wss://" 로 시작하는 전체 주소(예: 터널 주소)는 그대로 쓴다. 형식이 잘못되었으면 false.
        /// </summary>
        public static bool TryResolve(string baseUrl, string address, out string url)
        {
            url = null;
            try
            {
                if (address.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) || address.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
                {
                    url = new Uri(address).ToString();
                    return true;
                }

                var builder = new UriBuilder(baseUrl);
                string[] parts = address.Split(':');
                if (parts.Length > 2 || parts[0].Length == 0)
                    return false;

                builder.Host = parts[0];
                if (parts.Length == 2)
                {
                    if (!int.TryParse(parts[1], out int port) || port <= 0 || port > 65535)
                        return false;
                    builder.Port = port;
                }

                url = builder.Uri.ToString();
                return true;
            }
            catch (UriFormatException)
            {
                return false;
            }
        }

        /// <summary>url 이 로비 주소(ws, wss 의 절대 주소)이면 그 Uri 와 true.</summary>
        public static bool TryGetLobbyUri(string url, out Uri uri)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out uri) && (uri.Scheme == "ws" || uri.Scheme == "wss"))
                return true;

            uri = null;
            return false;
        }

        /// <summary>로비 주소(ws, wss)에 대한 방 목록 주소(http, https, ProtocolInfo.RoomsPath). 로비 주소가 아니면 null.</summary>
        public static Uri RoomListUri(string lobbyUrl)
        {
            return TryGetLobbyUri(lobbyUrl, out Uri lobby) ? HttpUri(lobby, ProtocolInfo.RoomsPath) : null;
        }

        /// <summary>
        /// 로비 주소(ws, wss)와 같은 서버의 HTTP 주소(http, https). path 는 로비 주소에 대한 상대 경로다(ProtocolInfo.RoomsPath, GuestSignUpPath 등).
        /// 로비가 ws://host:5055/ws 면 http://host:5055/{path}.
        /// </summary>
        public static Uri HttpUri(Uri lobby, string path)
        {
            return new UriBuilder(new Uri(lobby, path)) { Scheme = lobby.Scheme == "wss" ? "https" : "http" }.Uri;
        }
    }
}
