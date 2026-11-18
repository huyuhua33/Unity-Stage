using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
    [CustomEditor(typeof(CharacterAbilityController))]
    public sealed class CharacterAbilityControllerEditor : UnityEditor.Editor
    {
        private SkillDefinition newSkill;
        private MechanicDefinition newMechanic;
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!Application.isPlaying) return;
            var character = (CharacterAbilityController)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Grade {character.Grade} / World {character.WorldGrade}");
            EditorGUILayout.LabelField("Active", character.ActiveSkillId ?? "None");
            foreach (string id in new System.Collections.Generic.List<string>(character.SkillIds))
            {
                EditorGUILayout.BeginHorizontal();
                bool enabled = EditorGUILayout.ToggleLeft(id, character.IsSkillEnabled(id));
                if (enabled != character.IsSkillEnabled(id)) character.SetSkillEnabled(id, enabled);
                if (GUILayout.Button("Use", GUILayout.Width(45))) character.TryUseSkill(id);
                if (GUILayout.Button("Remove", GUILayout.Width(65))) character.RevokeSkill(id);
                EditorGUILayout.EndHorizontal();
            }
            foreach (string id in new System.Collections.Generic.List<string>(character.MechanicIds))
            {
                EditorGUILayout.BeginHorizontal();
                bool enabled = EditorGUILayout.ToggleLeft(id, character.IsMechanicEnabled(id));
                if (enabled != character.IsMechanicEnabled(id)) character.SetMechanicEnabled(id, enabled);
                if (GUILayout.Button("Remove", GUILayout.Width(65))) character.RemoveMechanic(id);
                EditorGUILayout.EndHorizontal();
            }
            newSkill = (SkillDefinition)EditorGUILayout.ObjectField("Grant skill", newSkill, typeof(SkillDefinition), false);
            if (newSkill != null && GUILayout.Button("Grant Skill")) character.GrantSkill(newSkill);
            newMechanic = (MechanicDefinition)EditorGUILayout.ObjectField("Add mechanic", newMechanic, typeof(MechanicDefinition), false);
            if (newMechanic != null && GUILayout.Button("Add Mechanic")) character.AddMechanic(newMechanic);
            if (!string.IsNullOrEmpty(character.LastDenial)) EditorGUILayout.HelpBox(character.LastDenial, MessageType.Info);
            Repaint();
        }
    }
}
