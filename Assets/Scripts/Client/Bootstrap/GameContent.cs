using MiniChess.Client.Units;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 화면이 쓰는 게임 내용 자원(카탈로그와 전투 공용 프리팹)을 불러오는 유일한 곳. GameSession 이 하나 만든다.
    ///   - 로비 자원(Lobby): 캐릭터 선택 화면과 HUD 가 보이는 정보. 앱을 켤 때 불러온다(Load).
    ///   - 전투 자원(Battle): 경기 화면이 쓰는 몸체, 이펙트, 토큰. 경기 화면을 열기 전에 준비하고(PrepareBattle), BattleScreen 이 뷰마다 필요한 것만 넘긴다.
    /// 지금은 둘 다 Resources 에서 바로 불러온다. 원격(S3)에서 받게 되면 이 클래스의 불러오기만 바꾸고,
    /// 경기 화면은 맵처럼 준비가 끝난 뒤에 연다(뷰는 넘겨받은 것만 쓰므로 그대로 둔다).
    /// 늘 앱에 들어 있는 기본 자원(글꼴, 재질, UI 프리팹, GameOptions)은 여기 두지 않고 쓰는 곳이 바로 불러온다.
    /// </summary>
    public sealed class GameContent
    {
        private const string SharedShieldPath = "Effects/FX_SharedShield";
        private const string SpawnLightPath = "Effects/FX_SpawnLight";
        private const string HpTokenPath = "Tokens/Prefabs/P_Token_HP";
        private const string ApTokenPath = "Tokens/Prefabs/P_Token_AP";

        private GameContent(LobbyContent lobby)
        {
            Lobby = lobby;
        }

        public LobbyContent Lobby { get; }

        /// <summary>경기 화면이 쓰는 자원. PrepareBattle 전에는 null.</summary>
        public BattleContent Battle { get; private set; }

        /// <summary>앱을 켤 때: 로비 자원을 불러온다.</summary>
        public static GameContent Load()
        {
            return new GameContent(new LobbyContent(
                Resources.Load<CharacterVisualCatalog>(CharacterVisualCatalog.ResourcePath),
                Resources.Load<SkillDescriptionCatalog>(SkillDescriptionCatalog.ResourcePath),
                Resources.Load<StatusVisualCatalog>(StatusVisualCatalog.ResourcePath),
                Resources.Load<SpellVisualCatalog>(SpellVisualCatalog.ResourcePath)));
        }

        /// <summary>경기 화면을 열기 전에: 전투 자원을 준비한다. 한 번 준비한 것은 다음 경기에도 쓴다.</summary>
        public BattleContent PrepareBattle()
        {
            if (Battle == null)
            {
                Battle = new BattleContent(
                    Resources.Load<CharacterVisualCatalog>(CharacterVisualCatalog.ResourcePath),
                    Resources.Load<SkillEffectCatalog>(SkillEffectCatalog.ResourcePath),
                    Resources.Load<FieldEffectCatalog>(FieldEffectCatalog.ResourcePath),
                    Resources.Load<StatusVisualCatalog>(StatusVisualCatalog.ResourcePath),
                    Resources.Load<SharedShield>(SharedShieldPath),
                    Resources.Load<GameObject>(HpTokenPath),
                    Resources.Load<GameObject>(ApTokenPath),
                    Resources.Load<SpawnLightEffect>(SpawnLightPath));
            }

            return Battle;
        }
    }
}
