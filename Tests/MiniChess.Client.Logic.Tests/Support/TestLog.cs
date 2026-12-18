using MiniChess.Client.Common;

namespace MiniChess.Client.Tests.Support
{
    /// <summary>남긴 로그를 모아 둔다(경고, 오류가 났는지 확인할 때 쓴다).</summary>
    internal sealed class TestLog : IClientLog
    {
        public List<string> Infos { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
        public List<string> Errors { get; } = new List<string>();
        public List<Exception> Exceptions { get; } = new List<Exception>();

        public void Info(string message) => Infos.Add(message);
        public void Warning(string message) => Warnings.Add(message);
        public void Error(string message) => Errors.Add(message);
        public void Exception(Exception exception) => Exceptions.Add(exception);
    }
}
