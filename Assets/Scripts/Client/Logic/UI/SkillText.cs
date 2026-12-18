using MiniChess.Core.Skills;

namespace MiniChess.Client.UI
{
    /// <summary>스킬 버튼, 타일, 툴팁에 보일 스킬 문구.</summary>
    public static class SkillText
    {
        /// <summary>스킬 이름: 정의의 이름(예: "강타"). 정의에 이름이 없으면 Id 에서 캐릭터 접두어("{캐릭터 Id}_")를 뗀 것.</summary>
        public static string Name(string characterId, string skillId, SkillDefinition definition)
        {
            if (!string.IsNullOrEmpty(definition?.Name))
                return definition.Name;

            string prefix = characterId + "_";
            return skillId.StartsWith(prefix) ? skillId.Substring(prefix.Length) : skillId;
        }
    }
}
