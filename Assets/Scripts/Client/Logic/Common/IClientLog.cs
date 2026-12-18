using System;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// Unity 를 모르는 클라이언트 로직(MiniChess.Client.Logic)이 로그를 남기는 곳.
    /// Unity 에서는 UnityClientLog(Debug.Log 계열)를 넣고, 테스트에서는 남긴 줄을 모으는 구현을 넣는다.
    /// </summary>
    public interface IClientLog
    {
        void Info(string message);
        void Warning(string message);
        void Error(string message);
        void Exception(Exception exception);
    }
}
