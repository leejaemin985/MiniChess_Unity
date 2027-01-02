using System.Text.RegularExpressions;
using MiniChess.Client.Common;
using MiniChess.Client.Tests.Support;
using MiniChess.Core.Presets;
using MiniChess.Core.Spells;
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
        [InlineData("Assets/Art/CharacterVisuals/Battle", "skillId", CoreIdKind.Skill)]
        [InlineData("Assets/Art/CharacterVisuals/Battle", "characterId", CoreIdKind.Character)]
        [InlineData("Assets/Art/CharacterVisuals", "skillId", CoreIdKind.Skill)]
        [InlineData("Assets/Art/Battle/FieldEffectCatalog.asset", "kind", CoreIdKind.CellEffect)]
        [InlineData("Assets/Art/Battle/StatusEffectCatalog.asset", "statusId", CoreIdKind.Status)]
        [InlineData("Assets/Resources/SpellVisualCatalog.asset", "spellId", CoreIdKind.Spell)]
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
        [InlineData(CoreIdKind.Spell)]
        public void CoreIds_AreListedOnceEach(CoreIdKind kind)
        {
            IReadOnlyList<string> ids = CoreIds.Get(kind);

            Assert.NotEmpty(ids);
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.DoesNotContain(ids, string.IsNullOrEmpty);
        }

        /// <summary>화면의 캐릭터 이름은 코어 이름 하나를 쓴다. 비거나 겹치면 화면에서 구분되지 않는다.</summary>
        [Fact]
        public void CharacterNames_AreFilledAndUnique()
        {
            string[] names = PrototypeTestPreset.CreateCharacters().Select(character => character.Name).ToArray();

            Assert.DoesNotContain(names, string.IsNullOrWhiteSpace);
            Assert.Equal(names.Length, names.Distinct().Count());
        }

        /// <summary>정보나 전투 자원이 없는 캐릭터가 나오면 경기가 자원을 기다리다 멈춘다. 에셋 이름도 Id 와 같아야 한다.</summary>
        [Theory]
        [InlineData("Assets/Art/CharacterVisuals")]
        [InlineData("Assets/Art/CharacterVisuals/Battle")]
        public void EveryCharacter_HasInfoAndBattleAssets(string folder)
        {
            List<(string File, string Id)> visuals = ReadIds(folder, "characterId");

            Assert.Equal(CoreIds.Get(CoreIdKind.Character).OrderBy(id => id), visuals.Select(entry => entry.Id).OrderBy(id => id));
            Assert.All(visuals, entry => Assert.Equal(entry.Id + ".asset", entry.File));
        }

        [Fact]
        public void EveryCharacter_HasKeywords()
        {
            List<(string File, string Id)> keywords = ReadIds("Assets/Art/CharacterVisuals", "keywords");

            Assert.Equal(CoreIds.Get(CoreIdKind.Character).Count, keywords.Count);
            Assert.DoesNotContain(keywords, entry => string.IsNullOrWhiteSpace(entry.Id));
        }

        /// <summary>
        /// 스킬 설명과 이펙트는 그 스킬을 가진 캐릭터의 에셋에 있어야 한다. 다른 캐릭터에 두면 그 캐릭터를 받지 않았을 때 빠진다.
        /// </summary>
        [Theory]
        [InlineData("Assets/Art/CharacterVisuals")]
        [InlineData("Assets/Art/CharacterVisuals/Battle")]
        public void SkillData_BelongsToTheCharacterThatHasTheSkill(string folder)
        {
            Dictionary<string, string[]> skills = PrototypeTestPreset.CreateCharacters().ToDictionary(
                character => character.Id + ".asset",
                character => character.SkillSlots.Concat(character.ExtraSkillIds).Where(id => id != null).ToArray());
            string[] owned = skills.Values.SelectMany(ids => ids).ToArray();

            foreach ((string file, string id) in ReadIds(folder, "skillId").Where(entry => owned.Contains(entry.Id)))
                Assert.True(skills[file].Contains(id), $"{file}: {id} 는 이 캐릭터의 스킬이 아니다");
        }

        /// <summary>스펠 선택 창은 코어의 스펠을 모두 보이므로 표시 데이터도 모두 있어야 한다.</summary>
        [Fact]
        public void EverySpell_HasAVisual()
        {
            IEnumerable<string> ids = ReadIds("Assets/Resources/SpellVisualCatalog.asset", "spellId").Select(entry => entry.Id);

            Assert.Equal(CoreIds.Get(CoreIdKind.Spell).OrderBy(id => id), ids.OrderBy(id => id));
        }

        /// <summary>전투 안내 문구는 고를 칸마다 하나, 지정 없는 스펠은 하나다.</summary>
        [Fact]
        public void EverySpell_HasAPromptPerTarget()
        {
            var counts = new Dictionary<string, int>();
            string id = null;
            foreach (string line in File.ReadLines(Path.Combine(RepositoryPaths.Root, "Assets/Resources/SpellVisualCatalog.asset")))
            {
                Match entry = Regex.Match(line, @"^  - spellId:\s*(\S+)");
                if (entry.Success)
                    counts[id = entry.Groups[1].Value] = 0;
                else if (id != null && Regex.IsMatch(line, @"^    - \S"))
                    counts[id]++;
            }

            foreach (SpellDefinition spell in SpellCatalog.Create(PrototypeTestPreset.CreateSpellRules()).All)
                Assert.Equal(Math.Max(1, spell.TargetCount), counts[spell.Id]);
        }

        /// <summary>path(.asset 파일 하나, 또는 폴더 안의 .asset 전부)에서 "field: 값" 줄의 값들.</summary>
        private static List<(string File, string Id)> ReadIds(string path, string field)
        {
            string full = Path.Combine(RepositoryPaths.Root, path);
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
    }
}
