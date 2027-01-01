using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 화면이 쓰는 게임 내용 자원을 불러오고 푸는 유일한 곳. GameSession 이 하나 만든다.
    ///   - 로비 자원(Lobby): 캐릭터 선택 화면과 HUD 가 보이는 정보. 상태와 스펠은 기본 앱에 들어 있고(Resources) 앱을 켤 때 불러온다(Load).
    ///     캐릭터 정보는 캐릭터마다 따로 묶여 있고 로비에서부터 받는다(PrepareCharacterInfo). 작고 다음 경기에도 쓰므로 풀지 않는다.
    ///   - 전투 자원(Battle): 경기 화면이 쓰는 몸체, 이펙트, 토큰. 기본 앱과 따로 묶여 있고(Addressables) 필요할 때 ContentLoader 로 받는다.
    ///     공용(PrepareCommon)은 경기에 들어갈 때, 캐릭터(PrepareCharacters)는 그 경기에 나오는 것만 받고, 다음 경기를 열 때 안 쓰는 것을 푼다(ReleaseCharactersExcept).
    /// 맵 씬은 MapLoader 가 같은 Loader 로 받는다. 받는 순서와 기다림은 GameSession.Content 가 맡는다.
    /// 늘 앱에 들어 있는 기본 자원(글꼴, 재질, UI 프리팹, GameOptions)은 여기 두지 않고 쓰는 곳이 바로 불러온다.
    /// </summary>
    public sealed class GameContent : IDisposable
    {
        private GameContent(LobbyContent lobby)
        {
            Lobby = lobby;
        }

        /// <summary>따로 받는 자원의 창구. 맵도 이것으로 받는다.</summary>
        public ContentLoader Loader { get; } = new ContentLoader();

        public LobbyContent Lobby { get; }

        /// <summary>경기 화면이 쓰는 자원. 전투 공용 자원을 받기 전에는 null.</summary>
        public BattleContent Battle { get; private set; }

        /// <summary>앱을 켤 때: 로비 자원을 불러온다.</summary>
        public static GameContent Load()
        {
            return new GameContent(new LobbyContent(
                Resources.Load<CharacterCommonVisual>(CharacterCommonVisual.ResourcePath),
                Resources.Load<StatusVisualCatalog>(StatusVisualCatalog.ResourcePath),
                Resources.Load<SpellVisualCatalog>(SpellVisualCatalog.ResourcePath)));
        }

        /// <summary>캐릭터들의 정보를 받는다. 받은 것은 Lobby.Characters 에 채워지고, 실패한 것은 채워지지 않는다.</summary>
        public IEnumerator PrepareCharacterInfo(IReadOnlyCollection<string> characterIds)
        {
            yield return Loader.Load<CharacterVisual>(characterIds.Select(ContentAddress.CharacterInfo).ToList());

            foreach (string id in characterIds)
            {
                var visual = Loader.Get<CharacterVisual>(ContentAddress.CharacterInfo(id));
                if (visual != null)
                    Lobby.Characters.Set(id, visual);
            }
        }

        /// <summary>characterIds 중 아직 정보를 받지 않은 캐릭터.</summary>
        public IReadOnlyCollection<string> MissingCharacterInfo(IEnumerable<string> characterIds)
        {
            return characterIds.Where(id => !Lobby.Characters.IsLoaded(id)).ToList();
        }

        /// <summary>경기에 들어갈 때: 전투 공용 자원을 받는다. 실패하면 Battle 이 null 로 남는다. 한 번 받은 것은 다음 경기에도 쓴다.</summary>
        public IEnumerator PrepareCommon()
        {
            if (Battle != null)
                yield break;

            yield return Loader.Load<BattleCommonAssets>(new[] { ContentAddress.BattleCommon });

            BattleCommonAssets common = Loader.Get<BattleCommonAssets>(ContentAddress.BattleCommon);
            if (common != null)
                Battle = new BattleContent(Lobby, common);
        }

        /// <summary>캐릭터들의 전투 자원을 받는다(PrepareCommon 뒤에 부른다). 받은 것은 Battle.Characters 에 채워지고, 실패한 것은 채워지지 않는다.</summary>
        public IEnumerator PrepareCharacters(IReadOnlyCollection<string> characterIds)
        {
            yield return Loader.Load<CharacterBattleVisual>(characterIds.Select(ContentAddress.Character).ToList());

            foreach (string id in characterIds)
            {
                var visual = Loader.Get<CharacterBattleVisual>(ContentAddress.Character(id));
                if (visual != null)
                    Battle.Characters.Set(id, visual);
            }
        }

        /// <summary>characterIds 중 아직 전투 자원을 받지 않은 캐릭터.</summary>
        public IReadOnlyCollection<string> MissingCharacters(IEnumerable<string> characterIds)
        {
            return characterIds.Where(id => Battle == null || !Battle.Characters.IsLoaded(id)).ToList();
        }

        /// <summary>characterIds 말고는 푼다. 그 캐릭터의 유닛과 이펙트를 모두 지운 뒤(새 경기 화면을 연 뒤)에 부른다.</summary>
        public void ReleaseCharactersExcept(IReadOnlyCollection<string> characterIds)
        {
            if (Battle == null)
                return;

            foreach (string id in Battle.Characters.LoadedIds.Where(id => !characterIds.Contains(id)).ToList())
            {
                Battle.Characters.Remove(id);
                Loader.Release(ContentAddress.Character(id));
            }
        }

        public void Dispose()
        {
            Loader.Dispose();
            Battle = null;
        }
    }
}
