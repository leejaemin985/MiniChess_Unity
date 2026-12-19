using UnityEngine;

namespace MiniChess.Client.Network
{
    /// <summary>
    /// 게스트 키를 PlayerPrefs 에 서버마다 간직한다(키 이름 MiniChess.GuestKey.{host:port}). 앱을 지우면 함께 사라진다(웹은 브라우저 저장소).
    /// 같은 PC 에서 띄운 여러 클라이언트는 이 저장소를 같이 쓰므로 같은 계정이 된다.
    /// </summary>
    public sealed class PlayerPrefsGuestKeys : IGuestKeyStore
    {
        private const string Prefix = "MiniChess.GuestKey.";

        public string Get(string server)
        {
            string guestKey = PlayerPrefs.GetString(Prefix + server, null);
            return string.IsNullOrEmpty(guestKey) ? null : guestKey;
        }

        public void Set(string server, string guestKey)
        {
            PlayerPrefs.SetString(Prefix + server, guestKey);
            PlayerPrefs.Save();
        }

        public void Delete(string server)
        {
            PlayerPrefs.DeleteKey(Prefix + server);
            PlayerPrefs.Save();
        }
    }
}
