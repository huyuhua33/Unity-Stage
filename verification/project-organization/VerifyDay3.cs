using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Reflection;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class VerifyDay3
{
    private const string Output = "verification/project-organization/day3";
    private static readonly List<string> checks = new();
    private static PlatformerMotor motor;
    private static CharacterAbilityController actor;
    private static Day3BodyController bodies;
    private static Day3Route route;
    private static int firstFrame;
    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        checks.Add("PASS: " + description);
    }
    private static async Task Until(Func<bool> ready, float timeout = 3f)
    {
        double until = EditorApplication.timeSinceStartup + timeout;
        while (!ready())
        {
            if (EditorApplication.timeSinceStartup > until) throw new Exception("Timed out waiting for runtime state.");
            await Task.Delay(20);
        }
    }
    private static async Task Seconds(float seconds)
    {
        float end = Time.time + seconds;
        await Until(() => Time.time >= end, Math.Max(5f, seconds * 3f));
    }
    private static async Task Press(Key key)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        UpdateGameplayInput();
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
        UpdateGameplayInput();
        await Seconds(0.07f);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        UpdateGameplayInput();
    }
    private static void UpdateGameplayInput() => typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic,
        null, new[] { typeof(InputUpdateType) }, null).Invoke(null, new object[] { InputUpdateType.Dynamic });
    public static async Task<string> Run()
    {
        checks.Clear();
        var oldBackground = InputSystem.settings.backgroundBehavior;
        var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Check(EditorApplication.isPlaying, "Day3 is running in Play mode");
            route = Object.FindAnyObjectByType<Day3Route>();
            motor = route.GetComponent<PlatformerMotor>(); actor = route.GetComponent<CharacterAbilityController>(); bodies = route.GetComponent<Day3BodyController>();
            firstFrame = Time.frameCount;
            var rooms = Object.FindObjectsByType<Day3Room>();
            Check(rooms.Length == 20, "twenty authored rooms loaded");
            Check(Object.FindObjectsByType<Day3Collectible>().Length == 15, "fifteen collectibles loaded");
            Check(Object.FindObjectsByType<Day3AnchorBottle>().Length == 40, "forty bottle anchors loaded");
            Check(!motor.AirJumpEnabled && actor.MaximumGrade == 1 && actor.IsSkillEnabled("drunk-shadow"), "Day3 keeps its grade limit and uses the shared J skill");
            await Seconds(0.1f);
            Check(Time.frameCount > firstFrame + 1, "game frames advance while the editor is unfocused");

            var first = rooms.Single(r => r.id == "L3-1");
            var bottle = first.GetComponentInChildren<Day3AnchorBottle>();
            motor.Respawn(first.transform.Find("Spawn").position);
            bottle.ResetBottle(); await Seconds(0.1f);
            motor.Respawn(bottle.WakePosition); Physics2D.SyncTransforms();
            await Until(() => actor.Grade == 1);
            Check(bodies.HasAnchor && actor.WorldGrade == 0, "physical bottle contact drinks and records a return anchor");
            float changedAt = Time.time;
            await Seconds(0.25f);
            Check(actor.WorldGrade == 0, "world remains sober immediately after pickup");
            await Until(() => actor.WorldGrade == 1, 8f);
            Check(Time.time - changedAt >= 0.7f && Time.time - changedAt < 1f, "drunk world follows within one second");

            motor.Relocate(new Vector2(6.5f, 7.5f));
            Check(actor.HandleAction("Shadow"), "J starts the same grade-one fart as other maps");
            actor.Tick(0.02f);
            Check(actor.Grade == 1 && bodies.BodyCount == 0 && actor.GetComponent<CharacterAbilityFx>().LastCue == AbilityFxCues.Fart,
                "J emits fart FX without leaving a body or consuming grade");
            await Seconds(0.15f); actor.InterruptSkill();
            motor.Relocate(new Vector2(6.5f, 7.5f));
            Check(actor.HandleAction("LeaveBody"), "the separate B action starts the body ability");
            actor.Tick(0.02f);
            Check(actor.GetComponent<CharacterAudioFx>().LastCue == AbilityFxCues.BodyLeave && actor.GetComponent<CharacterAudioFx>().ActionSource.isPlaying,
                "leaving a body plays its shared audio FX instead of a scene-local sound");
            await Until(() => bodies.BodyCount == 1);
            Check(actor.Grade == 0 && bottle.HoldsBody, "B leaves a body and spends the grade");
            Check(Vector2.Distance(motor.Position, bottle.WakePosition) < 0.2f, "body skill returns to the last bottle without a death");
            var plank = Object.FindAnyObjectByType<Day3BodyPlank>();
            motor.Relocate((Vector2)plank.transform.position + Vector2.up * 1.7f);
            await Until(() => motor.IsGrounded, 5f);
            Check(Mathf.Abs(motor.Position.x - plank.transform.position.x) < 0.2f && motor.Position.y > plank.transform.position.y,
                "the abandoned body physically supports the runner from above");
            Capture("body-platform.png");
            actor.HandleAction("LeaveBody");
            actor.Tick(0.02f);
            Check(actor.GetComponent<CharacterAudioFx>().LastCue == AbilityFxCues.BodyRecall && actor.GetComponent<CharacterAudioFx>().ActionSource.isPlaying,
                "recalling a body plays its shared audio FX");
            await Until(() => bodies.BodyCount == 0);
            Check(!bottle.HoldsBody && Vector2.Distance(motor.Position, bottle.WakePosition) < 0.25f, "sober B recalls the body and returns safely");
            await Seconds(0.6f);

            // A body must hold the sensor after its owner has warped away.
            route.EnterRoom("L3-8"); await Seconds(0.65f);
            var room8 = rooms.Single(r => r.id == "L3-8");
            var circuit = room8.GetComponent<Day3Circuit>();
            var sensor = room8.GetComponentsInChildren<BoxCollider2D>().First(c => c.gameObject.name.StartsWith("Sensor"));
            bottle = room8.GetComponentInChildren<Day3AnchorBottle>();
            bodies.SetAnchor(bottle); actor.TrySetGrade(1);
            motor.Relocate((Vector2)sensor.bounds.center + Vector2.up * 0.6f);
            actor.HandleAction("LeaveBody"); await Until(() => bodies.BodyCount == 1 && circuit.Sensed);
            Check(circuit.Sensed, "a body holds the room sensor after the player warps away");
            var gates = (Day3Circuit.Gate[])typeof(Day3Circuit).GetField("gates", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(circuit);
            Check(gates.Where(g => g.bridge).All(g => g.content.activeSelf) && gates.Where(g => !g.bridge).All(g => !g.content.activeSelf),
                "sensor pressure opens doors and forms the bridge");
            GameObject gate = gates.First(g => !g.bridge).content;
            motor.Relocate(gate.transform.position);
            bodies.ResetBodies(); Physics2D.SyncTransforms(); await Seconds(0.15f);
            Check(!gate.activeSelf, "sensor door waits while the player occupies its closing space");
            motor.Relocate(room8.transform.position + new Vector3(3f, 8f, 0f)); await Seconds(0.15f);
            Check(gate.activeSelf, "sensor door closes after the occupied space clears");

            route.EnterRoom("L3-12"); await Seconds(0.65f);
            var room12 = rooms.Single(r => r.id == "L3-12");
            var beam = room12.GetComponentInChildren<Day3Beam>();
            float openLength = beam.Length;
            var blocker = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Day3/Body Platform.prefab"), beam.transform.position + Vector3.down * 1.3f, Quaternion.identity);
            Physics2D.SyncTransforms(); await Seconds(0.1f);
            Check(beam.Length < openLength - 0.5f, "a body physically blocks a ceiling light beam");
            Object.Destroy(blocker); await Seconds(0.1f);
            Check(beam.Length > openLength - 0.15f, "removing the body restores the beam");

            for (int n = 1; n <= 20; n++)
            {
                await Seconds(0.55f);
                route.EnterRoom("L3-" + n);
                await Seconds(0.12f);
                Check(route.CurrentRoom == "L3-" + n, "room " + n + " transition selects its checkpoint");
                Vector2 start = rooms.Single(r => r.id == "L3-" + n).transform.Find("Spawn").position;
                Check(Vector2.Distance(motor.Position, start) < 2f, "room " + n + " starts near its authored spawn");
                Capture("unity-room-" + n.ToString("00") + ".png");
            }
            await Seconds(0.6f); route.EnterRoom("L3-1"); await Seconds(0.2f);
            Check(actor.ActiveSkillId == null && bodies.BodyCount == 0, "room entry clears temporary bodies and active skills");
            await Seconds(0.5f);
            motor.Relocate(new Vector2(19.5f, 6.5f));
            route.TraverseRoom("L3-2", "right");
            await Seconds(0.04f);
            var roomCamera = Camera.main.GetComponent<RoomCameraController>();
            Check(route.CurrentRoom == "L3-2" && roomCamera.IsTransitioning, "walking between adjacent rooms uses a camera pan");
            Check(motor.Position.x > 20f && motor.Position.x < 21f, "connected rooms preserve the crossing position instead of returning to spawn");
            await Seconds(0.6f);
            route.EnterRoom("L3-1"); await Seconds(0.65f);
            int deaths = route.Deaths;
            motor.Relocate(new Vector2(8f, 0.9f));
            await Until(() => route.Deaths > deaths, 6f);
            Check(motor.Position.y > 5f && actor.Grade == 0 && bodies.BodyCount == 0,
                "real glass contact plays the death response and resets the room checkpoint");
            await Seconds(0.6f);
            route.EnterRoom(null);
            Check(!motor.enabled && Object.FindObjectsByType<Image>().Any(image => image.gameObject.name == "Day3 Clear"), "the final exit displays the completion screen");
            route.GetComponent<LevelProgressController>().SendMessage("Restart"); await Seconds(0.15f);
            Check(motor.enabled && route.CurrentRoom == "L3-1", "the restart action works after completion");
            string result = JsonConvert.SerializeObject(new { passed = true, checks, firstFrame, lastFrame = Time.frameCount,
                limitation = "Transitions and core mechanics were exercised. This does not claim a continuous no-teleport solution to all twenty rooms." }, Formatting.Indented);
            File.WriteAllText(Output + "/play-verification.json", result);
            Debug.Log("PASS: Day3 body, recall, world timing, circuit safety, beam shielding and twenty room transitions.");
            return result;
        }
        catch (Exception ex)
        {
            string result = JsonConvert.SerializeObject(new { passed = false, checks, error = ex.ToString() }, Formatting.Indented);
            File.WriteAllText(Output + "/play-verification.json", result);
            return result;
        }
        finally
        {
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
        }
    }
    public static void Capture(string name)
    {
        Camera camera = Camera.main;
        var canvas = Object.FindAnyObjectByType<Canvas>();
        RenderMode mode = canvas.renderMode; Camera oldCamera = canvas.worldCamera;
        var texture = new RenderTexture(1280, 720, 24);
        var previousTarget = camera.targetTexture; var previousActive = RenderTexture.active;
        float aspect = camera.aspect;
        Texture2D pixels = null;
        try
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
            camera.aspect = 16f / 9f; camera.targetTexture = texture; Canvas.ForceUpdateCanvases(); camera.Render();
            RenderTexture.active = texture; pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
            Directory.CreateDirectory(Output); File.WriteAllBytes(Output + "/" + name, pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget; camera.aspect = aspect; RenderTexture.active = previousActive;
            canvas.renderMode = mode; canvas.worldCamera = oldCamera;
            texture.Release(); Object.Destroy(texture); if (pixels != null) Object.Destroy(pixels);
        }
    }
}
