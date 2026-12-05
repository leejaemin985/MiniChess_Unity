using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using MiniChess.Core.Presets;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 설명 문구의 수치 자리표시자를 코어 프리셋 값으로 채운다. 수치를 프리셋에서만 고치면 화면 문구가 따라 바뀐다.
    ///   - {Warrior.Smash.Damage}: 스킬 수치(PrototypeTestPreset.CreateSkillTuning 아래 경로)
    ///   - {Rules.Token.HealAmount}: 규칙 수치(PrototypeTestPreset.CreateRules 아래 경로)
    /// 경로를 찾지 못하면 경고를 남기고 자리표시자를 그대로 둔다.
    /// 숫자 바로 뒤에는 받침에 따라 바뀌는 조사(을/를, 이/가)를 쓰지 않는다. "의", "만큼" 처럼 바뀌지 않는 말을 쓴다.
    /// </summary>
    public static class BalanceText
    {
        private const string RulesPrefix = "Rules.";
        private static readonly Regex Placeholder = new Regex(@"\{([A-Za-z0-9_.]+)\}");
        private static readonly Dictionary<string, string> Resolved = new Dictionary<string, string>();
        private static object _skills;
        private static object _rules;

        public static string Fill(string template)
        {
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0)
                return template;

            return Placeholder.Replace(template, match => Resolve(match.Groups[1].Value) ?? match.Value);
        }

        private static string Resolve(string path)
        {
            if (Resolved.TryGetValue(path, out string cached))
                return cached;

            object value = path.StartsWith(RulesPrefix)
                ? Walk(_rules ??= PrototypeTestPreset.CreateRules(), path.Substring(RulesPrefix.Length))
                : Walk(_skills ??= PrototypeTestPreset.CreateSkillTuning(), path);

            string text = value?.ToString();
            if (text == null)
                Debug.LogWarning($"[BalanceText] 수치 경로를 찾지 못함: {{{path}}}");

            Resolved[path] = text;
            return text;
        }

        private static object Walk(object target, string path)
        {
            foreach (string name in path.Split('.'))
            {
                PropertyInfo property = target?.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (property == null)
                    return null;

                target = property.GetValue(target);
            }

            return target;
        }
    }
}
