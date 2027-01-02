using System.Collections.Generic;
using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 클라이언트의 네트워크 설정. 기본 서버(호스트, 포트, 스킴)와 클라이언트가 정하는 시간 값은 여기서만 정하고, 쓰는 곳은 모두 이 값을 읽는다.
    ///   - 서버와 같아야 하는 값은 Core 의 ProtocolInfo 에 있다: 경로(LobbyPath, GamePath, RoomsPath, 계정 API), Ping 간격과 연결 감시 시간.
    ///   - 실행 중에 다른 서버로 가는 길: 로비 설정의 서버 주소(게스트), 웹 빌드 페이지 주소의 ?server=.
    ///     그 입력이 "IP" 나 "IP:포트" 면 ServerUrl 에서 호스트와 포트만 바꾼다(ServerAddress.TryResolve).
    ///   - 값을 바꾸면 다시 빌드한다. 배포 서버가 생겨 빌드마다 서버가 달라지면 그 값도 여기에 둔다.
    /// </summary>
    public static class NetworkSettings
    {
        /// <summary>
        /// 기본 서버의 호스트(IP 또는 도메인). 지금은 배포 서버의 임시 주소다. 정식 도메인이 생기면 이 값과 서버의 /etc/rune-server/address.env 를 같이 바꾸고 다시 빌드한다.
        /// 개발 PC 의 서버(StartServer.bat)로 시험할 때는 Host "127.0.0.1", Port 5055, Scheme "ws" 로 잠깐 바꾼다. localhost 는 쓰지 않는다:
        /// 서버는 IPv4 로만 받는데 Windows 는 localhost 를 IPv6(::1)로 먼저 시도했다가 다시 시도해, 연결마다 약 2초 늦어진다.
        /// </summary>
        public const string Host = "43-200-44-55.sslip.io";

        /// <summary>기본 서버의 포트. 배포 서버는 TLS 를 여는 프록시의 443, 개발 PC 의 서버는 5055(StartServer.bat).</summary>
        public const int Port = 443;

        /// <summary>로비 연결의 스킴. "ws", 또는 서버 앞에 TLS 를 여는 프록시가 있으면 "wss"(HTTP 요청은 각각 http, https 가 된다).</summary>
        public const string Scheme = "wss";

        /// <summary>기본 서버의 로비 주소(ws://Host:Port/LobbyPath). 로그인, 계정 API, 방 목록, 인게임 주소를 모두 이 주소에서 만든다.</summary>
        public static string ServerUrl => $"{Scheme}://{Host}:{Port}/{ProtocolInfo.LobbyPath}";

        /// <summary>
        /// 웹 빌드가 맵과 캐릭터 자원을 받는 자원 서버의 주소(예: https://cdn.example.com/minichess). 이 아래에 ServerData 의 플랫폼 폴더(WebGL, Windows)를 올린다.
        /// 비우면 페이지와 같은 곳에서 받는다. 웹 말고는 자원이 모두 앱에 들어 있어 쓰지 않는다. 빌드할 때도 읽는다(ContentBuildProcessor. 게시할 때 assets.json 의 주소에도 쓴다).
        /// 배포한 뒤에 바뀐 자원은 이 값이 아니라 게임 서버가 알린 주소에서 받는다(ContentCatalog).
        /// </summary>
        public const string ContentUrl = "https://leejaemin-rune-skirmisher.s3.ap-northeast-2.amazonaws.com/resources";

        /// <summary>서버 주소 입력 안내에 보이는 예시(같은 망의 다른 PC 의 서버). 그 서버는 TLS 가 없어 기본 서버와 스킴이 다르므로 전체 주소로 적는다.</summary>
        public static string AddressExample => $"ws://192.168.100.23:5055/{ProtocolInfo.LobbyPath}";

        /// <summary>WebSocket 연결을 여는 제한 시간(초). 넘으면 연결 실패로 본다.</summary>
        public const int ConnectTimeoutSeconds = 10;

        /// <summary>HTTP 요청(계정 API, 방 목록)의 제한 시간(초). 넘으면 서버에 닿지 못한 것으로 본다.</summary>
        public const int HttpTimeoutSeconds = 10;

        /// <summary>명령 결과를 이 시간(초) 안에 받지 못하면 기다리기를 그만두고 입력을 다시 받는다(늦게 온 결과는 무시된다).</summary>
        public const float CommandResultTimeoutSeconds = 10f;

        /// <summary>경기 시작 때 그 경기의 수치를 받지 못했으면 다시 받을 때까지의 간격(초).</summary>
        public const float BalanceRetrySeconds = 2f;

        /// <summary>
        /// 경기 중 끊겼을 때 재접속을 그만두는 시간(초). 서버의 재접속 유예(운영 설정 ReconnectGrace, 60초)보다 넉넉히 잡는다.
        /// 서버가 끊김을 늦게 알아챌 수 있고, 그 전에 경기가 끝났으면 서버가 입장을 거절(EntryDenied)해 일찍 끝난다.
        /// </summary>
        public const float ReconnectWindowSeconds = 75f;

        /// <summary>재접속 시도 사이의 간격(초). 시도가 늘면 마지막 값을 계속 쓴다.</summary>
        public static readonly IReadOnlyList<float> ReconnectDelaysSeconds = new[] { 0f, 1f, 2f, 4f, 5f };
    }
}
