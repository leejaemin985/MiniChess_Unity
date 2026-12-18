namespace MiniChess.Client.Tests.Support
{
    /// <summary>저장소의 파일을 직접 읽는 테스트(표시 데이터, 소스 구조)가 쓰는 경로.</summary>
    internal static class RepositoryPaths
    {
        /// <summary>저장소 루트(Assets, Tests 폴더가 있는 곳). 테스트 실행 폴더에서 위로 찾는다.</summary>
        public static string Root
        {
            get
            {
                for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
                {
                    if (Directory.Exists(Path.Combine(directory.FullName, "Assets")) && Directory.Exists(Path.Combine(directory.FullName, "Tests")))
                        return directory.FullName;
                }

                throw new DirectoryNotFoundException("저장소 루트(Assets, Tests 폴더)를 찾지 못했다");
            }
        }

        /// <summary>클라이언트 소스 폴더(Assets/Scripts/Client).</summary>
        public static string ClientScripts => Path.Combine(Root, "Assets", "Scripts", "Client");
    }
}
