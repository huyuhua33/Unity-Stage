using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DG.Tweening;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using OverMyDeadBody.Editor;
using TMPro;
using UniRx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyStoryDialogue
{
    private const string Root = "verification/story-dialogue/";
    private const string ShortChant = "阿彌陀佛阿彌陀佛阿彌陀佛阿彌陀佛阿彌陀佛阿彌陀佛";
    private static readonly List<string> checks = new();
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        checks.Add(message);
    }
    private static T Read<T>(Object target, string field) where T : Object =>
        (T)new SerializedObject(target).FindProperty(field).objectReferenceValue;
    private static void Write(string file, object value) => File.WriteAllText(Root + file, JsonConvert.SerializeObject(value, Formatting.Indented));
    private static async Task Wait(float seconds)
    {
        double until = Time.realtimeSinceStartupAsDouble + seconds;
        int frame = Time.frameCount;
        double timeout = EditorApplication.timeSinceStartup + seconds + 10;
        do
        {
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Editor player loop stopped advancing.");
            await Task.Delay(12);
        } while (Time.realtimeSinceStartupAsDouble < until || Time.frameCount <= frame);
    }
    private static async Task Until(Func<bool> condition, float seconds = 5f)
    {
        double timeout = EditorApplication.timeSinceStartup + seconds;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup >= timeout) throw new Exception("Timed out waiting for a gameplay condition.");
            await Task.Delay(12);
        }
    }
    private static async Task Drain(LevelNarrative story, Action observe = null)
    {
        double timeout = EditorApplication.timeSinceStartup + 15;
        do
        {
            observe?.Invoke();
            var player = story.Player;
            if (player.IsPlaying && player.StepIndex >= 0 && player.StepIndex < player.Sequence.Count &&
                player.Sequence.GetStep(player.StepIndex).kind == NarrativeSequence.StepKind.Dialogue) player.Advance();
            await Wait(0.025f);
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Story stalled at " + story.CurrentEntry + "/" + story.Player.WaitingCue);
        } while (story.Player.IsPlaying || story.CurrentEntry != null);
    }
    private static async Task Load(string name)
    {
        var operation = SceneManager.LoadSceneAsync("Assets/Scenes/" + name + ".unity");
        await Until(() => operation.isDone);
        await Wait(0.15f);
    }

    public static string Audit()
    {
        checks.Clear();
        var source = JObject.Parse(File.ReadAllText(StoryNarrativeInstaller.SourcePath));
        var imported = new List<string>();
        foreach (var item in source["sequences"])
        {
            string id = (string)item["id"];
            var asset = AssetDatabase.LoadAssetAtPath<NarrativeSequence>(StoryNarrativeInstaller.SequencePath(id));
            Check(asset != null && asset.Validate(out _) && asset.Count == item["steps"].Count(), id + ": valid authored sequence.");
            int index = 0;
            foreach (var step in item["steps"])
            {
                var actual = asset.GetStep(index++);
                if ((string)step["kind"] != "Dialogue") continue;
                Check(actual.text == (string)step["text"] && actual.lineId == (string)step["lineId"], actual.lineId + ": exact source text.");
                if (actual.lineId.StartsWith("story.")) imported.Add(actual.text);
            }
        }
        var document = JObject.Parse(File.ReadAllText(Root + "source-document.json"));
        string[] quoted = document["paragraphs"].SelectMany(p => Regex.Matches((string)p["text"], "「([^」]*)」").Cast<Match>().Select(m => m.Groups[1].Value)).ToArray();
        string originalChant = string.Concat(Enumerable.Repeat("阿彌陀佛", 20));
        var expected = quoted.Select(s => s switch
        {
            "咦⋯⋯奇怪⋯⋯" => "咦？奇怪⋯⋯",
            _ when s == originalChant => ShortChant,
            _ => s
        });
        Check(quoted.Length == 26 && expected.OrderBy(s => s).SequenceEqual(imported.OrderBy(s => s)),
            "All 26 source lines are represented, including the revised final intro line and shortened chant.");
        var intro = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/OMDB_InteractiveIntro.prefab").GetComponent<IntroStage>();
        Check(intro.OpeningDialogue != null && Enumerable.Range(0, intro.OpeningDialogue.Count)
            .Count(i => intro.OpeningDialogue.GetStep(i).kind == NarrativeSequence.StepKind.Dialogue) == 4,
            "Opening is bound to all four source lines and shared presentation cues.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            foreach (string name in new[] { "Day1", "Day2" })
            {
                string path = "Assets/Scenes/" + name + ".unity";
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var story = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelNarrative>(true)).Single();
                Check(story.Player != null && story.Actor != null, name + ": scene-local player and actor bound.");
                Check(story.Player.View.Body.fontSize == 64 && story.Player.View.Body.color == Color.white && !story.Player.View.Body.enableAutoSizing,
                    name + ": fixed 64px white dialogue.");
                if (name == "Day1")
                    Check(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelNarrativeTrigger>(true)).Any(t => t.Story == story && t.EntryId == "day1.tunnel") && Read<TunnelCardPlayers>(story, "cardPlayers") != null, "Day1 has a separate interior dialogue trigger and the real escape condition.");
                else
                {
                    Check(Read<Day3Bottle>(story, "firstBottle").name == "Beer 01", "Day2 binds the first ground bottle.");
                    Check(Read<WorldStageObject>(story, "firstChangedGround") != null, "Day2 binds actual changed ground.");
                    Check(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NarrativeContactCaption>(true)).Count() == 2,
                        "Both street NPCs have nonblocking contact captions.");
                }
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        Write("audit.json", new { passed = true, checks });
        return JsonConvert.SerializeObject(new { passed = true, count = checks.Count });
    }

    public static string Prepare()
    {
        var setup = EditorSceneManager.GetSceneManagerSetup();
        Check(!EditorApplication.isPlaying && setup.All(s => !SceneManager.GetSceneByPath(s.path).isDirty), "Original edit scenes are clean.");
        Write("editor-before.json", new { scenes = setup.Select(s => new { s.path, s.isLoaded, s.isActive }),
            selection = AssetDatabase.GetAssetPath(Selection.activeObject), Application.runInBackground });
        StagePlayMode.Play(GameStage.Day1);
        return "Started isolated Day1 story verification.";
    }

    public static async Task<string> Run()
    {
        checks.Clear();
        int startFrame = Time.frameCount;
        try
        {
            if (EditorApplication.isPlaying && SceneManager.GetActiveScene().name != "Day1") await Load("Day1");
            Check(EditorApplication.isPlaying && SceneManager.GetActiveScene().name == "Day1", "Verification starts in Day1 Play Mode.");
            var day1 = Object.FindAnyObjectByType<Day1Narrative>();
            await Until(() => day1.CurrentEntry == "day1.arrival");
            var actor = day1.Actor;
            var input = actor.GetComponent<PlatformerInput>();
            float startX = actor.Position.x;
            Check(!input.enabled && actor.HasMotionControl, "Day1 arrival locks normal character input.");
            Check(day1.Player.Sequence.GetStep(0).text == "咦，我怎麼睡著了？", "Day1 opens with the document's wake-up line.");
            await Until(() => day1.Player.StepIndex == 0 && day1.Player.View.IsRevealed);
            Preview("day1-arrival.png");
            bool alarmSeen = false;
            var alarm = actor.transform.Find("Story Exclamation");
            await Drain(day1, () => alarmSeen |= alarm.gameObject.activeSelf);
            Check(day1.HasCompleted("day1.arrival") && actor.Position.x > startX + 0.4f, "Day1 takes the authored short approach before handing back control.");
            Check(alarmSeen && !alarm.gameObject.activeSelf, "Exclamation appears during surprise and is cleaned up.");
            Check(input.enabled && !actor.HasMotionControl && !day1.GetComponentInChildren<NarrativeCaption>(true).IsShowing,
                "Arrival restores movement without an extra jump caption.");
            var glass = Object.FindObjectsByType<Collider2D>().Where(c => c.name.StartsWith("Glass ")).OrderBy(c => c.bounds.min.x).First();
            Check(actor.GetComponent<Collider2D>().bounds.max.x < glass.bounds.min.x, "Approach stops safely before the real glass hazard.");

            actor.Relocate(new Vector2(43.42f, 5.125f)); Physics2D.SyncTransforms();
            await Wait(0.12f);
            Check(Object.FindAnyObjectByType<StageSecretTunnel>().IsRevealed && !day1.Player.IsPlaying, "Entrance contact opens the passage without starting its dialogue.");
            actor.Relocate(new Vector2(45.1f, 5.125f)); Physics2D.SyncTransforms();
            await Until(() => day1.CurrentEntry == "day1.tunnel");
            Check(Object.FindAnyObjectByType<StageSecretTunnel>().IsRevealed, "Full interior entry starts dialogue while the passage remains open.");
            day1.Player.Cancel();
            await Wait(0.12f);
            Check(!day1.Player.IsPlaying, "Cancelling a held trigger does not immediately reopen the same dialogue.");
            actor.Relocate(new Vector2(41f, 5.74f)); Physics2D.SyncTransforms();
            await Wait(0.1f);
            actor.Relocate(new Vector2(45.1f, 5.125f)); Physics2D.SyncTransforms();
            await Until(() => day1.CurrentEntry == "day1.tunnel");
            await Drain(day1);
            actor.Relocate(new Vector2(50.6f, 5.125f)); Physics2D.SyncTransforms();
            await Until(() => day1.CurrentEntry == "day1.cards");
            var pair = Object.FindAnyObjectByType<TunnelCardPlayers>();
            Check(pair.HasTriggered, "Card-player escape triggers the matching conversation.");
            await Drain(day1);
            await Wait(0.7f);
            Check(pair.HasEscaped && day1.HasCompleted("day1.cards"), "NPC escape and dialogue both finish.");
            actor.GetComponent<LevelProgressController>().Respawn();
            await Wait(0.15f);
            Check(day1.HasCompleted("day1.arrival") && day1.HasCompleted("day1.tunnel") && !day1.Player.IsPlaying,
                "Checkpoint respawn keeps completed dialogue from repeating.");
            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Until(() => day1.CurrentEntry == "day1.arrival");
            Check(!day1.HasCompleted("day1.tunnel"), "Full restart rearms authored story entries.");
            day1.Player.Cancel();

            await Load("Day2");
            var day2 = Object.FindAnyObjectByType<Day2Narrative>();
            await Until(() => day2.CurrentEntry == "day2.arrival");
            actor = day2.Actor;
            var character = actor.GetComponent<CharacterAbilityController>();
            var animator = actor.GetComponentInChildren<Animator>();
            bool drinkSeen = false;
            await Drain(day2, () => drinkSeen |= animator.GetInteger("Action") == 1);
            Check(drinkSeen && character.Grade == 0, "Arrival plays the real drink presentation without inventing extra drunkenness.");
            var bottle = Read<Day3Bottle>(day2, "firstBottle");
            actor.Relocate((Vector2)bottle.transform.position + Vector2.up * 0.9f); Physics2D.SyncTransforms();
            await Until(() => day2.CurrentEntry == "day2.first-bottle");
            Check(bottle.IsTaken && character.Grade == 1, "Collecting the actual first bottle starts its tutorial at grade one.");
            float groundY = actor.Position.y;
            bool propelled = false, zoomSeen = false;
            var room = Object.FindAnyObjectByType<RoomCameraController>();
            float normalSize = room.GetComponent<Camera>().orthographicSize;
            await Drain(day2, () =>
            {
                propelled |= actor.Position.y > groundY + 0.5f && actor.Velocity.y > 1;
                zoomSeen |= room.GetComponent<Camera>().orthographicSize < normalSize * 0.85f;
            });
            Check(propelled && zoomSeen && actor.IsGrounded, "First-fart tutorial uses real propulsion, camera zoom and actual landing.");
            Check(!actor.HasMotionControl && actor.GetComponent<PlatformerInput>().enabled && character.MaximumGrade == 2,
                "Tutorial returns normal controls and preserves Day2's grade cap.");
            Check(day2.GetComponentInChildren<NarrativeCaption>(true).CurrentText.Contains("J"), "Skill tutorial shows the existing J binding.");
            actor.Relocate(new Vector2(5f, 2.1f)); Physics2D.SyncTransforms();
            await Until(() => actor.IsGrounded);
            day2.Player.TryPlay(AssetDatabase.LoadAssetAtPath<NarrativeSequence>(StoryNarrativeInstaller.SequencePath("day2.first-bottle")), actor);
            await Until(() => day2.Player.StepIndex == 0);
            day2.Player.Advance(); day2.Player.Advance();
            await Until(() => day2.Player.WaitingCue == "actor.first-fart" && actor.Velocity.y > 1f);
            day2.Player.Cancel();
            Check(!actor.HasMotionControl && character.ActiveSkillId == null && actor.GetComponent<PlatformerInput>().enabled,
                "Cancelling the real fart cue releases skill and dialogue ownership and restores input.");
            await Until(() => actor.IsGrounded);
            await Until(() => !character.IsWorldPending, 5);
            Check(character.WorldGrade == 1, "World change still uses the shared delayed mechanic.");
            Check(day2.CurrentEntry == null, "Offscreen road changes do not start dialogue.");
            actor.Relocate(new Vector2(42f, 2.1f)); Physics2D.SyncTransforms();
            room.RequestCut();
            await Until(() => actor.IsGrounded); await Wait(0.2f);
            Check(character.TrySetGrade(0), "Schedule a real road change in view.");
            await Until(() => character.WorldGrade == 0 && !character.IsWorldPending);
            Check(day2.CurrentEntry == null, "Terrain changes before the observation dialogue.");
            await Until(() => day2.CurrentEntry == "day2.world-change");
            Check(Read<WorldStageObject>(day2, "firstChangedGround").Content.activeSelf, "A witnessed actual terrain change triggers the road dialogue.");
            await Until(() => day2.Player.StepIndex == 0 && day2.Player.View.IsRevealed);
            Check(!day2.GetComponentInChildren<NarrativeCaption>(true).IsShowing, "New dialogue dismisses the previous tutorial caption.");
            Preview("day2-world-change.png");
            await Drain(day2);

            var contacts = Object.FindObjectsByType<NarrativeContactCaption>();
            var caption = day2.GetComponentInChildren<NarrativeCaption>(true);
            // The cycling NPC reaches the exit lane. Isolate caption probes from scene-transition probes.
            var exits = Object.FindObjectsByType<LevelTrigger>().Where(t => new SerializedObject(t).FindProperty("kind").enumValueIndex == (int)LevelTrigger.Kind.Exit)
                .Select(t => t.GetComponent<Collider2D>()).ToArray();
            foreach (var exit in exits) exit.enabled = false;
            foreach (string npc in new[] { "Drunk", "Amitabha Sister" })
            {
                var contact = contacts.Single(c => c.transform.parent.name == npc);
                actor.Relocate(contact.GetComponent<Collider2D>().bounds.center); Physics2D.SyncTransforms();
                await Until(() => caption.IsShowing && caption.CurrentText.Contains(npc == "Drunk" ? "乾啦" : "被超度"));
                Check(!day2.Player.IsPlaying && actor.GetComponent<PlatformerInput>().enabled, npc + ": actual contact shows its quip without taking input.");
                if (npc == "Amitabha Sister")
                {
                    await Until(() => caption.CurrentText.StartsWith("阿彌陀佛姐："), 5);
                    var captionText = Read<TMP_Text>(caption, "text");
                    Check(caption.CurrentText == "阿彌陀佛姐：" + ShortChant && captionText.textInfo.pageCount == 1,
                        "The full in-game chant fits on one caption page.");
                }
            }
            foreach (var exit in exits) exit.enabled = true;

            await Load("Opening");
            var intro = Object.FindAnyObjectByType<IntroStage>();
            intro.keyboardControl = false; intro.Replay();
            var opening = intro.DialoguePlayer;
            await Until(() => { if (opening.StepIndex < 5) opening.Advance(); return opening.StepIndex == 5; });
            opening.Advance();
            var openingBody = opening.View.Body;
            Check(openingBody.text == intro.OpeningDialogue.GetStep(5).text && intro.background.sprite == intro.shots[2],
                "Opening shows the previously missing send-data line on the computer shot.");
            Check(openingBody.fontSize == 64 && openingBody.overflowMode == TextOverflowModes.Page,
                "The long opening line uses shared fixed-size pagination.");
            Preview("intro-send-data.png");
            await Until(() => { if (opening.StepIndex == 5) opening.Advance(); return opening.StepIndex == 6; });
            Check(opening.View.Body.text == "咦？奇怪⋯⋯", "Continue advances to the revised fourth line before the title.");
            intro.SkipToTitle();
            Check(intro.CurrentPhase == IntroStage.Phase.Title && intro.title.gameObject.activeSelf, "Opening keeps its blink/title handoff.");
            Write("play-verification.json", new { passed = true, startFrame, endFrame = Time.frameCount, checks,
                limitations = "Conditions use actual collision/state changes with controlled placement. Exit colliders are temporarily suppressed during NPC-caption probes. Full continuous playthrough and physical keyboard focus are not covered." });
            return JsonConvert.SerializeObject(new { passed = true, count = checks.Count, checks });
        }
        catch (Exception error)
        {
            Write("play-verification.json", new { passed = false, startFrame, endFrame = Time.frameCount, checks, error = error.ToString() });
            throw;
        }
    }

    public static string Preview(string file)
    {
        var camera = Object.FindAnyObjectByType<Camera>();
        var canvases = Object.FindObjectsByType<Canvas>().Where(c => c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var previousCameras = canvases.Select(c => c.worldCamera).ToArray();
        var distances = canvases.Select(c => c.planeDistance).ToArray();
        var target = new RenderTexture(1920, 1080, 24);
        var texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        float oldAspect = camera.aspect, oldSize = camera.orthographicSize;
        try
        {
            camera.targetTexture = target; camera.aspect = 16f / 9f;
            var room = camera.GetComponent<RoomCameraController>();
            if (room != null && room.CurrentRoomIndex >= 0) camera.orthographicSize = room.CurrentRoomBounds.height * 0.5f;
            foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1; }
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); texture.Apply();
            File.WriteAllBytes(Root + file, texture.EncodeToPNG());
            return Root + file;
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = RenderMode.ScreenSpaceOverlay; canvases[i].worldCamera = previousCameras[i]; canvases[i].planeDistance = distances[i]; }
            camera.targetTexture = oldTarget; camera.aspect = oldAspect; camera.orthographicSize = oldSize; RenderTexture.active = oldActive;
            target.Release(); Object.Destroy(texture); Object.Destroy(target);
        }
    }
    public static string Restore()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        var before = JObject.Parse(File.ReadAllText(Root + "editor-before.json"));
        EditorSceneManager.RestoreSceneManagerSetup(before["scenes"].Select(s => new SceneSetup { path = (string)s["path"], isLoaded = (bool)s["isLoaded"], isActive = (bool)s["isActive"] }).ToArray());
        Application.runInBackground = (bool)before["runInBackground"];
        Selection.activeObject = AssetDatabase.LoadMainAssetAtPath((string)before["selection"]);
        return "Original edit scenes, selection and settings restored.";
    }
}
