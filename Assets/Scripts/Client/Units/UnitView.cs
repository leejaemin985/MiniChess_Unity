using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using MiniChess.Core.State;
using MiniChess.Core.Statuses;
using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 유닛 하나의 표시(몸체 + 발밑 팀 고리 + 머리 위 작은 얼굴, HP 바, 상태 아이콘, 실드가 있으면 몸을 감싸는 공용 실드 막). 몸체는 캐릭터 모델 프리팹이 있으면 그것을, 없으면 캡슐을 쓴다(UnitBody).
    /// 이름과 정확한 HP 숫자는 머리 위에 띄우지 않고 하단 유닛 카드에서 본다.
    /// 모델 몸체는 팀 색을 칠하지 않으므로 팀은 발밑 고리로 구분하고, 이번 턴 행동을 마치면 고리를 어둡게 한다. 몸체는 처음에 상대 진영 쪽(facingYaw)을 보고,
    /// 평타/스킬을 쓰면(FaceTowards) 시전 방향으로 부드럽게 틀어 그대로 유지한다. 대시 이동(BeginDashMove)도 가는 방향으로 틀어 도착한 뒤 그 방향을 유지한다.
    /// 얼굴은 시각 데이터가 있을 때만 몸체 위에 띄운다. 코어 Unit 을 읽기만 하며, Sync 로 상태를 그대로 반영한다.
    /// 상태 표시 데이터에 몸체 머티리얼이 있는 상태(봉인 등)에 걸려 있으면 몸체 머티리얼을 그것으로 바꾼다.
    /// 몸체 말고 유닛에 붙는 표시(발밑 고리, 실드 막, 얼굴, HP 바, 상태 아이콘, 행동 아이콘, 분신 오라)는 한 묶음(Decor) 아래에 두어 한꺼번에 숨길 수 있다.
    /// 이동 연출(칸을 차례로 지나기, 대시 이동)은 UnitView.Move, 관문 이동(가라앉았다 솟기, 실 관문 걷기)은 UnitView.Portal 부분 파일에 있다.
    /// 몸 돌리기는 UnitView.Turn, 행동 아이콘은 UnitView.Icon, 탭 판정(몸통 원기둥, 얼굴 구)은 UnitView.Pick.
    /// </summary>
    public partial class UnitView : MonoBehaviour
    {
        private const float BodyHeight = 1f;
        private const float BodyWidth = 0.6f;
        /// <summary>소환물(분신)은 본체보다 작게 그린다.</summary>
        private const float SummonScale = 0.75f;
        /// <summary>얼굴 한 변 길이와 테두리 두께(월드 단위).</summary>
        private const float FaceSize = 0.2f;
        private const float FaceFrame = 0.05f;
        /// <summary>캡슐 꼭대기와 얼굴 사이, 얼굴과 HP 바 사이 간격.</summary>
        private const float FaceGap = 0.08f;
        /// <summary>머리 위 HP 바 크기(월드 단위).</summary>
        private const float HpBarWidth = 0.42f;
        private const float HpBarHeight = 0.06f;
        /// <summary>발밑 팀 색 고리(Resources, MiniChess/GlowMarker)와 지름(월드).</summary>
        private const string TeamRingPath = "Materials/TeamRing";
        private const float TeamRingSize = 0.8f;
        /// <summary>실드가 있는 동안 몸을 감싸는 공용 실드 막(Resources).</summary>
        private const string SharedShieldPath = "Effects/FX_SharedShield";
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        /// <summary>그림자 소환물의 얼굴 색(보라 그림자 톤, 반투명).</summary>
        private static readonly Color SummonFaceTint = new Color(0.75f, 0.55f, 1f, 0.7f);

        private UnitBody _body;
        /// <summary>몸체 말고 유닛에 붙는 표시의 부모(발밑 고리, 실드 막, 얼굴, HP 바, 상태 아이콘, 행동 아이콘, 분신 오라). 관문을 지나는 동안 숨긴다.</summary>
        private Transform _decor;
        private StatusVisualCatalog _statusVisuals;
        /// <summary>지금 몸체 머티리얼을 정한 상태 표시(없으면 null). 바뀔 때 굳기/깨지기 연출 시간을 여기서 읽는다.</summary>
        private StatusVisual _bodyStatus;
        private UnitHpBar _hpBar;
        private SharedShield _shield;
        private FaceBadge _face;
        private StatusBadgeRow _statuses;
        /// <summary>머리 위 표시(HP 바 → 상태 아이콘 줄)가 시작되는 높이(얼굴 위).</summary>
        private float _overheadHeight;
        private Color _teamColor;
        private Color _actedColor;
        private Renderer _ring;
        private MaterialPropertyBlock _ringBlock;
        private Color _ringColor;
        private Color _ringActedColor;
        /// <summary>Sync 가 정한 자리. 이동 연출 중에 Sync 가 왔으면 연출이 끝날 때 여기에 맞춘다(_targetSyncedDuringMove).</summary>
        private Vector3 _targetPosition;
        /// <summary>
        /// 지금 이동 연출을 시작한 뒤에 Sync 가 자리를 정했는지. 아니면 _targetPosition 은 연출 전 자리일 수 있어
        /// (덫에 걸리는 이동은 덫 칸에 닿을 때까지 Sync 를 미룬다) 연출이 끝나면 경로 끝에 둔다.
        /// </summary>
        private bool _targetSyncedDuringMove;

        public Unit Unit { get; private set; }

        /// <summary>몸체가 바라보는 방향(월드). 몸체 모델은 +z 를 앞으로 만든다.</summary>
        public Vector3 Forward => _body.transform.forward;

        /// <summary>피해 숫자의 기준 위치. 사망 처리로 코어의 Position 이 없어져도 현재 뷰 위치를 사용한다.</summary>
        public Vector3 DamageNumberPosition => transform.TransformPoint(Vector3.up * (_overheadHeight + 0.3f));

        /// <param name="face">얼굴 스프라이트. null 이면 얼굴 없이 캡슐과 라벨만 그린다.</param>
        /// <param name="faceMask">얼굴 마스크 모양. null 이면 원.</param>
        /// <param name="frameShape">얼굴 테두리 모양. null 이면 원.</param>
        /// <param name="statusVisuals">상태 이름/색/아이콘. null 이면 상태를 기본 색과 이름 글자로 그린다.</param>
        /// <param name="statusStyle">상태 배지 모양(UnitsView 인스펙터 값, 공유). null 이면 기본값.</param>
        /// <param name="bodyPrefab">캐릭터 모델 프리팹. null 이면 캡슐.</param>
        /// <param name="ringColor">발밑 고리 색(팀 색). ringActedColor 는 이번 턴 행동을 마쳤을 때의 색.</param>
        /// <param name="facingYaw">몸체가 바라볼 방향(도, 0 = +z). 모델 프리팹은 +z 를 앞으로 만든다.</param>
        public static UnitView Create(
            Transform parent, Unit unit, Color teamColor, Color actedColor, Color ringColor, Color ringActedColor, float facingYaw,
            Sprite face, Sprite faceMask = null, Sprite frameShape = null,
            StatusVisualCatalog statusVisuals = null, StatusBadgeStyle statusStyle = null, GameObject bodyPrefab = null)
        {
            var root = new GameObject($"Unit {unit.Id} {unit.Team} {unit.Stats.Base.Id}");
            root.transform.SetParent(parent, false);

            var view = root.AddComponent<UnitView>();
            view.Unit = unit;
            view._teamColor = teamColor;
            view._actedColor = actedColor;
            view._ringColor = ringColor;
            view._ringActedColor = ringActedColor;
            view._statusVisuals = statusVisuals;
            float scale = unit.IsSummon ? SummonScale : 1f;
            view._body = UnitBody.Create(root.transform, bodyPrefab, BodyHeight, BodyWidth, scale);
            view._bodyBaseRotation = view._body.transform.localRotation;
            view._decor = new GameObject("Decor").transform;
            view._decor.SetParent(root.transform, false);
            view.ApplyYaw(facingYaw);
            view.CreateTeamRing();
            view.CreateSharedShield(scale);
            view._pickBodyTop = BodyHeight * scale;
            float labelHeight = BodyHeight * scale + FaceGap;
            view._iconHeight = labelHeight + IconSize * 0.5f;

            if (face != null)
            {
                view._face = FaceBadge.Create(view._decor, face, teamColor, FaceSize * scale, FaceFrame, faceMask, frameShape);
                view._face.transform.localPosition = Vector3.up * (labelHeight + view._face.OuterSize * 0.5f);
                view._iconHeight = labelHeight + view._face.OuterSize * 0.5f;
                view._pickFaceHeight = view._iconHeight;
                view._pickFaceRadius = view._face.OuterSize * 0.5f;

                // 소환물(분신)은 소환자 얼굴을 옅게 쓴다.
                if (unit.IsSummon)
                    view._face.SetImageColor(new Color(1f, 1f, 1f, 0.6f));

                labelHeight += view._face.OuterSize + FaceGap;
            }

            // 아래부터 캡슐 → 얼굴 → HP 바 → 상태 아이콘 줄(상태가 있을 때만).
            view._overheadHeight = labelHeight;
            view._hpBar = UnitHpBar.Create(view._decor, HpBarWidth * scale, HpBarHeight);
            view._hpBar.transform.localPosition = Vector3.up * (labelHeight + HpBarHeight * 0.5f);
            view._statuses = StatusBadgeRow.Create(view._decor, statusVisuals, statusStyle);

            return view;
        }

        /// <summary>
        /// 소환물 모습을 소환자 캐릭터의 소환물 데이터로 바꾼다(분신 → 그림자 몸, 발밑 연기, 보라빛 얼굴).
        /// 기본 몸체 머티리얼이 있으면 팀 색 대신 그 머티리얼로 그린다(팀은 발밑 고리로 구분). 데이터가 없으면 그대로(옅은 팀 색).
        /// </summary>
        public void ApplySummonLook(CharacterVisual visual)
        {
            if (visual == null || visual.SummonBodyMaterial == null)
                return;

            _body.SetBaseMaterial(visual.SummonBodyMaterial);
            if (visual.SummonAura != null)
                Instantiate(visual.SummonAura, _decor, false).name = "Summon Aura";
            if (_face != null)
                _face.SetImageColor(SummonFaceTint);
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

        private void CreateTeamRing()
        {
            Material material = Resources.Load<Material>(TeamRingPath);
            if (material == null)
                return;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "Team Ring";
            Destroy(ring.GetComponent<Collider>()); // 클릭은 칸이 받는다
            ring.transform.SetParent(_decor, false);
            ring.transform.localPosition = Vector3.up * 0.015f;
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // 바닥에 눕힌다
            ring.transform.localScale = Vector3.one * TeamRingSize;
            _ring = ring.GetComponent<Renderer>();
            _ring.sharedMaterial = material;
            _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ring.receiveShadows = false;
            _ringBlock = new MaterialPropertyBlock();
            SetRingColor(_ringColor);
        }

        /// <summary>공용 실드 막을 몸에 붙인다(처음엔 숨김). 소환물은 몸 크기에 맞춰 줄인다. 프리팹이 없으면 막 없이 HP 바로만 실드를 보인다.</summary>
        private void CreateSharedShield(float scale)
        {
            SharedShield prefab = Resources.Load<SharedShield>(SharedShieldPath);
            if (prefab == null)
                return;

            _shield = Instantiate(prefab, _decor, false);
            _shield.name = "Shared Shield";
            _shield.transform.localScale = Vector3.one * scale;
        }

        private void SetRingColor(Color color)
        {
            if (_ring == null)
                return;

            _ringBlock.SetColor(ColorId, color);
            _ring.SetPropertyBlock(_ringBlock);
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
                StopMove();
                EndPortal();
                EndPortalWalk();
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            _targetPosition = coordinates.ToWorld(Unit.Position.Value);
            if (_movePath.Count > 0)
                _targetSyncedDuringMove = true;
            else if (!_portal && !_portalWalk)
                transform.localPosition = _targetPosition;

            bool acted = !Unit.HasCombatActionLeft;
            _body.SetTint(acted ? _actedColor : _teamColor);
            if (_portalCopy != null)
                _portalCopy.SetTint(acted ? _actedColor : _teamColor);
            SetRingColor(acted ? _ringActedColor : _ringColor);
            SyncBodyMaterial();
            if (_face != null)
                _face.SetDimmed(acted);

            _statuses.Sync(Unit.Statuses);
            _body.SyncInstalled(Unit.IsInstalled);
            _hpBar.Set(Unit.Stats.CurrentHp, Unit.Stats.MaxHp, Unit.Stats.Shield);
            if (_shield != null)
                _shield.Set(Unit.Stats.Shield > 0);
            _statuses.transform.localPosition = Vector3.up * (_overheadHeight + _hpBar.Height + FaceGap * 0.5f + _statuses.BadgeSize * 0.5f);
        }

        /// <summary>몸체가 쥔 무기의 궤적(WeaponTrail)을 seconds 초 동안 끄고 남은 궤적을 지운다(돌진 등 몸 전체가 빠르게 움직일 때).</summary>
        public void SuppressWeaponTrails(float seconds)
        {
            foreach (WeaponTrail trail in GetComponentsInChildren<WeaponTrail>())
                trail.Suppress(seconds);
        }

        private void Update()
        {
            UpdateTurn();

            if (_portalWalk)
            {
                UpdatePortalWalk();
                return;
            }

            if (_portal)
            {
                UpdatePortal();
                return;
            }

            UpdateMove();
        }

        /// <summary>기본 공격이 맞는 칸(윗면 중심, 월드)을 몸체 부품(바늘 비행 등)에 넘긴다. 공격 모션 전에 호출한다.</summary>
        public void AimAttack(Vector3 target)
        {
            _body.AimAttack(target);
        }

        /// <summary>몸체 동작 애니메이션(공격, 스킬)을 재생한다. 애니메이션 없는 몸체는 무시.</summary>
        public void PlayAction(UnitAction action)
        {
            _body.PlayAction(action);
            if (_portalCopy != null)
                _portalCopy.PlayAction(action);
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
        /// 상태 머티리얼끼리 바뀌면 바로 바꾼다.
        /// </summary>
        private void SyncBodyMaterial()
        {
            StatusVisual next = FindBodyStatus();
            if (next == _bodyStatus)
                return;

            if (_bodyStatus == null)
                _body.PetrifyTo(next.BodyMaterial, next.BodyApplyTime);
            else if (next == null)
                _body.ShatterFrom(_bodyStatus.BodyMaterial, _bodyStatus.BodyRemoveTime);
            else
                _body.PetrifyTo(next.BodyMaterial, 0f);

            _bodyStatus = next;
        }

        /// <summary>걸린 상태 중 몸체 머티리얼이 지정된 첫 상태(먼저 걸린 상태 우선). 없으면 null(원래 머티리얼).</summary>
        private StatusVisual FindBodyStatus()
        {
            if (_statusVisuals == null)
                return null;

            foreach (StatusEffect status in Unit.Statuses)
            {
                StatusVisual visual = _statusVisuals.Find(status.Definition.Id);
                if (visual != null && visual.BodyMaterial != null)
                    return visual;
            }

            return null;
        }
    }
}
