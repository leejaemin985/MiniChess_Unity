using MiniChess.Client.Units;
using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Bootstrap
{
    /// <summary>
    /// 캐릭터와 상관없이 모든 경기가 쓰는 전투 자원의 묶음. 경기에 들어갈 때 한 번 받는다(ContentAddress.BattleCommon).
    /// 늘 앱에 들어 있는 에셋(Resources, 빌드 씬)에서 가리키지 않는다(가리키면 기본 앱에 딸려 들어간다).
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Battle Common Assets", fileName = "BattleCommon")]
    public class BattleCommonAssets : ScriptableObject
    {
        [Tooltip("장판 종류별 이펙트와 발동 이펙트.")]
        [SerializeField] private FieldEffectCatalog fieldEffects;
        [Tooltip("상태 이펙트(걸림, 풀림, 반응)와 몸체 재질.")]
        [SerializeField] private StatusEffectCatalog statusEffects;
        [Tooltip("기본 공격(유닛/장애물) 때 맞은 자리에서 공격 방향으로 재생하는 이펙트(모든 캐릭터 공통).")]
        [SerializeField] private HitEffect basicAttackEffect;
        [Tooltip("실드가 있는 동안 유닛을 감싸는 공용 막.")]
        [SerializeField] private SharedShield sharedShield;
        [Tooltip("전투를 시작할 때 유닛이 나타나는 빛줄기.")]
        [SerializeField] private SpawnLightEffect spawnLight;
        [SerializeField] private GameObject hpToken;
        [SerializeField] private GameObject apToken;

        public FieldEffectCatalog FieldEffects => fieldEffects;
        public StatusEffectCatalog StatusEffects => statusEffects;
        public HitEffect BasicAttackEffect => basicAttackEffect;
        public SharedShield SharedShield => sharedShield;
        public SpawnLightEffect SpawnLight => spawnLight;
        public GameObject HpToken => hpToken;
        public GameObject ApToken => apToken;
    }
}
