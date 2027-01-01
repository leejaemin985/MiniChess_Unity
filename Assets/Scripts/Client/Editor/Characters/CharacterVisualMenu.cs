using System.Linq;
using MiniChess.Client.Visuals;
using MiniChess.Core.Characters;
using UnityEditor;
using UnityEngine;

namespace MiniChess.Client.Editor
{
    /// <summary>
    /// 코어 캐릭터마다 정보(CharacterVisual)와 전투 자원(CharacterBattleVisual) 에셋을 만들고 묶음(ContentGroupsMenu)에 넣는다.
    /// 이미 있는 에셋은 건드리지 않으므로, 캐릭터가 추가될 때마다 다시 실행하면 빠진 것만 채운다.
    /// 일러스트와 얼굴 영역, 스킬 설명, 무기와 이펙트는 만들어진 에셋에서 직접 지정한다.
    /// </summary>
    public static class CharacterVisualMenu
    {
        private const string VisualFolder = "Assets/Art/CharacterVisuals";
        public const string BattleVisualFolder = VisualFolder + "/Battle";

        [MenuItem("MiniChess/Create Missing Character Visuals")]
        public static void CreateMissing()
        {
            EnsureFolder(BattleVisualFolder);
            int created = PieceModules.All.Sum(piece => Create<CharacterVisual>(VisualFolder, piece.Id) + Create<CharacterBattleVisual>(BattleVisualFolder, piece.Id));
            AssetDatabase.SaveAssets();
            ContentGroupsMenu.UpdateGroups();
            Debug.Log($"[CharacterVisualMenu] 새 에셋 {created}개 ({VisualFolder})");
        }

        /// <summary>캐릭터의 에셋이 없으면 만든다. 만든 수(0 또는 1).</summary>
        private static int Create<T>(string folder, string characterId) where T : ScriptableObject
        {
            string path = $"{folder}/{characterId}.asset";
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
                return 0;

            var visual = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(visual, path);
            var visualObject = new SerializedObject(visual);
            visualObject.FindProperty("characterId").stringValue = characterId;
            visualObject.ApplyModifiedPropertiesWithoutUndo();
            return 1;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
