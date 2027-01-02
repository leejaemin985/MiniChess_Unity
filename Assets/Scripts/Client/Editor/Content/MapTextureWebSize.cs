using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MiniChess.Client.Editor
{
    /// <summary>
    /// 웹에서만 맵의 노멀과 거칠기 텍스처를 절반 크기로 쓰게 맞춘다(휴대폰 브라우저의 메모리와 맵을 받는 양을 줄이려고). 다른 플랫폼과 색(Albedo)은 그대로다.
    /// 자원을 만들 때마다 돌아(ContentGroupsMenu.UpdateGroups) 새로 넣은 맵 텍스처도 빠지지 않는다. 크기는 텍스처 설정(.meta)의 WebGL 항목에 남는다.
    /// </summary>
    public static class MapTextureWebSize
    {
        private const string MapArtFolder = "Assets/Art/Maps";
        private const string WebPlatform = "WebGL";
        private static readonly string[] HalvedSuffixes = { "_Normal", "_Roughness" };

        /// <returns>설정을 바꾼 텍스처 수.</returns>
        public static int Apply()
        {
            int changed = 0;
            foreach (string path in AssetDatabase.FindAssets("t:Texture2D", new[] { MapArtFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!HalvedSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal)) || !(AssetImporter.GetAtPath(path) is TextureImporter importer))
                    continue;

                int size = HalfSize(importer);
                TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings(WebPlatform);
                if (web.overridden && web.maxTextureSize == size)
                    continue;

                // 크기 말고는 기본 설정을 따른다.
                TextureImporterPlatformSettings settings = importer.GetDefaultPlatformTextureSettings();
                settings.name = WebPlatform;
                settings.overridden = true;
                settings.maxTextureSize = size;
                importer.SetPlatformTextureSettings(settings);
                importer.SaveAndReimport();
                changed++;
            }

            return changed;
        }

        /// <summary>다른 플랫폼에서 쓰는 크기(원본과 기본 최대 크기 중 작은 쪽)의 절반.</summary>
        private static int HalfSize(TextureImporter importer)
        {
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            int used = Mathf.Min(Mathf.Max(width, height), importer.maxTextureSize);
            return Mathf.Max(32, Mathf.ClosestPowerOfTwo(used) / 2);
        }
    }
}
