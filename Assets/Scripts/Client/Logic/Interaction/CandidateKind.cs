namespace MiniChess.Client.Interaction
{
    /// <summary>확정을 기다리는 행동의 종류(BattleSelection.Candidate).</summary>
    public enum CandidateKind
    {
        None,
        Move,
        Attack,
        AttackObstacle,
        Skill,
        Spell,
    }
}
