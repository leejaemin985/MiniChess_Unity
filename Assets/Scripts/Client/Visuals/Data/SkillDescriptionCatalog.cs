using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 코어 스킬 Id → 스킬 버튼의 표시 데이터.
    ///   - 설명: 스킬을 눌러 대상을 고르는 동안 스킬 버튼 위 말풍선에 띄운다. 한 줄로 짧게 쓴다(말풍선이 길어지지 않게). 없으면 말풍선을 띄우지 않는다.
    ///   - 그림: 스킬 버튼 위쪽 그림 영역을 꽉 채운다(정사각형 512 권장, 영역에 맞춰 위아래가 잘린다). 없으면 이름과 비용만 보인다.
    ///   - 전투 아이콘: 전투 버튼에서 이름 왼쪽에 작게 보이는 기호(투명 배경). 없으면 그림을 대신 쓴다.
    /// Resources/SkillDescriptionCatalog 에 두면 자동으로 불러온다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Skill Description Catalog", fileName = "SkillDescriptionCatalog")]
    public class SkillDescriptionCatalog : ScriptableObject
    {
        public const string ResourcePath = "SkillDescriptionCatalog";

        [Serializable]
        private class Entry
        {
            [Tooltip("코어 스킬 Id(예: SCYTHE_SHADOW_CLONE).")]
            [CoreId(CoreIdKind.Skill)] public string skillId;
            [Tooltip("말풍선에 띄울 짧은 설명. 수치는 {Warrior.Smash.Damage} 처럼 프리셋 경로로 쓰면 코어 값으로 채운다(BalanceText).")]
            [TextArea(1, 3)] public string description;
            [Tooltip("스킬 버튼 위쪽 그림(정사각형 512 권장). 비우면 그림 없이 이름과 비용만.")]
            public Sprite icon;
            [Tooltip("그림을 버튼 영역에 맞춰 위아래를 자를 때 보일 세로 위치. 0 = 아래, 0.5 = 가운데, 1 = 위.")]
            [Range(0f, 1f)] public float iconFocus = 0.5f;
            [Tooltip("전투 버튼의 작은 아이콘(투명 배경 정사각형 512 권장, 색은 그림에 칠한 그대로 보인다). 비우면 위 그림을 작게 넣는다.")]
            public Sprite battleIcon;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        /// <summary>스킬 설명(수치 자리표시자를 채운 것). 없으면 null.</summary>
        public string Find(string skillId)
        {
            foreach (Entry entry in entries)
            {
                if (entry.skillId == skillId && !string.IsNullOrWhiteSpace(entry.description))
                    return BalanceText.Fill(entry.description);
            }

            return null;
        }

        /// <summary>전투 버튼의 작은 아이콘. 없으면 null(그림을 대신 쓴다).</summary>
        public Sprite FindBattleIcon(string skillId)
        {
            foreach (Entry entry in entries)
            {
                if (entry.skillId == skillId && entry.battleIcon != null)
                    return entry.battleIcon;
            }

            return null;
        }

        /// <summary>스킬 그림과 보일 세로 위치(focus). 없으면 null(focus 0.5).</summary>
        public Sprite FindIcon(string skillId, out float focus)
        {
            foreach (Entry entry in entries)
            {
                if (entry.skillId == skillId && entry.icon != null)
                {
                    focus = entry.iconFocus;
                    return entry.icon;
                }
            }

            focus = 0.5f;
            return null;
        }
    }
}
