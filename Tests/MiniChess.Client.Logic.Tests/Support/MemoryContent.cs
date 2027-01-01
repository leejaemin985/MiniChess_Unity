using MiniChess.Client.Network;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>받은 콘텐츠나 수치를 메모리에 간직한다.</summary>
    internal sealed class MemoryContent : IContentStore
    {
        public string Json { get; set; }

        public string Load() => Json;

        public void Save(string json) => Json = json;
    }
}
