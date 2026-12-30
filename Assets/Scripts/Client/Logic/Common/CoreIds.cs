using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MiniChess.Core.Characters;
using MiniChess.Core.Effects;
using MiniChess.Core.Presets;
using MiniChess.Core.Spells;
using MiniChess.Core.Statuses.Library;

namespace MiniChess.Client.Common
{
    /// <summary>표시 데이터(카탈로그, 표시 에셋)가 가리키는 코어 Id 의 종류.</summary>
    public enum CoreIdKind
    {
        Character,
        Skill,
        Status,
        CellEffect,
        Spell,
    }

    /// <summary>
    /// 표시 데이터가 쓸 수 있는 코어 Id 목록. 인스펙터 드롭다운([CoreId])과 카탈로그 검사 테스트가 같은 목록을 쓴다.
    ///   - 캐릭터: PieceModules 의 캐릭터 Id
    ///   - 스킬: 프리셋 스킬 목록의 Id(고유 기능, 소환물 스킬 포함)
    ///   - 상태: StatusLibrary 의 "...Id" 문자열 상수
    ///   - 칸 효과: CellEffectKinds 의 문자열 상수
    ///   - 스펠: SpellIds 의 문자열 상수
    /// 코어에 추가되면 자동으로 늘어난다.
    /// </summary>
    public static class CoreIds
    {
        private static readonly Dictionary<CoreIdKind, IReadOnlyList<(string Id, string Name)>> Cache =
            new Dictionary<CoreIdKind, IReadOnlyList<(string Id, string Name)>>();

        /// <summary>그 종류의 Id 들(코어 정의 순).</summary>
        public static IReadOnlyList<string> Get(CoreIdKind kind) => Entries(kind).Select(entry => entry.Id).ToList();

        public static bool Contains(CoreIdKind kind, string id) => Entries(kind).Any(entry => entry.Id == id);

        /// <summary>목록에 보일 이름. 캐릭터와 스킬은 "Id - 이름", 나머지는 Id. 코어에 없는 Id 면 Id 그대로.</summary>
        public static string Describe(CoreIdKind kind, string id)
        {
            foreach ((string Id, string Name) entry in Entries(kind))
            {
                if (entry.Id == id)
                    return entry.Name == null ? id : $"{id} - {entry.Name}";
            }

            return id;
        }

        private static IReadOnlyList<(string Id, string Name)> Entries(CoreIdKind kind)
        {
            lock (Cache)
            {
                if (!Cache.TryGetValue(kind, out IReadOnlyList<(string Id, string Name)> entries))
                    Cache[kind] = entries = Create(kind);
                return entries;
            }
        }

        private static IReadOnlyList<(string Id, string Name)> Create(CoreIdKind kind)
        {
            switch (kind)
            {
                case CoreIdKind.Character:
                    return PieceModules.All.Select(piece => (piece.Id, piece.Name)).ToList();
                case CoreIdKind.Skill:
                    return PrototypeTestPreset.CreateSkills().All.Select(skill => (skill.Id, skill.Name)).ToList();
                case CoreIdKind.Status:
                    return Constants(typeof(StatusLibrary), "Id");
                case CoreIdKind.CellEffect:
                    return Constants(typeof(CellEffectKinds), "");
                case CoreIdKind.Spell:
                    return Constants(typeof(SpellIds), "");
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        /// <summary>type 의 public 문자열 상수 중 이름이 suffix 로 끝나는 것들의 값.</summary>
        private static IReadOnlyList<(string Id, string Name)> Constants(Type type, string suffix)
        {
            return type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string) && field.Name.EndsWith(suffix, StringComparison.Ordinal))
                .Select(field => ((string)field.GetRawConstantValue(), (string)null))
                .ToList();
        }
    }
}
