using UnityEngine;

namespace MiniChess.Client.Network
{
    /// <summary>마지막으로 받은 게시된 콘텐츠를 PlayerPrefs 에 간직한다(웹은 브라우저 저장소).</summary>
    public sealed class PlayerPrefsContent : IContentStore
    {
        private const string Key = "MiniChess.Content";

        public string Load()
        {
            return PlayerPrefs.GetString(Key, null);
        }

        public void Save(string json)
        {
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
        }
    }
}
