using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ResizeDialogue
{
    private static readonly string[] Assets =
    {
        "Assets/Prefabs/Presentation/Narrative System.prefab", "Assets/Prefabs/OMDB_InteractiveIntro.prefab",
        "Assets/Scenes/Opening.unity", "Assets/Scenes/IntroDemo.unity", "Assets/Scenes/Day1.unity",
        "Assets/Scenes/Day2.unity", "Assets/Scenes/DialogueDemo.unity"
    };
    private static void Backup(string path)
    {
        string target = "verification/dialogue-size/before/" + path;
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        if (!File.Exists(target)) File.Copy(path, target);
    }
    private static int ResizeLoaded()
    {
        int count = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!Assets.Contains(scene.path)) continue;
            bool clean = !scene.isDirty;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.font == null || !text.font.name.Contains("Naikai SemiBold") || text.fontSize != 80) continue;
                    text.fontSize = 64;
                    if (PrefabUtility.IsPartOfPrefabInstance(text)) PrefabUtility.RecordPrefabInstancePropertyModifications(text);
                    EditorUtility.SetDirty(text);
                    count++;
                }
                foreach (var text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                {
                    if (text.font == null || !text.font.name.Contains("NaikaiFont-SemiBold") || text.fontSize != 80) continue;
                    text.fontSize = 64;
                    if (PrefabUtility.IsPartOfPrefabInstance(text)) PrefabUtility.RecordPrefabInstancePropertyModifications(text);
                    EditorUtility.SetDirty(text);
                    count++;
                }
            }
            if (!EditorApplication.isPlaying && clean && scene.isDirty) EditorSceneManager.SaveScene(scene);
        }
        Canvas.ForceUpdateCanvases();
        return count;
    }
    private static void UpdateDefaults()
    {
        foreach (string path in new[] {
            "Assets/Scripts/Editor/Stages/IntroStageBuilder.cs",
            "Assets/Scripts/Editor/Stages/NarrativeInstaller.cs",
            "Assets/Scripts/Editor/Stages/StoryNarrativeInstaller.cs",
            "Docs/Narrative.md", "Docs/Day2.md",
            "verification/narrative/VerifyNarrative.cs", "verification/story-dialogue/VerifyStoryDialogue.cs" })
        {
            string before = File.ReadAllText(path);
            string after = before.Replace("fontSize=80", "fontSize=64").Replace("fontSize = 80", "fontSize = 64")
                .Replace("fontSize == 80", "fontSize == 64").Replace("80px", "64px").Replace("80 reference pixels", "64 reference pixels")
                .Replace("Label(t,\"Dialogue\",font,80,", "Label(t,\"Dialogue\",font,64,")
                .Replace("Label(\"Dialogue\", panel.transform, font, 80,", "Label(\"Dialogue\", panel.transform, font, 64,");
            if (after == before) continue;
            Backup(path);
            File.WriteAllText(path, after);
        }
    }
    private static void AfterPlay(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= AfterPlay;
        ResizeLoaded();
        UpdateDefaults();
        AssetDatabase.Refresh();
        File.WriteAllText("verification/dialogue-size/defaults-synced.txt", "Dialogue defaults synced to 64px after Play Mode ended.");
    }
    public static object Apply()
    {
        var changed = new List<string>();
        foreach (string path in Assets)
        {
            string before = File.ReadAllText(path);
            string after = Regex.Replace(before, @"(?m)^(\s*(?:m_fontSize|m_fontSizeBase|m_FontSize|m_MaxSize): )80([ \t]*\r?$)", "${1}64${2}");
            after = Regex.Replace(after, @"(propertyPath: (?:m_fontSize|m_fontSizeBase|m_FontData\.m_FontSize|m_FontData\.m_MaxSize)\r?\n\s*value: )80\b", "${1}64");
            if (after == before) continue;
            Backup(path); File.WriteAllText(path, after); changed.Add(path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
        int live = ResizeLoaded();
        bool deferred = EditorApplication.isPlaying;
        if (deferred) EditorApplication.playModeStateChanged += AfterPlay;
        else { UpdateDefaults(); AssetDatabase.Refresh(); }
        var result = new { fontSize = 64, savedAssets = changed, liveTextsUpdated = live, preservedPlayMode = EditorApplication.isPlaying, defaultsSyncAfterPlay = deferred };
        Directory.CreateDirectory("verification/dialogue-size");
        File.WriteAllText("verification/dialogue-size/result.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
        return result;
    }
}
