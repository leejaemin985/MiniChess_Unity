namespace MiniChess.Client.Network
{
    /// <summary>마지막으로 받은 게시된 콘텐츠나 수치를 기기에 간직하는 곳. 서버에 닿지 못할 때 쓴다. Unity 는 PlayerPrefsContent, 테스트는 메모리다.</summary>
    public interface IContentStore
    {
        /// <summary>간직한 내용(서버가 준 JSON). 없으면 null.</summary>
        string Load();

        void Save(string json);
    }
}
