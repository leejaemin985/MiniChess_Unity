using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Visuals;
using MiniChess.Core.Common;
using MiniChess.Core.Data;
using MiniChess.Core.Skills;
using UnityEngine;

namespace MiniChess.Client.UI
{
    // 보고 있는 캐릭터: 일러스트, 짧은 이름과 소개, 평타와 스킬 타일, 고른 타일의 이름, 비용, 설명.
    public partial class CharacterSelectView
    {
        private void RefreshCharacter()
        {
            CharacterDefinition character = Find(_focusedId);
            CharacterVisual visual = character != null && _visuals != null ? _visuals.Find(character.Id) : null;

            Sprite art = visual != null ? visual.Illustration : null;
            illustration.gameObject.SetActive(art != null);
            if (art != null)
                illustration.SetAnchored(art, visual.FaceCenter.y, illustrationFaceFromTop, Color.white);

            nameText.text = character != null ? ShortName(character) : string.Empty;
            taglineText.text = visual != null ? visual.Tagline : string.Empty;

            RefreshSkills(character);
        }

        /// <summary>평타 + 스킬 칸 + 추가 스킬 순. 캐릭터를 바꾸면 첫 스킬을 본다(스킬이 없으면 평타).</summary>
        private static List<string> SkillIds(CharacterDefinition character)
        {
            var ids = new List<string> { null };
            if (character != null)
            {
                ids.AddRange(character.SkillSlots.Where(id => !string.IsNullOrEmpty(id)));
                ids.AddRange(character.ExtraSkillIds.Where(id => !string.IsNullOrEmpty(id)));
            }
            return ids;
        }

        private static int DefaultSkillIndex(CharacterDefinition character) => SkillIds(character).Count > 1 ? 1 : 0;

        private void RefreshSkills(CharacterDefinition character)
        {
            List<string> ids = SkillIds(character);
            _skillIndex = Mathf.Clamp(_skillIndex, 0, ids.Count - 1);

            while (_skillTiles.Count < ids.Count)
            {
                int index = _skillTiles.Count;
                SkillButtonView tile = Instantiate(skillTemplate, skillContainer);
                tile.name = $"Skill {index}";
                tile.Button.onClick.AddListener(() => SelectSkill(index));
                _skillTiles.Add(tile);
                _tileSkillIds.Add(null);
            }

            for (int i = 0; i < _skillTiles.Count; i++)
            {
                bool used = i < ids.Count;
                _skillTiles[i].gameObject.SetActive(used);
                _tileSkillIds[i] = used ? ids[i] : null;
                if (!used)
                    continue;

                Color border = i == _skillIndex ? selectedSkillBorderColor : skillBorderColor;
                if (ids[i] == null)
                {
                    _skillTiles[i].Set("평타", string.Empty, _visuals != null ? _visuals.BasicAttackIcon : null, skillColor, border);
                    _skillTiles[i].SetArt(null, 0.5f, Color.white);
                    continue;
                }

                _skillTiles[i].Set(SkillName(character, ids[i]), string.Empty, null, skillColor, border);
                float focus = 0.5f;
                Sprite art = skillDescriptions != null ? skillDescriptions.FindIcon(ids[i], out focus) : null;
                _skillTiles[i].SetArt(art, focus, Color.white);
            }

            RefreshSkillDetail(character, ids[_skillIndex]);
        }

        private void SelectSkill(int index)
        {
            if (_skillIndex == index)
                return;

            _skillIndex = index;
            RefreshSkills(Find(_focusedId));
        }

        /// <summary>고른 타일의 이름, 비용(◆ n AP), 설명. 평타는 공격력/사거리를 설명으로 쓴다.</summary>
        private void RefreshSkillDetail(CharacterDefinition character, string skillId)
        {
            if (character == null)
            {
                skillNameText.text = skillCostText.text = skillDescriptionText.text = string.Empty;
                return;
            }

            // 배치하는 팀이 실제로 내는 AP(테스트 모드의 AP 무료 포함).
            Team team = _placement.PlacingTeam ?? Team.Player1;
            if (skillId == null)
            {
                skillNameText.text = "평타";
                skillCostText.text = CostLabel(_session.State.Rules.GetBasicAttackCost(team));
                skillDescriptionText.text = $"공격력 {character.Attack?.ToString() ?? "?"}의 피해 · 사거리 {character.AttackRange?.ToString() ?? "?"}";
                return;
            }

            SkillDefinition definition = _session.State.Skills.Find(skillId);
            skillNameText.text = SkillName(character, skillId);
            skillCostText.text = CostLabel(definition?.ApCost != null ? _session.State.Rules.GetSkillCost(team, definition) : (int?)null);
            skillDescriptionText.text = skillDescriptions != null ? skillDescriptions.Find(skillId) ?? string.Empty : string.Empty;
        }

        private static string CostLabel(int? cost) =>
            $"<color=#FFFFFF40>|</color>  {HudPalette.Diamond} {cost?.ToString() ?? "?"} AP";

        private string SkillName(CharacterDefinition character, string skillId)
        {
            SkillDefinition definition = _session.State.Skills.Find(skillId);
            if (!string.IsNullOrEmpty(definition?.Name))
                return definition.Name;

            string prefix = character.Id + "_";
            return skillId.StartsWith(prefix) ? skillId.Substring(prefix.Length) : skillId;
        }
    }
}
