namespace MiniChess.Client.Board
{
    public enum CellHighlight
    {
        Selected,
        Move,
        Attack,

        /// <summary>스킬이 닿는 사거리(대상 유무와 무관, 스킬 버튼에 마우스를 올렸을 때 미리보기).</summary>
        SkillRange,

        /// <summary>스킬로 지정할 수 있는 칸.</summary>
        SkillTarget,

        /// <summary>스킬 범위 미리보기.</summary>
        SkillArea,

        /// <summary>여러 칸을 지정하는 스킬에서 이미 고른 칸.</summary>
        SkillChosen,

        /// <summary>미는 스킬로 대상이 밀려 도착할 칸(미리보기).</summary>
        PushDestination,

        /// <summary>기본 공격이 닿는 사거리(대상 유무와 무관, 평타 버튼 미리보기/평타 지정 중).</summary>
        AttackRange,

        /// <summary>확정 전 이동 후보가 지나갈 칸.</summary>
        Path,

        /// <summary>확정 전 후보 칸(이동 도착 칸, 공격 대상).</summary>
        Candidate,

        /// <summary>스킬로 이동할 수 있는 착지 칸. 추가 공격 대상을 고르는 칸과 구별한다.</summary>
        Landing,

        /// <summary>범위 안에서 실제 피해 대상이 되는 적 또는 장애물.</summary>
        SkillHit,

        /// <summary>팀 스펠로 지정할 수 있는 칸. 평타 대상과 같은 모양을 보라색으로 그린다.</summary>
        SpellTarget,

        /// <summary>팀 스펠로 고른 칸(지정 없는 스펠이면 적용될 아군).</summary>
        SpellChosen,

        /// <summary>배치 단계에서 캐릭터를 놓은 시작 칸.</summary>
        Placed,

        /// <summary>배치 단계: 비어 있는 시작 칸.</summary>
        PlaceCell,

        /// <summary>배치 단계: 고른 캐릭터가 놓인 칸.</summary>
        PlaceSelected,

        /// <summary>배치 단계에서 고른 캐릭터를 놓거나 옮길 칸(미리보기).</summary>
        PlaceTarget,
    }
}
