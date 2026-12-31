using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using MiniChess.Core.State;
using UnityEngine;

namespace MiniChess.Client.Units
{
    /// <summary>
    /// 유닛 몸체 말고 붙는 표시: 발밑 팀 고리, 실드가 있으면 몸을 감싸는 공용 실드 막, 머리 위 작은 얼굴, HP 바, 상태 아이콘 줄, 행동 아이콘(UnitOverhead.Icon), 분신 오라.
    /// 모두 한 묶음(Decor) 아래에 두어 한꺼번에 숨길 수 있다(실 관문을 지나는 동안). 유닛 뷰(UnitView)와 같은 오브젝트에 붙고, UnitView 가 만들고 Sync 로 맞춘다.
    /// 모델 몸체는 팀 색을 칠하지 않으므로 팀은 발밑 고리로 구분하고, 이번 턴 행동을 마치면 고리와 얼굴을 어둡게 한다.
    /// 얼굴은 시각 데이터가 있을 때만 몸체 위에 띄운다. 이름과 정확한 HP 숫자는 머리 위에 띄우지 않고 하단 유닛 카드에서 본다.
    /// </summary>
    public partial class UnitOverhead : MonoBehaviour
    {
        /// <summary>얼굴 한 변 길이와 테두리 두께(월드 단위).</summary>
        private const float FaceSize = 0.4f;
        private const float FaceFrame = 0.02f;
        /// <summary>몸 꼭대기와 얼굴 사이, 얼굴과 HP 바 사이 간격.</summary>
        private const float FaceGap = 0.08f;
        /// <summary>머리 위 HP 바 크기(월드 단위).</summary>
        private const float HpBarWidth = 0.42f;
        private const float HpBarHeight = 0.06f;
        /// <summary>그림자 소환물의 얼굴 색(보라 그림자 톤, 반투명).</summary>
        private static readonly Color SummonFaceTint = new Color(0.75f, 0.55f, 1f, 0.7f);

        /// <summary>몸체 말고 유닛에 붙는 표시의 부모(발밑 고리, 실드 막, 얼굴, HP 바, 상태 아이콘, 행동 아이콘, 분신 오라). 관문을 지나는 동안 숨긴다.</summary>
        private Transform _decor;
        private UnitHpBar _hpBar;
        private SharedShield _shield;
        private FaceBadge _face;
        private StatusBadgeRow _statuses;
        /// <summary>머리 위 표시(HP 바 → 상태 아이콘 줄)가 시작되는 높이(얼굴 위).</summary>
        private float _overheadHeight;
        private Renderer _ring;
        private MaterialPropertyBlock _ringBlock;
        private Color _ringColor;
        private Color _ringActedColor;

        /// <summary>피해 숫자의 기준 위치. 사망 처리로 코어의 Position 이 없어져도 현재 뷰 위치를 사용한다.</summary>
        public Vector3 DamageNumberPosition => _decor.TransformPoint(Vector3.up * (_overheadHeight + 0.3f));

        /// <summary>머리 위 얼굴의 중심 높이와 반지름(월드 단위, 탭 판정). 얼굴이 없으면 반지름 0.</summary>
        public float FaceHeight { get; private set; }
        public float FaceRadius { get; private set; }

