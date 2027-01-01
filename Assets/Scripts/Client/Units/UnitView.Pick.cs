using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 탭 판정: 화면 탭이 이 유닛(몸통 원기둥, 머리 위 얼굴 구)에 맞았는지.
    public partial class UnitView
    {
        /// <summary>탭 판정: 몸통 원기둥 높이(몸 꼭대기). 머리 위 얼굴 구는 UnitOverhead 의 FaceHeight, FaceRadius(얼굴이 없으면 반지름 0).</summary>
        private float _pickBodyTop;
        /// <summary>탭 판정: 몸 크기 배율을 곱한 몸통 원기둥 반지름.</summary>
        private float _pickRadius;

        /// <summary>
        /// 화면 탭의 레이가 이 유닛에 맞는지. 맞으면 레이 위 거리.
        /// 판정은 실제 몸(발밑부터 몸 꼭대기까지의 가는 세로 원기둥)과 머리 위 얼굴(작은 구)만이다. 그 사이 간격, HP 바, 상태 아이콘은 판정이 없다.
        /// 콜라이더 없이 계산하므로 비스듬한 시점에서 상반신/얼굴을 눌러도 그 뒤 칸이 아니라 이 유닛을 고른다. 숨긴 유닛은 맞지 않는다.
        /// </summary>
        public bool TryPick(Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            if (!gameObject.activeInHierarchy || _awaitingSpawn)
                return false;

            Vector3 foot = transform.position;
            float faceRadius = _overhead.FaceRadius;
            if (faceRadius > 0f)
            {
                // 얼굴 구: 레이 위에서 구 중심에 가장 가까운 점이 반지름 안이면 맞음(앞쪽 교차 거리).
                Vector3 toFace = foot + Vector3.up * _overhead.FaceHeight - ray.origin;
                float along = Vector3.Dot(toFace, ray.direction);
                float squared = toFace.sqrMagnitude - along * along;
                float radius = faceRadius * faceRadius;
                if (along >= 0f && squared <= radius)
                    distance = along - Mathf.Sqrt(radius - squared);
            }

            BodyPick.Cylinder(ray, foot, _pickRadius, _pickBodyTop, ref distance);
            return !float.IsPositiveInfinity(distance);
        }
    }
}
