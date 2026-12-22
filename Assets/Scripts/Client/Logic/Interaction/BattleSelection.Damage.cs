using System;
using System.Collections.Generic;
using System.Linq;
using MiniChess.Core.Combat;
using MiniChess.Core.Controller;
using MiniChess.Core.Events;
using MiniChess.Core.State;
using MiniChess.Core.Statuses.Library;

namespace MiniChess.Client.Interaction
{
    // 확정 직전의 직접 타격만 표시한다. 이동 뒤 밟는 칸, 턴 종료 피해와 예약 포격은 예고에 넣지 않는다.
    public partial class BattleSelection
    {
        private readonly Dictionary<int, (int Hp, int Shield)> _losses = new Dictionary<int, (int, int)>();

        /// <summary>유닛 Id 별 체력과 보호막의 예상 감소량. 판정이 불확실한 유닛은 제외한다.</summary>
        public IReadOnlyDictionary<int, (int Hp, int Shield)> PreviewLosses => _losses;

        /// <summary>행동 요약에서 대상 수 뒤에 붙일 문구.</summary>
        public string PreviewDamageText { get; private set; } = string.Empty;

        private string BuildDamagePreview()
        {
            _losses.Clear();
            if (_actionCandidate == CandidateKind.Attack || _actionCandidate == CandidateKind.AttackObstacle)
            {
                PreviewDamagePerEnemy = _selected.Stats.Attack;
                if (_actionCandidate == CandidateKind.Attack)
                    _previewEnemies.Add(_candidateTarget);
                else
                    PreviewObstacleCount = 1;
            }

            int count = PreviewEnemyCount + PreviewObstacleCount;
            if (PreviewDamagePerEnemy <= 0 || count == 0)
                return string.Empty;

            string basic = count > 1 ? $"각 기본 피해 {PreviewDamagePerEnemy}" : $"기본 피해 {PreviewDamagePerEnemy}";
            if (!CanConfirm || PreviewEnemyCount == 0)
                return basic;

            // 표시할 두 게이지에 기본 피해를 나눠 담는다. 호위·표식·소환 해제는 실제 코어 판정에 맡긴다.
            bool special = _previewEnemies.Any(RequiresResolution);
            string effect = string.Empty;
            if (special && !Game.IsReadOnly)
                effect = ResolveOnCopy();
            else
                FillVisibleBars();

            if (special && Game.IsReadOnly)
            {
                if (_previewEnemies.Any(unit => unit.FindStatus(StatusLibrary.GuardId) != null))
                    return $"{basic} · 호위 중";
                if (_previewEnemies.Any(unit => unit.FindStatus(StatusLibrary.CurseMarkId) != null))
                    return $"{basic} · 표식";
                return basic;
            }
            if (PreviewObstacleCount > 0)
                return effect + basic;
            return DescribeLosses(effect, count);
        }

        private string DescribeLosses(string effect, int count)
        {
            if (count > 1 && effect.Length == 0 && _losses.Count == count &&
                _losses.Values.All(loss => loss.Shield == 0 && loss.Hp == PreviewDamagePerEnemy))
                return $"각 {PreviewDamagePerEnemy} 피해";

            int hp = _losses.Values.Sum(loss => loss.Hp);
            int shield = _losses.Values.Sum(loss => loss.Shield);
            string prefix = effect + (count > 1 || _losses.Count > 1 ? "총 " : "");
            if (shield == 0)
                return $"{prefix}피해 {hp}";
            return $"{prefix}보호막 {shield} · HP {hp}";
        }

        private bool RequiresResolution(Unit unit)
        {
            if (unit.IsSummon && _previewEnemies.Contains(unit.SummonOwner))
                return true;

            // 직접 피해를 바꾸지 않는 상태만 허용한다. 알 수 없는 상태는 추측하지 않는다.
            return unit.Statuses.Any(status => status.Definition.Id is not
                (StatusLibrary.BurnId or StatusLibrary.PoisonId or StatusLibrary.RootId or
                 StatusLibrary.StunnedId or StatusLibrary.DistanceLimitId));
        }

        // 복원한 경기에서는 호위자도 다른 유닛의 피해를 받을 수 있어 예고에서 뺀다.
        private void FillVisibleBars()
        {
            foreach (Unit unit in _previewEnemies)
            {
                if (RequiresResolution(unit) ||
                    _previewEnemies.Any(target => target.FindStatus(StatusLibrary.GuardId)?.Source == unit))
                    continue;
                int shield = Math.Min(unit.Stats.Shield, PreviewDamagePerEnemy);
                _losses[unit.Id] = (Math.Min(unit.Stats.CurrentHp, PreviewDamagePerEnemy - shield), shield);
            }
        }

        // 한 화면 교대처럼 명령 실행이 가능한 경기에서만 호출한다. 복사할 때 상대의 숨겨진 칸 효과를 제거한다.
        private string ResolveOnCopy()
        {
            var team = _selected.Team;
            GameController copy = Game.Fork(viewer: team);
            var events = _skill == null
                ? copy.Attack(new AttackRequest(team, _selected.Id, _candidateTarget.Id)).Events
                : copy.UseSkill(new UseSkillRequest(team, _selected.Id, _skill.Id, _skill.CommandTargets(_selected), _skill.Rotation)).Events;

            bool guard = false;
            bool mark = false;
            foreach (var damage in events.OfType<UnitDamagedEvent>())
            {
                if (damage.SourceId != _selected.Id ||
                    (damage.Type != DamageType.Direct && damage.Type != DamageType.Redirected && damage.Type != DamageType.MarkBonus))
                    continue;
                guard |= damage.Type == DamageType.Redirected;
                mark |= damage.Type == DamageType.MarkBonus;
                if (damage.AppliedAmount == 0 && damage.ShieldAbsorbed == 0)
                    continue;
                _losses.TryGetValue(damage.TargetId, out var prev);
                _losses[damage.TargetId] = (prev.Hp + damage.AppliedAmount, prev.Shield + damage.ShieldAbsorbed);
            }
            return (guard ? "호위 · " : "") + (mark ? "표식 · " : "");
        }
    }
}
