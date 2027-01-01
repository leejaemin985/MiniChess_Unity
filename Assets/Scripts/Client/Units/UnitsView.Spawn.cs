using MiniChess.Client.Visuals.Effects;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 전투 시작 스폰: 배치 단계에 만든 유닛을 숨겨 두었다가 한 명씩 나타나게 한다. 순서와 간격은 UnitSpawnView 가 정한다.
    public partial class UnitsView
    {
        /// <summary>켜 둔 동안 새로 만드는 유닛 뷰는 BeginSpawn 전까지 숨는다. 새 경기(Build) 전에 정한다.</summary>
        public bool HideNewUnits { get; set; }

        /// <summary>숨어 있던 유닛이 style 대로 나타나기 시작한다. 지금 자세의 몸체를 돌려준다. 뷰가 없거나 판 위에 없으면 null.</summary>
        public GameObject BeginSpawn(int unitId, SpawnLightStyle style)
        {
            return TryGetView(unitId, out UnitView view) && view.Unit.IsPlaced ? view.BeginSpawn(style) : null;
        }

        /// <summary>다 나타난 유닛의 붙는 표시(고리, 얼굴, HP 바)를 보인다.</summary>
        public void EndSpawn(int unitId)
        {
            if (TryGetView(unitId, out UnitView view))
                view.EndSpawn();
        }
    }
}
