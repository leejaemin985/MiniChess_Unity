using MiniChess.Client.Network;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 로그인한 아이디. 서버에 아이디 계정이 아직 없어 온라인 닉네임(게스트 계정 닉네임)으로 쓴다.
    /// 로그인 씬(LoginEntry)이 정하고 경기 씬의 로비(LobbyScreenView)가 읽는다. 기기에 기억해서, 경기 씬으로 바로 플레이해도 마지막 아이디를 쓴다.
    /// 기억한 것이 없거나 규칙에 맞지 않으면 "플레이어" 뒤에 숫자 넷을 붙여 만들고 기억한다.
    /// </summary>
    public static class LoginProfile
    {
        /// <summary>예전 접속 패널이 닉네임을 기억하던 키를 그대로 쓴다.</summary>
        private const string NicknamePrefKey = "MiniChess.Nickname";

        public static string Nickname
        {
            get
            {
                if (NicknameInput.TryNormalize(PlayerPrefs.GetString(NicknamePrefKey, string.Empty), out string saved))
                    return saved;

                string made = $"플레이어{Random.Range(0, 10000):D4}";
                Save(made);
                return made;
            }
            set => Save(value);
        }

        private static void Save(string nickname)
        {
            PlayerPrefs.SetString(NicknamePrefKey, nickname);
            PlayerPrefs.Save();
        }
    }
}
