using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 코어 스펠 Id → 화면에 보일 아이콘, 색, 설명. 이름, 비용, 쿨타임은 코어 값을 쓴다. Resources/SpellVisualCatalog 에 둔다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Spell Visual Catalog", fileName = "SpellVisualCatalog")]
    public class SpellVisualCatalog : ScriptableObject
    {
        public const string ResourcePath = "SpellVisualCatalog";

        [Serializable]
        private class Entry
        {
            [Tooltip("코어 스펠 Id(예: SPELL_STUN).")]
            [CoreId(CoreIdKind.Spell)] public string spellId;
            [Tooltip("흰색 투명 아이콘. 아래 색을 입혀 그린다.")]
            public Sprite icon;
            public Color color = Color.white;
            [Tooltip("짧은 설명. 수치는 {Rules.Spell.Recover.Heal} 처럼 프리셋 경로로 쓰면 코어 값으로 채운다(BalanceText).")]
            [TextArea(1, 3)] public string description;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        /// <summary>아이콘과 입힐 색. 없으면 null(흰색).</summary>
        public Sprite FindIcon(string spellId, out Color color)
        {
            Entry entry = Find(spellId);
            color = entry?.color ?? Color.white;
            return entry?.icon;
        }

        /// <summary>설명(수치 자리표시자를 채운 것). 없으면 빈 글자.</summary>
        public string FindDescription(string spellId)
        {
            return BalanceText.Fill(Find(spellId)?.description) ?? string.Empty;
        }

        private Entry Find(string spellId) => entries.Find(entry => entry.spellId == spellId);
    }
}
