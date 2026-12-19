using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.Networking;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// HTTP 요청(UnityWebRequest). 본문은 JSON(UTF-8)이고, 접속 토큰이 있으면 Authorization: Bearer 헤더를 단다. 답은 메인 스레드에서 넘긴다.
    /// 웹 빌드에서도 같은 방식으로 돈다(서버가 계정 경로에 CORS 를 연다). Dispose 하면 보내는 중인 요청을 모두 그만두고 그 답은 넘기지 않는다.
    /// </summary>
    public sealed class UnityHttpTransport : IHttpTransport, IDisposable
    {
        /// <summary>이 시간(초) 안에 답이 오지 않으면 서버에 닿지 못한 것으로 본다.</summary>
        private const int TimeoutSeconds = 10;

        /// <summary>보내는 중인 요청. 그만둔 요청은 빠지므로, 끝났을 때 여기에 없으면 답을 넘기지 않는다.</summary>
        private readonly HashSet<UnityWebRequest> _pending = new HashSet<UnityWebRequest>();

        public void Send(string method, Uri uri, string body, string accessToken, Action<int, string> done)
        {
            var request = new UnityWebRequest(uri, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = TimeoutSeconds };
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.SetRequestHeader("Content-Type", "application/json");
            }

            if (accessToken != null)
                request.SetRequestHeader("Authorization", "Bearer " + accessToken);

            _pending.Add(request);
            request.SendWebRequest().completed += _ =>
            {
                bool current = _pending.Remove(request);
                // 서버에 닿지 못했으면(연결 실패, 시간 초과) 상태 0. HTTP 오류(4xx, 5xx)는 상태와 본문을 그대로 넘긴다.
                int status = request.result == UnityWebRequest.Result.ConnectionError ? 0 : (int)request.responseCode;
                string text = request.downloadHandler?.text;
                request.Dispose();
                if (current)
                    done(status, string.IsNullOrEmpty(text) ? null : text);
            };
        }

        public void Dispose()
        {
            var requests = new List<UnityWebRequest>(_pending);
            _pending.Clear();
            foreach (UnityWebRequest request in requests)
                request.Abort();
        }
    }
}
