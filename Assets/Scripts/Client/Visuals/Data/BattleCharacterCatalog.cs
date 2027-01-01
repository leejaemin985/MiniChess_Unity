using System.Collections.Generic;
using System.Linq;
using MiniChess.Client.Visuals.Effects;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 경기 화면이 쓰는 캐릭터 데이터. 늘 있는 정보(Info: 얼굴, 아이콘)와 불러온 캐릭터의 전투 자원(CharacterBattleVisual)을 코어 캐릭터 Id 로 찾는다.
    /// 전투 자원은 그 경기에 나오는 캐릭터만 GameContent 가 불러와 넣고 뺀다. 뷰는 이 객체를 한 번 받아 두고 쓸 때마다 찾는다.
    /// </summary>
    public sealed class BattleCharacterCatalog
    {
        private readonly Dictionary<string, CharacterBattleVisual> _loaded = new Dictionary<string, CharacterBattleVisual>();

        /// <param name="info">캐릭터 정보(로비 자원). 없으면 null.</param>
        /// <param name="basicAttackEffect">모든 캐릭터 공통 기본 공격 타격 이펙트. 없으면 null.</param>
        public BattleCharacterCatalog(CharacterVisualCatalog info, HitEffect basicAttackEffect)
        {
            Info = info;
            BasicAttackEffect = basicAttackEffect;
        }

        /// <summary>얼굴과 행동 아이콘. 없으면 null.</summary>
        public CharacterVisualCatalog Info { get; }

        /// <summary>공통 기본 공격 타격 이펙트. 지정하지 않았으면 null(재생 안 함).</summary>
        public HitEffect BasicAttackEffect { get; }

        /// <summary>전투 자원을 불러온 캐릭터 Id.</summary>
        public IEnumerable<string> LoadedIds => _loaded.Keys;

        /// <summary>불러온 캐릭터들의 스킬 이펙트.</summary>
        public IEnumerable<SkillEffectEntry> SkillEffects => _loaded.Values.SelectMany(visual => visual.SkillEffects);

        public void Set(string characterId, CharacterBattleVisual visual) => _loaded[characterId] = visual;

        public void Remove(string characterId) => _loaded.Remove(characterId);

        public bool IsLoaded(string characterId) => _loaded.ContainsKey(characterId);

        /// <summary>캐릭터의 전투 자원. 불러오지 않았거나 데이터가 없는 캐릭터(소환물 등)면 null.</summary>
        public CharacterBattleVisual Find(string characterId)
        {
            return _loaded.TryGetValue(characterId, out CharacterBattleVisual visual) ? visual : null;
        }

        /// <summary>
        /// 그 캐릭터의 기본 공격 타격 이펙트: 캐릭터 데이터에 따로 있으면 그것, 없으면 공통.
        /// 투사체(화살 등)를 쓰는 캐릭터는 명중 연출을 투사체가 맡으므로 따로 지정하지 않았으면 공통도 쓰지 않는다(null).
        /// </summary>
        public HitEffect FindBasicAttackEffect(string characterId)
        {
            CharacterBattleVisual visual = Find(characterId);
            if (visual != null && visual.BasicAttackEffect != null)
                return visual.BasicAttackEffect;
            return visual != null && visual.BasicAttackProjectile != null ? null : BasicAttackEffect;
        }
    }
}
