using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UniRx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyTunnelCardPlayers
{
    private const string DirectoryPath = "verification/tunnel-card-players";
    private static readonly List<string> Checks = new();
    private static TunnelCardPlayers encounter;
    private static PlatformerMotor motor;
    private static Rigidbody2D body;
    private static SpriteRenderer visual;
    private static void Require(bool value, string message)
    {
        if (!value) throw new Exception(message);
        Checks.Add(message);
    }
    private static T Read<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

    public static string Prepare()
    {
        if (EditorApplication.isPlaying) throw new Exception("Already in Play mode.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) throw new Exception("An open scene is unsaved.");
        EditorSceneManager.OpenScene("Assets/Scenes/StageOne.unity", OpenSceneMode.Single);
        return "Opened saved StageOne for isolated encounter verification.";
    }

    public static string AuditSavedAssets()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play mode first.");
        Checks.Clear();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NPCs/Tunnel Card Players.prefab");
        var component = prefab.GetComponent<TunnelCardPlayers>();
        var frames = Read<Sprite[]>(component, "playingFrames").Concat(Read<Sprite[]>(component, "escapeFrames")).ToArray();
        Require(frames.Length == 16 && frames.All(s => s != null), "All sixteen saved sprite references resolve after artwork relocation.");
        Require(frames.All(s => Mathf.Approximately(s.pixelsPerUnit, 320f)), "Every frame retains the intended 320-pixels-per-unit scale.");
        Require(frames.All(s => Mathf.Abs(s.pivot.y - 20f) < 0.01f), "Playing and escape frames share the twenty-pixel floor pivot.");
        Require(frames.All(s => AssetDatabase.GetAssetPath(s).StartsWith("Assets/Art/StageOne/Characters/TunnelCardPlayers/")),
            "Runtime artwork is isolated from the unrelated shared NPC importer.");
        var placed = Object.FindAnyObjectByType<TunnelCardPlayers>();
        Require(placed != null && PrefabUtility.IsPartOfPrefabInstance(placed), "The saved StageOne placement remains a connected Prefab instance.");
        Require(Read<GameObject>(placed, "closedTunnelCover") != null, "The saved closed-cover binding resolves.");
        var progress = Object.FindAnyObjectByType<LevelProgressController>();
        var reset = Read<UnityEngine.Events.UnityEvent>(progress, "onRespawn");
        Require(Enumerable.Range(0, reset.GetPersistentEventCount()).Any(i => reset.GetPersistentTarget(i) == placed && reset.GetPersistentMethodName(i) == "ResetEncounter"),
            "The saved stage respawn event targets the placed encounter.");
        Require(!SceneManager.GetActiveScene().isDirty, "The StageOne scene is saved and is outside Play mode.");
        string result = "PASS\n" + string.Join("\n", Checks);
        File.WriteAllText(DirectoryPath + "/saved-assets.txt", result);
        return result;
    }

    private static async Task Wait(float seconds)
    {
        float deadline = Time.time + seconds;
        var watchdog = DateTime.UtcNow.AddSeconds(15);
        while (Time.time < deadline)
        {
            if (DateTime.UtcNow > watchdog) throw new Exception("Play mode stopped ticking.");
            await Task.Delay(10);
        }
    }
    private static void Place(float x, float y)
    {
        body.position = new Vector2(x, y);
        motor.transform.position = new Vector3(x, y, motor.transform.position.z);
        Physics2D.SyncTransforms();
    }
    private static void Capture(string name)
    {
        var camera = Camera.main;
        var previousPosition = camera.transform.position;
        float previousSize = camera.orthographicSize;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = new RenderTexture(1600, 900, 24);
        var texture = new Texture2D(1600, 900, TextureFormat.RGBA32, false);
        try
        {
            camera.transform.position = new Vector3(50f, 5.625f, -10f);
            camera.orthographicSize = 5.625f;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            texture.Apply();
            File.WriteAllBytes($"{DirectoryPath}/{name}.png", texture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            camera.transform.position = previousPosition;
            camera.orthographicSize = previousSize;
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(target);
        }
    }

    public static async Task<string> Run()
    {
        Checks.Clear();
        encounter = Object.FindAnyObjectByType<TunnelCardPlayers>();
        var progress = Object.FindAnyObjectByType<LevelProgressController>();
        motor = progress.GetComponent<PlatformerMotor>();
        body = motor.GetComponent<Rigidbody2D>();
        visual = Read<SpriteRenderer>(encounter, "visual");
        var controller = motor.GetComponent<CharacterAbilityController>();
        var input = motor.GetComponent<PlayerInput>();
        input.DeactivateInput();
        float gravity = body.gravityScale;
        RigidbodyConstraints2D constraints = body.constraints;
        var shape = motor.GetComponent<CapsuleCollider2D>();
        shape.enabled = false;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeAll;
        Application.runInBackground = true;
        Time.maximumDeltaTime = 0.05f;
        Application.targetFrameRate = 60;
        try
        {
            Require(Object.FindObjectsByType<TunnelCardPlayers>().Length == 1,
                "Exactly one paired encounter exists in D1.");
            Require(Read<Transform>(encounter, "player") == motor.transform,
                "Encounter binds to the actual stage player.");
            Require(Read<Sprite[]>(encounter, "playingFrames").Length == 8 && Read<Sprite[]>(encounter, "escapeFrames").Length == 8,
                "Both supplied eight-frame animation sets are assigned.");
            Place(50.75f, 5.125f);
            await Wait(0.15f);
            Require(!encounter.HasTriggered && !visual.enabled, "Closed tunnel hides the pair and prevents proximity activation.");
            Capture("closed-tunnel");
            Place(48f, 5.125f);
            Require(controller.HandleAction("Drink"), "The real drinking action is accepted by the active player.");
            await Wait(3.2f);
            Require(controller.WorldGrade > 0 && visual.enabled, "Opening the drunk-world tunnel reveals the card players.");
            var first = visual.sprite;
            await Wait(0.22f);
            Require(visual.sprite != first && !encounter.HasTriggered, "Card-playing frames animate while the player remains far away.");
            await Wait(1.5f);
            Require(!encounter.HasTriggered, "Idle animation loops without starting the escape.");
            Capture("playing-cards");
            Place(52.5f, 8f);
            await Wait(0.15f);
            Require(!encounter.HasTriggered, "Passing above the tunnel does not trigger the encounter.");
            Place(52.5f, 2f);
            await Wait(0.15f);
            Require(!encounter.HasTriggered, "Passing below the tunnel does not trigger the encounter.");
            Place(50.4f, 5.125f);
            await Wait(0.15f);
            Require(!encounter.HasTriggered, "Player outside the two-unit approach range leaves the pair playing.");
            Place(50.6f, 5.125f);
            await Wait(0.025f);
            Require(encounter.HasTriggered && !encounter.HasEscaped, "Entering the approach range automatically starts the escape.");
            await Wait(0.23f);
            Capture("running-away");
            await Wait(0.55f);
            Require(encounter.HasEscaped && !visual.enabled, "Escape runs once, completes, and hides the pair.");
            Capture("after-escape");
            Place(48f, 5.125f);
            await Wait(0.05f);
            Place(51f, 5.125f);
            await Wait(0.1f);
            Require(encounter.HasEscaped && !visual.enabled, "Leaving and returning does not replay the escape.");
            progress.Respawn();
            await Wait(0.15f);
            Require(!encounter.HasTriggered && !encounter.HasEscaped,
                "The stage's real respawn event resets the encounter.");
            var platformerInput = motor.GetComponent<PlatformerInput>();
            ((IObserver<Unit>)platformerInput.RestartPressed).OnNext(Unit.Default);
            await Wait(0.15f);
            Require(!encounter.HasTriggered && !encounter.HasEscaped && motor.Position.x < 2f,
                "Restart restores the player start and the card-playing encounter.");
            var result = "PASS\n" + string.Join("\n", Checks);
            File.WriteAllText(DirectoryPath + "/verification.txt", result);
            return result;
        }
        catch (Exception error)
        {
            File.WriteAllText(DirectoryPath + "/verification.txt", "FAIL\n" + string.Join("\n", Checks) + "\n" + error);
            throw;
        }
        finally
        {
            shape.enabled = true;
            body.gravityScale = gravity;
            body.constraints = constraints;
            input.ActivateInput();
        }
    }
}
