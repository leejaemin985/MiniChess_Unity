using MiniChess.Client.Network;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>게스트 키를 메모리에 서버마다 둔다(기기 저장소 대신). 같은 인스턴스를 넘기면 앱을 다시 켠 것과 같다.</summary>
    internal sealed class MemoryGuestKeys : IGuestKeyStore
    {
        public Dictionary<string, string> Keys { get; } = new Dictionary<string, string>();

        public string Get(string server) => Keys.TryGetValue(server, out string guestKey) ? guestKey : null;

        public void Set(string server, string guestKey) => Keys[server] = guestKey;

        public void Delete(string server) => Keys.Remove(server);
    }
}
