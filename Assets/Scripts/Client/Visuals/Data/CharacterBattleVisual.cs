using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 몸체 곁에 붙어 다니는 오브젝트 하나. 위치/회전은 몸체 루트(발밑 가운데, 앞 = +z) 기준이며 모델의 기본 자세(바인드 포즈)에서 잰다.
    /// followBone 이면 그 자리에서 bone 에 붙여 뼈를 따라 움직인다(예: 허리춤 권총 → Hips). 아니면 몸체 루트에 고정(예: 떠다니는 불 정령).
    /// </summary>
    [Serializable]
    public struct BodyCompanion
    {
        public GameObject prefab;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public bool followBone;
        public HumanBodyBones bone;
    }

    /// <summary>
    /// 박격포 설치(Unit.IsInstalled)에 따른 자세 바꾸기(InstallStance). enabled 가 꺼져 있으면 쓰지 않는다. 위치/회전은 모두 몸체 루트(칸 가운데 발밑, 앞 = +z) 기준.
    /// 설치 중인 동안:
    ///   - 손에 쥔 무기를 stowBone 아래 보관 지점으로 옮긴다(위치/회전은 모델의 기본 자세(바인드 포즈)에서 잰다. 무기 루트(손잡이 지점)가 이 지점에 겹친다).
    ///   - 설치물(deployPrefab, 예: 박격포)을 칸에 보이고, 캐릭터 모델을 bodyPosition 으로 옮겨 bodyYaw 방향을 보게 한다.
    ///   - 보조 대기(AltIdle)를 재생한다.
    /// </summary>
    [Serializable]
    public struct InstallStanceSettings
    {
        public bool enabled;
        public HumanBodyBones stowBone;
        public Vector3 stowPosition;
        public Vector3 stowEulerAngles;
        public GameObject deployPrefab;
        public Vector3 deployPosition;
        public Vector3 deployEulerAngles;
        public Vector3 bodyPosition;
        public float bodyYaw;
    }

    /// <summary>
    /// 캐릭터 하나의 전투 자원(몸체, 애니메이터, 무기, 기본 공격과 스킬 이펙트, 소환물 모습). 캐릭터마다 한 묶음으로 따로 받는다.
    /// GameContent 가 주소(ContentAddress.Character)로 불러 BattleCharacterCatalog 에 넣는다. 늘 앱에 들어 있는 에셋(Resources, 빌드 씬)에서 가리키지 않는다.
    /// 이름, 일러스트, 얼굴은 CharacterVisual 에 있다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Character Battle Visual", fileName = "CharacterBattleVisual")]
    public class CharacterBattleVisual : ScriptableObject
    {
        [SerializeField, CoreId(CoreIdKind.Character)] private string characterId;

        [Tooltip("보드 위 몸체로 쓸 캐릭터 모델 프리팹(피벗은 발밑, 높이 약 1). 비우면 팀 색 캡슐을 쓴다.")]
        [SerializeField] private GameObject bodyPrefab;

        [Tooltip("리깅된 몸체의 Animator 컨트롤러(보통 공용 AC_Unit 의 캐릭터별 오버라이드). 비우면 AC_Unit. 몸체 프리팹 생성 메뉴가 넣는다.")]
        [SerializeField] private RuntimeAnimatorController animatorController;
        [Tooltip("손에 쥘 무기 프리팹. 쥐는 손과 반대손 IK 지점은 무기 프리팹(CharacterWeapon)에서 정한다. 몸체 프리팹 생성 메뉴가 붙인다.")]
        [SerializeField] private CharacterWeapon weaponPrefab;
        [Tooltip("반대손에 따로 쥘 무기 프리팹(예: 조각가 → 오른손 망치 + 왼손 끌). 그 프리팹의 쥐는 손 소켓에 붙이기만 한다(반대손 IK 는 주 무기만). 몸체 프리팹 생성 메뉴가 붙인다.")]
        [SerializeField] private CharacterWeapon offHandWeaponPrefab;
        [Tooltip("몸체 곁에 늘 붙어 다니는 오브젝트(예: 화염술사 → 불 정령). 몸체 프리팹 생성 메뉴가 몸체 루트 아래에 붙인다.")]
        [SerializeField] private BodyCompanion[] companions = Array.Empty<BodyCompanion>();
        [Tooltip("박격포 설치 중 자세(권총을 허리춤에 넣고 박격포 조작 대기). enabled 를 끄면 쓰지 않는다. 몸체 프리팹 생성 메뉴가 붙인다.")]
        [SerializeField] private InstallStanceSettings installStance;
        [Tooltip("기본 공격 타격 이펙트(예: 낫 → 몸통을 가로지르는 베기 선). 비우면 공용(BattleCharacterCatalog.BasicAttackEffect). 기본 공격 투사체가 있으면 비웠을 때 공용도 쓰지 않는다(투사체가 명중 연출을 맡는다).")]
        [SerializeField] private HitEffect basicAttackEffect;
        [Tooltip("기본 공격 투사체(예: 궁수 → 화살). 있으면 공격 클립 Hit 시점(없으면 기본 타격 시점)에 쏘고, 타격 이펙트와 피해 숫자는 도착할 때 보인다. 비우면 투사체 없이 바로 타격.")]
        [SerializeField] private ProjectileEffect basicAttackProjectile;

        [Header("Summon (이 캐릭터가 부른 소환물, 예: 낫 → 그림자 분신)")]
        [Tooltip("소환물 몸체의 기본 머티리얼(예: 그림자). 비우면 팀 색을 옅게 칠한다. 지정하면 소환물 발밑에 팀 색 고리를 둔다.")]
        [SerializeField] private Material summonBodyMaterial;
        [Tooltip("소환물에 붙여 두는 상주 연출 프리팹(예: 발밑 그림자 연기). 소환물이 있는 동안 계속 재생된다.")]
        [SerializeField] private GameObject summonAura;
        [Tooltip("소환할 때 소환자 → 소환 칸으로 재생하는 이펙트(예: 그림자가 미끄러져 가 연기로 솟음).")]
        [SerializeField] private LineEffect summonSpawnEffect;
        [Tooltip("소환 뒤 몸체가 바닥에서 솟아오르기 시작하기까지(초). 소환 이펙트가 소환 칸에 닿는 시간(ArriveTime)을 알려 주면 그것을 쓰고, 이 값은 그렇지 않을 때만 쓴다.")]
        [SerializeField, Min(0f)] private float summonAppearDelay = 0.25f;
        [Tooltip("몸체가 바닥에서 솟아올라 형체를 갖추는 시간(초). 0 이면 바로 보인다.")]
        [SerializeField, Min(0f)] private float summonAppearTime = 0.35f;
        [Tooltip("소환물이 사라질(사망) 때 그 자리에서 재생하는 이펙트(예: 보라 연기로 흩어짐).")]
        [SerializeField] private CastEffect summonVanishEffect;
        [Tooltip("소환물이 기본 공격할 때 타격 이펙트(예: 분신 → 작은 베기 선). 비우면 공용(BattleCharacterCatalog.BasicAttackEffect).")]
        [SerializeField] private HitEffect summonBasicAttackEffect;

        [Header("Skills (이 캐릭터가 쓰는 스킬, 고유 기능과 소환물 스킬 포함)")]
        [SerializeField] private List<SkillEffectEntry> skillEffects = new List<SkillEffectEntry>();

        public string CharacterId => characterId;

        /// <summary>몸체 모델 프리팹. 지정하지 않았으면 null(캡슐).</summary>
        public GameObject BodyPrefab => bodyPrefab;

        /// <summary>몸체 Animator 컨트롤러. 지정하지 않았으면 null(공용 컨트롤러).</summary>
        public RuntimeAnimatorController AnimatorController => animatorController;

        /// <summary>손에 쥘 무기 프리팹. 없으면 null.</summary>
        public CharacterWeapon WeaponPrefab => weaponPrefab;

        /// <summary>반대손에 따로 쥘 무기 프리팹. 없으면 null.</summary>
        public CharacterWeapon OffHandWeaponPrefab => offHandWeaponPrefab;

        /// <summary>몸체 곁에 붙어 다니는 오브젝트들(없으면 빈 배열).</summary>
        public BodyCompanion[] Companions => companions ?? Array.Empty<BodyCompanion>();

        /// <summary>박격포 설치 중 자세 설정. enabled 가 꺼져 있으면 쓰지 않는다.</summary>
        public InstallStanceSettings InstallStance => installStance;

        /// <summary>이 캐릭터만의 기본 공격 타격 이펙트. 없으면 null(공용을 쓴다).</summary>
        public HitEffect BasicAttackEffect => basicAttackEffect;

        /// <summary>기본 공격 투사체. 없으면 null(바로 타격).</summary>
        public ProjectileEffect BasicAttackProjectile => basicAttackProjectile;

        /// <summary>소환물 몸체 기본 머티리얼. 없으면 null(팀 색).</summary>
        public Material SummonBodyMaterial => summonBodyMaterial;
        public GameObject SummonAura => summonAura;
        public LineEffect SummonSpawnEffect => summonSpawnEffect;
        public float SummonAppearDelay => summonAppearDelay;
        public float SummonAppearTime => summonAppearTime;
        public CastEffect SummonVanishEffect => summonVanishEffect;

        /// <summary>이 캐릭터가 부른 소환물의 기본 공격 타격 이펙트. 없으면 null(공용을 쓴다).</summary>
        public HitEffect SummonBasicAttackEffect => summonBasicAttackEffect;

        /// <summary>이 캐릭터 스킬의 이펙트. SkillEffectCatalog 가 스킬 Id 로 찾는다.</summary>
        public IReadOnlyList<SkillEffectEntry> SkillEffects => skillEffects;
    }
}
