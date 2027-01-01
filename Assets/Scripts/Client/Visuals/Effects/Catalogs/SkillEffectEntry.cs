using System;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>스킬 하나의 이펙트 프리팹들. 종류별 뜻은 SkillEffectCatalog 에 있다. CharacterBattleVisual 이 캐릭터마다 목록으로 갖는다.</summary>
    [Serializable]
    public class SkillEffectEntry
    {
        [Tooltip("코어 스킬 Id(예: SCYTHE_SLASH).")]
        [CoreId(CoreIdKind.Skill)] public string skillId;
        [Tooltip("범위 양 끝을 잇는 라인 이펙트. 비우면 재생 안 함.")]
        public LineEffect prefab;
        [Tooltip("사용 때 시전자 자리에서 재생하는 이펙트. 비우면 재생 안 함.")]
        public CastEffect castEffect;
        [Tooltip("켜면 시전 이펙트를 사용 때(Hit 이벤트가 있으면 타격 시점)가 아니라 스킬 모션이 시작될 때 재생한다. 이펙트가 모션 프레임에 맞춰 스스로 시점을 정할 때 쓴다.")]
        public bool castOnMotionStart;
        [Tooltip("사용 때 범위 각 칸에서 시전자 → 칸 방향으로 재생하는 타격 이펙트. 비우면 재생 안 함.")]
        public HitEffect hitEffect;
        [Tooltip("사용 때 시전자에서 범위 각 칸으로 날아가는 투사체 이펙트. 비우면 재생 안 함.")]
        public ProjectileEffect projectileEffect;
        [Tooltip("켜면 투사체를 범위 각 칸이 아니라 범위 가운데로 하나만 던진다. 스킬 클립의 Hit 이벤트(손을 놓는 순간)에 던지고, 타격 결과(상태 반영, 장판 등)는 떨어질 때 보인다.")]
        public bool throwToAreaCenter;
        [Tooltip("사용 직후 시전자가 이동한 경로(출발 → 도착)를 따라 재생하는 이펙트. 비우면 재생 안 함.")]
        public PathEffect pathEffect;
        [Tooltip("경로 이펙트와 함께 시전자 오브젝트 아래에 로컬 0 으로 붙여 재생하는 이펙트(돌진 바람 등). 시전자를 따라 움직인다. 비우면 재생 안 함.")]
        public HitEffect travelEffect;
        [Tooltip("예약 공격이 떨어질 때 범위에서 재생하는 이펙트. 비우면 재생 안 함.")]
        public StrikeEffect strikeEffect;
        [Tooltip("사용으로 시전자가 일으킨 순간이동(출발 → 도착)마다 재생하는 이펙트. 지정하면 옮겨지는 유닛이 가라앉았다 솟아오른다. 비우면 재생 안 함(바로 옮겨짐).")]
        public WarpEffect warpEffect;
        [Tooltip("대상과 방향을 고르는 밀기 스킬 사용 때 대상 칸에서 고른 방향으로 재생하는 이펙트(실제 도착 칸 포함). 비우면 재생 안 함.")]
        public PushEffect pushEffect;
        [Tooltip("연속 베기 순간이동 연출(몸 연기, 사라짐/나타남 펑, 대상 위 베기). 비우면 재생 안 함.")]
        public ChainStrikeEffect chainStrikeEffect;
        [Tooltip("스킬 모션이 시작될 때 시전자 손 소켓에 붙여 재생하는 이펙트(손, 켜는/멈추는 프레임은 프리팹에서). 비우면 재생 안 함.")]
        public HandCastEffect handCastEffect;
    }
}
