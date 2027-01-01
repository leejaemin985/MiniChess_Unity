using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.State;
using MiniChess.Core.Statuses;
using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 유닛 하나의 표시. 같은 오브젝트의 세 부분을 묶고, 바깥(UnitsView, 연출, 이펙트)은 이 클래스로만 부른다.
    ///   - 몸체(UnitBody): 캐릭터 모델 프리팹, 없으면 캡슐. 동작 애니메이션, 무기, 재질 연출.
    ///   - 붙는 표시(UnitOverhead): 발밑 팀 고리, 실드 막, 머리 위 작은 얼굴, HP 바, 상태 아이콘, 행동 아이콘, 분신 오라.
    ///   - 움직임(UnitMotion): 칸 이동, 대시 이동, 관문 이동, 몸 돌리기.
    /// 코어 Unit 을 읽기만 하며, Sync 로 상태를 그대로 반영한다(자리, 이번 턴 행동을 마쳤으면 어둡게, 상태 머티리얼, 설치 자세, HP, 상태 아이콘).
    /// 몸체는 처음에 상대 진영 쪽(facingYaw)을 보고, 평타/스킬을 쓰면(FaceTowards) 시전 방향으로, 대시 이동(BeginDashMove)은 가는 방향으로 부드럽게 틀어 그대로 유지한다.
    /// 상태 표시 데이터에 몸체 머티리얼이 있는 상태(봉인 등)에 걸려 있으면 몸체 머티리얼을 그것으로 바꾼다.
    /// 탭 판정(몸통 원기둥, 얼굴 구)은 UnitView.Pick, 피격 반응(반동, 섬광)은 UnitView.Impact, 전투 시작 스폰은 UnitView.Spawn 부분 파일에 있다.
    /// </summary>
    public partial class UnitView : MonoBehaviour
    {
        private const float BodyHeight = 1f;
        private const float BodyWidth = 0.6f;
        /// <summary>소환물(분신)은 본체보다 작게 그린다.</summary>
        private const float SummonScale = 0.75f;

        private UnitBody _body;
        private UnitOverhead _overhead;
        private UnitMotion _motion;
        private StatusEffectCatalog _statusEffects;
        /// <summary>지금 몸체 머티리얼을 정한 상태 표시(없으면 null). 바뀔 때 굳기/깨지기 연출 시간을 여기서 읽는다.</summary>
        private StatusEffectEntry _bodyStatus;
        private Color _teamColor;
        private Color _actedColor;

        public Unit Unit { get; private set; }

        /// <summary>몸체가 바라보는 방향(월드). 몸체 모델은 +z 를 앞으로 만든다.</summary>
        public Vector3 Forward => _body.transform.forward;

        /// <summary>피해 숫자의 기준 위치. 사망 처리로 코어의 Position 이 없어져도 현재 뷰 위치를 사용한다.</summary>
        public Vector3 DamageNumberPosition => _overhead.DamageNumberPosition;

        /// <param name="face">얼굴 스프라이트. null 이면 얼굴 없이 캡슐과 라벨만 그린다.</param>
        /// <param name="faceMask">얼굴 마스크 모양. null 이면 원.</param>
        /// <param name="frameShape">얼굴 테두리 모양. null 이면 원.</param>
        /// <param name="statusVisuals">상태 이름/색/아이콘. null 이면 상태를 기본 색과 이름 글자로 그린다.</param>
        /// <param name="statusEffects">상태에 걸린 동안의 몸체 재질. null 이면 몸체를 바꾸지 않는다.</param>
        /// <param name="statusStyle">상태 배지 모양(UnitsView 인스펙터 값, 공유). null 이면 기본값.</param>
        /// <param name="bodyPrefab">캐릭터 모델 프리팹. null 이면 캡슐.</param>
        /// <param name="sharedShield">실드가 있는 동안 몸을 감싸는 공용 막 프리팹. null 이면 막 없이 HP 바로만 실드를 보인다.</param>
        /// <param name="unitScale">유닛 크기 배율(칸 대비). 몸과 붙는 표시(발밑 고리, 얼굴, HP 바 등)에 같이 곱한다.</param>
        /// <param name="ringColor">발밑 고리 색(팀 색). ringActedColor 는 이번 턴 행동을 마쳤을 때의 색.</param>
        /// <param name="facingYaw">몸체가 바라볼 방향(도, 0 = +z). 모델 프리팹은 +z 를 앞으로 만든다.</param>
        public static UnitView Create(
            Transform parent, Unit unit, float unitScale, Color teamColor, Color actedColor, Color ringColor, Color ringActedColor, float facingYaw,
            Sprite face, Sprite faceMask = null, Sprite frameShape = null,
            StatusVisualCatalog statusVisuals = null, StatusEffectCatalog statusEffects = null, StatusBadgeStyle statusStyle = null, GameObject bodyPrefab = null, SharedShield sharedShield = null)
        {
            var root = new GameObject($"Unit {unit.Id} {unit.Team} {unit.Stats.Base.Id}");
            root.transform.SetParent(parent, false);

            var view = root.AddComponent<UnitView>();
            view.Unit = unit;
            view._teamColor = teamColor;
            view._actedColor = actedColor;
            view._statusEffects = statusEffects;
            float scale = unit.IsSummon ? SummonScale : 1f;
            // 이동은 유닛 루트, 방향 전환은 몸체가 담당하므로 피격 반동은 그 사이의 전용 축에서 한다.
            view._recoil = new GameObject("Recoil").transform;
            view._recoil.SetParent(root.transform, false);
            view._body = UnitBody.Create(view._recoil, bodyPrefab, BodyHeight, BodyWidth, scale * unitScale);
            view._pickBodyTop = BodyHeight * scale * unitScale;
            view._pickRadius = BodyPick.Radius * unitScale;
            view._overhead = UnitOverhead.Create(
                root, unitScale, BodyHeight * scale, scale, unit.IsSummon, teamColor, ringColor, ringActedColor,
                face, faceMask, frameShape, statusVisuals, statusStyle, sharedShield);
            view._motion = UnitMotion.Create(root, view._body, view._overhead, facingYaw);
            return view;
        }

        /// <summary>
        /// 소환물 모습을 소환자 캐릭터의 소환물 데이터로 바꾼다(분신 → 그림자 몸, 발밑 연기, 보라빛 얼굴).
        /// 기본 몸체 머티리얼이 있으면 팀 색 대신 그 머티리얼로 그린다(팀은 발밑 고리로 구분). 데이터가 없으면 그대로(옅은 팀 색).
        /// </summary>
        public void ApplySummonLook(CharacterBattleVisual visual)
        {
            if (visual == null || visual.SummonBodyMaterial == null)
                return;

            _body.SetBaseMaterial(visual.SummonBodyMaterial);
            _overhead.ApplySummonLook(visual.SummonAura);
        }

        /// <summary>몸체가 delay 초 뒤 duration 초 동안 바닥에서 솟아오르며 형체를 갖춘다(소환 연출).</summary>
        public void PlayAppear(float delay, float duration)
        {
            _body.Appear(delay, duration);
        }

        /// <summary>몸체가 순간이동 노이즈로 duration 초 동안 사라진다(BlinkIn 전까지 숨은 채).</summary>
        public void BlinkOut(float duration)
        {
            _body.BlinkOut(duration);
        }

        /// <summary>몸체가 순간이동 노이즈로 duration 초 동안 나타난다.</summary>
        public void BlinkIn(float duration)
        {
            _body.BlinkIn(duration);
        }

        /// <summary>같은 유닛(같은 Id)을 새로 만든 상태의 객체로 바꾼다(온라인 스냅샷 복원). 모양은 그대로 둔다.</summary>
        public void Rebind(Unit unit)
        {
            Unit = unit;
        }

        /// <summary>코어 상태를 그대로 반영한다. 보드에서 빠진 유닛(사망 등)은 숨긴다. 이번 턴에 쓸 기본 공격/스킬이 없으면(행동 종료 포함) 어둡게 그린다.</summary>
        public void Sync(BoardCoordinates coordinates)
        {
            if (!Unit.IsPlaced)
            {
                _motion.Stop();
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            _motion.SyncPosition(coordinates.ToWorld(Unit.Position.Value));

            bool acted = !Unit.HasCombatActionLeft;
            Color tint = acted ? _actedColor : _teamColor;
            _body.SetTint(tint);
            if (_motion.PortalCopy != null)
                _motion.PortalCopy.SetTint(tint);
            SyncBodyMaterial();
            _body.SyncInstalled(Unit.IsInstalled);
            _overhead.Sync(Unit, acted);
        }

        // 움직임과 행동 아이콘. 설명은 UnitMotion, UnitOverhead 의 같은 이름 메서드에 있다.

        public void BeginMove(IReadOnlyList<Vector3> cells, float duration, bool easeOut, float delay = 0f) =>
            _motion.BeginMove(cells, duration, easeOut, delay);

        public void BeginDashMove(IReadOnlyList<Vector3> cells, float duration, bool easeOut, float poseIn, float poseOut) =>
            _motion.BeginDashMove(cells, duration, easeOut, poseIn, poseOut);

        public float? GetArrivalDelay(Vector3 point) => _motion.GetArrivalDelay(point);

        public void BeginPortal(Vector3 from, Vector3 to, float delay, float sinkTime, float riseTime) =>
            _motion.BeginPortal(from, to, delay, sinkTime, riseTime);

        public void BeginPortalWalk(
            Vector3 from, Vector3 to, Vector3 entry, Vector3 exit, float delay, float speed, Color glowColor, float glowWidth, float poseIn, float poseOut) =>
            _motion.BeginPortalWalk(from, to, entry, exit, delay, speed, glowColor, glowWidth, poseIn, poseOut);

        public void FaceTowards(Vector3 worldPoint) => _motion.FaceTowards(worldPoint);

        public void ShowActionIcon(Sprite icon, float duration) => _overhead.ShowActionIcon(icon, duration);

        /// <summary>조준 중인 스킬에 맞으면 줄어들 HP 를 HP 바에 표시한다(0 이면 지움).</summary>
        public void PreviewDamage(int amount) => _overhead.PreviewDamage(amount);

        /// <summary>몸체가 쥔 무기의 궤적(WeaponTrail)을 seconds 초 동안 끄고 남은 궤적을 지운다(돌진 등 몸 전체가 빠르게 움직일 때).</summary>
        public void SuppressWeaponTrails(float seconds)
        {
            foreach (WeaponTrail trail in GetComponentsInChildren<WeaponTrail>())
                trail.Suppress(seconds);
        }

        /// <summary>기본 공격이 맞는 칸(윗면 중심, 월드)을 몸체 부품(바늘 비행 등)에 넘긴다. 공격 모션 전에 호출한다.</summary>
        public void AimAttack(Vector3 target)
        {
            _body.AimAttack(target);
        }

        /// <summary>몸체 동작 애니메이션(공격, 스킬)을 재생한다. 관문을 지나는 중이면 출발 쪽 사본도 같이. 애니메이션 없는 몸체는 무시.</summary>
        public void PlayAction(UnitAction action)
        {
            _body.PlayAction(action);
            if (_motion.PortalCopy != null)
                _motion.PortalCopy.PlayAction(action);
        }

        /// <summary>캐릭터가 동작 클립을 바꿔 끼웠는지(막기 반응처럼 캐릭터마다 있을 수도 없을 수도 있는 동작에 쓴다).</summary>
        public bool HasAction(UnitAction action)
        {
            return _body.HasActionClip(action);
        }

        /// <summary>동작 클립의 타격 시점(초, Hit 이벤트). 애니메이션이나 Hit 이벤트가 없으면 null.</summary>
        public float? GetHitTime(UnitAction action)
        {
            return _body.GetEventTime(action, UnitActions.HitEvent);
        }

        /// <summary>동작 클립에서 eventName 이벤트의 시간(초, MoveStart/Land 등). 애니메이션이나 이벤트가 없으면 null.</summary>
        public float? GetEventTime(UnitAction action, string eventName)
        {
            return _body.GetEventTime(action, eventName);
        }

        /// <summary>동작 클립 길이(초). 애니메이션이 없으면 0.</summary>
        public float GetActionLength(UnitAction action)
        {
            return _body.GetActionLength(action);
        }

        /// <summary>
        /// 몸체 머티리얼을 걸린 상태대로 맞춘다. 원래 모습 → 상태 머티리얼은 굳기(BodyApplyTime), 상태 머티리얼 → 원래 모습은 깨지기(BodyRemoveTime)로 연출하고,
        /// 상태 머티리얼끼리 바뀌면 바로 바꾼다. 애니메이션 멈춤(FreezeAnimation)도 함께 맞춘다(굳기 시작에 멈추고 깨지기 시작에 다시 움직임).
        /// </summary>
        private void SyncBodyMaterial()
        {
            StatusEffectEntry next = FindBodyStatus();
            if (next == _bodyStatus)
                return;

            if (_bodyStatus == null)
                _body.PetrifyTo(next.BodyMaterial, next.BodyApplyTime);
            else if (next == null)
                _body.ShatterFrom(_bodyStatus.BodyMaterial, _bodyStatus.BodyRemoveTime);
            else
                _body.PetrifyTo(next.BodyMaterial, 0f);

            _body.SetAnimationFrozen(next != null && next.FreezeAnimation);
            _bodyStatus = next;
        }

        /// <summary>걸린 상태 중 몸체 머티리얼이 지정된 첫 상태(먼저 걸린 상태 우선). 없으면 null(원래 머티리얼).</summary>
        private StatusEffectEntry FindBodyStatus()
        {
            if (_statusEffects == null)
                return null;

            foreach (StatusEffect status in Unit.Statuses)
            {
                StatusEffectEntry visual = _statusEffects.Find(status.Definition.Id);
                if (visual != null && visual.BodyMaterial != null)
                    return visual;
            }

            return null;
        }
    }
}
