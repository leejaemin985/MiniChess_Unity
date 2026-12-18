using MiniChess.Client.Network;
using MiniChess.Protocol;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>
    /// 서버 대신 테스트가 메시지를 넣는 연결. 접속과 보내기는 바로 끝나고(보낸 메시지는 Sent 에 남는다),
    /// 받을 메시지는 Receive 로 넣고 연결 끊김은 Close 로 흉내 낸다.
    /// </summary>
    internal sealed class FakeServerConnection : IServerConnection
    {
        private readonly Queue<ServerMessage> _inbox = new Queue<ServerMessage>();

        public FakeServerConnection(float openedAt)
        {
            OpenedAt = openedAt;
        }

        /// <summary>이 연결을 만든 시각(테스트 시계).</summary>
        public float OpenedAt { get; }

        /// <summary>접속한 주소. 접속하기 전이면 null.</summary>
        public Uri Uri { get; private set; }

        public List<ClientMessage> Sent { get; } = new List<ClientMessage>();
        public bool IsClosed { get; private set; }
        public string CloseReason { get; private set; }
        public bool IsDisposed { get; private set; }

        public Task ConnectAsync(Uri uri)
        {
            Uri = uri;
            return Task.CompletedTask;
        }

        public Task SendAsync(ClientMessage message)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }

        public bool TryReceive(out ServerMessage message) => _inbox.TryDequeue(out message);

        public void Tick()
        {
        }

        public void Dispose()
        {
            IsDisposed = true;
            IsClosed = true;
        }

        /// <summary>서버가 이 메시지를 보낸 것으로 한다(다음 Tick 에 처리된다).</summary>
        public void Receive(ServerMessage message) => _inbox.Enqueue(message);

        /// <summary>연결이 끊긴 것으로 한다. reason 이 null 이면 정상 종료.</summary>
        public void Close(string reason = null)
        {
            CloseReason = reason;
            IsClosed = true;
        }
    }
}
