using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using UniRx;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

public static class VerifyStageSystems
{
    private static T Read<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(16);
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static async Task<string> Check()
    {
        var progress = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
        var motor = progress.GetComponent<PlatformerMotor>();
        var input = progress.GetComponent<PlatformerInput>();
        var playerInput = progress.GetComponent<PlayerInput>();
        var checks = new List<string>();
        playerInput.DeactivateInput();
        try
        {
            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            motor.Respawn(new Vector2(21.3f, 2.1f));
            await Wait(0.25f);
            Require(Read<int>(progress, "checkpointOrder") == 1, "Checkpoint trigger did not activate.");
            motor.Respawn(new Vector2(4f, 1.25f));
            await Wait(0.15f);
            Require(motor.Position.x > 20f && motor.Position.x < 22f, "Glass did not respawn the player at the checkpoint.");
            checks.Add("A real glass trigger returns the player to the active checkpoint.");
            motor.Respawn(new Vector2(5f, -3f));
            await Wait(0.15f);
            Require(motor.Position.x > 20f && motor.Position.x < 22f, "Fall limit did not respawn at the checkpoint.");
            checks.Add("Falling below the map returns the player to the active checkpoint.");

            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Wait(0.2f);
            var platform = GameObject.Find("Moving Platform").GetComponent<PlatformSurface2D>();
            var collider = platform.GetComponent<BoxCollider2D>();
            float timeout = Time.time + 4f;
            while ((platform.transform.position.x > 64f || Mathf.Abs(platform.Velocity.x) > 0.1f) && Time.time < timeout)
                await Task.Delay(16);
            Require(platform.transform.position.x < 64.1f, "Moving platform did not return to the boarding end.");
            motor.Respawn(new Vector2(platform.transform.position.x, collider.bounds.max.y + 0.78f));
            await Wait(0.15f);
            Require(motor.IsGrounded, "Player cannot stand on the moving platform.");
            float riderStart = motor.Position.x;
            float platformStart = platform.transform.position.x;
            await Wait(0.65f);
            float platformTravel = platform.transform.position.x - platformStart;
            float riderTravel = motor.Position.x - riderStart;
            Require(platformTravel > 0.3f && Mathf.Abs(platformTravel - riderTravel) < 0.3f, "Moving platform failed to carry its rider.");
            checks.Add($"Moving platform carries the player: platform {platformTravel:F2}, rider {riderTravel:F2} units.");

            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Wait(0.2f);
            ((IObserver<Unit>)input.GodModePressed).OnNext(Unit.Default);
            Require(!motor.GetComponent<Rigidbody2D>().simulated && !motor.enabled, "Debug flight did not activate.");
            ((IObserver<Unit>)input.RestartPressed).OnNext(Unit.Default);
            await Wait(0.2f);
            Require(motor.GetComponent<Rigidbody2D>().simulated && motor.enabled && motor.IsGrounded, "Restart did not exit debug flight.");
            checks.Add("Restart exits debug flight and restores normal movement at the start.");
            string result = "PASS\n" + string.Join("\n", checks);
            File.WriteAllText("verification/stage-one-repair/systems-verification.txt", result);
            return result;
        }
        finally { playerInput.ActivateInput(); }
    }

    public static string Capture()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before capturing the saved map.");
        var camera = Camera.main;
        Vector3 position = camera.transform.position;
        float size = camera.orthographicSize;
        float aspect = camera.aspect;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        try
        {
            foreach (var view in new[] { ("overview", 40f, 2560, 360), ("office", 10f, 1280, 720), ("service", 49f, 1280, 720), ("stairs", 70f, 1280, 720) })
            {
                var target = new RenderTexture(view.Item3, view.Item4, 24);
                var pixels = new Texture2D(view.Item3, view.Item4, TextureFormat.RGB24, false);
                try
                {
                    camera.transform.position = new Vector3(view.Item2, 5.625f, position.z);
                    camera.orthographicSize = 5.625f;
                    camera.aspect = (float)view.Item3 / view.Item4;
                    camera.targetTexture = target;
                    camera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, view.Item3, view.Item4), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes("verification/stage-one-repair/" + view.Item1 + ".png", pixels.EncodeToPNG());
                }
                finally
                {
                    camera.targetTexture = previousTarget;
                    RenderTexture.active = previousActive;
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(pixels);
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }
        }
        finally
        {
            camera.transform.position = position;
            camera.orthographicSize = size;
            camera.aspect = aspect;
        }
        return "Saved overview, office, service and stair renders from the repaired scene.";
    }
}
