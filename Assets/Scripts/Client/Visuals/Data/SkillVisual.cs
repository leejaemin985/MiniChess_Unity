using System;
using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>스킬 하나의 표시 데이터(설명, 그림, 아이콘). 그 스킬을 가진 캐릭터의 CharacterVisual 에 둔다. 화면은 SkillDescriptionCatalog 로 찾는다.</summary>
    [Serializable]
    public sealed class SkillVisual
    {
        [Tooltip("코어 스킬 Id(예: SCYTHE_SHADOW_CLONE).")]
        [SerializeField, CoreId(CoreIdKind.Skill)] private string skillId;
        [Tooltip("말풍선에 띄울 짧은 설명(한 줄). 비우면 말풍선을 띄우지 않는다. 수치는 {Warrior.Smash.Damage} 처럼 프리셋 경로로 쓰면 코어 값으로 채운다(BalanceText).")]
        [SerializeField, TextArea(1, 3)] private string description;
        [Tooltip("스킬 버튼 위쪽 그림(정사각형 512 권장). 비우면 그림 없이 이름과 비용만.")]
        [SerializeField] private Sprite icon;
        [Tooltip("그림을 버튼 영역에 맞춰 위아래를 자를 때 보일 세로 위치. 0 = 아래, 0.5 = 가운데, 1 = 위.")]
        [SerializeField, Range(0f, 1f)] private float iconFocus = 0.5f;
        [Tooltip("전투 버튼의 작은 아이콘(투명 배경 정사각형 512 권장, 색은 그림에 칠한 그대로 보인다). 비우면 위 그림을 작게 넣는다.")]
        [SerializeField] private Sprite battleIcon;

        public string SkillId => skillId;
        public string Description => description;
        public Sprite Icon => icon;
        public float IconFocus => iconFocus;
        public Sprite BattleIcon => battleIcon;
    }
}
