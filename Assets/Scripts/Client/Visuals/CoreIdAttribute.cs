using MiniChess.Client.Common;
using UnityEngine;

namespace MiniChess.Client.Visuals
{
    /// <summary>
    /// 문자열 필드(문자열 목록이면 각 칸)를 코어 Id 드롭다운으로 보이게 한다(에디터 전용 표시, 오타 방지).
    /// 목록은 CoreIds 에서 읽으므로 코어에 추가되면 자동으로 늘어난다. 코어에 없는 값도 지우지 않고 "(코어에 없음)" 으로 보인다.
    /// 카탈로그와 표시 에셋의 값이 코어에 있는지는 클라이언트 로직 테스트(VisualCatalogTests)가 확인한다.
    /// </summary>
    public class CoreIdAttribute : PropertyAttribute
    {
        public CoreIdAttribute(CoreIdKind kind)
        {
            Kind = kind;
        }

        public CoreIdKind Kind { get; }
    }
}
