using MiniChess.Protocol.Accounts;

namespace MiniChess.Client.Network
{
    /// <summary>로그인 화면의 아이디와 비밀번호를 규칙(LoginIds, Passwords)에 맞게 다듬고 검사한다. 로그인 화면과 계정 로그인(AccountClient)이 쓴다.</summary>
    public static class LoginInput
    {
        /// <summary>아이디 규칙 안내(입력이 규칙에 맞지 않을 때, 계정 API 가 InvalidLoginId 로 거절했을 때).</summary>
        public static readonly string IdRule = $"아이디는 {LoginIds.MinLength}~{LoginIds.MaxLength}자의 영문, 숫자로 입력하세요";

        /// <summary>비밀번호 규칙 안내(가입할 때 입력이 규칙에 맞지 않을 때, 계정 API 가 InvalidPassword 로 거절했을 때).</summary>
        public static readonly string PasswordRule = $"비밀번호는 {Passwords.MinLength}~{Passwords.MaxLength}자로 입력하세요";

        public const string PasswordMissing = "비밀번호를 입력하세요";

        public const string PasswordMismatch = "비밀번호 확인이 일치하지 않습니다";

        /// <summary>입력을 다듬은 아이디(LoginIds.Normalize. 앞뒤 공백을 자르고 소문자로)가 규칙에 맞으면 true. 맞지 않으면 IdRule 을 안내한다.</summary>
        public static bool TryNormalizeId(string input, out string loginId)
        {
            loginId = LoginIds.Normalize(input);
            return LoginIds.IsValid(loginId);
        }
    }
}
