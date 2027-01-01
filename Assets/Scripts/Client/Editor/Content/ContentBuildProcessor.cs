using System.IO;
using MiniChess.Client.Network;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEngine;

namespace MiniChess.Client.Editor
{
    /// <summary>
    /// 플레이어를 빌드하기 직전에 따로 받는 자원(맵, 캐릭터, 전투 공용)을 만들고, 대상 플랫폼에 따라 어디에 둘지 정한다.
    ///   - Steam(Windows 등 웹이 아닌 모든 대상): 모두 앱에 넣는다. 네트워크 없이 읽는다.
    ///   - 웹: 앱에 넣지 않고 ServerData/WebGL 에 만든다. 이 폴더를 NetworkSettings.ContentUrl 아래에 올리면 경기 때 거기서 받는다.
    ///     ContentUrl 이 비어 있는 동안은 페이지와 같은 곳(StreamingAssets)에 둔다. 이때도 첫 화면의 데이터 파일에는 들지 않고 경기 때 따로 받는다.
    /// 빌드 창이든 메뉴(WebGLBuildMenu)든 모든 빌드가 거치므로 따로 고를 것이 없다. 실행 중 코드는 둘을 구분하지 않는다.
    /// </summary>
    public class ContentBuildProcessor : BuildPlayerProcessor
    {
        public const string BundledBuildPath = "[UnityEngine.AddressableAssets.Addressables.BuildPath]/[BuildTarget]";
        public const string BundledLoadPath = "{UnityEngine.AddressableAssets.Addressables.RuntimePath}/[BuildTarget]";
        private const string RemoteBuildPath = "ServerData/[BuildTarget]";

        /// <summary>Addressables 의 빌드 단계(1)보다 먼저: 그 단계가 여기서 만든 결과를 앱에 넣는다.</summary>
        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            BuildContent(buildPlayerContext.BuildPlayerOptions.target);
        }

        [MenuItem("MiniChess/Content/Build Content (Active Platform)")]
        public static void BuildForActivePlatform()
        {
            BuildContent(EditorUserBuildSettings.activeBuildTarget);
        }

        private static void BuildContent(BuildTarget target)
        {
            ContentGroupsMenu.UpdateGroups();
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            bool remote = IsRemote(target);
            SetPaths(settings, remote);

            // 이전 빌드가 남긴 파일이 섞이지 않게 비운다(이름에 해시가 붙어 덮어써지지 않는다).
            if (remote && Directory.Exists($"ServerData/{target}"))
                Directory.Delete($"ServerData/{target}", true);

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
                SetPaths(settings, false);
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"[ContentBuild] {target}: {(remote ? $"서버에서 받음 ({NetworkSettings.ContentUrl}), 올릴 폴더 ServerData/{target}" : "앱과 함께 배포")}");
        }

        private static bool IsRemote(BuildTarget target)
        {
            return target == BuildTarget.WebGL && !string.IsNullOrEmpty(NetworkSettings.ContentUrl);
        }

        private static void SetPaths(AddressableAssetSettings settings, bool remote)
        {
            AddressableAssetProfileSettings profiles = settings.profileSettings;
            string url = NetworkSettings.ContentUrl.TrimEnd('/');
            profiles.SetValue(settings.activeProfileId, ContentGroupsMenu.BuildPathVariable, remote ? RemoteBuildPath : BundledBuildPath);
            profiles.SetValue(settings.activeProfileId, ContentGroupsMenu.LoadPathVariable, remote ? $"{url}/[BuildTarget]" : BundledLoadPath);
        }
    }
}
