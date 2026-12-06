using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public static class VerifySharedCamera
{
    private const string Output = "verification/shared-camera/";
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(12);
    }

    private static void Near(Vector2 actual, Vector2 expected, string message) =>
        Require(Vector2.Distance(actual, expected) < 0.035f, message + ": " + actual + " instead of " + expected);

    private static RoomCameraController.RoomFrame[] Frames(RoomCameraController controller) =>
        (RoomCameraController.RoomFrame[])typeof(RoomCameraController).GetField("frames", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);

    private static void Capture(Camera camera, string name)
    {
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = new RenderTexture(1280, 720, 24);
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Output + name + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.Destroy(pixels);
            UnityEngine.Object.Destroy(target);
        }
    }

    public static async Task<string> Runtime()
    {
        string scene = SceneManager.GetActiveScene().name;
        var camera = Camera.main;
        if (camera == null) camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        var controller = camera.GetComponent<RoomCameraController>();
        Require(controller != null && controller.GetType() == typeof(RoomCameraController), "No shared camera controller in " + scene);
        var frames = Frames(controller);
        var checks = new List<string>();
        var errors = new List<string>();
        Application.LogCallback log = (message, stack, type) => { if (type == LogType.Exception || type == LogType.Error) errors.Add(message); };
        Application.logMessageReceived += log;
        float originalAspect = camera.aspect;
        int originalFps = Application.targetFrameRate;
        Application.targetFrameRate = 60;
        Application.runInBackground = true;
        Time.maximumDeltaTime = 0.05f;
        try
        {
            camera.aspect = 16f / 9f;
            var motor = controller.Target == null ? null : controller.Target.GetComponent<PlatformerMotor>();
            Rigidbody2D body = null;
            if (motor != null)
            {
                motor.GetComponent<PlayerInput>().DeactivateInput();
                if (motor.TryGetComponent<LevelProgressController>(out var progress)) progress.enabled = false;
                foreach (var zone in UnityEngine.Object.FindObjectsByType<LevelTrigger>()) zone.enabled = false;
                motor.enabled = false;
                body = motor.GetComponent<Rigidbody2D>();
                body.simulated = false;
            }

            Action<Vector2> place = point =>
            {
                if (body != null) body.position = point;
                if (controller.Target != null) controller.Target.position = point;
            };
            if (controller.Target != null) place(frames[0].WorldBounds.center);
            controller.RequestCut();
            await Wait(0.08f);
            Near(camera.transform.position, frames[0].WorldBounds.center, "Initial frame is incorrect");
            Require(!controller.IsTransitioning, "Initial frame should cut.");
            checks.Add("Initial room/fixed frame cuts to the authored center.");
            Capture(camera, scene + "-room-1");

            if (frames.Length > 1)
            {
                for (int i = 0; i < 8; i++)
                {
                    place(frames[0].WorldBounds.center + new Vector2((i % 2 == 0 ? -1f : 1f) * 0.1f, 0.1f));
                    await Wait(0.02f);
                    Near(camera.transform.position, frames[0].WorldBounds.center, "Camera jitters inside a room");
                }
                checks.Add("Small target movements inside a room do not move the camera.");

                int neighbour = Array.FindIndex(frames, f => Mathf.Abs(f.cell.x - frames[0].cell.x) + Mathf.Abs(f.cell.y - frames[0].cell.y) == 1);
                Require(neighbour >= 0, "No neighbouring room configured.");
                foreach (int fps in new[] { 30, 120 })
                {
                    Application.targetFrameRate = fps;
                    place(frames[0].WorldBounds.center);
                    controller.RequestCut();
                    await Wait(0.08f);
                    place(frames[neighbour].WorldBounds.center);
                    await Wait(0.08f);
                    Require(controller.CurrentRoomIndex == neighbour && controller.IsTransitioning, "Adjacent rooms did not start a pan at " + fps + " fps");
                    Require(Vector2.Distance(camera.transform.position, frames[neighbour].WorldBounds.center) > 0.1f, "Adjacent room snapped instead of panning.");
                    await Wait(0.4f);
                    Near(camera.transform.position, frames[neighbour].WorldBounds.center, "Pan did not finish at room center");
                    Require(!controller.IsTransitioning, "Pan did not finish.");
                    checks.Add("Adjacent room pan completes at the correct center at target " + fps + " fps.");
                }
                Application.targetFrameRate = 60;
                Capture(camera, scene + "-room-2");

                int vertical = Array.FindIndex(frames, f => f.cell.x == frames[neighbour].cell.x && Mathf.Abs(f.cell.y - frames[neighbour].cell.y) == 1);
                if (vertical >= 0)
                {
                    place(frames[vertical].WorldBounds.center);
                    await Wait(0.08f);
                    Require(controller.IsTransitioning, "Vertical neighbour did not pan.");
                    await Wait(0.4f);
                    Near(camera.transform.position, frames[vertical].WorldBounds.center, "Vertical pan endpoint is wrong");
                    checks.Add("Vertical room transitions retain Day 3 framing.");
                }

                place(frames[0].WorldBounds.center);
                controller.RequestCut();
                await Wait(0.05f);
                int distant = Array.FindIndex(frames, f => Mathf.Abs(f.cell.x - frames[0].cell.x) + Mathf.Abs(f.cell.y - frames[0].cell.y) > 1);
                Require(distant >= 0, "No distant room configured.");
                place(frames[distant].WorldBounds.center);
                await Wait(0.05f);
                Near(camera.transform.position, frames[distant].WorldBounds.center, "Distant room did not cut");
                Require(!controller.IsTransitioning, "Distant room incorrectly pans.");
                checks.Add("Non-neighbouring room teleports cut immediately.");

                place(frames[0].WorldBounds.center);
                controller.RequestCut();
                await Wait(0.05f);
                motor.Respawn(frames[neighbour].WorldBounds.center);
                await Wait(0.05f);
                Near(camera.transform.position, frames[neighbour].WorldBounds.center, "Respawn camera cut is delayed by interpolation");
                Require(!controller.IsTransitioning, "Respawn into a neighbouring room should cut.");
                checks.Add("Motor respawn cuts to the destination even in a neighbouring room.");

                place(frames[0].WorldBounds.center);
                await Wait(0.08f);
                Require(controller.IsTransitioning, "Expected an active return pan.");
                controller.enabled = false;
                Vector2 held = camera.transform.position;
                await Wait(0.4f);
                Near(camera.transform.position, held, "Disabled camera left an active tween");
                Require(!controller.IsTransitioning, "Disable did not cancel the camera tween.");
                controller.enabled = true;
                await Wait(0.05f);
                Near(camera.transform.position, frames[0].WorldBounds.center, "Re-enabled camera did not cut to its target");
                checks.Add("Disable cancels the pan; re-enable rebinds the target and cuts correctly.");
            }

            if (controller.Target != null)
            {
                Rect room = controller.CurrentRoomBounds;
                var viewSize = new Vector2(camera.orthographicSize * 2f * camera.aspect, camera.orthographicSize * 2f);
                Near(viewSize, room.size, "Gameplay view must meet all four room edges");
                Rect pixels = camera.pixelRect;
                Require(Mathf.Abs(pixels.width - pixels.height * camera.aspect) < 2f, "Viewport distorts the room");
                Near(camera.rect.center, new Vector2(0.5f, 0.5f), "Gameplay viewport is off center");
                checks.Add("The gameplay viewport matches all four room edges and stays centered on the display.");
            }
            else
            {
                foreach (float aspect in new[] { 16f / 9f, 4f / 3f, 21f / 9f, 9f / 16f })
                {
                    camera.aspect = aspect;
                    await Wait(0.05f);
                    Rect room = controller.CurrentRoomBounds;
                    var viewSize = new Vector2(camera.orthographicSize * 2f * aspect, camera.orthographicSize * 2f);
                    Require(viewSize.x + 0.01f >= room.width && viewSize.y + 0.01f >= room.height, "Fixed frame is cropped at aspect " + aspect);
                }
                checks.Add("16:9, 4:3, 21:9 and portrait views retain the whole fixed frame.");
            }
            Rect level = controller.LevelBounds;
            Vector2 padding = new Vector2(0.4f, 0.74f);
            Near(controller.ClampToLevel(new Vector2(-1000f, -1000f), padding), level.min + padding, "Lower god-mode bounds are wrong");
            Near(controller.ClampToLevel(new Vector2(1000f, 1000f), padding), level.max - padding, "Upper god-mode bounds are wrong");
            Near(controller.ClampToLevel(Vector2.zero, Vector2.one * 10000f), level.center, "Oversized padding does not clamp safely");
            checks.Add("Shared ILevelBounds clamps debug flight and oversized padding safely.");
            Require(errors.Count == 0, "Runtime errors: " + string.Join("; ", errors));
            checks.Add("No runtime errors or exceptions were logged during camera verification.");
            string result = "PASS: " + scene + "\n" + string.Join("\n", checks);
            File.WriteAllText(Output + scene + "-runtime.txt", result);
            return result;
        }
        finally
        {
            camera.aspect = originalAspect;
            Application.targetFrameRate = originalFps;
            Application.logMessageReceived -= log;
        }
    }
}
