using UnityEngine;

namespace MiniChess.Client.UI
{
    /// <summary>전투 HUD 공용 색(시안 기준). AP 는 글자 대신 보라 마름모 ◆ 로 표기한다.</summary>
    public static class HudPalette
    {
        /// <summary>AP 마름모와 채워진 AP 칸(보라 #B57CF0).</summary>
        public static readonly Color ApFilled = new Color32(0xB5, 0x7C, 0xF0, 0xFF);

        /// <summary>빈 AP 칸(짙은 회보라 #453C50).</summary>
        public static readonly Color ApEmpty = new Color32(0x45, 0x3C, 0x50, 0xFF);

        /// <summary>쓸 AP 미리보기 칸의 바탕(주황 #FF7A1A).</summary>
        public static readonly Color ApPreview = new Color32(0xFF, 0x7A, 0x1A, 0xFF);

        /// <summary>쓸 AP 미리보기 칸의 사선(노랑 #FFE14D).</summary>
        public static readonly Color ApPreviewHatch = new Color32(0xFF, 0xE1, 0x4D, 0xFF);

        /// <summary>HUD 바/버튼 바탕과 테두리.</summary>
        public static readonly Color Panel = new Color32(0x1C, 0x1B, 0x22, 0xF2);
        public static readonly Color ButtonFill = new Color32(0x24, 0x23, 0x2B, 0xF2);
        public static readonly Color ButtonBorder = new Color32(0x8A, 0x88, 0x92, 0xFF);

        /// <summary>고른 것(배치할 캐릭터, 배치 확정 버튼)의 바탕(주황).</summary>
        public static readonly Color Selected = new Color(0.95f, 0.55f, 0.1f, 1f);

        /// <summary>고른 설정과 확정·다시 시작 버튼의 바탕(초록).</summary>
        public static readonly Color Confirm = new Color(0.2f, 0.5f, 0.3f, 1f);

        /// <summary>"◆ 3" 처럼 보라 마름모를 붙인 AP 표기(TMP 리치 텍스트).</summary>
        public static string Ap(int amount) => $"{Diamond} {amount}";

        public static string Diamond => $"<color=#{ColorUtility.ToHtmlStringRGB(ApFilled)}>◆</color>";
    }
}
