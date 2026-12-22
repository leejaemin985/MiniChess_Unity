using UnityEngine;

namespace MiniChess.Client.Units
{
    // 탭 판정: 화면 탭이 이 유닛(몸통 원기둥, 머리 위 얼굴 구)에 맞았는지.
    public partial class UnitView
    {
        /// <summary>
        /// 탭으로 유닛을 고르는 몸통 원기둥의 반지름(월드 단위). 실제 캐릭터 실루엣에 맞춰 가늘게 잡는다
        /// (두꺼우면 비스듬한 시점에서 뒤 칸을 많이 가린다).
        /// </summary>
        private const float PickRadius = 0.25f;

        /// <summary>탭 판정: 몸통 원기둥 높이(몸 꼭대기). 머리 위 얼굴 구는 UnitOverhead 의 FaceHeight, FaceRadius(얼굴이 없으면 반지름 0).</summary>
        private float _pickBodyTop;

        /// <summary>
        /// 화면 탭의 레이가 이 유닛에 맞는지. 맞으면 레이 위 거리.
        /// 몸통, 체력 바, 표시 중인 얼굴 배지를 판정한다.
        /// 콜라이더 없이 계산하므로 비스듬한 시점에서 상반신/얼굴을 눌러도 그 뒤 칸이 아니라 이 유닛을 고른다. 숨긴 유닛은 맞지 않는다.
        /// </summary>
        public bool TryPick(Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            if (!gameObject.activeInHierarchy)
                return false;

            Vector3 foot = transform.position;
            if (_overhead.TryPickBar(ray, out float barDistance))
                distance = barDistance;
            float faceRadius = _overhead.FaceRadius;
            if (faceRadius > 0f)
            {
                // 얼굴 구: 레이 위에서 구 중심에 가장 가까운 점이 반지름 안이면 맞음(앞쪽 교차 거리).
                Vector3 toFace = foot + Vector3.up * _overhead.FaceHeight - ray.origin;
                float along = Vector3.Dot(toFace, ray.direction);
                float squared = toFace.sqrMagnitude - along * along;
                float radius = faceRadius * faceRadius;
                if (along >= 0f && squared <= radius)
                    distance = Mathf.Min(distance, along - Mathf.Sqrt(radius - squared));
            }

            float top = foot.y + _pickBodyTop;
            Vector2 origin = new Vector2(ray.origin.x - foot.x, ray.origin.z - foot.z);
            Vector2 direction = new Vector2(ray.direction.x, ray.direction.z);

            // 옆면: 수평으로 축에서 PickRadius 거리가 되는 지점 중 앞쪽, 그 높이가 몸통 안이면 맞음.
            float a = Vector2.Dot(direction, direction);
            float b = 2f * Vector2.Dot(origin, direction);
            float c = Vector2.Dot(origin, origin) - PickRadius * PickRadius;
            float discriminant = b * b - 4f * a * c;
            if (a > 1e-6f && discriminant >= 0f)
            {
                float enter = (-b - Mathf.Sqrt(discriminant)) / (2f * a);
                float y = ray.origin.y + ray.direction.y * enter;
                if (enter >= 0f && enter < distance && y >= foot.y && y <= top)
                    distance = enter;
            }

            // 윗면: 위에서 내려다보면 몸 꼭대기 원판으로 들어온다.
            if (Mathf.Abs(ray.direction.y) > 1e-6f)
            {
                float enter = (top - ray.origin.y) / ray.direction.y;
                Vector2 hit = origin + direction * enter;
                if (enter >= 0f && enter < distance && hit.sqrMagnitude <= PickRadius * PickRadius)
                    distance = enter;
            }

            return !float.IsPositiveInfinity(distance);
        }

        public void PreviewDamage(int hpLoss, int shieldLoss) => _overhead.PreviewDamage(hpLoss, shieldLoss);
    }
}
