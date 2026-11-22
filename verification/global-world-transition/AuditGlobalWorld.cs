using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class AuditGlobalWorld
{
    public static readonly string[] Scenes = { "Day1", "Day2", "Day3", "JumpPractice", "SkillSandbox" };
    public static string Run()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty) throw new Exception("Requires saved Edit scenes.");
        var rows = new List<object>();
        var stale = new List<object>();
        foreach (string name in Scenes)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var actor = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CharacterAbilityController>(true)).Single();
                var loadout = (CharacterLoadout)new SerializedObject(actor).FindProperty("initialLoadout").objectReferenceValue;
                var mechanic = loadout.Mechanics.Single(m => m is DelayedWorldMechanicDefinition || m.GetType().Name == "Day3LoopMechanicDefinition");
                var data = new SerializedObject(mechanic);
                float seconds = (data.FindProperty("delaySeconds") ?? data.FindProperty("worldDelay")).floatValue;
                if (!Mathf.Approximately(seconds, 0.8f)) throw new Exception(name + " world delay is " + seconds);
                rows.Add(new { scene = name, loadout = loadout.name, mechanic = mechanic.GetType().Name, seconds });
                foreach (Text text in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Text>(true)))
                {
                    if (!text.text.Contains("三秒")) continue;
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(text);
                    stale.Add(new { scene = name, text.name, value = text.text,
                        sourceAsset = source == null ? "" : AssetDatabase.GetAssetPath(source), sourceText = source?.text });
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
        Directory.CreateDirectory("verification/global-world-transition");
        string json = JsonConvert.SerializeObject(new { passed = true, rows, stale }, Formatting.Indented);
        File.WriteAllText("verification/global-world-transition/audit.json", json);
        return json;
    }
}
