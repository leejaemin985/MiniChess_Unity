using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>화면 탭이 캐릭터 몸(발밑부터 몸 꼭대기까지의 가는 세로 원기둥)에 맞았는지 콜라이더 없이 계산한다. 유닛 뷰와 배치 미리보기가 같은 판정을 쓴다.</summary>
    public static class BodyPick
    {
        /// <summary>
        /// 몸통 원기둥의 반지름(월드 단위, 몸 크기 배율 1 기준). 실제 캐릭터 실루엣에 맞춰 가늘게 잡는다
        /// (두꺼우면 비스듬한 시점에서 뒤 칸을 많이 가린다).
        /// </summary>
        public const float Radius = 0.25f;

        /// <summary>레이가 원기둥에 distance 보다 가까이 맞으면 distance 를 그 거리로 줄인다.</summary>
        public static void Cylinder(Ray ray, Vector3 foot, float radius, float height, ref float distance)
        {
            float top = foot.y + height;
            Vector2 origin = new Vector2(ray.origin.x - foot.x, ray.origin.z - foot.z);
            Vector2 direction = new Vector2(ray.direction.x, ray.direction.z);

            // 옆면: 수평으로 축에서 radius 거리가 되는 지점 중 앞쪽, 그 높이가 몸통 안이면 맞음.
            float a = Vector2.Dot(direction, direction);
            float b = 2f * Vector2.Dot(origin, direction);
            float c = Vector2.Dot(origin, origin) - radius * radius;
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
                if (enter >= 0f && enter < distance && hit.sqrMagnitude <= radius * radius)
                    distance = enter;
            }
        }
    }
}
