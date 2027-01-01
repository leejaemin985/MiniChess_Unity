using System;

namespace MiniChess.Client.Network
{
    /// <summary>HTTP 요청을 보내고 답을 받는 곳. 계정 API(AccountClient)와 게시된 콘텐츠(ContentClient)가 쓴다. Unity 는 UnityHttpTransport, 테스트는 가짜 서버다.</summary>
    public interface IHttpTransport
    {
        /// <summary>
        /// method(GET, POST, PUT)로 uri 에 body(JSON, 없으면 null)를 보낸다. accessToken 이 있으면 Authorization: Bearer 헤더를 단다.
        /// 끝나면 done(HTTP 상태, 받은 본문)을 메인 스레드에서 부른다. 서버에 닿지 못했으면(연결 실패, 시간 초과) 상태 0, 본문이 없으면 null 이다.
        /// </summary>
        void Send(string method, Uri uri, string body, string accessToken, Action<int, string> done);
    }
}
