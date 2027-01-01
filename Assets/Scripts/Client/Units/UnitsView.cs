using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 경기의 모든 유닛 뷰를 Unit.Id 기준으로 관리한다.
    /// 경기 중에 생기는 유닛(분신 등 소환물)은 Sync 때 뷰를 새로 만든다.
    /// 부분 파일: 이동, 워프, 실 관문 걷기 연출은 UnitsView.Move, 연속 베기 순간이동 연출은 UnitsView.ChainBlink, 전투 시작 스폰은 UnitsView.Spawn.
    /// </summary>
    public partial class UnitsView : MonoBehaviour
    {
        [SerializeField] private Color player1Color = new Color(0.25f, 0.45f, 0.95f);
        [SerializeField] private Color player2Color = new Color(0.9f, 0.3f, 0.25f);
        [SerializeField, Range(0f, 1f)] private float actedDarken = 0.55f;
        [SerializeField, Range(0f, 1f)] private float summonLighten = 0.45f;

        private readonly Dictionary<int, UnitView> _views = new Dictionary<int, UnitView>();
        private BoardCoordinates _coordinates;
        private GameState _state;
        private BattleCharacterCatalog _visuals;
        private StatusVisualCatalog _statusVisuals;
        private StatusEffectCatalog _statusEffects;
        private SharedShield _sharedShield;
        /// <summary>팀마다 몸체가 바라볼 방향(도). 비어 있으면 0(+z).</summary>
        private System.Func<Team, float> _facingYaw;
        /// <summary>몸 크기 배율(GameOptions.UnitScale)과, 지금 뷰들을 만들 때 쓴 값.</summary>
        private System.Func<float> _unitScale;
        private float _builtScale = 1f;

        [Tooltip("유닛 머리 위 상태 배지 모양. 플레이 중에 바꾸면 바로 반영된다.")]
        [SerializeField] private StatusBadgeStyle statusBadge = new StatusBadgeStyle();

        [Tooltip("일반 이동에서 칸 하나를 지나는 시간(초).")]
        [SerializeField, Min(0f)] private float moveCellDuration = 0.16f;
        [Tooltip("돌진 전체에 걸리는 시간(초, 칸 수와 무관). 돌진 경로 이펙트(PathEffect)도 이 시간을 받는다.")]
        [SerializeField, Min(0f)] private float dashDuration = 0.25f;
        [Tooltip("밀려남/당겨짐에서 칸 하나를 지나는 시간(초). 감속하며 미끄러진다. 밀기 이펙트(자리 교정의 기둥)도 이 값을 쓴다.")]
        [SerializeField, Min(0f)] private float knockbackCellDuration = 0.1f;
        [Tooltip("밀려남/당겨짐이 출발하기 전 기다리는 시간(초). 스킬 이펙트가 닿는 시간을 모를 때(타격 이펙트뿐인 심판 등) 쓴다.\n" +
                 "투사체(충격탄)나 밀기 이펙트(자리 교정)가 있으면 그것이 닿는 시간에 출발한다(BattlePresenter → PlayMove).")]
        [SerializeField, Min(0f)] private float knockbackDelay = 0.15f;
        [Tooltip("일반 이동/돌진에서 대시 자세(AC_Unit 의 Dash 레이어)로 들어가는 속도. 클수록 빨리 대시 자세가 된다.")]
        [SerializeField, Min(0.01f)] private float dashPoseIn = 24f;
        [Tooltip("도착한 뒤 대시 자세에서 빠져나오는 속도. 클수록 빨리 기본 자세로 돌아온다.")]
        [SerializeField, Min(0.01f)] private float dashPoseOut = 12.8f;
        [Tooltip("연속 베기 순간이동 연출 타이밍.")]
        [SerializeField] private ChainBlinkTiming chainBlink = new ChainBlinkTiming();
        [Tooltip("동작 동안 무기 궤적을 끌 때 클립 길이에 더하는 시간(초). 동작으로 들어가는 전환(AC_Unit 0.1)과 끝나고 대기로 돌아가는 전환(0.18) 동안의 휘두름까지 끈다.")]
        [SerializeField, Min(0f)] private float actionTrailMargin = 0.35f;

        /// <summary>방금 소환되어 뷰를 만들 때 솟아오르는 연출을 할 소환물 Id 와 솟기 시작하는 시간(ExpectSummon, null 이면 캐릭터 데이터의 등장 지연).</summary>
        private readonly Dictionary<int, float?> _appearing = new Dictionary<int, float?>();

        /// <summary>밀려남/당겨짐에서 칸 하나를 지나는 시간(초). 밀기 이펙트가 기둥을 세우는 간격도 이것을 쓴다.</summary>
        public float KnockbackCellDuration => knockbackCellDuration;

        /// <summary>돌진 전체에 걸리는 시간(초, 칸 수와 무관). 돌진 경로 이펙트(PathEffect)의 머리도 이 시간에 도착 칸에 닿는다.</summary>
        public float DashDuration => dashDuration;

        /// <summary>유닛 몸체를 worldPoint(대상 칸 중심 등) 쪽으로 부드럽게 돌린다(시전 방향). 뷰가 없거나 자기 자리면 무시.</summary>
        public void FaceTowards(int unitId, Vector3 worldPoint)
        {
            if (TryGetView(unitId, out UnitView view))
                view.FaceTowards(worldPoint);
        }

        /// <summary>기본 공격이 맞는 칸(윗면 중심, 월드)을 유닛 몸체 부품(재봉사 바늘 비행 등)에 넘긴다. 공격 모션 전에 호출한다. 뷰가 없으면 무시.</summary>
        public void AimAttack(int unitId, Vector3 target)
        {
            if (TryGetView(unitId, out UnitView view))
                view.AimAttack(target);
        }

        /// <summary>유닛 동작 클립에서 eventName 이벤트의 시간(초). 뷰, 애니메이션, 이벤트 중 하나라도 없으면 null.</summary>
        public float? GetEventTime(int unitId, UnitAction action, string eventName)
        {
            return TryGetView(unitId, out UnitView view) ? view.GetEventTime(action, eventName) : null;
        }

        /// <summary>유닛 동작 클립 길이(초). 뷰나 애니메이션이 없으면 0.</summary>
        public float GetActionLength(int unitId, UnitAction action)
        {
            return TryGetView(unitId, out UnitView view) ? view.GetActionLength(action) : 0f;
        }

        /// <summary>
        /// 곧 Sync 에서 뷰가 만들어질 소환물. 그 뷰는 바닥에서 솟아오른다. Sync 전에 호출한다.
        /// appearDelay: 솟기 시작하는 시간(초, 소환 이펙트가 소환 칸에 닿는 시간). null 이면 소환자 캐릭터 데이터의 등장 지연(SummonAppearDelay).
        /// </summary>
        public void ExpectSummon(int summonId, float? appearDelay = null)
        {
            _appearing[summonId] = appearDelay;
        }

        /// <summary>소환물의 소환물 데이터(자기 캐릭터 데이터에 없으면 소환자 캐릭터 것). 소환물이 아니거나 없으면 null.</summary>
        public CharacterBattleVisual FindSummonVisual(Unit unit)
        {
            if (_visuals == null || unit == null || !unit.IsSummon)
                return null;

            CharacterBattleVisual own = _visuals.Find(unit.Stats.Base.Id);
            if (own != null && own.SummonBodyMaterial != null)
                return own;

            return unit.SummonOwner != null ? _visuals.Find(unit.SummonOwner.Stats.Base.Id) : null;
        }

        /// <summary>소환자(ownerId)의 캐릭터 데이터 중 소환물 데이터가 있는 것. 없으면 null. 소환물 뷰가 아직 없을 때(소환 순간) 쓴다.</summary>
        public CharacterBattleVisual FindSummonVisualByOwner(int ownerId)
        {
            if (_visuals == null || !TryGetView(ownerId, out UnitView owner))
                return null;

            CharacterBattleVisual visual = _visuals.Find(owner.Unit.Stats.Base.Id);
            return visual != null && visual.SummonBodyMaterial != null ? visual : null;
        }

        /// <param name="visuals">캐릭터 몸체와 얼굴 데이터(전투 자원). null 이면 얼굴 없이 캡슐로 그린다.</param>
        /// <param name="statusVisuals">상태 이름/색/아이콘(유닛 머리 위 상태 아이콘). null 이면 기본 색과 이름 글자로 그린다.</param>
        /// <param name="statusEffects">상태에 걸린 동안의 몸체 재질. null 이면 몸체를 바꾸지 않는다.</param>
        /// <param name="sharedShield">실드가 있는 동안 유닛을 감싸는 공용 막. null 이면 막 없이 HP 바로만 실드를 보인다.</param>
        /// <param name="unitScale">몸 크기 배율. 유닛 뷰를 만들 때 읽는다.</param>
        /// <param name="facingYaw">팀마다 몸체가 바라볼 방향(도, 상대 진영 쪽). null 이면 모두 +z.</param>
        public void Build(
            GameState state, BoardCoordinates coordinates, BattleCharacterCatalog visuals, StatusVisualCatalog statusVisuals,
            StatusEffectCatalog statusEffects, SharedShield sharedShield, System.Func<float> unitScale, System.Func<Team, float> facingYaw = null)
        {
            Clear();
            _coordinates = coordinates;
            _state = state;
            _visuals = visuals;
            _statusVisuals = statusVisuals;
            _statusEffects = statusEffects;
            _sharedShield = sharedShield;
            _unitScale = unitScale;
            _builtScale = unitScale();
            _facingYaw = facingYaw;

            Sync();
        }

        /// <summary>모든 유닛 뷰를 현재 코어 상태로 맞춘다. 뷰가 없는 유닛(새 소환물)은 뷰를 만든다. 숨겨 둘 유닛의 몸체를 아직 받는 중이면 다음으로 미룬다.</summary>
        public void Sync()
        {
            if (_state == null)
                return;

            foreach (Unit unit in _state.AllUnits())
            {
                if (!_views.ContainsKey(unit.Id) && !IsWaitingForBody(unit))
                    _views[unit.Id] = CreateView(unit);
            }

            foreach (UnitView view in _views.Values)
                view.Sync(_coordinates);
        }

        /// <summary>
        /// 같은 경기를 새로 만든 상태(온라인: 서버 스냅샷으로 복원)로 바꾼다. 같은 Id 의 뷰는 그대로 두고 새 유닛을 가리키게 하며,
        /// 새 상태에 없는 유닛(사망해 스냅샷에서 빠짐)의 뷰는 지운다.
        /// </summary>
        public void Rebind(GameState state)
        {
            _state = state;
            var units = new Dictionary<int, Unit>();
            foreach (Unit unit in state.AllUnits())
                units[unit.Id] = unit;

            foreach (int id in new List<int>(_views.Keys))
            {
                if (units.TryGetValue(id, out Unit unit))
                {
                    _views[id].Rebind(unit);
                    continue;
                }

                if (_views[id] != null)
                    Destroy(_views[id].gameObject);
                _views.Remove(id);
            }

            Sync();
        }

#if UNITY_EDITOR
        /// <summary>플레이 중 인스펙터에서 상태 배지 모양을 바꾸면 바로 다시 그린다.</summary>
        private void OnValidate()
        {
            if (Application.isPlaying)
                Sync();
        }

        /// <summary>플레이 중에 몸 크기 배율을 바꾸면 유닛 뷰를 새 크기로 다시 만든다.</summary>
        private void Update()
        {
            if (_state == null || Mathf.Approximately(_unitScale(), _builtScale))
                return;

            GameState state = _state;
            Clear();
            _state = state;
            _builtScale = _unitScale();
            Sync();
        }
#endif

        public Color GetTeamColor(Team team)
        {
            return team == Team.Player1 ? player1Color : player2Color;
        }

        /// <summary>유닛 위에 행동 아이콘을 잠깐 띄운다. 뷰가 없거나 아이콘이 없으면 무시.</summary>
        public void ShowActionIcon(Unit unit, Sprite icon, float duration)
        {
            if (unit != null && icon != null && _views.TryGetValue(unit.Id, out UnitView view))
                view.ShowActionIcon(icon, duration);
        }

        /// <summary>유닛 몸체의 동작 애니메이션(공격, 스킬)을 재생한다. 뷰가 없으면 무시.</summary>
        public void PlayAction(int unitId, UnitAction action)
        {
            if (TryGetView(unitId, out UnitView view))
                view.PlayAction(action);
        }

        /// <summary>유닛 캐릭터가 동작 클립을 바꿔 끼웠는지(막기 반응 등). 뷰가 없으면 false.</summary>
        public bool HasAction(int unitId, UnitAction action)
        {
            return TryGetView(unitId, out UnitView view) && view.HasAction(action);
        }

        /// <summary>유닛 동작 클립의 타격 시점(초, Hit 이벤트). 뷰, 애니메이션, Hit 이벤트 중 하나라도 없으면 null.</summary>
        public float? GetHitTime(int unitId, UnitAction action)
        {
            return TryGetView(unitId, out UnitView view) ? view.GetHitTime(action) : null;
        }

        /// <summary>유닛의 무기 궤적을 동작(action)이 대기로 돌아갈 때까지(클립 길이 + 전환 여유, 최소 돌진 시간) 끈다. 돌진 스킬처럼 이동과 모션이 함께일 때 쓴다.</summary>
        public void SuppressWeaponTrails(int unitId, UnitAction action)
        {
            if (TryGetView(unitId, out UnitView view))
                view.SuppressWeaponTrails(Mathf.Max(dashDuration, view.GetActionLength(action) + actionTrailMargin));
        }

        /// <summary>
        /// 화면 탭의 레이가 맞는 유닛 중 카메라에 가장 가까운 유닛의 칸(보드 위 유닛만). 맞는 유닛이 없으면 false.
        /// 칸 판정(판 평면)보다 먼저 써서, 비스듬히 볼 때 캐릭터 상반신을 눌러도 그 뒤 칸이 아니라 그 유닛이 눌리게 한다.
        /// </summary>
        public bool TryPickUnit(Ray ray, out Position cell)
        {
            cell = default;
            float nearest = float.PositiveInfinity;
            foreach (UnitView view in _views.Values)
            {
                if (view == null || !view.Unit.IsPlaced || !view.TryPick(ray, out float distance) || distance >= nearest)
                    continue;

                nearest = distance;
                cell = view.Unit.Position.Value;
            }

            return !float.IsPositiveInfinity(nearest);
        }

        /// <summary>유닛 Id 로 뷰를 찾는다. 코어에서 이미 빠진(사망한) 유닛도 뷰가 남아 있으면 찾는다.</summary>
        public bool TryGetView(int unitId, out UnitView view)
        {
            return _views.TryGetValue(unitId, out view) && view != null;
        }

        /// <summary>
        /// 조준 중인 스킬에 맞을 유닛의 HP 바에 줄어들 HP 를 표시하고, 나머지 유닛의 표시는 지운다.
        /// 실드나 상태가 있으면 실제 피해가 달라질 수 있어 표시하지 않는다.
        /// </summary>
        public void PreviewDamage(IReadOnlyList<Unit> targets, int amount)
        {
            foreach (UnitView view in _views.Values)
            {
                if (view != null)
                    view.PreviewDamage(0);
            }

            if (amount <= 0)
                return;

            foreach (Unit target in targets)
            {
                if (target.Statuses.Count == 0 && target.Stats.Shield == 0 && TryGetView(target.Id, out UnitView view))
                    view.PreviewDamage(amount);
            }
        }

        public void Clear()
        {
            StopAllCoroutines();
            foreach (ChainStrikeEffect effect in _chainEffects)
            {
                if (effect != null)
                    effect.Finish();
            }
            _chainEffects.Clear();
            foreach (UnitView view in _views.Values)
            {
                if (view != null)
                    Destroy(view.gameObject);
            }

            _views.Clear();
            _appearing.Clear();
            _state = null;
        }

        /// <summary>소환물은 팀 색을 옅게 해 본체와 구분한다. 발밑 고리는 본래 팀 색이고, 행동을 마치면 어두워진다.</summary>
        private UnitView CreateView(Unit unit)
        {
            Color ringColor = GetTeamColor(unit.Team);
            Color color = ringColor;
            if (unit.IsSummon)
                color = Color.Lerp(color, Color.white, summonLighten);

            Color actedColor = Color.Lerp(color, Color.gray, actedDarken);
            Color ringActedColor = Color.Lerp(ringColor, Color.gray, actedDarken);

            float facing = _facingYaw?.Invoke(unit.Team) ?? 0f;
            UnitView view = UnitView.Create(
                transform, unit, _builtScale, color, actedColor, ringColor, ringActedColor, facing,
                FindFace(unit), _visuals?.Info?.FaceMask, _visuals?.Info?.FaceFrame, _statusVisuals, _statusEffects, statusBadge, FindBodyPrefab(unit), _sharedShield);

            // 소환물: 소환자 캐릭터의 소환물 모습(분신 → 그림자). 방금 소환된 것이면 바닥에서 솟아오른다.
            CharacterBattleVisual summonVisual = FindSummonVisual(unit);
            view.ApplySummonLook(summonVisual);
            if (HideNewUnits)
                view.AwaitSpawn();
            bool appearing = _appearing.TryGetValue(unit.Id, out float? appearDelay);
            _appearing.Remove(unit.Id);
            if (appearing && summonVisual != null)
                view.PlayAppear(appearDelay ?? summonVisual.SummonAppearDelay, summonVisual.SummonAppearTime);

            return view;
        }

        /// <summary>전투 전이라 아직 보이지 않을 유닛이고, 그 캐릭터의 전투 자원을 받는 중인지. 지금 만들면 캡슐이 된다.</summary>
        private bool IsWaitingForBody(Unit unit)
        {
            return HideNewUnits && _visuals != null && !unit.IsSummon && !_visuals.IsLoaded(unit.Stats.Base.Id);
        }

        /// <summary>유닛의 몸체 모델 프리팹. 소환물은 자기 데이터가 없으면 소환자의 것을 쓴다. 없으면 null(캡슐).</summary>
        private GameObject FindBodyPrefab(Unit unit)
        {
            if (_visuals == null)
                return null;

            GameObject prefab = _visuals.Find(unit.Stats.Base.Id)?.BodyPrefab;
            if (prefab == null && unit.IsSummon && unit.SummonOwner != null)
                prefab = _visuals.Find(unit.SummonOwner.Stats.Base.Id)?.BodyPrefab;

            return prefab;
        }

        /// <summary>유닛의 얼굴. 소환물은 자기 데이터가 없으면 소환자의 얼굴을 쓴다.</summary>
        private Sprite FindFace(Unit unit)
        {
            if (_visuals?.Info == null)
                return null;

            Sprite face = _visuals.Info.FindFace(unit.Stats.Base.Id);
            if (face == null && unit.IsSummon && unit.SummonOwner != null)
                face = _visuals.Info.FindFace(unit.SummonOwner.Stats.Base.Id);

            return face;
        }
    }
}
