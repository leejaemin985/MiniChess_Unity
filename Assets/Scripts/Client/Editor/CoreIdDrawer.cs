using System.Collections.Generic;
using MiniChess.Client.Common;
using MiniChess.Client.Visuals;
using UnityEditor;
using UnityEngine;

namespace MiniChess.Client.Editor
{
    /// <summary>[CoreId] 문자열 필드를 그 종류의 코어 Id 드롭다운으로 그린다.</summary>
    [CustomPropertyDrawer(typeof(CoreIdAttribute))]
    public class CoreIdDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            CoreIdKind kind = ((CoreIdAttribute)attribute).Kind;
            var ids = new List<string> { string.Empty };
            var options = new List<GUIContent> { new GUIContent("(없음)") };
            foreach (string id in CoreIds.Get(kind))
            {
                ids.Add(id);
                // 드롭다운은 '/' 를 하위 메뉴로 해석하므로 바꿔 쓴다.
                options.Add(new GUIContent(CoreIds.Describe(kind, id).Replace(" / ", ", ").Replace('/', ',')));
            }

            string current = property.stringValue ?? string.Empty;
            int index = ids.IndexOf(current);
            if (index < 0)
            {
                // 코어에서 사라진 Id 도 값은 보존해 보여준다.
                ids.Add(current);
                options.Add(new GUIContent($"{current} (코어에 없음)"));
                index = ids.Count - 1;
            }

            EditorGUI.BeginProperty(position, label, property);
            int selected = EditorGUI.Popup(position, label, index, options.ToArray());
            if (selected != index)
                property.stringValue = ids[selected];
            EditorGUI.EndProperty();
        }
    }
}
