using System.Collections.Generic;
using System.IO;
using System.Linq;
using MiniChess.Client.Bootstrap;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace MiniChess.Client.Editor
{
    /// <summary>
    /// 따로 받는 자원(Addressables)의 묶음을 프로젝트 에셋대로 맞춘다. 빌드할 때 자동으로 돌고(ContentBuildProcessor), 새 캐릭터나 맵을 넣은 뒤 에디터에서 확인하려면 메뉴로 돌린다.
    ///   - Battle: 전투 공용 자원(BattleCommonAssets)
    ///   - CharacterInfo: 캐릭터마다 한 묶음(CharacterVisual). 로비에서 받으므로 전투 자원과 에셋을 나눠 쓰지 않는다
    ///   - Characters: 캐릭터마다 한 묶음(CharacterBattleVisual)
    ///   - Maps: 맵 씬마다 한 묶음(Assets/Scenes 의 "...Map" 씬)
    ///   - Shared: 위 묶음 둘 이상이 같이 쓰는 에셋. 따로 묶지 않으면 묶음마다 복사되어 들어간다. 의존성을 보고 매번 다시 정한다.
    /// 맵 텍스처의 웹용 크기도 함께 맞춘다(MapTextureWebSize).
    /// 묶음을 손으로 고치지 않는다(다시 돌리면 이 규칙대로 돌아간다). 앱에 넣을지 서버에서 받을지는 프로필이 정한다(ContentBuildProcessor).
    /// </summary>
    public static class ContentGroupsMenu
    {
        public const string BuildPathVariable = "Content.BuildPath";
        public const string LoadPathVariable = "Content.LoadPath";

        private const string CommonPath = "Assets/Art/Battle/BattleCommon.asset";
        private const string MapFolder = "Assets/Scenes";
        private const string MapSuffix = "Map";

        [MenuItem("MiniChess/Content/Update Content Groups")]
        public static void UpdateGroups()
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            Configure(settings);

            var battle = new Dictionary<string, string> { [CommonPath] = ContentAddress.BattleCommon };
            Dictionary<string, string> infos = FindAssets("t:CharacterVisual", "Assets/Art")
                .ToDictionary(path => path, path => ContentAddress.CharacterInfo(AssetDatabase.LoadAssetAtPath<CharacterVisual>(path).CharacterId));
            Dictionary<string, string> characters = FindAssets("t:CharacterBattleVisual", "Assets/Art")
                .ToDictionary(path => path, path => ContentAddress.Character(AssetDatabase.LoadAssetAtPath<CharacterBattleVisual>(path).CharacterId));
            Dictionary<string, string> maps = FindAssets("t:Scene", MapFolder)
                .Where(path => Path.GetDirectoryName(path).Replace('\\', '/') == MapFolder && Path.GetFileNameWithoutExtension(path).EndsWith(MapSuffix))
                .ToDictionary(path => path, path => ContentAddress.Map(Path.GetFileNameWithoutExtension(path)));

            if (AssetDatabase.LoadAssetAtPath<BattleCommonAssets>(CommonPath) == null)
                Debug.LogError($"[ContentGroupsMenu] 전투 공용 자원이 없음: {CommonPath}");

            List<string> roots = battle.Keys.Concat(infos.Keys).Concat(characters.Keys).Concat(maps.Keys).ToList();
            Dictionary<string, string> shared = FindShared(roots).ToDictionary(path => path, path => path);

            const BundledAssetGroupSchema.BundlePackingMode together = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
            const BundledAssetGroupSchema.BundlePackingMode separately = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
            SetGroup(settings, "Battle", together, battle);
            SetGroup(settings, "CharacterInfo", separately, infos);
            SetGroup(settings, "Characters", separately, characters);
            SetGroup(settings, "Maps", separately, maps);
            SetGroup(settings, "Shared", together, shared);
            // Unity 기본 셰이더의 묶음은 기본 그룹의 위치를 따른다. 다른 묶음과 함께 배포되도록 우리 그룹을 기본으로 둔다.
            settings.DefaultGroup = settings.FindGroup("Shared");

            int resized = MapTextureWebSize.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log($"[ContentGroupsMenu] 캐릭터 {characters.Count}, 맵 {maps.Count}, 같이 쓰는 에셋 {shared.Count}, 웹용 크기를 바꾼 맵 텍스처 {resized}");
        }

        private static void Configure(AddressableAssetSettings settings)
        {
            settings.BuildRemoteCatalog = false;
            settings.DisableCatalogUpdateOnStartup = true;
            // 플레이어 빌드 직전에 ContentBuildProcessor 가 만든다(실패하면 빌드를 멈추려고).
            settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer;

            AddressableAssetProfileSettings profiles = settings.profileSettings;
            if (!profiles.GetVariableNames().Contains(BuildPathVariable))
                profiles.CreateValue(BuildPathVariable, ContentBuildProcessor.BundledBuildPath);
            if (!profiles.GetVariableNames().Contains(LoadPathVariable))
                profiles.CreateValue(LoadPathVariable, ContentBuildProcessor.BundledLoadPath);
        }

        private static void SetGroup(
            AddressableAssetSettings settings, string name, BundledAssetGroupSchema.BundlePackingMode packing, Dictionary<string, string> addresses)
        {
            AddressableAssetGroup group = settings.FindGroup(name)
                ?? settings.CreateGroup(name, false, false, false, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));

            var schema = group.GetSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(settings, BuildPathVariable);
            schema.LoadPath.SetVariableByName(settings, LoadPathVariable);
            schema.BundleMode = packing;
            // 웹은 LZMA 를 풀지 못한다. 파일 이름에 해시를 붙여, 서버에 새 버전을 올려도 이전 앱이 받는 파일을 덮어쓰지 않는다.
            schema.Compression = BundledAssetGroupSchema.BundleCompressionMode.LZ4;
            schema.BundleNaming = BundledAssetGroupSchema.BundleNamingStyle.AppendHash;
            EditorUtility.SetDirty(schema);

            Dictionary<string, string> byGuid = addresses.ToDictionary(pair => AssetDatabase.AssetPathToGUID(pair.Key), pair => pair.Value);
            foreach (AddressableAssetEntry stale in group.entries.Where(entry => !byGuid.ContainsKey(entry.guid)).ToList())
                settings.RemoveAssetEntry(stale.guid, false);
            foreach (KeyValuePair<string, string> pair in byGuid.OrderBy(pair => pair.Value))
                settings.CreateOrMoveEntry(pair.Key, group, false, false).SetAddress(pair.Value, false);
            EditorUtility.SetDirty(group);
            EditorUtility.SetDirty(settings);
        }

        /// <summary>둘 이상의 묶음(roots)이 의존하는 에셋.</summary>
        private static IEnumerable<string> FindShared(List<string> roots)
        {
            return roots
                .SelectMany(root => AssetDatabase.GetDependencies(root, true).Distinct())
                .GroupBy(path => path)
                .Where(users => users.Count() > 1 && !roots.Contains(users.Key) && CanBundle(users.Key))
                .Select(users => users.Key)
                .OrderBy(path => path);
        }

        /// <summary>스크립트와 Resources 에셋은 묶음에 넣을 수 없다.</summary>
        private static bool CanBundle(string path)
        {
            string extension = Path.GetExtension(path);
            return path.StartsWith("Assets/") && extension != ".cs" && extension != ".dll" && extension != ".hlsl" && extension != ".cginc"
                && !path.Contains("/Resources/") && !path.Contains("/Editor/");
        }

        private static IEnumerable<string> FindAssets(string filter, string folder)
        {
            return AssetDatabase.FindAssets(filter, new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct();
        }
    }
}
