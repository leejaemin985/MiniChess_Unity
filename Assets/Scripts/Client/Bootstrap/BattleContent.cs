using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 전투 자원: 경기 화면(유닛, 보드, 연출)이 쓰는 몸체, 애니메이터, 무기, 이펙트, 토큰. 경기 화면을 열기 전에 준비된다(GameContent.PrepareBattle).
    /// 캐릭터와 상태 카탈로그는 지금 LobbyContent 와 같은 에셋이다. 경기 화면은 몸체와 이펙트를 여기서 읽고,
    /// 유닛 머리 위 얼굴과 상태 아이콘처럼 같은 에셋에 함께 있는 정보도 여기서 읽는다.
    /// 없는 자원은 null 이다(그 모양이나 연출만 빠진다).
    /// </summary>
    public sealed class BattleContent
    {
        public BattleContent(
            CharacterVisualCatalog characters, SkillEffectCatalog skillEffects, FieldEffectCatalog fieldEffects, StatusVisualCatalog statuses,
            SharedShield sharedShield, GameObject hpToken, GameObject apToken, SpawnLightEffect spawnLight)
        {
            Characters = characters;
            SkillEffects = skillEffects;
            FieldEffects = fieldEffects;
            Statuses = statuses;
            SharedShield = sharedShield;
            HpToken = hpToken;
            ApToken = apToken;
            SpawnLight = spawnLight;
        }

        /// <summary>몸체, 애니메이터, 무기, 기본 공격 이펙트와 투사체, 소환물 모습.</summary>
        public CharacterVisualCatalog Characters { get; }

        /// <summary>스킬별 범위, 시전, 타격, 투사체 이펙트.</summary>
        public SkillEffectCatalog SkillEffects { get; }

        /// <summary>장판 종류별 이펙트와 발동 이펙트.</summary>
        public FieldEffectCatalog FieldEffects { get; }

        /// <summary>상태 이펙트(걸림, 풀림, 반응)와 몸체 재질.</summary>
        public StatusVisualCatalog Statuses { get; }

        /// <summary>실드가 있는 동안 유닛을 감싸는 공용 막.</summary>
        public SharedShield SharedShield { get; }

        /// <summary>보드 위 HP, AP 토큰 프리팹.</summary>
        public GameObject HpToken { get; }

        public GameObject ApToken { get; }

        /// <summary>전투를 시작할 때 유닛이 나타나는 빛줄기와 몸체가 빛나는 모습.</summary>
        public SpawnLightEffect SpawnLight { get; }
    }
}
