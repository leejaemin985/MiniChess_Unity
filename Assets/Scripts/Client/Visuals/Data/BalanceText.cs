using System.Text.RegularExpressions;
using MiniChess.Protocol;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 설명 문구의 수치 자리표시자를 지금 경기의 수치(Use)로 채운다. 서버가 수치를 바꾸면 화면 문구도 따라 바뀐다.
    ///   - {Warrior.Smash.Damage}: 스킬 수치
    ///   - {Rules.Token.HealAmount}: 규칙과 스펠 수치. 이름의 모양은 Core 의 GameBalance 와 같다.
    /// 이름을 찾지 못하면 경고를 남기고 자리표시자를 그대로 둔다.
    /// 숫자 바로 뒤에는 받침에 따라 바뀌는 조사(을/를, 이/가)를 쓰지 않는다. "의", "만큼" 처럼 바뀌지 않는 말을 쓴다.
    /// </summary>
    public static class BalanceText
    {
        private static readonly Regex Placeholder = new Regex(@"\{([A-Za-z0-9_.]+)\}");
        private static GameBalance _balance;

        /// <summary>이제부터 이 수치로 채운다. 경기를 시작할 때마다 부른다. 부르기 전에는 프리셋이다.</summary>
        public static void Use(GameBalance balance)
        {
            _balance = balance;
        }

        public static string Fill(string template)
        {
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0)
                return template;

            return Placeholder.Replace(template, match => Find(match.Groups[1].Value) ?? match.Value);
        }

        private static string Find(string path)
        {
            string text = (_balance ?? GameBalance.Preset).Find(path);
            if (text == null)
                Debug.LogWarning($"[BalanceText] 수치를 찾지 못함: {{{path}}}");
            return text;
        }
    }
}
