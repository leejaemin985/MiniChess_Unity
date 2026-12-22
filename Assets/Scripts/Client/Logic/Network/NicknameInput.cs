using MiniChess.Protocol;

namespace MiniChess.Client.Network
{
    /// <summary>입력한 닉네임을 규칙(Nicknames)에 맞게 다듬고 검사한다. 접속 패널, 접속 준비, 계정 로그인(AccountClient)이 모두 이것을 쓴다.</summary>
    public static class NicknameInput
    {
        /// <summary>닉네임 규칙 안내(입력이 규칙에 맞지 않을 때, 계정 API 가 InvalidNickname 으로 거절했을 때).</summary>
        public static readonly string Rule = $"닉네임은 {Nicknames.MinLength}~{Nicknames.MaxLength}자의 한글, 영문, 숫자만 쓸 수 있습니다";

        /// <summary>로그인 아이디 규칙 안내. 서버에 아이디 계정이 아직 없어 로그인 아이디를 닉네임으로 쓰므로 닉네임과 같은 규칙이다.</summary>
        public static readonly string IdRule = $"아이디는 {Nicknames.MinLength}~{Nicknames.MaxLength}자의 한글, 영문, 숫자로 입력하세요";

        /// <summary>입력을 다듬은 닉네임(Nicknames.Normalize)이 규칙에 맞으면 true. 맞지 않으면 Rule 을 안내한다.</summary>
        public static bool TryNormalize(string input, out string nickname)
        {
            nickname = Nicknames.Normalize(input);
            return Nicknames.IsValid(nickname);
        }
    }
}
