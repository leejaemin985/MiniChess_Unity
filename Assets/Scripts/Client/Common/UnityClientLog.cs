using System;
using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>클라이언트 로직(MiniChess.Client.Logic)의 로그를 Unity 콘솔에 남긴다.</summary>
    public sealed class UnityClientLog : IClientLog
    {
        public static readonly UnityClientLog Instance = new UnityClientLog();

        public void Info(string message) => Debug.Log(message);
        public void Warning(string message) => Debug.LogWarning(message);
        public void Error(string message) => Debug.LogError(message);
        public void Exception(Exception exception) => Debug.LogException(exception);
    }
}
