using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FartAnimationSpeed
{
    private const string Folder = "verification/fart-animation-speed/";
    private const string ClipPath = "Assets/Animation/RunnerFart.anim";
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (Time.time < until)
        {
            Require(watch.Elapsed.TotalSeconds < seconds + 10, "Unity frames stopped.");
            await Task.Delay(5);
        }
    }
    public static string Apply()
    {
        Require(!Application.isPlaying, "Apply in Edit Mode.");
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        float oldLength = clip.length;
        float scale = (1.04f / 1.5f) / oldLength;
        var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
        var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
        var frames = keys.Select(k => k.value).ToArray();
        for (int i = 0; i < keys.Length; i++) keys[i].time *= scale;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        clip.frameRate = 150f;
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        settings.stopTime = 1.04f / 1.5f;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssetIfDirty(clip);
        var actual = AnimationUtility.GetObjectReferenceCurve(clip, binding);
        Require(actual.Select(k => k.value).SequenceEqual(frames), "Sprite order changed.");
        Require(actual.Select(k => k.value).Distinct().Count() == 8 && Mathf.Abs(clip.length - 1.04f / 1.5f) < 0.001f, "Wrong animation timing.");
        string json = JsonConvert.SerializeObject(new { beforeSeconds = oldLength, afterSeconds = clip.length, frameCount = 8, speedMultiplier = 1.5f }, Formatting.Indented);
        File.WriteAllText(Folder + "asset-verification.json", json);
        return json;
    }
    public static async Task<string> Runtime()
    {
        Require(Application.isPlaying, "Start Play Mode first.");
        Scene original = SceneManager.GetActiveScene();
        Scene fixture = SceneManager.CreateScene("Fart Animation Speed Verification");
        SceneManager.SetActiveScene(fixture);
        var floor = new GameObject("Verification Floor");
        floor.transform.position = new Vector3(0f, 198f);
        floor.AddComponent<BoxCollider2D>().size = new Vector2(100f, 1f);
        var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab"), new Vector3(0f, 199.25f), Quaternion.identity);
        try
        {
            var actor = player.GetComponent<CharacterAbilityController>();
            var animator = player.GetComponentInChildren<Animator>();
            var renderer = animator.GetComponent<SpriteRenderer>();
            player.GetComponent<PlayerInput>().DeactivateInput();
            await Wait(0.35f);
            Require(actor.TrySetGrade(1), "Could not set up grade-one skill.");
            actor.Tick(3.1f);
            await Wait(1.05f);
            float start = Time.time;
            Require(actor.HandleAction("Sober") && actor.Grade == 0, "Actual K fart did not start.");
            var seen = new HashSet<string>();
            bool propelled = false, started = false;
            while (Time.time - start < 0.9f)
            {
                Require(actor.Grade == 0, "K did not retain its consumed-grade state.");
                propelled |= actor.Motor.Velocity.y > 1f;
                if (animator.GetCurrentAnimatorStateInfo(0).IsName("Fart"))
                {
                    started = true;
                    seen.Add(renderer.sprite.name);
                }
                if (started && animator.GetInteger("Action") == 0) break;
                await Wait(0.005f);
            }
            float duration = Time.time - start;
            Require(started && propelled && seen.Count == 8, "Fart did not propel and display all eight frames.");
            Require(duration > 0.66f && duration < 0.78f && animator.GetInteger("Action") == 0, "Animation timer did not finish at the new clip length.");
            await Wait(0.05f);
            Require(!animator.GetCurrentAnimatorStateInfo(0).IsName("Fart"), "Fart state remained after playback.");
            string json = JsonConvert.SerializeObject(new { passed = true, durationSeconds = duration, frames = seen, propelled, returnedToLocomotion = true }, Formatting.Indented);
            File.WriteAllText(Folder + "play-verification.json", json);
            return json;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            var unload = SceneManager.UnloadSceneAsync(fixture);
            while (!unload.isDone) await Task.Delay(5);
        }
    }
}
