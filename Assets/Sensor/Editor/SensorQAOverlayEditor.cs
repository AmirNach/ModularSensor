using UnityEditor;
using UnityEngine;

namespace SensorSystem
{
    /// <summary>The QA overlay's inspector: the key field only shows when a key is used, with a warning when it cannot be read.</summary>
    [CustomEditor(typeof(SensorQAOverlay))]
    public class SensorQAOverlayEditor : Editor
    {
        private const string OpenWithField = "_openWith";
        private const string ToggleKeyField = "_toggleKey";

        /// <summary>True when this mode uses a key, so the key field is shown.</summary>
        public static bool ShowsKeyField(SensorQAOverlay.OpenMode mode) => mode != SensorQAOverlay.OpenMode.ButtonOnly;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var mode = (SensorQAOverlay.OpenMode)serializedObject.FindProperty(OpenWithField).intValue;
            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (property.propertyPath == "m_Script")
                {
                    using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(property);
                    continue;
                }

                if (property.propertyPath == ToggleKeyField)
                {
                    if (!ShowsKeyField(mode)) continue;

                    EditorGUILayout.PropertyField(property);
                    var key = (KeyCode)property.intValue;
                    if (!SensorDebugKeys.CanRead(key))
                    {
                        EditorGUILayout.HelpBox(key == KeyCode.None
                            ? "No key is set, so only the button opens the panel."
                            : $"{key} is not a keyboard key this project can read. Pick another key.", MessageType.Warning);
                    }
                    continue;
                }

                EditorGUILayout.PropertyField(property, true);
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
