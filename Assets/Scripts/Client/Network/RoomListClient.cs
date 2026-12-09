using System;
using MiniChess.Protocol;
using UnityEngine.Networking;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 방 목록 조회(HTTP GET). 로비 주소(ws://host:5055/ws)를 같은 서버의 방 목록 주소(http://host:5055/rooms, ProtocolInfo.RoomsPath)로 바꿔 받는다.
    /// 웹 빌드에서도 같은 방식으로 돈다(서버가 이 경로에 CORS 를 연다). 결과는 메인 스레드에서 넘긴다.
    /// 한 번에 하나만 받는다. 새로 요청하거나 그만두면(Cancel) 앞 요청의 결과는 버린다.
    /// </summary>
    public sealed class RoomListClient : IDisposable
    {
        /// <summary>이 시간(초) 안에 답이 오지 않으면 실패로 본다.</summary>
        private const int TimeoutSeconds = 10;

        /// <summary>받는 중인 요청. 없으면 null.</summary>
        private UnityWebRequest _request;

        /// <summary>받는 중인지.</summary>
        public bool IsLoading => _request != null;

        /// <summary>로비 주소(ws, wss)에 대한 방 목록 주소(http, https). 로비 주소가 아니면 null.</summary>
        public static Uri RoomListUri(string lobbyUrl)
        {
            if (!Uri.TryCreate(lobbyUrl, UriKind.Absolute, out Uri lobby) || (lobby.Scheme != "ws" && lobby.Scheme != "wss"))
                return null;

            return new UriBuilder(new Uri(lobby, ProtocolInfo.RoomsPath)) { Scheme = lobby.Scheme == "wss" ? "https" : "http" }.Uri;
        }

        /// <summary>lobbyUrl 서버의 방 목록을 받아 done 에 넘긴다(받은 목록, 실패면 null 과 안내 문구). 받던 요청은 버린다.</summary>
        public void Fetch(string lobbyUrl, Action<RoomListResponse, string> done)
        {
            Cancel();
            Uri uri = RoomListUri(lobbyUrl);
            if (uri == null)
            {
                done(null, $"서버 주소가 잘못되었습니다: {lobbyUrl}");
                return;
            }

            UnityWebRequest request = UnityWebRequest.Get(uri);
            request.timeout = TimeoutSeconds;
            _request = request;
            request.SendWebRequest().completed += _ =>
            {
                bool current = _request == request;
                if (current)
                    _request = null;

                string error = null;
                RoomListResponse list = null;
                if (request.result != UnityWebRequest.Result.Success)
                    error = request.responseCode == 404 ? "이 서버는 방 목록을 지원하지 않습니다 (서버 업데이트 필요)" : $"방 목록을 받지 못했습니다: {request.error}";
                else if ((list = ProtocolJson.DecodeRoomList(request.downloadHandler.text))?.Rooms == null)
                    error = "방 목록을 읽지 못했습니다";

                request.Dispose();
                if (current)
                    done(error == null ? list : null, error);
            };
        }

        /// <summary>받던 요청을 그만둔다. 그 결과는 넘기지 않는다.</summary>
        public void Cancel()
        {
            UnityWebRequest request = _request;
            _request = null;
            request?.Abort();
        }

        public void Dispose()
        {
            Cancel();
        }
    }
}
