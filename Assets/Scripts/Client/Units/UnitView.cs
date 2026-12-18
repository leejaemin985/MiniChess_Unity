using System.Collections;
using System.Collections.Generic;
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
    /// </summary>
    public class UnitView : MonoBehaviour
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
        /// <summary>
        /// 탭으로 유닛을 고르는 몸통 원기둥의 반지름(월드 단위). 실제 캐릭터 실루엣에 맞춰 가늘게 잡는다
        /// (두꺼우면 비스듬한 시점에서 뒤 칸을 많이 가린다).
        /// </summary>
        private const float PickRadius = 0.25f;
        /// <summary>머리 위 HP 바 크기(월드 단위).</summary>
        private const float HpBarWidth = 0.42f;
        private const float HpBarHeight = 0.06f;
        /// <summary>행동 아이콘 한 변 길이(월드 단위)와 등장/사라짐 시간.</summary>
        private const float IconSize = 0.55f;
        private const float IconPopTime = 0.12f;
        private const float IconFadeTime = 0.15f;
        /// <summary>관문 이동에서 가라앉는 깊이(몸 높이보다 조금 깊게)와 가장 작아지는 크기.</summary>
        private const float PortalDepth = 1.2f;
        private const float PortalMinScale = 0.35f;
        /// <summary>몸체가 새 방향으로 도는 시간(초). 짧은 쪽으로 감속하며 돈다.</summary>
        private const float TurnTime = 0.15f;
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
        /// <summary>탭 판정: 몸통 원기둥 높이(몸 꼭대기), 머리 위 얼굴 구의 중심 높이와 반지름(얼굴이 없으면 반지름 0).</summary>
        private float _pickBodyTop;
        private float _pickFaceHeight;
        private float _pickFaceRadius;
        private Transform _iconRoot;
        private SpriteRenderer _icon;
        private Coroutine _iconRoutine;
        /// <summary>행동 아이콘을 띄울 높이(얼굴 중심, 얼굴이 없으면 캡슐 위).</summary>
        private float _iconHeight;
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
        /// <summary>이동 연출 경로(지금 자리 → 거치는 칸들). 비어 있으면 이동 중이 아니다(Sync 가 바로 옮긴다).</summary>
        private readonly List<Vector3> _movePath = new List<Vector3>();
        private float _moveStart;
        private float _moveDuration;
        /// <summary>경로 전체에 감속을 거는지(돌진). 아니면 일정한 속도로 칸을 지난다.</summary>
        private bool _moveEaseOut;
        /// <summary>대시 이동인지(BeginDashMove: 구간마다 그 방향으로 틀고 대시 자세)와 마지막으로 튼 구간(-1 = 아직).</summary>
        private bool _moveDash;
        private int _moveSegment;
        /// <summary>몸체 모델의 원래 회전(프리팹). 방향(yaw)은 그 위에 곱한다.</summary>
        private Quaternion _bodyBaseRotation;
        /// <summary>몸체가 보는 방향(도, 0 = +z)과 도는 중인 구간(시작 → 목표, 시작 시각).</summary>
        private float _yaw;
        private float _turnFrom;
        private float _turnTo;
        private float _turnStart;
        private bool _turning;
        /// <summary>관문 이동 중인지(출발 칸으로 가라앉았다가 도착 칸에서 솟아오름). 이동 중이면 Sync 가 자리를 바로 옮기지 않는다.</summary>
        private bool _portal;
        private Vector3 _portalFrom;
        private Vector3 _portalTo;
        private float _portalStart;
        private float _portalSink;
        private float _portalRise;
        /// <summary>
        /// 실 관문을 걸어서 지나는 중인지(BeginPortalWalk). 이 뷰는 출구 뒤에서 도착 칸까지 걷고, 출발 쪽에는 몸체 사본(_portalCopy)이 입구로 걸어 들어간다.
        /// 지나는 중이면 Sync 가 자리를 바로 옮기지 않는다.
        /// </summary>
        private bool _portalWalk;
        private Vector3 _walkFrom;
        private Vector3 _walkDirection;
        private float _walkDistance;
        private float _walkSpeed;
        private float _walkStart;
        /// <summary>관문을 걷는 동안 쓰는 대시 자세 속도(들어감/빠짐)와 대시 자세를 켰는지(걷기 시작에 켠다).</summary>
        private float _walkPoseIn;
        private float _walkPoseOut;
        private bool _walkDashing;
        private UnitBody _portalCopy;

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

        /// <summary>
        /// 화면 탭의 레이가 이 유닛에 맞는지. 맞으면 레이 위 거리.
        /// 판정은 실제 몸(발밑부터 몸 꼭대기까지의 가는 세로 원기둥)과 머리 위 얼굴(작은 구)만이다. 그 사이 간격, HP 바, 상태 아이콘은 판정이 없다.
        /// 콜라이더 없이 계산하므로 비스듬한 시점에서 상반신/얼굴을 눌러도 그 뒤 칸이 아니라 이 유닛을 고른다. 숨긴 유닛은 맞지 않는다.
        /// </summary>
        public bool TryPick(Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            if (!gameObject.activeInHierarchy)
                return false;

            Vector3 foot = transform.position;
            if (_pickFaceRadius > 0f)
            {
                // 얼굴 구: 레이 위에서 구 중심에 가장 가까운 점이 반지름 안이면 맞음(앞쪽 교차 거리).
                Vector3 toFace = foot + Vector3.up * _pickFaceHeight - ray.origin;
                float along = Vector3.Dot(toFace, ray.direction);
                float squared = toFace.sqrMagnitude - along * along;
                float radius = _pickFaceRadius * _pickFaceRadius;
                if (along >= 0f && squared <= radius)
                    distance = along - Mathf.Sqrt(radius - squared);
            }

            float top = foot.y + _pickBodyTop;
            Vector2 origin = new Vector2(ray.origin.x - foot.x, ray.origin.z - foot.z);
            Vector2 direction = new Vector2(ray.direction.x, ray.direction.z);

            // 옆면: 수평으로 축에서 PickRadius 거리가 되는 지점 중 앞쪽, 그 높이가 몸통 안이면 맞음.
            float a = Vector2.Dot(direction, direction);
            float b = 2f * Vector2.Dot(origin, direction);
            float c = Vector2.Dot(origin, origin) - PickRadius * PickRadius;
            float discriminant = b * b - 4f * a * c;
            if (a > 1e-6f && discriminant >= 0f)
            {
                float enter = (-b - Mathf.Sqrt(discriminant)) / (2f * a);
                float y = ray.origin.y + ray.direction.y * enter;
                if (enter >= 0f && enter < distance && y >= foot.y && y <= top)
                    distance = enter;
            }

            // 윗면: 위에서 내려다보면 몸 꼭대기 원판으로 들어온다.
            if (Mathf.Abs(ray.direction.y) > 1e-6f)
            {
                float enter = (top - ray.origin.y) / ray.direction.y;
                Vector2 hit = origin + direction * enter;
                if (enter >= 0f && enter < distance && hit.sqrMagnitude <= PickRadius * PickRadius)
                    distance = enter;
            }

            return !float.IsPositiveInfinity(distance);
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

        /// <summary>
        /// 지금 자리에서 cells(거치는 칸들의 월드 위치, 마지막이 도착 칸)를 차례로 지나 duration 초 동안 옮긴다. Sync 전에 호출한다.
        /// easeOut 이면 경로 전체에 감속을 건다(돌진, 밀려남), 아니면 일정한 속도로 지난다(일반 이동).
        /// delay 초 동안은 제자리에 있다가 출발한다(밀려남을 타격 시점에 맞출 때).
        /// 끝나면 그동안 Sync 가 정한 자리에, Sync 가 없었으면 경로 끝(마지막 칸)에 둔다. 이 연출 없이 Sync 하면 바로 옮겨진다(워프 등).
        /// </summary>
        public void BeginMove(IReadOnlyList<Vector3> cells, float duration, bool easeOut, float delay = 0f)
        {
            if (!gameObject.activeInHierarchy || duration <= 0f || cells == null || cells.Count == 0)
                return;

            StopMove();
            _targetSyncedDuringMove = false;
            _movePath.Add(transform.localPosition);
            _movePath.AddRange(cells);
            _moveStart = Time.time + delay;
            _moveDuration = duration;
            _moveEaseOut = easeOut;
        }

        /// <summary>
        /// BeginMove 처럼 옮기되(지연 없음), 경로 구간마다 그 방향으로 몸을 틀고(TurnTime 감속) 가는 동안 대시 자세(UnitBody.BeginDash)를 poseIn 속도로 켠다.
        /// 도착하거나 이동이 끊기면 대시 자세를 poseOut 속도로 풀고, 몸 방향은 마지막 구간 방향을 유지한다(일반 이동, 돌진).
        /// </summary>
        public void BeginDashMove(IReadOnlyList<Vector3> cells, float duration, bool easeOut, float poseIn, float poseOut)
        {
            BeginMove(cells, duration, easeOut);
            if (_movePath.Count < 2)
                return;

            _moveDash = true;
            _moveSegment = -1;
            _body.BeginDash(poseIn, poseOut);
        }

        /// <summary>진행 중인 이동 연출을 멈추고(경로 비움) 대시 자세를 푼다. 자리는 그대로 둔다.</summary>
        private void StopMove()
        {
            _movePath.Clear();
            if (_moveDash)
                _body.EndDash();
            _moveDash = false;
        }

        /// <summary>
        /// 진행 중인 이동 연출(BeginMove)이 point(BeginMove 에 넘긴 칸 위치)에 닿기까지 남은 시간(초). 이미 지났으면 0.
        /// 이동 중이 아니거나 경로에 없는 칸이면 null. 칸마다 같은 시간을 나눠 쓰고 감속(easeOut)도 BeginMove 와 같게 계산한다.
        /// </summary>
        public float? GetArrivalDelay(Vector3 point)
        {
            if (_portal || _portalWalk || _movePath.Count < 2)
                return null;

            for (int i = 1; i < _movePath.Count; i++)
            {
                if ((_movePath[i] - point).sqrMagnitude > 1e-4f)
                    continue;

                float progress = i / (float)(_movePath.Count - 1);
                float t = _moveEaseOut ? 1f - Mathf.Sqrt(1f - progress) : progress;
                return Mathf.Max(0f, _moveStart + t * _moveDuration - Time.time);
            }

            return null;
        }

        /// <summary>
        /// 몸체를 worldPoint(대상 칸 중심 등) 쪽으로 돌린다(TurnTime 동안 짧은 쪽으로 감속). 돈 방향은 다음에 돌 때까지 유지한다.
        /// 거의 같은 자리(자기 칸)면 돌지 않는다.
        /// </summary>
        public void FaceTowards(Vector3 worldPoint)
        {
            TurnToDirection(transform.InverseTransformDirection(worldPoint - transform.position));
        }

        /// <summary>localDirection(이 오브젝트 기준, 수평 성분만 씀) 쪽으로 돌기 시작한다. 길이가 거의 0 이면 무시.</summary>
        private void TurnToDirection(Vector3 localDirection)
        {
            localDirection.y = 0f;
            if (localDirection.sqrMagnitude < 0.0001f)
                return;

            float target = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;
            _turnFrom = _yaw;
            _turnTo = _yaw + Mathf.DeltaAngle(_yaw, target);
            _turnStart = Time.time;
            _turning = true;
        }

        private void UpdateTurn()
        {
            if (!_turning)
                return;

            float t = Mathf.Clamp01((Time.time - _turnStart) / TurnTime);
            ApplyYaw(Mathf.Lerp(_turnFrom, _turnTo, 1f - (1f - t) * (1f - t)));
            if (t >= 1f)
                _turning = false;
        }

        private void ApplyYaw(float yaw)
        {
            _yaw = yaw;
            _body.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * _bodyBaseRotation;
            if (_portalCopy != null)
                _portalCopy.transform.localRotation = _body.transform.localRotation;
        }

        /// <summary>몸체가 쥔 무기의 궤적(WeaponTrail)을 seconds 초 동안 끄고 남은 궤적을 지운다(돌진 등 몸 전체가 빠르게 움직일 때).</summary>
        public void SuppressWeaponTrails(float seconds)
        {
            foreach (WeaponTrail trail in GetComponentsInChildren<WeaponTrail>())
                trail.Suppress(seconds);
        }

        /// <summary>
        /// 관문 이동: delay 초 뒤 sinkTime 동안 from 칸 아래로 작아지며 가라앉고, riseTime 동안 to 칸에서 커지며 솟아오른다(실 관문 등). Sync 전에 호출한다.
        /// 위치는 BeginMove 와 같은 좌표(칸 윗면 중심). 끝나면 Sync 가 정한 자리에 맞춘다.
        /// </summary>
        public void BeginPortal(Vector3 from, Vector3 to, float delay, float sinkTime, float riseTime)
        {
            if (!gameObject.activeInHierarchy)
                return;

            StopMove();
            _portal = true;
            _portalFrom = from;
            _portalTo = to;
            _portalStart = Time.time + delay;
            _portalSink = Mathf.Max(0.01f, sinkTime);
            _portalRise = Mathf.Max(0.01f, riseTime);
            transform.localPosition = from;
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

            if (_movePath.Count == 0)
                return;

            float t = Mathf.Clamp01((Time.time - _moveStart) / _moveDuration);
            if (_moveEaseOut)
                t = 1f - (1f - t) * (1f - t);

            if (t >= 1f || Mathf.Approximately(_moveDuration, 0f))
            {
                // 이동 중에 상태 반영(Sync)이 왔으면 그 자리(이동 중 재동기화로 바뀌었을 수 있다), 아니면 경로 끝(= 도착 칸)에 둔다.
                // Sync 가 도착과 같은 프레임이거나 조금 늦어도 출발 칸으로 튀지 않게 한다.
                transform.localPosition = _targetSyncedDuringMove ? _targetPosition : _movePath[_movePath.Count - 1];
                StopMove();
                return;
            }

            // 경로 구간마다 같은 시간을 나눠 쓴다(칸 하나 = 구간 하나).
            float scaled = t * (_movePath.Count - 1);
            int segment = Mathf.Min((int)scaled, _movePath.Count - 2);
            if (_moveDash && segment != _moveSegment)
            {
                // 새 구간에 들어서면 그 구간 방향으로 튼다(경로는 부모 기준 위치).
                _moveSegment = segment;
                Vector3 step = _movePath[segment + 1] - _movePath[segment];
                if (transform.parent != null)
                    step = transform.parent.TransformDirection(step);
                TurnToDirection(transform.InverseTransformDirection(step));
            }
            transform.localPosition = Vector3.Lerp(_movePath[segment], _movePath[segment + 1], scaled - segment);
        }

        private void UpdatePortal()
        {
            float elapsed = Time.time - _portalStart;
            if (elapsed >= _portalSink + _portalRise)
            {
                EndPortal();
                transform.localPosition = _targetPosition;
                return;
            }

            // under: 0 = 제자리, 1 = 바닥 아래로 다 들어감.
            bool rising = elapsed >= _portalSink;
            float t = rising ? 1f - (elapsed - _portalSink) / _portalRise : Mathf.Clamp01(elapsed / _portalSink);
            float under = t * t;
            transform.localPosition = (rising ? _portalTo : _portalFrom) + Vector3.down * (PortalDepth * under);
            transform.localScale = Vector3.one * Mathf.Lerp(1f, PortalMinScale, under);
        }

        private void EndPortal()
        {
            _portal = false;
            transform.localScale = Vector3.one;
        }

        /// <summary>
        /// 실 관문을 걸어서 지난다(ThreadPortalEffect). from/to 는 출발/도착 칸 윗면 중심, entry/exit 는 입구/출구 문 중심(월드). Sync 전에 호출한다.
        ///   - 이 뷰(실제 유닛)는 바로 출구 뒤(from + 입구 → 출구)로 옮겨 출구 뒤쪽이 지워진 채 서고, 출발 자리에는 같은 모습의 몸체 사본을 두어 입구 너머가 지워지게 한다.
        ///     사본은 이 뷰의 자식이라 이 뷰와 같이 움직인다(입구 → 출구만큼 떨어진 자리). 화면에서는 출발 자리의 유닛이 그대로 입구로 걸어 들어가고 출구에서 걸어 나온다.
        ///   - 몸체는 이동 방향으로 돌고 도착한 뒤에도 그 방향을 유지한다. 몸체 말고 붙는 표시(Decor)는 지나는 동안 숨긴다.
        ///   - delay 초 뒤 speed(m/초)로 걸어(일반 이동처럼 대시 자세, poseIn/poseOut, 사본도 같이) 도착 칸에 닿으면 사본을 지우고 자르기를 끄고 표시를 다시 보인다.
        /// 문에 닿는 몸 자리는 glowColor 로 glowWidth 폭만큼 빛난다.
        /// </summary>
        public void BeginPortalWalk(Vector3 from, Vector3 to, Vector3 entry, Vector3 exit, float delay, float speed, Color glowColor, float glowWidth, float poseIn, float poseOut)
        {
            if (!gameObject.activeInHierarchy)
                return;

            EndPortal();
            EndPortalWalk();
            StopMove();

            Vector3 direction = to - from;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
                return;
            direction.Normalize();

            Vector3 offset = exit - entry;
            _walkFrom = from + offset;
            _walkDirection = direction;
            _walkDistance = Mathf.Max(0f, Vector3.Dot(to - _walkFrom, direction));
            _walkSpeed = Mathf.Max(0.01f, speed);
            _walkStart = Time.time + delay;
            _walkPoseIn = poseIn;
            _walkPoseOut = poseOut;

            // 사본은 옮기기 전(출발 자리)에 만들어 실 모양까지 그대로 가져오고, 이 뷰가 출구 뒤로 옮겨진 뒤에도 출발 자리에 남게 되돌린다.
            // 이 뷰의 실은 월드 좌표라 함께 옮겨야 출발 자리에서 끌려오지 않는다.
            _portalCopy = _body.CreateCopy(transform);
            transform.localPosition = _walkFrom;
            _portalCopy.transform.localPosition = _body.transform.localPosition - transform.InverseTransformVector(offset);
            _body.ShiftWorldState(offset);
            _portalCopy.BeginPlaneClip(direction, entry, glowColor, glowWidth);
            _body.BeginPlaneClip(-direction, exit, glowColor, glowWidth);
            _decor.gameObject.SetActive(false);
            TurnToDirection(transform.InverseTransformDirection(direction));
            _portalWalk = true;
        }

        private void UpdatePortalWalk()
        {
            if (!_walkDashing && Time.time >= _walkStart)
            {
                _walkDashing = true;
                _body.BeginDash(_walkPoseIn, _walkPoseOut);
                if (_portalCopy != null)
                    _portalCopy.BeginDash(_walkPoseIn, _walkPoseOut);
            }

            float walked = Mathf.Max(0f, Time.time - _walkStart) * _walkSpeed;
            if (walked >= _walkDistance)
            {
                EndPortalWalk();
                transform.localPosition = _targetPosition;
                return;
            }

            transform.localPosition = _walkFrom + _walkDirection * walked;
        }

        /// <summary>관문 지나기를 끝낸다: 사본을 지우고 자르기를 끄고 붙는 표시를 다시 보인다. 지나는 중이 아니면 아무것도 하지 않는다.</summary>
        private void EndPortalWalk()
        {
            if (!_portalWalk)
                return;

            _portalWalk = false;
            if (_walkDashing)
                _body.EndDash();
            _walkDashing = false;
            if (_portalCopy != null)
                Destroy(_portalCopy.gameObject);
            _portalCopy = null;
            _body.EndPlaneClip();
            _decor.gameObject.SetActive(true);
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
        /// 행동 아이콘(기본 공격 등)을 얼굴 위에 duration 초 동안 띄운다. 커지며 나타나고 끝에 흐려진다.
        /// 이미 떠 있으면 처음부터 다시 보여준다.
        /// </summary>
        public void ShowActionIcon(Sprite icon, float duration)
        {
            if (icon == null || !gameObject.activeInHierarchy)
                return;

            if (_icon == null)
                CreateIcon();

            _icon.sprite = icon;
            float width = icon.bounds.size.x;
            _icon.transform.localScale = Vector3.one * (width > 0f ? IconSize / width : IconSize);

            if (_iconRoutine != null)
                StopCoroutine(_iconRoutine);
            _iconRoutine = StartCoroutine(IconRoutine(duration));
        }

        private IEnumerator IconRoutine(float duration)
        {
            _iconRoot.gameObject.SetActive(true);

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float pop = Mathf.Clamp01(t / IconPopTime);
                _iconRoot.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, 1f - (1f - pop) * (1f - pop));

                float remaining = duration - t;
                _icon.color = new Color(1f, 1f, 1f, remaining < IconFadeTime ? remaining / IconFadeTime : 1f);
                yield return null;
            }

            _iconRoot.gameObject.SetActive(false);
            _iconRoutine = null;
        }

        private void CreateIcon()
        {
            var root = new GameObject("ActionIcon");
            root.transform.SetParent(_decor, false);
            root.transform.localPosition = Vector3.up * _iconHeight;
            root.AddComponent<Billboard>();
            _iconRoot = root.transform;

            var image = new GameObject("Icon");
            image.transform.SetParent(_iconRoot, false);
            // 얼굴보다 카메라 쪽으로 살짝 앞에, 정렬 순서도 위로 둔다.
            image.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            _icon = image.AddComponent<SpriteRenderer>();
            _icon.sortingOrder = 10;

            root.SetActive(false);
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
