using UnityEngine;

namespace MiniChess.Client.Network
{
    /// <summary>마지막으로 받은 게시된 콘텐츠나 수치를 PlayerPrefs 에 간직한다(웹은 브라우저 저장소).</summary>
    public sealed class PlayerPrefsContent : IContentStore
    {
        public const string ReleaseKey = "MiniChess.Content";
        public const string BalanceKey = "MiniChess.Balance";

        private readonly string _key;

        /// <param name="key">저장할 이름(ReleaseKey, BalanceKey).</param>
        public PlayerPrefsContent(string key)
        {
            _key = key;
        }

        public string Load()
        {
            return PlayerPrefs.GetString(_key, null);
        }

        public void Save(string json)
        {
            PlayerPrefs.SetString(_key, json);
            PlayerPrefs.Save();
        }
    }
}
