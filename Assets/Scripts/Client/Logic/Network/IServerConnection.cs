using System;
using System.Threading.Tasks;
using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 서버 연결 하나(OnlineMatchClient 가 쓰는 면). 실제 연결은 ServerConnection 이고, 테스트는 서버 메시지를 직접 넣는 가짜 연결을 쓴다.
    /// 받은 메시지는 메인 스레드(OnlineMatchClient.Tick)가 TryReceive 로 꺼낸다.
    /// </summary>
    public interface IServerConnection : IDisposable
    {
        /// <summary>연결이 끊겼는지(서버가 닫았거나 오류). 끊긴 뒤에도 이미 받은 메시지는 꺼낼 수 있다.</summary>
        bool IsClosed { get; }

        /// <summary>끊긴 이유(오류일 때). 정상 종료면 null.</summary>
        string CloseReason { get; }

        Task ConnectAsync(Uri uri);

        Task SendAsync(ClientMessage message);

        bool TryReceive(out ServerMessage message);

        /// <summary>메인 스레드에서 매 프레임 부른다(연결 확인 등).</summary>
        void Tick();
    }
}
