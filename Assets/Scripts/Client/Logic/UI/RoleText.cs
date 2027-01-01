using MiniChess.Core.Data;

namespace MiniChess.Client.UI
{
    /// <summary>화면에 보일 캐릭터 역할 이름(캐릭터 선택 화면의 탭, 배치 패널).</summary>
    public static class RoleText
    {
        public static string Name(CharacterRole role)
        {
            switch (role)
            {
                case CharacterRole.Combat: return "전투형";
                case CharacterRole.Guardian: return "수호형";
                case CharacterRole.Control: return "유틸형";
                default: return role.ToString();
            }
        }
    }
}
