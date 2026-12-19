using System.Text.RegularExpressions;
using MiniChess.Client.Tests.Support;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 클라이언트 폴더, 참조, 크기 규칙(Assets/Scripts/Client/README.md 3장)을 소스 파일로 확인한다. Unity 없이 .cs 텍스트만 읽는다.
    /// 규칙을 바꾸면 README 3장과 이 테스트의 표를 같이 고친다.
    /// </summary>
    public class ClientStructureTests
    {
        /// <summary>
        /// 영역 폴더(Client 기준, Logic/ 은 떼고 본다)와 그 네임스페이스(MiniChess.Client. 뒤). 가장 깊게 맞는 폴더가 그 파일의 영역이다.
        /// 영역 안의 분류용 하위 폴더(Data/, Kinds/, Characters/{캐릭터}/ 등)는 네임스페이스를 늘리지 않는다.
        /// </summary>
        private static readonly Dictionary<string, string> Areas = new Dictionary<string, string>
        {
            ["Bootstrap"] = "Bootstrap",
            ["Channels"] = "Channels",
            ["Network"] = "Network",
            ["Interaction"] = "Interaction",
            ["Players"] = "Players",
            ["UI"] = "UI",
            ["Presentation"] = "Presentation",
            ["Board"] = "Board",
            ["Units"] = "Units",
            ["Visuals"] = "Visuals",
            ["Visuals/Effects"] = "Visuals.Effects",
            ["Common"] = "Common",
            ["Editor"] = "Editor",
            ["Editor/Environment"] = "Editor.Environment",
        };

        /// <summary>
        /// 화면 쪽 영역의 층. 층 번호가 더 작은 영역만 참조할 수 있고, 같은 층에서는 같은 묶음(Visuals 와 Visuals.Effects)끼리만 참조한다.
        /// 여기에 없는 영역(Bootstrap, UI, Interaction, Players, Network, Channels)은 앱 쪽이라 서로 참조해도 되지만, 화면 쪽은 앱 쪽을 참조하지 않는다.
        /// </summary>
        private static readonly Dictionary<string, (int Layer, string Group)> ScreenAreas = new Dictionary<string, (int, string)>
        {
            ["Presentation"] = (3, "Presentation"),
            ["Board"] = (2, "Board"),
            ["Units"] = (2, "Units"),
            ["Visuals"] = (1, "Visuals"),
            ["Visuals.Effects"] = (1, "Visuals"),
            ["Common"] = (0, "Common"),
        };

        /// <summary>런타임 코드(Editor/ 밖) 파일 하나의 최대 줄 수. 넘으면 기능별 partial 파일이나 별도 클래스로 나눈다.</summary>
        private const int MaxFileLines = 400;

        /// <summary>런타임 코드 메서드 하나의 최대 줄 수(선언부터 닫는 중괄호까지). 넘으면 단계별로 나눈다.</summary>
        private const int MaxMethodLines = 60;

        private static readonly Regex NamespaceLine = new Regex(@"^namespace ([\w.]+)", RegexOptions.Multiline);

        /// <summary>네임스페이스 바로 안(들여쓰기 4칸)에 선언된 타입 이름.</summary>
        private static readonly Regex DeclaredTypes = new Regex(
            @"^    (?:\[[^\n]*\]\s*)?(?:(?:public|internal|static|sealed|abstract|partial|readonly)\s+)*(?:class|struct|enum|interface)\s+(\w+)",
            RegexOptions.Multiline);

        /// <summary>LobbyContent, BattleContent 의 자원 속성(자동 속성). 타입 이름을 잡는다.</summary>
        private static readonly Regex ContentProperty = new Regex(@"^        public (\w+) \w+ \{ get; \}", RegexOptions.Multiline);

        private static readonly Regex ResourcesLoad = new Regex(@"Resources\.Load<(\w+)>");

        /// <summary>클래스 바로 안(들여쓰기 8칸)의 메서드, 생성자, 속성 선언 줄. 이름을 잡는다.</summary>
        private static readonly Regex MemberLine = new Regex(
            @"^        (?:\[[^\]]*\]\s*)*(?:(?:public|private|protected|internal|static|override|virtual|abstract|async|sealed|new|extern|unsafe)\s+)+[\w<>\[\],.?() ]+?\s+(\w+)\s*\(");

        [Fact]
        public void Namespace_FollowsAreaFolder()
        {
            var problems = new List<string>();
            foreach (SourceFile file in SourceFile.All())
            {
                string area = FindArea(file.Folder);
                if (area == null)
                    problems.Add($"{file.Path}: README 3장의 영역 폴더 밖에 있다");
                else if (file.Namespace != "MiniChess.Client." + Areas[area])
                    problems.Add($"{file.Path}: 네임스페이스 {file.Namespace}, 영역 폴더 {area} 이면 MiniChess.Client.{Areas[area]}");
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void ScreenAreas_DependOnlyDownward()
        {
            var problems = new List<string>();
            foreach (SourceFile file in SourceFile.All())
            {
                string from = file.Namespace.Substring("MiniChess.Client.".Length);
                if (!ScreenAreas.TryGetValue(from, out (int Layer, string Group) source))
                    continue;

                foreach (string to in file.ReferencedAreas())
                {
                    if (to == from)
                        continue;
                    if (!ScreenAreas.TryGetValue(to, out (int Layer, string Group) target))
                        problems.Add($"{file.Path}: 화면 쪽({from})이 앱 쪽({to})을 참조한다");
                    else if (target.Layer > source.Layer || (target.Layer == source.Layer && target.Group != source.Group))
                        problems.Add($"{file.Path}: {from} 이 같은 층이나 위층인 {to} 를 참조한다");
                }
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void SharedCode_DoesNotNameCharacterTypes()
        {
            List<SourceFile> files = SourceFile.All().Where(file => !file.Path.StartsWith("Editor/")).ToList();
            var characterTypes = new HashSet<string>(files.Where(IsCharacterCode).SelectMany(file => DeclaredTypes.Matches(file.Text).Select(match => match.Groups[1].Value)));
            Assert.NotEmpty(characterTypes);

            var problems = new List<string>();
            foreach (SourceFile file in files.Where(file => !IsCharacterCode(file)))
            {
                string code = file.CodeWithoutComments;
                foreach (string type in characterTypes.Where(type => Regex.IsMatch(code, $@"\b{type}\b")).OrderBy(type => type))
                    problems.Add($"{file.Path}: 캐릭터 전용 타입 {type} 을 쓴다(공용 종류 클래스의 가상 멤버나 인터페이스로 연다)");
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        /// <summary>캐릭터 전용 코드(Characters/{캐릭터}/ 아래)인지.</summary>
        private static bool IsCharacterCode(SourceFile file) => file.Folder.Split('/').Contains("Characters");

        /// <summary>
        /// 게임 내용 자원(LobbyContent, BattleContent 에 있는 자원 타입)을 Resources 에서 바로 불러오는 곳은 GameContent 뿐이다.
        /// 원격에서 받게 되면 이곳만 바꾸므로, 뷰는 GameSession 이 넘긴 것만 쓴다. 타입으로 가릴 수 없는 GameObject(토큰)는 보지 않는다.
        /// </summary>
        [Fact]
        public void ContentAssets_AreLoadedOnlyByGameContent()
        {
            List<SourceFile> files = SourceFile.All().Where(file => !file.Path.StartsWith("Editor/")).ToList();
            var contentTypes = new HashSet<string>(files
                .Where(file => file.Path == "Bootstrap/LobbyContent.cs" || file.Path == "Bootstrap/BattleContent.cs")
                .SelectMany(file => ContentProperty.Matches(file.Text).Select(match => match.Groups[1].Value))
                .Where(type => type != "GameObject"));
            Assert.Contains("CharacterVisualCatalog", contentTypes);
            Assert.Contains("SharedShield", contentTypes);

            var problems = new List<string>();
            foreach (SourceFile file in files.Where(file => file.Path != "Bootstrap/GameContent.cs"))
            {
                foreach (Match load in ResourcesLoad.Matches(file.CodeWithoutComments).Where(load => contentTypes.Contains(load.Groups[1].Value)))
                    problems.Add($"{file.Path}: {load.Groups[1].Value} 를 Resources 에서 바로 불러온다(GameContent 가 불러 GameSession 이 넘긴다)");
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void RuntimeFilesAndMethods_StayWithinTheSizeLimits()
        {
            var problems = new List<string>();
            foreach (SourceFile file in SourceFile.All().Where(file => !file.Path.StartsWith("Editor/")))
            {
                string[] lines = file.Lines;
                if (lines.Length > MaxFileLines)
                    problems.Add($"{file.Path}: {lines.Length}줄(파일은 {MaxFileLines}줄까지)");

                foreach ((string name, int line, int length) in Methods(lines).Where(method => method.Length > MaxMethodLines))
                    problems.Add($"{file.Path}:{line} {name}: {length}줄(메서드는 {MaxMethodLines}줄까지)");
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        /// <summary>본문이 중괄호 블록인 멤버(이름, 선언 줄 번호, 선언부터 닫는 중괄호까지 줄 수). 식 본문(=>)과 선언만 있는 멤버는 빠진다.</summary>
        private static IEnumerable<(string Name, int Line, int Length)> Methods(string[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                Match member = MemberLine.Match(lines[i]);
                if (!member.Success)
                    continue;

                int open = i;
                while (open < lines.Length && lines[open].TrimEnd() != "        {" && !lines[open].TrimEnd().EndsWith(";") && !lines[open].Contains("=>"))
                    open++;
                if (open >= lines.Length || lines[open].TrimEnd() != "        {")
                    continue;

                int close = open + 1;
                while (close < lines.Length && lines[close].TrimEnd() != "        }")
                    close++;
                yield return (member.Groups[1].Value, i + 1, close - i + 1);
                i = close;
            }
        }

        /// <summary>폴더(Client 기준, '/' 구분)가 속한 영역. Logic/ 은 떼고 가장 깊게 맞는 영역 폴더를 찾는다.</summary>
        private static string FindArea(string folder)
        {
            string path = folder.StartsWith("Logic/") ? folder.Substring("Logic/".Length) : folder;
            return Areas.Keys
                .Where(area => path == area || path.StartsWith(area + "/"))
                .OrderByDescending(area => area.Length)
                .FirstOrDefault();
        }

        private sealed class SourceFile
        {
            private static readonly Regex ClientReference = new Regex(@"\bMiniChess\.Client\.([\w.]+)");

            private SourceFile(string path, string folder, string text)
            {
                Path = path;
                Folder = folder;
                Text = text;
                Match match = NamespaceLine.Match(text);
                Namespace = match.Success ? match.Groups[1].Value : "";
            }

            /// <summary>Client 기준 파일 경로('/' 구분).</summary>
            public string Path { get; }

            /// <summary>Client 기준 폴더('/' 구분, 바로 아래 파일이면 "").</summary>
            public string Folder { get; }

            public string Text { get; }

            /// <summary>줄(줄 끝 문자 없이). 파일 끝의 마지막 줄바꿈 뒤 빈 줄은 세지 않는다.</summary>
            public string[] Lines
            {
                get
                {
                    string[] lines = Text.Replace("\r\n", "\n").Split('\n');
                    return lines.Length > 0 && lines[lines.Length - 1].Length == 0 ? lines.Take(lines.Length - 1).ToArray() : lines;
                }
            }

            public string Namespace { get; }

            /// <summary>// 주석(/// 요약 주석 포함)을 뺀 코드. 주석에 적은 타입 이름은 참조로 보지 않는다.</summary>
            public string CodeWithoutComments => Regex.Replace(Text, @"//[^\n]*", string.Empty);

            public static IEnumerable<SourceFile> All()
            {
                string root = RepositoryPaths.ClientScripts;
                foreach (string full in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    string path = System.IO.Path.GetRelativePath(root, full).Replace('\\', '/');
                    int slash = path.LastIndexOf('/');
                    yield return new SourceFile(path, slash < 0 ? "" : path.Substring(0, slash), File.ReadAllText(full));
                }
            }

            /// <summary>
            /// using 과 코드에 적힌 클라이언트 네임스페이스(MiniChess.Client. 뒤, 알려진 영역 네임스페이스 중 가장 긴 것). 주석과 자기 namespace 줄은 뺀다.
            /// </summary>
            public IEnumerable<string> ReferencedAreas()
            {
                var known = new HashSet<string>(Areas.Values);
                var found = new HashSet<string>();
                foreach (string raw in Text.Split('\n'))
                {
                    int comment = raw.IndexOf("//", StringComparison.Ordinal);
                    string line = comment < 0 ? raw : raw.Substring(0, comment);
                    if (line.StartsWith("namespace "))
                        continue;

                    foreach (Match match in ClientReference.Matches(line))
                    {
                        string name = match.Groups[1].Value;
                        while (name.Length > 0 && !known.Contains(name))
                            name = name.Contains('.') ? name.Substring(0, name.LastIndexOf('.')) : "";
                        if (name.Length > 0)
                            found.Add(name);
                    }
                }

                return found;
            }
        }
    }
}
