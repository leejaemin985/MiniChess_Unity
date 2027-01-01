using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 전투 시작 스폰: 자기 차례(UnitSpawnView)까지 숨어 있다가 빛과 함께 나타난다. 붙는 표시(고리, 얼굴, HP 바)는 다 나타난 뒤에 보인다.
    public partial class UnitView
    {
        /// <summary>스폰 차례를 기다리며 숨어 있는지. 그동안 누를 수 없다.</summary>
        private bool _awaitingSpawn;

        /// <summary>BeginSpawn 전까지 숨는다. 오브젝트는 켜 둔다(끄면 사슬처럼 꺼질 때 부품을 지우고 다시 만드는 무기가 깨진다).</summary>
        public void AwaitSpawn()
        {
            _awaitingSpawn = true;
            _overhead.SetVisible(false);
            _body.Hide();
        }

        /// <summary>숨어 있던 유닛이 style 대로 나타나게 한다. 몸체(지금 자세)를 돌려준다. 붙는 표시는 EndSpawn 에서 보인다.</summary>
        public GameObject BeginSpawn(SpawnLightStyle style)
        {
            _awaitingSpawn = false;
            _body.EvaluatePose();
            _body.PlaySpawn(style);
            return _body.gameObject;
        }

        /// <summary>다 나타났다: 붙는 표시를 보인다.</summary>
        public void EndSpawn()
        {
            _overhead.SetVisible(true);
        }
    }
}
