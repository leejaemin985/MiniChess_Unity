using MiniChess.Client.Visuals;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 로비 자원: 캐릭터 선택 화면과 HUD 가 보이는 정보(이름, 일러스트, 얼굴, 아이콘, 설명). 상태와 스펠은 기본 앱에 들어 있어 앱을 켤 때 준비되고(GameContent.Load),
    /// 캐릭터와 스킬은 로비에서부터 받아 채운다(GameContent.PrepareCharacterInfo). 몸체와 이펙트는 BattleContent 에 있다.
    /// 상태나 스펠 카탈로그가 없으면 null 이다(화면은 기본 모양으로 그린다).
    /// </summary>
    public sealed class LobbyContent
    {
        public LobbyContent(CharacterCommonVisual characterCommon, StatusVisualCatalog statuses, SpellVisualCatalog spells)
        {
            Characters = new CharacterVisualCatalog(characterCommon);
            SkillDescriptions = new SkillDescriptionCatalog(() => Characters.Skills);
            Statuses = statuses;
            Spells = spells;
        }

        /// <summary>캐릭터 키워드, 일러스트, 얼굴, 평타와 스킬 시전 아이콘.</summary>
        public CharacterVisualCatalog Characters { get; }

        /// <summary>스킬 설명과 스킬 그림.</summary>
        public SkillDescriptionCatalog SkillDescriptions { get; }

        /// <summary>상태 이름, 색, 아이콘, 설명.</summary>
        public StatusVisualCatalog Statuses { get; }

        /// <summary>스펠 아이콘, 색, 설명.</summary>
        public SpellVisualCatalog Spells { get; }
    }
}
