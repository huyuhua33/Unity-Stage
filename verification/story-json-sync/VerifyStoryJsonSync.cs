using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyStoryJsonSync
{
    private const string Folder = "verification/story-json-sync/";
    private static readonly List<string> Checks = new List<string>();
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        Checks.Add(message);
    }
    private static JObject Source() => JObject.Parse(File.ReadAllText(StoryNarrativeInstaller.SourcePath));
    private static NarrativeSequence Arrival() => AssetDatabase.LoadAssetAtPath<NarrativeSequence>(StoryNarrativeInstaller.SequencePath("day1.arrival"));
    private static string ExpectedSpeaker() => (string)Source()["sequences"].Single(s => (string)s["id"] == "day1.arrival")["steps"][0]["speaker"];
    private static void MakeArrivalStale()
    {
        var asset = Arrival();
        var data = new SerializedObject(asset);
        data.FindProperty("steps").GetArrayElementAtIndex(0).FindPropertyRelative("speaker").stringValue = "__stale_sync_probe__";
        data.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(asset);
    }
    private static async Task Until(Func<bool> ready)
    {
        double end = EditorApplication.timeSinceStartup + 8;
        while (!ready())
        {
            if (EditorApplication.timeSinceStartup > end) throw new Exception("Timed out waiting for story synchronization.");
            await Task.Delay(25);
        }
    }
    private static void Audit()
    {
        foreach (var item in Source()["sequences"].OfType<JObject>())
        {
            string id = (string)item["id"];
            var expected = item["steps"].ToObject<NarrativeSequence.Step[]>();
            var actual = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(StoryNarrativeInstaller.SequencePath(id));
            Check(actual != null && actual.Count == expected.Length, "Sequence exists with matching step count: " + id);
            for (int i = 0; i < expected.Length; i++)
            {
                var a = actual.GetStep(i);
                var b = expected[i];
                if (a.kind != b.kind || a.lineId != (b.lineId ?? "") || a.speaker != (b.speaker ?? "") ||
                    a.text != (b.text ?? "") || a.cue != (b.cue ?? "") || a.waitForCompletion != b.waitForCompletion ||
                    Mathf.Abs(a.seconds - b.seconds) > 0.0001f)
                    throw new Exception("JSON and asset differ at " + id + " step " + i);
            }
        }
        Check(true, "All dialogue text, speakers, IDs, waits and animation cues match the JSON.");
    }
    private static bool Rejects(JObject invalid)
    {
        try
        {
            typeof(StoryNarrativeInstaller).GetMethod("ValidateSource", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { invalid });
            return false;
        }
        catch (TargetInvocationException e) when (e.InnerException is InvalidDataException) { return true; }
    }
    public static async Task<string> EditorChecks()
    {
        Checks.Clear();
        var original = SceneManager.GetActiveScene();
        StoryNarrativeInstaller.SyncDialogueData();
        Audit();
        var unsaved = EditorSceneManager.NewPreviewScene();
        try
        {
            EditorSceneManager.MarkSceneDirty(unsaved);
            StoryNarrativeInstaller.SyncDialogueData();
            Check(unsaved.isDirty && unsaved.path == "", "Dialogue sync preserves unsaved scene edits.");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(unsaved);
            SceneManager.SetActiveScene(original);
        }
        try
        {
            MakeArrivalStale();
            AssetDatabase.ImportAsset(StoryNarrativeInstaller.SourcePath, ImportAssetOptions.ForceUpdate);
            await Until(() => Arrival().GetStep(0).speaker == ExpectedSpeaker());
            Check(true, "Importing the saved JSON automatically updates stale dialogue assets.");
        }
        finally { StoryNarrativeInstaller.SyncDialogueData(); }
        var duplicate = (JObject)Source().DeepClone();
        duplicate["sequences"][1]["id"] = duplicate["sequences"][0]["id"].Value<string>();
        Check(Rejects(duplicate), "Duplicate sequence IDs are rejected before asset writes.");
        var badStep = (JObject)Source().DeepClone();
        badStep["sequences"][0]["steps"][0]["kind"] = 999;
        Check(Rejects(badStep), "Invalid step kinds are rejected before asset writes.");
        Audit();
        return Save("editor");
    }
    public static string PreparePlay()
    {
        MakeArrivalStale();
        StagePlayMode.Play(GameStage.Day1);
        return "Testing the automatic sync immediately before Play Mode.";
    }
    public static async Task<string> Runtime()
    {
        Checks.Clear();
        Check(Application.isPlaying, "Day1 runs in Play Mode.");
        await Until(() => Object.FindAnyObjectByType<Day1Narrative>() != null);
        var story = Object.FindAnyObjectByType<Day1Narrative>();
        await Until(() => story.Player.IsPlaying && story.Player.StepIndex >= 0);
        Check(Arrival().GetStep(0).speaker == ExpectedSpeaker(), "Entering Play Mode synchronizes stale dialogue data.");
        var speaker = (TMP_Text)new SerializedObject(story.Player.View).FindProperty("speaker").objectReferenceValue;
        Check(speaker.text == ExpectedSpeaker(), "The actual Day1 dialogue UI displays the JSON speaker: " + speaker.text);
        var expected = Source()["sequences"].Single(s => (string)s["id"] == "day1.arrival")["steps"][0];
        Check(story.Player.View.Body.text == (string)expected["text"], "The actual Day1 dialogue UI displays the matching JSON line.");
        Check(story.Actor.HasMotionControl && !story.Actor.GetComponent<PlatformerInput>().enabled,
            "Opening dialogue retains its existing actor-control policy.");
        return Save("runtime");
    }
    private static string Save(string name)
    {
        string report = JsonConvert.SerializeObject(new { passed = true, checks = Checks }, Formatting.Indented);
        File.WriteAllText(Folder + name + "-verification.json", report);
        return report;
    }
}
