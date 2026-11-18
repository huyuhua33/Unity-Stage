using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
    [CustomEditor(typeof(DrunkStatusManager))]
    public sealed class DrunkStatusManagerEditor : UnityEditor.Editor
    {
        private DrunkState requestedState;
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var manager = (DrunkStatusManager)target;
            SerializedProperty targetProperty = serializedObject.FindProperty("target");
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(targetProperty);
            bool changedTarget = EditorGUI.EndChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onStateChanged"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onWorldStateChanged"));
            serializedObject.ApplyModifiedProperties();
            if (changedTarget && Application.isPlaying) manager.BindTarget((CharacterAbilityController)targetProperty.objectReferenceValue);
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Play mode: choose Sober / Drunk1 / Drunk2 / Drunk3. World changes keep the configured delay.", MessageType.Info);
                return;
            }
            if (!manager.IsBound) { EditorGUILayout.HelpBox("Assign a target character.", MessageType.Warning); return; }
            EditorGUILayout.LabelField("Character", manager.CurrentState.ToString());
            EditorGUILayout.LabelField("World", manager.WorldState + (manager.IsTransitioning ? " (pending)" : ""));
            requestedState = (DrunkState)EditorGUILayout.EnumPopup("Requested state", requestedState);
            if (GUILayout.Button("Apply State")) manager.TrySetState(requestedState);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Sober")) manager.SetSober();
            if (GUILayout.Button("Drunk1")) manager.SetDrunk1();
            if (GUILayout.Button("Drunk2")) manager.SetDrunk2();
            if (GUILayout.Button("Drunk3")) manager.SetDrunk3();
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(manager.LastDenial)) EditorGUILayout.HelpBox(manager.LastDenial, MessageType.Info);
            Repaint();
        }
    }
}
