using System.Collections.Generic;
using MiniChess.Core.Common;
using MiniChess.Core.Controller;
using MiniChess.Core.Skills.Areas;
using MiniChess.Core.State;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 지정 중인 스킬 하나: 지금 고를 수 있는 칸, 고른 칸(지정 순), 범위 회전. 다음 후보와 지정 완료는 코어 조회로 정한다.
    /// 자기 자신만 지정하는 스킬은 칸을 고르지 않고 바로 다 고른 것으로 본다.
    /// </summary>
    internal sealed class PendingSkill
    {
        private readonly List<Position> _candidates = new List<Position>();
        private readonly List<Position> _chosen = new List<Position>();

        public PendingSkill(SkillInfo skill, IEnumerable<Position> firstCandidates)
        {
            Id = skill.Id;
            TargetCount = skill.Definition.Targeting.TargetCount;
            IsSelfOnly = skill.Definition.Targeting.IsSelfOnly;
            CanRotate = skill.CanRotate;
            _candidates.AddRange(firstCandidates);
        }

        public string Id { get; }

        /// <summary>지정할 칸 수(지정 수가 바뀌는 스킬은 최대 칸 수).</summary>
        public int TargetCount { get; }

        public bool IsSelfOnly { get; }

        /// <summary>기준 칸을 고정해도 회전으로 적용 칸이 달라지는 스킬인지.</summary>
        public bool CanRotate { get; }

        public AreaRotation Rotation { get; private set; }

        /// <summary>지금 고를 수 있는 칸(다음 지정의 후보).</summary>
        public IReadOnlyList<Position> Candidates => _candidates;

        /// <summary>고른 칸(지정 순).</summary>
        public IReadOnlyList<Position> Chosen => _chosen;

        /// <summary>마지막으로 고른 칸. 고른 칸이 없으면 null.</summary>
        public Position? LastChosen => _chosen.Count > 0 ? _chosen[_chosen.Count - 1] : (Position?)null;

        /// <summary>지정을 다 했는지. 지정 수가 바뀌는 스킬(연속 베기: 착지 칸을 고르면 끝)도 있어 코어에 묻는다.</summary>
        public bool IsComplete(GameController game, Unit caster)
        {
            return IsSelfOnly || (_chosen.Count > 0 && game.IsSkillTargetingComplete(caster.Id, Id, _chosen));
        }

        /// <summary>스킬 사용 명령의 지정 칸: 자기 지정 스킬은 자기 칸, 아니면 고른 칸들.</summary>
        public IReadOnlyList<Position> CommandTargets(Unit caster)
        {
            return IsSelfOnly ? new[] { caster.Position.Value } : _chosen.ToArray();
        }

        /// <summary>자기 지정 스킬의 적용 범위(자기 칸 기준, 지금 회전).</summary>
        public IReadOnlyList<Position> SelfArea(GameController game, Unit caster)
        {
            return game.GetSkillArea(caster.Id, Id, caster.Position.Value, Rotation);
        }

        /// <summary>여러 칸 지정 스킬의 첫 단계에서 고를 수 있는 칸인지(다 고른 뒤 그 칸부터 다시 고를 때).</summary>
        public bool IsFirstStepCell(GameController game, Unit caster, Position cell)
        {
            return TargetCount > 1 && game.GetSkillTargets(caster.Id, Id).Contains(cell);
        }

        /// <summary>범위를 시계 방향 90도씩 steps 번 돌린다(음수면 반시계).</summary>
        public void Rotate(int steps)
        {
            int turns = ((steps % 4) + 4) % 4;
            for (int i = 0; i < turns; i++)
                Rotation = Rotation.Next();
        }

        public void Choose(Position cell)
        {
            _chosen.Add(cell);
        }

        public void ReplaceLast(Position cell)
        {
            _chosen[_chosen.Count - 1] = cell;
        }

        /// <summary>고른 칸을 비우고 cell 부터 다시 고른다.</summary>
        public void RestartFrom(Position cell)
        {
            _chosen.Clear();
            _chosen.Add(cell);
        }

        public void RemoveLast()
        {
            _chosen.RemoveAt(_chosen.Count - 1);
        }

        public void ClearChosen()
        {
            _chosen.Clear();
        }

        /// <summary>고른 칸 기준으로 다음 후보를 다시 구한다. 후보가 없으면 false(후보는 그대로 둔다).</summary>
        public bool RefreshCandidates(GameController game, Unit caster)
        {
            List<Position> next = game.GetSkillTargets(caster.Id, Id, _chosen);
            if (next.Count == 0)
                return false;

            _candidates.Clear();
            _candidates.AddRange(next);
            return true;
        }
    }
}
