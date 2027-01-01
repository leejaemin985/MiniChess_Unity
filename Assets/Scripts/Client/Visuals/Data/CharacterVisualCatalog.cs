using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 받은 캐릭터 정보(CharacterVisual)를 코어 캐릭터 Id 로 찾는다. 공용 얼굴 모양과 행동 아이콘(CharacterCommonVisual)도 여기서 읽는다.
    /// 정보는 GameContent 가 로비에서부터 받아 넣는다. 화면은 이 객체를 한 번 받아 두고 쓸 때마다 찾는다.
    /// 경기 화면은 여기에 전투 자원을 더한 BattleCharacterCatalog 를 쓴다.
    /// </summary>
    public sealed class CharacterVisualCatalog
    {
        private readonly CharacterCommonVisual _common;
        private readonly Dictionary<string, CharacterVisual> _loaded = new Dictionary<string, CharacterVisual>();

        /// <param name="common">공용 모양과 아이콘. 없으면 null.</param>
        public CharacterVisualCatalog(CharacterCommonVisual common)
        {
            _common = common;
        }

        /// <summary>받은 캐릭터들의 스킬 표시 데이터.</summary>
        public IEnumerable<SkillVisual> Skills => _loaded.Values.SelectMany(visual => visual.Skills);

        /// <summary>얼굴 마스크 모양. 지정하지 않았으면 null(FaceBadge 가 원을 쓴다).</summary>
        public Sprite FaceMask => _common != null ? _common.FaceMask : null;

        /// <summary>얼굴 테두리 모양. 지정하지 않았으면 null(FaceBadge 가 원을 쓴다).</summary>
        public Sprite FaceFrame => _common != null ? _common.FaceFrame : null;

        /// <summary>기본 공격 아이콘. 지정하지 않았으면 null(표시 안 함).</summary>
        public Sprite BasicAttackIcon => _common != null ? _common.BasicAttackIcon : null;

        /// <summary>스킬 시전 아이콘. 지정하지 않았으면 null(표시 안 함).</summary>
        public Sprite SkillCastIcon => _common != null ? _common.SkillCastIcon : null;

        public void Set(string characterId, CharacterVisual visual) => _loaded[characterId] = visual;

        public bool IsLoaded(string characterId) => _loaded.ContainsKey(characterId);

        /// <summary>캐릭터의 정보. 받지 않았거나 정보가 없는 캐릭터(소환물 등)면 null.</summary>
        public CharacterVisual Find(string characterId)
        {
            return _loaded.TryGetValue(characterId, out CharacterVisual visual) ? visual : null;
        }

        /// <summary>캐릭터의 얼굴 스프라이트. 정보나 일러스트가 없으면 null.</summary>
        public Sprite FindFace(string characterId)
        {
            CharacterVisual visual = Find(characterId);
            return visual != null ? visual.GetFaceSprite() : null;
        }
    }
}
