using System;
using System.Collections.Generic;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals.Effects
{
    /// <summary>
    /// 코어 스킬 Id → 스킬 이펙트 프리팹. 한 스킬에 종류별로 넣을 수 있고, 비운 종류는 재생하지 않는다.
    ///   - 라인(prefab): 사용 때 범위 양 끝을 잇는다(일자 베기 등).
    ///   - 시전(castEffect): 사용 때 시전자 자리에서 재생한다(박격포 발사 등).
    ///     castOnMotionStart 를 켜면 스킬 모션이 시작될 때 꺼내고, 이펙트가 모션 프레임에 맞춰 스스로 시점을 정한다(속박 덫 설치 등).
    ///   - 타격(hitEffect): 사용 때 범위 각 칸에서 시전자 → 칸 방향으로 재생한다(강타 등).
    ///   - 투사체(projectileEffect): 사용 때 시전자에서 범위 각 칸으로 날아가 명중한다(장거리 조준 등).
    ///     throwToAreaCenter 를 켜면 범위 가운데로 하나만, 스킬 클립의 Hit 이벤트(손을 놓는 순간)에 던지고 타격 결과는 떨어질 때 보인다(독가스 약병 등).
    ///   - 경로(pathEffect): 사용 직후 시전자가 직접 이동한 경로(출발 칸 → 도착 칸)를 따라 재생한다(돌진 등).
    ///   - 이동(travelEffect): 경로 이펙트와 함께 시전자에게 붙여 재생해 시전자를 따라 움직인다(돌진 바람 등).
    ///   - 착탄(strikeEffect): 예약 공격이 떨어질 때 범위에서 재생한다(박격포 착탄 등).
    ///   - 워프(warpEffect): 사용으로 시전자가 일으킨 순간이동/위치 교환마다 시전자/출발 칸/도착 칸에 재생하고, 옮겨지는 유닛은 가라앉았다 솟아오른다(실 관문 등).
    ///   - 밀기(pushEffect): 대상과 방향을 고르는 밀기 스킬 사용 때 대상 칸에서 고른 방향으로, 실제로 밀려난 도착 칸까지 재생한다(자리 교정 등).
    ///   - 연속 베기(chainStrikeEffect): 연속 베기 순간이동 동안 시전자 몸 연기, 사라짐/나타남 펑, 대상 위 베기를 재생한다.
    ///   - 손 시전(handCastEffect): 스킬 모션이 시작될 때 시전자 손 소켓에 붙어 손을 따라다닌다(정원사 실드 등).
    /// 목록에 없는 스킬은 이펙트 없이 시전 아이콘만 띄운다.
    /// GameSession 에 직접 연결하거나, Resources/SkillEffectCatalog 에 두면 자동으로 불러온다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Skill Effect Catalog", fileName = "SkillEffectCatalog")]
    public class SkillEffectCatalog : ScriptableObject
    {
        public const string ResourcePath = "SkillEffectCatalog";

        [Serializable]
        private class Entry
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

        [SerializeField] private List<Entry> entries = new List<Entry>();

        /// <summary>스킬의 라인 이펙트 프리팹. 없으면 null.</summary>
        public LineEffect Find(string skillId)
        {
            return FindEntry(skillId, entry => entry.prefab != null)?.prefab;
        }

        /// <summary>스킬의 시전 이펙트 프리팹. 없으면 null.</summary>
        public CastEffect FindCast(string skillId)
        {
            return FindEntry(skillId, entry => entry.castEffect != null)?.castEffect;
        }

        /// <summary>스킬의 시전 이펙트를 스킬 모션이 시작될 때 재생하는지(castOnMotionStart).</summary>
        public bool CastsOnMotionStart(string skillId)
        {
            return FindEntry(skillId, entry => entry.castEffect != null && entry.castOnMotionStart) != null;
        }

        /// <summary>스킬의 타격 이펙트 프리팹. 없으면 null.</summary>
        public HitEffect FindHit(string skillId)
        {
            return FindEntry(skillId, entry => entry.hitEffect != null)?.hitEffect;
        }

        /// <summary>스킬의 투사체 이펙트 프리팹. 없으면 null.</summary>
        public ProjectileEffect FindProjectile(string skillId)
        {
            return FindEntry(skillId, entry => entry.projectileEffect != null)?.projectileEffect;
        }

        /// <summary>스킬의 투사체를 범위 가운데로 하나만 던지고 타격 결과를 떨어질 때 보이는지(throwToAreaCenter).</summary>
        public bool ThrowsToAreaCenter(string skillId)
        {
            return FindEntry(skillId, entry => entry.projectileEffect != null && entry.throwToAreaCenter) != null;
        }

        /// <summary>스킬의 경로 이펙트 프리팹. 없으면 null.</summary>
        public PathEffect FindPath(string skillId)
        {
            return FindEntry(skillId, entry => entry.pathEffect != null)?.pathEffect;
        }

        /// <summary>경로 이동 동안 시전자에게 붙는 이펙트 프리팹(돌진 바람 등). 없으면 null.</summary>
        public HitEffect FindTravel(string skillId)
        {
            return FindEntry(skillId, entry => entry.travelEffect != null)?.travelEffect;
        }

        /// <summary>스킬의 착탄 이펙트 프리팹. 없으면 null.</summary>
        public StrikeEffect FindStrike(string skillId)
        {
            return FindEntry(skillId, entry => entry.strikeEffect != null)?.strikeEffect;
        }

        /// <summary>스킬의 워프 이펙트 프리팹. 없으면 null.</summary>
        public WarpEffect FindWarp(string skillId)
        {
            return FindEntry(skillId, entry => entry.warpEffect != null)?.warpEffect;
        }

        /// <summary>스킬의 밀기 이펙트 프리팹. 없으면 null.</summary>
        public PushEffect FindPush(string skillId)
        {
            return FindEntry(skillId, entry => entry.pushEffect != null)?.pushEffect;
        }

        /// <summary>연속 베기 순간이동 연출 프리팹. 없으면 null.</summary>
        public ChainStrikeEffect FindChainStrike(string skillId)
        {
            return FindEntry(skillId, entry => entry.chainStrikeEffect != null)?.chainStrikeEffect;
        }

        /// <summary>스킬 모션 시작 때 시전자 손에 붙는 이펙트 프리팹. 없으면 null.</summary>
        public HandCastEffect FindHandCast(string skillId)
        {
            return FindEntry(skillId, entry => entry.handCastEffect != null)?.handCastEffect;
        }

        private Entry FindEntry(string skillId, Predicate<Entry> hasEffect)
        {
            foreach (Entry entry in entries)
            {
                if (entry.skillId == skillId && hasEffect(entry))
                    return entry;
            }

            return null;
        }
    }
}
