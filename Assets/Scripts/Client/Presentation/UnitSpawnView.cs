using System;
using System.Collections;
using System.Collections.Generic;
using MiniChess.Client.Units;
using MiniChess.Client.Visuals.Effects;
using MiniChess.Core.State;
using UnityEngine;

namespace MiniChess.Client.Presentation
{
    /// <summary>
    /// 전투 시작 스폰: 배치가 끝나 전투가 시작되면 두 팀이 동시에, 팀마다 한 명씩(SpawnOrder) 빛줄기와 함께 나타난다. 그 전까지 유닛 모델은 숨긴다(확정 전에는 얼굴 토큰이 자리를 보인다).
    /// 배치 단계를 이 화면에서 본 경기에서만 한다. 이미 전투 중인 경기를 열면(재접속, 자동 배치) 유닛이 바로 보인다.
    /// 모습과 시간은 이펙트 프리팹(FX_SpawnLight)이 정한다.
    /// </summary>
    public class UnitSpawnView : MonoBehaviour
    {
        [Tooltip("한 팀에서 한 명이 나타나기 시작하고 그 팀의 다음 유닛이 시작하기까지의 시간(초). 스폰 길이보다 짧으면 앞 유닛이 걷히는 동안 다음 줄기가 내려온다.")]
        [SerializeField, Min(0f)] private float interval = 0.35f;

        private EffectCasterRegistry _casters;
        private UnitsView _units;
        private SpawnLightEffect _prefab;

        public void Initialize(EffectCasterRegistry casters, UnitsView units)
        {
            _casters = casters;
            _units = units;
        }

        /// <summary>경기를 연다. 유닛 뷰를 짓기 전에 부른다. prefab 이 null 이면 연출 없이 바로 보인다.</summary>
        public void Build(GameState state, SpawnLightEffect prefab)
        {
            Clear();
            _prefab = prefab;
            _units.HideNewUnits = prefab != null && IsBeforeBattle(state);
        }

        /// <summary>남은 스폰을 그만둔다(새 경기).</summary>
        public void Clear()
        {
            StopAllCoroutines();
        }

        /// <summary>숨겨 둔 유닛이 있고 전투가 시작됐으면 스폰을 시작하고, 모두 나타나기까지 걸리는 시간(초)을 돌려준다. 아니면 0. 유닛 뷰를 맞춘 뒤에 부른다.</summary>
        public float PlayIfBattleStarted(GameState state)
        {
            if (!_units.HideNewUnits || IsBeforeBattle(state))
                return 0f;

            _units.HideNewUnits = false;
            List<List<int>> steps = SpawnOrder.Collect(state);
            if (steps.Count == 0)
                return 0f;

            for (int i = 0; i < steps.Count; i++)
            {
                foreach (int unitId in steps[i])
                    StartCoroutine(SpawnAfter(unitId, i * interval));
            }

            return (steps.Count - 1) * interval + _prefab.Body.Duration;
        }

        private static bool IsBeforeBattle(GameState state) => state.Phase == GamePhase.Lineup || state.Phase == GamePhase.Setup;

        private IEnumerator SpawnAfter(int unitId, float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            Spawn(unitId);
            yield return new WaitForSeconds(_prefab.Body.Duration);
            _units.EndSpawn(unitId);
        }

        /// <summary>빛줄기가 실패해도 유닛은 나타나게 한다(유닛을 먼저 시작한다).</summary>
        private void Spawn(int unitId)
        {
            try
            {
                GameObject body = _units.BeginSpawn(unitId, _prefab.Body);
                if (body == null || !_units.TryGetView(unitId, out UnitView view))
                    return;

                // 경기마다 한 번뿐인 연출이라 풀은 팀끼리 같이 쓴다.
                Vector3 position = view.transform.position;
                _casters.ForTeam(view.Unit.Team).GetPool(_prefab, 1).Get(position).Play(body, position);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
