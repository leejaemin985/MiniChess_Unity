using TMPro;
using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// 한글 표시용 TMP 폰트. 기본 TMP 폰트(LiberationSans)에 한글 글리프가 없어,
    /// Resources 의 나눔고딕(OFL)으로 실행 중에 동적 폰트 에셋을 만들어 쓴다(에디터에서 폰트 에셋을 굽지 않아도 됨).
    /// 굵은 글씨(FontStyles.Bold)는 나눔고딕 Bold 로 그린다(폰트의 굵기 표에 넣는다). Bold 가 없으면 TMP 가 굵기를 흉내 낸다.
    /// 폰트를 불러오지 못하면 기본 폰트를 그대로 둔다.
    /// </summary>
    public static class KoreanFont
    {
        private const string ResourcePath = "Fonts/NanumGothic-Regular";
        private const string BoldResourcePath = "Fonts/NanumGothic-Bold";

        /// <summary>TMP 굵기 표에서 Bold(700)의 자리.</summary>
        private const int BoldWeightIndex = 7;

        private static TMP_FontAsset _asset;
        private static bool _loaded;

        /// <summary>한글 폰트 에셋. 불러오지 못했으면 null.</summary>
        public static TMP_FontAsset Asset
        {
            get
            {
                if (!_loaded)
                    Load();

                return _asset;
            }
        }

        /// <summary>텍스트에 한글 폰트를 적용한다. 폰트가 없으면 아무것도 하지 않는다.</summary>
        public static void Apply(TMP_Text text)
        {
            TMP_FontAsset asset = Asset;
            if (asset != null)
                text.font = asset;
        }

        /// <summary>
        /// root 아래(비활성 포함) 글자 중 기본 TMP 폰트를 쓰는 것만 한글 폰트로 바꾼다. 프리팹에서 다른 폰트를 지정했다면 그대로 둔다.
        /// </summary>
        public static void ApplyToDefaultTexts(GameObject root)
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == null || text.font == TMP_Settings.defaultFontAsset)
                    Apply(text);
            }
        }

        private static void Load()
        {
            _loaded = true;

            _asset = CreateAsset(ResourcePath);
            if (_asset == null)
                return;

            TMP_FontAsset bold = CreateAsset(BoldResourcePath);
            if (bold != null)
                _asset.fontWeightTable[BoldWeightIndex].regularTypeface = bold;
        }

        private static TMP_FontAsset CreateAsset(string resourcePath)
        {
            var font = Resources.Load<Font>(resourcePath);
            if (font == null)
            {
                Debug.LogWarning($"[KoreanFont] Resources/{resourcePath} 를 찾을 수 없어 기본 폰트(굵기)를 사용합니다.");
                return null;
            }

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font);
            if (asset == null)
            {
                Debug.LogWarning($"[KoreanFont] {font.name} 로 동적 폰트 에셋을 만들지 못해 기본 폰트(굵기)를 사용합니다.");
                return null;
            }

            asset.name = $"{font.name} (Runtime SDF)";
            return asset;
        }
    }
}
