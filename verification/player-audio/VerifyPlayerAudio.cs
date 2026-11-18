using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using OverMyDeadBody.Editor;
using UniRx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyPlayerAudio
{
    private static readonly string[] Maps = { "Day1", "Day2", "Day3", "JumpPractice", "SkillSandbox" };
    private static readonly string[] RequiredCues = { AbilityFxCues.Jump, AbilityFxCues.AirJump, AbilityFxCues.Fart,
        AbilityFxCues.Lift, AbilityFxCues.Throw, AbilityFxCues.Charge, AbilityFxCues.Ascend,
        AbilityFxCues.Impact, AbilityFxCues.BodyLeave, AbilityFxCues.BodyRecall, AbilityFxCues.Death };
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static IEnumerable<CharacterAbilityController> Actors(Scene scene) => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CharacterAbilityController>(true));
    private static void Write(string name, object report)
    {
        Directory.CreateDirectory("verification/player-audio");
        File.WriteAllText("verification/player-audio/" + name, JsonConvert.SerializeObject(report, Formatting.Indented));
    }

    public static string Audit()
    {
        Require(!EditorApplication.isPlaying, "Audit in Edit Mode.");
        var profile = AssetDatabase.LoadAssetAtPath<AbilityFxProfile>(CharacterAudioFxInstaller.ProfilePath);
        Require(profile != null && profile.SoundOutput != null, "The shared FX profile has no SFX mixer output.");
        foreach (string cue in RequiredCues)
        {
            var style = profile.Find(cue);
            Require(style != null && style.soundClips.Length > 0 && style.soundClips.All(clip => clip != null && clip.length > 0), "Missing audio variants: " + cue);
        }
        Require(profile.Find(AbilityFxCues.GradeDown).soundClips.Length == 0, "Lowering grade must not cast a fart sound.");
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterAudioFxInstaller.SourcePath).GetComponent<AudioSource>();
        Require(source != null && !source.playOnAwake && !source.loop && source.spatialBlend == 0f && source.outputAudioMixerGroup == profile.SoundOutput, "Invalid shared audio FX prefab.");
        Scene original = SceneManager.GetActiveScene();
        var actors = new List<object>();
        try
        {
            foreach (string map in Maps)
            {
                string path = "Assets/Scenes/" + map + ".unity";
                Scene scene = SceneManager.GetSceneByPath(path); bool owned = !scene.isLoaded;
                if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var actor = Actors(scene).Single();
                    var fx = actor.GetComponents<CharacterAudioFx>();
                    Require(fx.Length == 1 && fx[0].enabled && fx[0].Profile == profile && fx[0].SourcePrefab == source, "Player audio is missing or overridden in " + map);
                    Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(actor.gameObject) == AbilityPrefabBuilder.RunnerPath, "A map uses a different player prefab: " + map);
                    actors.Add(new { map, player = actor.name, profile = AssetDatabase.GetAssetPath(profile), source = CharacterAudioFxInstaller.SourcePath });
                }
                finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
            }
            foreach (string map in new[] { "Opening", "IntroDemo" })
            {
                string path = "Assets/Scenes/" + map + ".unity";
                Scene scene = SceneManager.GetSceneByPath(path); bool owned = !scene.isLoaded;
                if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var intro = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<IntroStage>(true)).Single();
                    var fx = intro.GetComponent<CharacterAudioFx>();
                    Require(fx != null && fx.enabled && fx.Profile == profile && fx.SourcePrefab == source, "Opening audio is missing: " + map);
                    actors.Add(new { map, player = intro.name, profile = AssetDatabase.GetAssetPath(profile), source = CharacterAudioFxInstaller.SourcePath });
                }
                finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
            }
        }
        finally { if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original); }
        Write("audit.json", new { passed = true, requiredCues = RequiredCues, mixer = AssetDatabase.GetAssetPath(profile.SoundOutput.audioMixer), actors });
        return "PASS: all seven opening/gameplay scenes share one audio FX prefab/profile; every required cue has real clips and mixer routing.";
    }

    private static async Task Until(Func<bool> condition, float timeout = 3f)
    {
        double end = EditorApplication.timeSinceStartup + timeout;
        while (!condition()) { if (EditorApplication.timeSinceStartup > end) throw new Exception("Timed out waiting for player/audio state."); await Task.Delay(10); }
    }

    private static async Task<double> Audible(AudioSource source)
    {
        Require(source != null && source.isPlaying, "AudioSource did not start a real one-shot.");
        var samples = new float[512];
        double end = EditorApplication.timeSinceStartup + 0.6;
        double peak = 0;
        do
        {
            await Task.Delay(15);
            source.GetOutputData(samples, 0);
            foreach (float sample in samples) peak = Math.Max(peak, Math.Abs(sample));
            if (peak > 0.000001) return peak;
        } while (EditorApplication.timeSinceStartup < end && source.isPlaying);
        throw new Exception("AudioSource produced no nonzero PCM output.");
    }

    public static async Task<string> Runtime()
    {
        Require(EditorApplication.isPlaying, "Run the audio verification in Play Mode.");
        Require(!AudioListener.pause && AudioListener.volume > 0f, "Audio output is paused or muted.");
        var results = new List<object>();
        var listener = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).First(l => l.enabled);
        Scene original = SceneManager.GetActiveScene();
        int firstFrame = Time.frameCount;
        try
        {
            foreach (string map in Maps)
            {
                Scene scene = SceneManager.GetSceneByName(map); bool owned = !scene.isLoaded;
                if (owned)
                {
                    var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + map + ".unity", new LoadSceneParameters(LoadSceneMode.Additive));
                    while (!load.isDone) await Task.Delay(10);
                    scene = SceneManager.GetSceneByName(map);
                }
                var disabled = new List<Behaviour>();
                GameObject floor = null;
                try
                {
                    foreach (var other in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AudioListener>(true)))
                        if (other != listener && other.enabled) { other.enabled = false; disabled.Add(other); }
                    var actor = Actors(scene).Single();
                    var audio = actor.GetComponent<CharacterAudioFx>();
                    var motor = actor.Motor;
                    var input = actor.GetComponent<PlatformerInput>();
                    actor.GetComponent<PlayerInput>().DeactivateInput();
                    foreach (var component in actor.GetComponents<Behaviour>())
                        if ((component is LevelProgressController || component is Day3Route) && component.enabled) { component.enabled = false; disabled.Add(component); }
                    foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Behaviour>()))
                        if ((component is PracticeRoomManager || component is AbilitySandbox) && component.enabled) { component.enabled = false; disabled.Add(component); }
                    float gravity = actor.Body.gravityScale;
                    floor = new GameObject("Player audio verification floor");
                    SceneManager.MoveGameObjectToScene(floor, scene);
                    floor.transform.position = new Vector3(1000f, 999f, 0f);
                    floor.AddComponent<BoxCollider2D>().size = new Vector2(20f, 1f);
                    motor.Respawn(new Vector2(1000f, 1000.26f));
                    Physics2D.SyncTransforms();
                    await Until(() => motor.IsGrounded);
                    int before = audio.PlayedSoundCount;
                    ((IObserver<Unit>)input.JumpPressed).OnNext(Unit.Default);
                    await Until(() => audio.PlayedSoundCount > before && audio.LastCue == AbilityFxCues.Jump);
                    double jumpPeak = await Audible(audio.ActionSource);
                    Require(audio.PlayedSoundCount == before + 1, "Jump was duplicated in " + map);
                    if (motor.AirJumpEnabled)
                    {
                        before = audio.PlayedSoundCount;
                        ((IObserver<Unit>)input.JumpPressed).OnNext(Unit.Default);
                        await Until(() => audio.PlayedSoundCount > before && audio.LastCue == AbilityFxCues.Fart);
                        Require(audio.PlayedSoundCount == before + 1, "Air jump fart was duplicated in " + map);
                        await Audible(audio.ActionSource);
                    }
                    motor.Respawn(new Vector2(1000f, 1005f));
                    actor.Body.gravityScale = 0f;
                    Require(actor.TrySetGrade(1) && actor.HandleAction("Shadow"), "Cannot start the shared fart: " + map);
                    await Until(() => audio.LastCue == AbilityFxCues.Fart);
                    double fartPeak = await Audible(audio.ActionSource);
                    Require(actor.Grade == 1, "Fart consumed grade in " + map);
                    actor.ResetRuntime();
                    foreach (string name in new[] { "StandaloneCharge", "StandaloneAscend", "StandaloneThrow" })
                    {
                        actor.Body.linearVelocity = Vector2.zero;
                        var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(WebAbilityInstaller.Root + "/" + name + ".asset");
                        Require(actor.GrantSkill(skill) && actor.TryUseSkill(skill.Id), "Cannot cast " + name + " in " + map);
                        string cue = name == "StandaloneCharge" ? AbilityFxCues.Charge : name == "StandaloneAscend" ? AbilityFxCues.Ascend : AbilityFxCues.Lift;
                        Require(audio.LastCue == cue, "A skill omitted its audio FX cue: " + name);
                        await Audible(audio.ActionSource);
                        if (name == "StandaloneThrow") { await Until(() => audio.LastCue == AbilityFxCues.Throw); await Audible(audio.ActionSource); }
                        actor.ResetRuntime(); actor.RevokeSkill(skill.Id);
                    }
                    var reaction = actor.GetComponent<CharacterHazardResponse>();
                    before = audio.PlayedSoundCount;
                    Require(reaction.TryReact(CharacterHazardKind.Electricity, null), "Death reaction denied: " + map);
                    Require(audio.LastCue == AbilityFxCues.Death && audio.PlayedSoundCount == before + 1, "Death cue missing/duplicated: " + map);
                    reaction.TryReact(CharacterHazardKind.Electricity, null);
                    Require(audio.PlayedSoundCount == before + 1, "Overlapping death triggers replay sound: " + map);
                    double deathPeak = await Audible(audio.DeathSource);
                    reaction.CancelReaction();
                    motor.Respawn(new Vector2(1000f, 1005f));
                    Require(audio.DeathSource.isPlaying, "Respawn cut off the death one-shot: " + map);
                    audio.enabled = false;
                    Require(!audio.ActionSource.isPlaying && !audio.DeathSource.isPlaying, "Disabling audio FX left live voices: " + map);
                    audio.enabled = true;
                    before = audio.PlayedSoundCount;
                    actor.RequestFx(AbilityFxCues.Jump, actor.Body.position, Vector2.zero);
                    Require(audio.PlayedSoundCount == before + 1, "Re-enable duplicated audio subscriptions: " + map);
                    before = audio.PlayedSoundCount;
                    actor.ResetRuntime(); actor.TrySetGrade(1); actor.Tick(3.1f); actor.HandleAction("Sober");
                    Require(audio.PlayedSoundCount == before, "Grade controls unexpectedly cast a sound skill: " + map);
                    actor.Body.gravityScale = gravity;
                    foreach (var component in disabled.Where(component => component != null && !(component is AudioListener))) component.enabled = true;
                    before = audio.PlayedSoundCount;
                    motor.Relocate(new Vector2(1000f, -1000f));
                    await Until(() => audio.PlayedSoundCount > before && audio.LastCue == AbilityFxCues.Death && motor.Position.y > -50f);
                    await Audible(audio.DeathSource);
                    int restartDeaths = 0;
                    Action<AbilityFxEvent> observeRestart = cue => { if (cue.Cue == AbilityFxCues.Death) restartDeaths++; };
                    actor.FxRequested += observeRestart;
                    try { ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default); await Task.Delay(40); }
                    finally { actor.FxRequested -= observeRestart; }
                    Require(restartDeaths == 0, "Manual restart played a death sound: " + map);
                    Require(audio.ActionSource.outputAudioMixerGroup == audio.Profile.SoundOutput && audio.DeathSource.outputAudioMixerGroup == audio.Profile.SoundOutput, "Audio bypasses SFX mixer: " + map);
                    Require(actor.GetComponentsInChildren<AudioSource>().Length == 2, "Audio FX spawned unbounded sources: " + map);
                    results.Add(new { map, passed = true, jumpPeak, fartPeak, deathPeak, voices = 2, cues = audio.PlayedSoundCount });
                }
                finally
                {
                    if (floor != null) Object.Destroy(floor);
                    foreach (var component in disabled) if (component != null) component.enabled = true;
                    if (owned) { var unload = SceneManager.UnloadSceneAsync(scene); while (!unload.isDone) await Task.Delay(10); }
                }
            }
            foreach (string map in new[] { "Opening", "IntroDemo" })
            {
                var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + map + ".unity", new LoadSceneParameters(LoadSceneMode.Additive));
                while (!load.isDone) await Task.Delay(10);
                Scene scene = SceneManager.GetSceneByName(map);
                try
                {
                    foreach (var other in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AudioListener>(true))) other.enabled = false;
                    var intro = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<IntroStage>()).Single();
                    var audio = intro.GetComponent<CharacterAudioFx>();
                    intro.autoplay = false; intro.keyboardControl = false;
                    intro.onGameplay = new UnityEngine.Events.UnityEvent();
                    typeof(IntroStage).GetField("showGameplayPreview", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(intro, true);
                    intro.BeginGameplay();
                    int before = audio.PlayedSoundCount;
                    intro.Jump();
                    await Until(() => audio.PlayedSoundCount > before && audio.LastCue == AbilityFxCues.Jump);
                    double jumpPeak = await Audible(audio.ActionSource);
                    Require(audio.PlayedSoundCount == before + 1, "Opening jump was duplicated: " + map);
                    intro.Replay(); Require(!audio.ActionSource.isPlaying, "Opening replay left an old jump sound: " + map);
                    results.Add(new { map, passed = true, jumpPeak });
                }
                finally { var unload = SceneManager.UnloadSceneAsync(scene); while (!unload.isDone) await Task.Delay(10); }
            }
            Write("play-verification.json", new { passed = true, firstFrame, lastFrame = Time.frameCount, results });
            return "PASS: five maps output nonzero PCM for actual jump, fart, skill casts and deaths; both opening/demo characters output jump audio; death tails, falling deaths, mixer routing and lifecycle cleanup verified.";
        }
        catch (Exception error)
        {
            Write("play-verification.json", new { passed = false, results, error = error.ToString() });
            throw;
        }
        finally { if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original); }
    }
}
