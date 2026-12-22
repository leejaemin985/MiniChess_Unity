using MiniChess.Client.Network;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 로그인 씬(LoginEntry)에서 경기 씬(GameSession, 로비)으로 넘기는 로그인 정보.
    ///   - Session: 아이디/비밀번호로 로그인한 것(서버, 접속 토큰, 계정). 경기 씬의 계정 로그인(AccountClient)이 이어받는다.
    ///     에디터에서 경기 씬으로 바로 플레이하면 없고, 그때는 예전처럼 게스트 계정으로 들어간다. 로그인 씬으로 돌아가면(로그아웃) 지운다.
    ///   - Nickname: 로비에 보이고 대기방에 들고 가는 닉네임. 로그인하면 계정 닉네임이 되고, 게스트로 들어갈 때는 그 계정의 닉네임으로 쓴다.
    ///     기기에 기억해서 경기 씬으로 바로 플레이해도 마지막 닉네임을 쓴다. 기억한 것이 없거나 규칙에 맞지 않으면 "플레이어" 뒤에 숫자 넷을 붙여 만든다.
    ///   - Notice: 경기 씬에서 로그인 화면으로 돌려보낼 때(로그인 만료 등) 로그인 화면에 띄울 안내. 띄우면 지운다.
    ///   - RejoinMatch: 로그인 화면의 진행 중인 경기 알림에서 확인을 눌렀다. 경기 씬이 시작하면 로비를 거치지 않고 그 경기에 다시 들어가고(MatchMode.Rejoin) 지운다.
    /// </summary>
    public static class LoginProfile
    {
        /// <summary>
        /// 로그인할 서버의 로비 주소. 지금은 코드에 정해 둔다(나중에 설정 파일로 옮긴다).
        /// 아이디/비밀번호로 로그인하면 로비도 이 서버에 들어간다(접속 토큰은 로그인한 서버에서만 쓴다).
        /// </summary>
        public const string ServerUrl = "ws://localhost:5055/ws";

        /// <summary>예전 접속 패널이 닉네임을 기억하던 키를 그대로 쓴다.</summary>
        private const string NicknamePrefKey = "MiniChess.Nickname";

        public static AccountSession Session { get; set; }

        public static string Notice { get; set; }

        public static bool RejoinMatch { get; set; }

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
