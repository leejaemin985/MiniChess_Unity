using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 코어 스킬 Id → 스킬 버튼의 설명, 그림, 전투 아이콘. 받은 캐릭터들의 CharacterVisual 에서 찾는다(에셋이 따로 없다).
    /// </summary>
    public sealed class SkillDescriptionCatalog
    {
        private readonly Func<IEnumerable<SkillVisual>> _skills;

        /// <param name="skills">지금 받은 캐릭터들의 스킬. 부를 때마다 다시 읽는다.</param>
        public SkillDescriptionCatalog(Func<IEnumerable<SkillVisual>> skills)
        {
            _skills = skills;
        }

        /// <summary>스킬 설명(수치 자리표시자를 채운 것). 없으면 null.</summary>
        public string Find(string skillId)
        {
            string description = FindSkill(skillId)?.Description;
            return string.IsNullOrWhiteSpace(description) ? null : BalanceText.Fill(description);
        }

        /// <summary>전투 버튼의 작은 아이콘. 없으면 null(그림을 대신 쓴다).</summary>
        public Sprite FindBattleIcon(string skillId) => FindSkill(skillId)?.BattleIcon;

        /// <summary>스킬 그림과 보일 세로 위치(focus). 없으면 null(focus 0.5).</summary>
        public Sprite FindIcon(string skillId, out float focus)
        {
            SkillVisual skill = FindSkill(skillId);
            focus = skill?.IconFocus ?? 0.5f;
            return skill?.Icon;
        }

        private SkillVisual FindSkill(string skillId) => _skills().FirstOrDefault(skill => skill.SkillId == skillId);
    }
}
