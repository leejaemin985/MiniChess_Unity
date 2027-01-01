namespace MiniChess.Client.Common
{
    /// <summary>
    /// 따로 받는 게임 자원(Addressables)의 주소. 불러오는 쪽(GameContent, MapLoader)과 묶음을 만드는 에디터 메뉴(ContentGroupsMenu)가 같이 쓴다.
    /// </summary>
    public static class ContentAddress
    {
        /// <summary>전투 공용 자원(BattleCommonAssets).</summary>
        public const string BattleCommon = "Battle/Common";

        /// <summary>캐릭터의 정보(CharacterVisual). characterId: 코어 캐릭터 Id.</summary>
        public static string CharacterInfo(string characterId) => $"CharacterInfo/{characterId}";

        /// <summary>캐릭터의 전투 자원(CharacterBattleVisual). characterId: 코어 캐릭터 Id.</summary>
        public static string Character(string characterId) => $"Character/{characterId}";

        /// <summary>맵 씬. sceneName: 씬 파일 이름.</summary>
        public static string Map(string sceneName) => $"Map/{sceneName}";
    }
}