        /// <param name="unitScale">표시 묶음 전체의 배율(GameOptions.UnitScale). 아래 값들은 이 배율을 곱하기 전 크기다.</param>
        /// <param name="bodyTop">몸 꼭대기 높이. 얼굴과 HP 바를 그 위에 쌓는다.</param>
        /// <param name="scale">몸 크기 배율(소환물은 작다). 얼굴, HP 바 폭, 실드 막을 같이 줄인다.</param>
        /// <param name="summon">소환물(분신)이면 소환자 얼굴을 옅게 쓴다.</param>
        /// <param name="ringColor">발밑 고리 색(팀 색). ringActedColor 는 이번 턴 행동을 마쳤을 때의 색.</param>
        /// <param name="face">얼굴 스프라이트. null 이면 얼굴 없이 그린다. faceMask, frameShape 는 null 이면 원.</param>
        /// <param name="statusVisuals">상태 이름/색/아이콘. null 이면 상태를 기본 색과 이름 글자로 그린다.</param>
        /// <param name="statusStyle">상태 배지 모양(UnitsView 인스펙터 값, 공유). null 이면 기본값.</param>
        /// <param name="sharedShield">실드가 있는 동안 몸을 감싸는 공용 막 프리팹. null 이면 막 없이 HP 바로만 실드를 보인다.</param>
        public static UnitOverhead Create(
            GameObject root, float unitScale, float bodyTop, float scale, bool summon, Color teamColor, Color ringColor, Color ringActedColor,
            Sprite face, Sprite faceMask, Sprite frameShape, StatusVisualCatalog statusVisuals, StatusBadgeStyle statusStyle, SharedShield sharedShield)
        {
            var overhead = root.AddComponent<UnitOverhead>();
            overhead._ringColor = ringColor;
            overhead._ringActedColor = ringActedColor;
            overhead._decor = new GameObject("Decor").transform;
            overhead._decor.SetParent(root.transform, false);
            overhead._decor.localScale = Vector3.one * unitScale;
            overhead.CreateTeamRing();
            overhead.CreateSharedShield(sharedShield, scale);
            float labelHeight = bodyTop + FaceGap;
            overhead._iconHeight = labelHeight + IconSize * 0.5f;

            if (face != null)
            {
                FaceBadge badge = FaceBadge.Create(overhead._decor, face, teamColor, FaceSize * scale, FaceFrame, faceMask, frameShape);
                badge.transform.localPosition = Vector3.up * (labelHeight + badge.OuterSize * 0.5f);
                overhead._face = badge;
                overhead._iconHeight = labelHeight + badge.OuterSize * 0.5f;
                overhead.FaceHeight = overhead._iconHeight * unitScale;
                overhead.FaceRadius = badge.OuterSize * 0.5f * unitScale;

                // 소환물(분신)은 소환자 얼굴을 옅게 쓴다.
                if (summon)
                    badge.SetImageColor(new Color(1f, 1f, 1f, 0.6f));

                labelHeight += badge.OuterSize + FaceGap;
            }

            // 아래부터 몸 → 얼굴 → HP 바 → 상태 아이콘 줄(상태가 있을 때만).
            overhead._overheadHeight = labelHeight;
            overhead._hpBar = UnitHpBar.Create(overhead._decor, HpBarWidth * scale, HpBarHeight);
            overhead._hpBar.transform.localPosition = Vector3.up * (labelHeight + HpBarHeight * 0.5f);
            overhead._statuses = StatusBadgeRow.Create(overhead._decor, statusVisuals, statusStyle);
            return overhead;
        }

        /// <summary>표시 묶음(Decor)을 보이거나 숨긴다(실 관문을 지나는 동안 숨긴다).</summary>
        public void SetVisible(bool visible)
        {
            _decor.gameObject.SetActive(visible);
        }

        /// <summary>유닛 상태를 반영한다: 이번 턴 행동을 마쳤으면(acted) 고리와 얼굴을 어둡게, HP 바와 실드 막, HP 바 위의 상태 아이콘 줄.</summary>
        public void Sync(Unit unit, bool acted)
        {
            SetRingColor(acted ? _ringActedColor : _ringColor);
            if (_face != null)
                _face.SetDimmed(acted);

            _statuses.Sync(unit.Statuses);
            _hpBar.Set(unit.Stats.CurrentHp, unit.Stats.MaxHp, unit.Stats.Shield);
            if (_shield != null)
                _shield.Set(unit.Stats.Shield > 0);
            _statuses.transform.localPosition = Vector3.up * (_overheadHeight + _hpBar.Height + FaceGap * 0.5f + _statuses.BadgeSize * 0.5f);
        }

        /// <summary>소환물 모습: 발밑 오라(있으면)를 붙이고 얼굴을 보라 그림자 톤으로 바꾼다.</summary>
        public void ApplySummonLook(GameObject aura)
        {
            if (aura != null)
                Instantiate(aura, _decor, false).name = "Summon Aura";
            if (_face != null)
                _face.SetImageColor(SummonFaceTint);
        }

        /// <summary>발밑 팀 색 고리(TeamRing). 머티리얼이 없으면 고리 없이 그린다.</summary>
        private void CreateTeamRing()
        {
            _ring = TeamRing.Create(_decor);
            if (_ring == null)
                return;

            _ringBlock = new MaterialPropertyBlock();
            SetRingColor(_ringColor);
        }

        /// <summary>공용 실드 막을 몸에 붙인다(처음엔 숨김). 소환물은 몸 크기에 맞춰 줄인다. 프리팹이 없으면 막 없이 HP 바로만 실드를 보인다.</summary>
        private void CreateSharedShield(SharedShield prefab, float scale)
        {
            if (prefab == null)
                return;

            _shield = Instantiate(prefab, _decor, false);
            _shield.name = "Shared Shield";
            _shield.transform.localScale = Vector3.one * scale;
        }

        /// <summary>조준 중인 스킬에 맞으면 줄어들 HP 를 HP 바에 표시한다(0 이면 지움).</summary>
        public void PreviewDamage(int amount) => _hpBar.PreviewDamage(amount);

        private void SetRingColor(Color color)
        {
            if (_ring == null)
                return;

            RendererColor.SetBaseColor(_ring, _ringBlock, color);
        }
    }
}
