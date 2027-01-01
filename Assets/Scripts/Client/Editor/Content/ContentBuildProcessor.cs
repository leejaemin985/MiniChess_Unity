using System.IO;
using System.Linq;
using MiniChess.Client.Common;
using MiniChess.Client.Network;
using MiniChess.Protocol;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace MiniChess.Client.Editor
{
    /// <summary>
    /// 따로 받는 자원(맵, 캐릭터, 전투 공용)을 만든다. 만드는 길은 둘이다.
    ///   1. 플레이어 빌드: 빌드하기 직전에 자동으로 만들고, 대상 플랫폼에 따라 어디에 둘지 정한다. 빌드 창이든 메뉴(WebGLBuildMenu)든 모든 빌드가 거친다.
    ///      - Steam(Windows 등 웹이 아닌 모든 대상): 모두 앱에 넣는다. 네트워크 없이 읽는다.
    ///      - 웹: NetworkSettings.ContentUrl 이 있으면 앱에 넣지 않고 2번과 같이 만든다(그 주소에서 받는다). 비어 있는 동안은 페이지와 같은 곳(StreamingAssets)에 두고,
    ///        이때도 첫 화면의 데이터 파일에는 들지 않고 필요할 때 따로 받는다.
    ///   2. 게시(Publish): 앱을 다시 빌드하지 않고 서버에서 받을 자원만 ServerData/{플랫폼} 에 만든다. 이 폴더의 묶음과 자원 목록(catalog_*.json)을 자원 서버에 올리고,
    ///      함께 나온 assets.json 의 내용을 게임 서버의 게시 파일(Assets)에 넣으면 이미 배포한 앱이 새 자원을 받는다(ContentCatalog).
    /// </summary>
    public class ContentBuildProcessor : BuildPlayerProcessor
    {
        public const string BundledBuildPath = "[UnityEngine.AddressableAssets.Addressables.BuildPath]/[BuildTarget]";
        public const string BundledLoadPath = "{UnityEngine.AddressableAssets.Addressables.RuntimePath}/[BuildTarget]";

        /// <summary>Addressables 의 빌드 단계(1)보다 먼저: 그 단계가 여기서 만든 결과를 앱에 넣는다.</summary>
        public override int callbackOrder => 0;

        private static string PublishFolder => $"ServerData/{ContentCatalog.Platform}";

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            // 자원은 에디터의 지금 플랫폼용으로 만들어진다. 대상이 다르면 다른 플랫폼의 자원이 앱에 들어가므로 멈춘다.
            BuildTarget target = buildPlayerContext.BuildPlayerOptions.target;
            if (target != EditorUserBuildSettings.activeBuildTarget)
                throw new BuildFailedException($"먼저 Build Settings 에서 플랫폼을 {target} 으로 바꾼 뒤 빌드한다(지금 {EditorUserBuildSettings.activeBuildTarget}).");

            bool remote = target == BuildTarget.WebGL && !string.IsNullOrEmpty(NetworkSettings.ContentUrl);
            if (remote)
                Publish();
            else
                BuildContent(BundledBuildPath, BundledLoadPath);
        }

        [MenuItem("MiniChess/Content/Build Content (Active Platform)")]
        public static void BuildForActivePlatform()
        {
            BuildContent(BundledBuildPath, BundledLoadPath);
        }

        /// <summary>서버에서 받을 자원을 지금 플랫폼용으로 만든다.</summary>
        [MenuItem("MiniChess/Content/Publish Content (Active Platform)")]
        public static void Publish()
        {
            // 이전에 만든 파일이 섞이지 않게 비운다(이름에 해시가 붙어 덮어써지지 않는다).
            if (Directory.Exists(PublishFolder))
                Directory.Delete(PublishFolder, true);

            BuildContent(PublishFolder, ContentCatalog.PublishedRoot);

            byte[] catalog = File.ReadAllBytes($"{Addressables.BuildPath}/catalog.json");
            string hash = ContentAssets.HashOf(catalog);
            string fileName = $"catalog_{hash.Substring(0, 16)}.json";
            File.WriteAllBytes($"{PublishFolder}/{fileName}", catalog);
            File.WriteAllText($"{PublishFolder}/assets.json", ProtocolJson.EncodeBody(new ContentAssets
            {
                Platform = ContentCatalog.Platform,
                Compatibility = ContentCatalog.Compatibility,
                CatalogUrl = $"{NetworkSettings.ContentUrl.TrimEnd('/')}/{ContentCatalog.Platform}/{fileName}",
                CatalogHash = hash,
            }));

            long size = new DirectoryInfo(PublishFolder).GetFiles("*.bundle", SearchOption.AllDirectories).Sum(file => file.Length);
            Debug.Log($"[ContentBuild] 올릴 폴더 {PublishFolder} ({size / (1024f * 1024f):0.0} MB). 올린 뒤 assets.json 의 내용을 게임 서버 게시 파일의 Assets 에 넣는다."
                + (string.IsNullOrEmpty(NetworkSettings.ContentUrl) ? " NetworkSettings.ContentUrl 이 비어 있으므로 CatalogUrl 앞에 자원 서버 주소를 붙인다." : string.Empty));
        }

        private static void BuildContent(string buildPath, string loadPath)
        {
            ContentGroupsMenu.UpdateGroups();
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            SetPaths(settings, buildPath, loadPath);
            try
            {
                AddressableAssetSettings.CleanPlayerContent(settings.ActivePlayerDataBuilder);
                AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
                if (!string.IsNullOrEmpty(result.Error))
                    throw new BuildFailedException($"따로 받는 자원을 만들지 못함: {result.Error}");
            }
            finally
            {
                // 설정 파일은 늘 앱에 넣는 쪽으로 남긴다(빌드할 때마다 바뀌지 않게).
                SetPaths(settings, BundledBuildPath, BundledLoadPath);
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"[ContentBuild] {ContentCatalog.Platform}: {(loadPath == BundledLoadPath ? "앱과 함께 배포" : "서버에서 받음")}");
        }

        private static void SetPaths(AddressableAssetSettings settings, string buildPath, string loadPath)
        {
            settings.profileSettings.SetValue(settings.activeProfileId, ContentGroupsMenu.BuildPathVariable, buildPath);
            settings.profileSettings.SetValue(settings.activeProfileId, ContentGroupsMenu.LoadPathVariable, loadPath);
        }
    }
}
