namespace MiniChess.Client.Network
{
    /// <summary>
    /// 게스트 키를 기기에 간직하는 곳. Unity 는 PlayerPrefsGuestKeys, 테스트는 메모리다. 키는 계정에 다시 들어가는 비밀이라 남에게 보이지 않게 다룬다.
    /// 서버(로비 주소의 host:port)마다 따로 둔다. 서버마다 계정이 따로 있어, 키 하나를 같이 쓰면 다른 서버에 붙을 때
    /// 그 서버가 모르는 키로 새 계정을 만들면서 원래 서버의 키를 덮어써 잃는다.
    /// </summary>
    public interface IGuestKeyStore
    {
        /// <summary>그 서버의 게스트 키. 없으면 null.</summary>
        string Get(string server);

        void Set(string server, string guestKey);

        void Delete(string server);
    }
}
