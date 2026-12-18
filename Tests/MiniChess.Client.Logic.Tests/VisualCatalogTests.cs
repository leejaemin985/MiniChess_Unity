using System.Text.RegularExpressions;
using MiniChess.Client.Common;
using Xunit;

namespace MiniChess.Client.Tests
{
    /// <summary>
    /// 표시 데이터(카탈로그, 표시 에셋)가 가리키는 코어 Id 가 코어에 있는지. 오타나 코어에서 바뀐 Id 는 화면에서 소리 없이 빠지므로 여기서 잡는다.
    /// Unity 에셋 파일(YAML)의 필드 줄을 직접 읽는다. 같은 Id 가 여러 줄이어도 카탈로그는 그 종류가 채워진 첫 줄을 쓰므로 중복은 보지 않는다.
    /// </summary>
    public class VisualCatalogTests
    {
        [Theory]
        [InlineData("Assets/Resources/SkillEffectCatalog.asset", "skillId", CoreIdKind.Skill)]
        [InlineData("Assets/Resources/SkillDescriptionCatalog.asset", "skillId", CoreIdKind.Skill)]
        [InlineData("Assets/Resources/FieldEffectCatalog.asset", "kind", CoreIdKind.CellEffect)]
        [InlineData("Assets/Art/CharacterVisuals", "characterId", CoreIdKind.Character)]
        [InlineData("Assets/Art/StatusVisuals", "statusId", CoreIdKind.Status)]
        public void Ids_AreKnownToCore(string path, string field, CoreIdKind kind)
        {
            List<(string File, string Id)> ids = ReadIds(path, field);

            Assert.NotEmpty(ids);
            string[] unknown = ids
                .Where(entry => !CoreIds.Contains(kind, entry.Id))
                .Select(entry => $"{entry.File}: {field} '{entry.Id}'")
                .ToArray();
            Assert.True(unknown.Length == 0, "코어에 없는 Id:\n" + string.Join("\n", unknown));
        }

        [Theory]
        [InlineData(CoreIdKind.Character)]
        [InlineData(CoreIdKind.Skill)]
        [InlineData(CoreIdKind.Status)]
        [InlineData(CoreIdKind.CellEffect)]
        public void CoreIds_AreListedOnceEach(CoreIdKind kind)
        {
            IReadOnlyList<string> ids = CoreIds.Get(kind);

            Assert.NotEmpty(ids);
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.DoesNotContain(ids, string.IsNullOrEmpty);
        }

        /// <summary>path(.asset 파일 하나, 또는 폴더 안의 .asset 전부)에서 "field: 값" 줄의 값들.</summary>
        private static List<(string File, string Id)> ReadIds(string path, string field)
        {
            string full = Path.Combine(RepositoryRoot(), path);
            IEnumerable<string> files = Directory.Exists(full)
                ? Directory.EnumerateFiles(full, "*.asset")
                : new[] { full };
            var line = new Regex($@"^\s*(?:-\s+)?{field}:\s*(.*?)\s*$");

            var ids = new List<(string, string)>();
            foreach (string file in files)
            {
                foreach (string text in File.ReadLines(file))
                {
                    Match match = line.Match(text);
                    if (match.Success)
                        ids.Add((Path.GetFileName(file), match.Groups[1].Value.Trim('\'', '"')));
                }
            }

            return ids;
        }

        private static string RepositoryRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "Assets")) && Directory.Exists(Path.Combine(directory.FullName, "Tests")))
                    return directory.FullName;
            }

            throw new DirectoryNotFoundException("저장소 루트(Assets, Tests 폴더)를 찾지 못했다");
        }
    }
}
