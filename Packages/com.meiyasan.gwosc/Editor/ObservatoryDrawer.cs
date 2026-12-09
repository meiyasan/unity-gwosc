using UnityEditor;
using UnityEngine;

namespace Gwosc.Editor
{
    /// <summary>The director's interferometer chosen from the event's observatories by name ("L1  LIGO Livingston"),
    /// the first to see the wave at the top; a plain number until the director has built its event.</summary>
    [CustomPropertyDrawer(typeof(ObservatoryAttribute))]
    public class ObservatoryDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var director = property.serializedObject.targetObject as MergerDirector;
            var list = director != null ? director.Detectors : null;
            if (list == null || list.Count == 0 || property.serializedObject.isEditingMultipleObjects)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }
            var names = new GUIContent[list.Count];
            for (int i = 0; i < list.Count; i++) names[i] = new GUIContent($"{list[i].Code}  {list[i].Name}");
            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.BeginChangeCheck();
            int chosen = EditorGUI.Popup(position, label, Mathf.Clamp(property.intValue, 0, list.Count - 1), names);
            if (EditorGUI.EndChangeCheck()) property.intValue = chosen;
            EditorGUI.EndProperty();
        }
    }
}
