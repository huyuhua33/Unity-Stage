using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FinalizeOrganization
{
    public static string RepairEventTypeNames()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Repair serialized event metadata in Edit mode.");

        const string path = "Assets/Scenes/Day2.unity";
        Scene scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (scene.isLoaded && scene.isDirty)
            throw new InvalidOperationException("Preserve the user's unsaved Day2 scene first.");
        string backup = "verification/project-organization/before/" + path;
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        if (!File.Exists(backup)) File.Copy(path, backup);
        int changed = 0;
        try
        {
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            JObject renames = (JObject)JObject.Parse(File.ReadAllText("verification/project-organization/baseline.json"))["renames"];
            foreach (LevelProgressController progress in scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<LevelProgressController>(true)))
            {
                var serialized = new SerializedObject(progress);
                SerializedProperty calls = serialized.FindProperty("onRespawn.m_PersistentCalls.m_Calls");
                for (int i = 0; i < calls.arraySize; i++)
                {
                    SerializedProperty call = calls.GetArrayElementAtIndex(i);
                    SerializedProperty typeName = call.FindPropertyRelative("m_TargetAssemblyTypeName");
                    foreach (JProperty rename in renames.Properties())
                    {
                        string oldName = "OverMyDeadBody." + rename.Name + ", Assembly-CSharp";
                        if (typeName.stringValue != oldName) continue;
                        typeName.stringValue = "OverMyDeadBody." + (string)rename.Value + ", Assembly-CSharp";
                        changed++;
                    }
                    UnityEngine.Object target = call.FindPropertyRelative("m_Target").objectReferenceValue;
                    string method = call.FindPropertyRelative("m_MethodName").stringValue;
                    if (target == null || UnityEngine.Events.UnityEventBase.GetValidMethodInfo(target, method, Type.EmptyTypes) == null)
                        throw new InvalidOperationException("Broken persistent respawn listener: " + method);
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            if (changed > 0 && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save Day2 event metadata.");
        }
        finally
        {
            if (opened && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }
        File.WriteAllText("verification/project-organization/event-migration.json",
            new JObject { ["passed"] = true, ["scene"] = path, ["eventTypeNamesUpdated"] = changed }.ToString(), new UTF8Encoding(false));
        return "Updated " + changed + " persistent listener type names; targets and ResetShuttle methods remain valid.";
    }
}
