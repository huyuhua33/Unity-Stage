using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class LevelMusicSetup
{
    public static readonly string[] Scenes = { "Opening", "IntroDemo", "Day1", "Day2", "Day3", "JumpPractice", "SkillSandbox" };
    private const string Folder = "verification/level-music/";

    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            Require(watch.Elapsed.TotalSeconds < seconds + 10, "Player loop stopped advancing.");
            await Task.Delay(10);
        }
    }

    public static string Audit()
    {
        Require(!Application.isPlaying, "Audit saved scenes outside Play mode.");
        var report = new List<object>();
        foreach (string name in Scenes)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var sources = roots.SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)).ToArray();
                var music = sources.Where(s => s.isActiveAndEnabled && OverMyDeadBody.Editor.LevelMusicInstaller.IsMusic(s)).Single();
                Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(music.gameObject) == OverMyDeadBody.Editor.LevelMusicInstaller.PrefabPath, name + ": music is not inherited from shared prefab.");
                Require(music.playOnAwake && music.loop && music.spatialBlend == 0f && !music.mute && Mathf.Abs(music.volume - 0.22f) < 0.0001f, name + ": invalid BGM settings.");
                Require(roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count(l => l.isActiveAndEnabled) == 1, name + ": needs exactly one active audio listener.");
                Require(!scene.isDirty, name + ": audit dirtied the scene.");
                report.Add(new { scene = name, passed = true, musicSources = 1, loop = music.loop, music.volume, sfxSources = sources.Count(s => !OverMyDeadBody.Editor.LevelMusicInstaller.IsMusic(s)) });
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        string result = JsonConvert.SerializeObject(new { passed = true, scenes = report }, Formatting.Indented);
        File.WriteAllText(Folder + "scene-audit.json", result);
        return result;
    }

    public static async Task<string> Runtime()
    {
        Require(Application.isPlaying, "Run in a disposable Play session.");
        Require(!AudioListener.pause && AudioListener.volume > 0f, "Audio is globally paused or muted.");
        var report = new List<object>();
        var errors = new List<string>();
        Application.LogCallback capture = (message, stack, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
        Application.logMessageReceived += capture;
        int startFrame = Time.frameCount;
        try
        {
            foreach (string name in Scenes)
            {
                var load = EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + name + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                while (!load.isDone) await Task.Delay(10);
                await Wait(0.4f);
                var sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
                var music = sources.Where(s => s.isActiveAndEnabled && OverMyDeadBody.Editor.LevelMusicInstaller.IsMusic(s)).Single();
                Require(music.isPlaying && music.loop, name + ": BGM did not auto-play.");
                float before = music.time;
                await Wait(0.2f);
                Require(music.time > before, name + ": audio playback time is not advancing.");
                Require(sources.Count(s => s.isPlaying && OverMyDeadBody.Editor.LevelMusicInstaller.IsMusic(s)) == 1, name + ": multiple BGM voices playing.");
                Require(Object.FindObjectsByType<AudioListener>().Count(l => l.isActiveAndEnabled) == 1, name + ": duplicate/missing listeners in Play mode.");
                music.time = 10f;
                float peak = 0f;
                var data = new float[1024];
                for (int i = 0; i < 12; i++)
                {
                    await Wait(0.02f);
                    music.GetOutputData(data, 0);
                    foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
                }
                Require(peak > 0.0001f, name + ": music output is silent.");
                if (name == "Day1")
                {
                    music.time = music.clip.length - 0.2f;
                    await Wait(0.55f);
                    Require(music.isPlaying && music.time < 2f, "Day1: BGM did not loop at the end of the track.");
                    var actor = Object.FindAnyObjectByType<OverMyDeadBody.Abilities.CharacterAbilityController>();
                    var sourceBeforeRespawn = music;
                    actor.Motor.Respawn(new Vector2(1.25f, 2.2f));
                    await Wait(0.1f);
                    var afterRespawn = Object.FindObjectsByType<AudioSource>().Single(s => s.isPlaying && OverMyDeadBody.Editor.LevelMusicInstaller.IsMusic(s));
                    Require(afterRespawn == sourceBeforeRespawn && afterRespawn.isPlaying, "Respawn interrupts or replaces the scene music.");
                }
                if (name == "Day3")
                {
                    var sfx = Object.FindAnyObjectByType<OverMyDeadBody.Day3Sfx>();
                    Require(sfx != null && sfx.GetComponent<AudioSource>().enabled && !sfx.GetComponent<AudioSource>().playOnAwake, "Day3 SFX was modified by BGM setup.");
                }
                report.Add(new { scene = name, passed = true, playingMusicSources = 1, outputPeak = peak, music.volume, music.loop });
            }
            Require(errors.Count == 0, string.Join("\n", errors));
            string result = JsonConvert.SerializeObject(new { passed = true, startFrame, endFrame = Time.frameCount, scenes = report, errors }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", result);
            return result;
        }
        catch (Exception e)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, error = e.ToString(), scenes = report, errors }, Formatting.Indented));
            throw;
        }
        finally { Application.logMessageReceived -= capture; }
    }

    public static string Inspect()
    {
        if (Application.isPlaying) throw new Exception("Inspect saved scenes outside Play mode.");
        Directory.CreateDirectory(Folder);
        var report = new List<object>();
        foreach (string name in Scenes)
        {
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/" + name + ".unity");
            bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Additive);
            try
            {
                var sources = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AudioSource>(true)).Select(s => new
                {
                    s.name, clip = AssetDatabase.GetAssetPath(s.clip), s.loop, s.volume, s.playOnAwake, s.spatialBlend,
                    s.enabled, active = s.gameObject.activeInHierarchy, prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(s.gameObject)
                }).ToArray();
                report.Add(new { scene = name, sources });
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !p.Contains("/Sfx/")).Select(p => { var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p); return new { path = p, clip.length, clip.channels, clip.frequency, clip.loadType }; }).ToArray();
        string result = JsonConvert.SerializeObject(new { scenes = report, clips }, Formatting.Indented);
        File.WriteAllText(Folder + "before-inventory.json", result);
        return result;
    }
}
