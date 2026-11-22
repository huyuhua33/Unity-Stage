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

public static class VerifyTunnelWall
{
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        while (Time.time < until)
        {
            if (DateTime.UtcNow > deadline) throw new Exception("Player loop stopped.");
            await Task.Delay(8);
        }
    }
    private static void Capture(string name)
    {
        var camera = Camera.main;
        Vector3 position = camera.transform.position;
        var previous = RenderTexture.active;
        var originalTarget = camera.targetTexture;
        var target = new RenderTexture(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.transform.position = new Vector3(50f, 5.625f, -10f);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes("verification/tunnel-wall-reveal/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.transform.position = position;
            camera.targetTexture = originalTarget;
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(target);
        }
    }
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter D1 Play Mode first.");
        var actor = UnityEngine.Object.FindAnyObjectByType<CharacterAbilityController>();
        var input = actor.GetComponent<PlatformerInput>();
        var tunnel = UnityEngine.Object.FindAnyObjectByType<StageSecretTunnel>();
        var cover = (GameObject)new SerializedObject(tunnel).FindProperty("closedTunnelCover").objectReferenceValue;
        var pair = UnityEngine.Object.FindAnyObjectByType<TunnelCardPlayers>();
        var visual = (SpriteRenderer)new SerializedObject(pair).FindProperty("visual").objectReferenceValue;
        var checks = new List<string>();
        void Require(bool value, string message)
        {
            if (!value) throw new Exception(message + "; player=" + actor.Body.position);
            checks.Add(message);
        }
        foreach (var story in UnityEngine.Object.FindObjectsByType<LevelNarrative>()) story.enabled = false;
        foreach (var player in UnityEngine.Object.FindObjectsByType<NarrativePlayer>()) { player.Cancel(); player.enabled = false; }
        input.enabled = true;
        input.SetOverride(true);
        Exception failure = null;
        try
        {
            actor.Motor.Respawn(new Vector2(42.9f, 5.125f));
            input.Feed(0f, false);
            await Wait(0.1f);
            Require(cover.activeInHierarchy && cover.GetComponent<SpriteRenderer>().enabled && !tunnel.IsRevealed,
                "The closed wall visibly conceals the tunnel before the player touches its entrance.");
            Require(!visual.enabled, "The card players stay hidden behind the wall.");
            Capture("concealed");
            input.Feed(1f, false);
            float until = Time.time + 2f;
            while (!tunnel.IsRevealed && Time.time < until) await Wait(0.01f);
            input.Feed(0f, false);
            await Wait(0.04f);
            Require(tunnel.IsRevealed && !cover.activeInHierarchy, "Normal walking into the entrance reveals the tunnel and removes its wall collision.");
            Require(visual.enabled, "The card players appear only after the tunnel is revealed.");
            Capture("revealed");
            actor.Motor.Relocate(new Vector2(41f, 5.74f));
            await Wait(0.12f);
            Require(!tunnel.IsRevealed && cover.activeInHierarchy && cover.GetComponent<SpriteRenderer>().enabled && !visual.enabled,
                "Leaving the passage conceals it and its card players again.");
            actor.Motor.Relocate(new Vector2(48f, 5.125f));
            await Wait(0.1f);
            Require(tunnel.IsRevealed, "Entering the passage reveals it again.");
            actor.GetComponent<LevelProgressController>().Respawn();
            await Wait(0.1f);
            Require(!tunnel.IsRevealed && cover.activeInHierarchy && cover.GetComponent<SpriteRenderer>().enabled,
                "Checkpoint respawn restores the concealed wall.");
        }
        catch (Exception error) { failure = error; }
        finally { input.Feed(0f, false); input.SetOverride(false); }
        string json = JsonConvert.SerializeObject(new { passed = failure == null, checks, failure = failure?.ToString() }, Formatting.Indented);
        File.WriteAllText("verification/tunnel-wall-reveal/play-verification.json", json);
        return json;
    }
}
