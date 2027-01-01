using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 상태(상태이상/버프) 하나의 표시 데이터: 이름, 색, 아이콘, 설명. 상태 Id 로 코어 상태와 연결한다.
    /// 늘 앱에 들어 있으므로 몸체 머티리얼과 이펙트는 가리키지 않는다. 그것은 전투 자원인 StatusEffectCatalog 에 둔다.
    /// </summary>
    [CreateAssetMenu(menuName = "MiniChess/Status Visual", fileName = "StatusVisual")]
    public class StatusVisual : ScriptableObject
    {
        [SerializeField, CoreId(CoreIdKind.Status)] private string statusId;

        [Tooltip("화면에 보일 이름(예: 화상).")]
        [SerializeField] private string displayName;

        [Tooltip("상태를 나타내는 색. 글자/아이콘 강조 등에 쓴다.")]
        [SerializeField] private Color color = Color.white;

        [Tooltip("상태 아이콘. 비우면 이름(글자)으로 표시한다.")]
        [SerializeField] private Sprite icon;

        [Tooltip("짧은 설명(상태 아이콘에 마우스를 올리거나 상태이상 설명 창에서 보인다). 수치는 {Scythe.ShadowClone.MarkBonusDamage} 처럼 프리셋 경로로 쓰면 코어 값으로 채운다(BalanceText).")]
        [SerializeField, TextArea(1, 3)] private string description;

        public string StatusId => statusId;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? statusId : displayName;
        public Color Color => color;
        public Sprite Icon => icon;

        /// <summary>짧은 설명(수치 자리표시자를 채운 것). 없으면 빈 문자열.</summary>
        public string Description => BalanceText.Fill(description) ?? string.Empty;
    }
}
