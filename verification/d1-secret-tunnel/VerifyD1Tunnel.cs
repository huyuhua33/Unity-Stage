using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

public static class VerifyD1Tunnel
{
    private static T Read<T>(Object owner, string name) where T : Object =>
        new SerializedObject(owner).FindProperty(name).objectReferenceValue as T;

    private static async Task Wait(float seconds)
    {
        float end = Time.time + seconds;
        DateTime watchdog = DateTime.UtcNow.AddSeconds(20);
        while (Time.time < end)
        {
            if (DateTime.UtcNow > watchdog) throw new Exception("D1 player loop stopped ticking.");
            await Task.Delay(10);
        }
    }

    public static string Inspect()
    {
        var lines = new List<string>();
        var actor = Object.FindAnyObjectByType<CharacterAbilityController>();
        lines.Add($"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().path}; frame={Time.frameCount}; grade={actor.Grade}; world={actor.WorldGrade}; pending={actor.IsWorldPending}; position={actor.transform.position}; mechanics={string.Join(",", actor.MechanicIds)}");
        foreach (var state in Object.FindObjectsByType<WorldStageObject>(FindObjectsInactive.Include))
        {
            var content = Read<GameObject>(state, "content");
            lines.Add($"state={state.name}; enabled={state.isActiveAndEnabled}; bound={state.Character == actor}; content={content?.name}; active={content?.activeInHierarchy}; deferred={state.IsDeferred}");
        }
        var pair = Object.FindAnyObjectByType<TunnelCardPlayers>();
        var visual = Read<SpriteRenderer>(pair, "visual");
        var cover = Read<GameObject>(pair, "closedTunnelCover");
        lines.Add($"pair={pair.transform.position}; playerBound={Read<Transform>(pair, "player") == actor.transform}; cover={cover?.name}; closed={cover?.activeInHierarchy}; visual={visual.enabled}; triggered={pair.HasTriggered}; escaped={pair.HasEscaped}");
        foreach (var vent in Object.FindObjectsByType<StageBreakaway>().Where(v => v.name.Contains("Vent")))
            lines.Add($"vent={vent.transform.position}; enabled={vent.enabled}; shape={vent.GetComponent<Collider2D>()?.bounds}");
        return string.Join("\n", lines);
    }

    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Day1")
            throw new Exception("Run this verification in Play mode on Day1.");

        var checks = new List<string>();
        void Require(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            checks.Add(message);
        }
        var actor = Object.FindAnyObjectByType<CharacterAbilityController>();
        var tunnel = Object.FindAnyObjectByType<StageSecretTunnel>();
        var cover = Read<GameObject>(tunnel, "closedTunnelCover");
        var trigger = tunnel.GetComponent<BoxCollider2D>();
        var pair = Object.FindAnyObjectByType<TunnelCardPlayers>();
        var visual = Read<SpriteRenderer>(pair, "visual");
        var body = actor.Body;
        Vector2 originalPosition = body.position;
        float originalGravity = body.gravityScale;
        var originalConstraints = body.constraints;
        object owner = new object();
        void Place(float x, float y)
        {
            body.position = new Vector2(x, y);
            actor.transform.position = new Vector3(x, y, actor.transform.position.z);
            body.linearVelocity = Vector2.zero;
            body.WakeUp();
            Physics2D.SyncTransforms();
        }
        try
        {
            Require(actor.Motor.TryAcquireMotion(owner), "The real player remains simulated with its capsule enabled for trigger tests.");
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeAll;
            Place(41f, 5.74f);
            await Wait(0.1f);
            Require(trigger.isTrigger && cover.activeSelf && !tunnel.IsRevealed, "The saved tunnel starts concealed with a separate, active 2D reveal trigger.");
            Require(tunnel.GetComponent<WorldStageObject>() == null, "The tunnel has no drunkenness observer.");

            for (int grade = 0; grade <= 3; grade++)
            {
                if (actor.Grade != grade)
                {
                    Require(actor.TrySetGrade(grade), $"Drunkenness can change to grade {grade} outside the tunnel.");
                    await Wait(3.2f);
                }
                Require(actor.WorldGrade == grade && cover.activeSelf, $"Grade {grade} leaves the unoccupied tunnel concealed, including after the world delay.");
                Place(43.42f, 5.125f);
                await Wait(0.1f);
                Require(tunnel.IsRevealed && !cover.activeInHierarchy && visual.enabled, $"At grade {grade}, actual player contact at the left entrance reveals the passage and card players immediately.");
                Require(!cover.GetComponent<Collider2D>().enabled || !cover.activeInHierarchy, "Revealing removes the concealed wall's collision.");
                Place(48f, 5.125f);
                await Wait(0.1f);
                Require(tunnel.IsRevealed && !pair.HasTriggered, "The tunnel stays revealed while occupied before reaching the card players.");
                Place(41f, 5.74f);
                await Wait(0.1f);
                Require(cover.activeSelf && !visual.enabled, $"At grade {grade}, leaving the tunnel conceals it and its NPCs again.");
            }

            Place(52.5f, 12f);
            await Wait(0.1f);
            Require(!tunnel.IsRevealed, "Passing above the tunnel does not reveal it.");
            Place(52.5f, 2f);
            await Wait(0.1f);
            Require(!tunnel.IsRevealed, "Passing below the tunnel does not reveal it.");
            Place(60.95f, 5.125f);
            await Wait(0.1f);
            Require(tunnel.IsRevealed, "Contact at the right entrance also reveals the tunnel.");
            Place(48f, 5.125f);
            await Wait(0.1f);
            Require(actor.TrySetGrade(0), "The character can sober while inside the tunnel.");
            await Wait(3.2f);
            Require(actor.Grade == 0 && actor.WorldGrade == 0 && tunnel.IsRevealed && !actor.IsWorldPending,
                "Sobering does not hide an occupied tunnel or create a terrain deferral.");
            Place(50.6f, 5.125f);
            await Wait(0.05f);
            Require(pair.HasTriggered, "Approaching the revealed card players starts their escape while sober.");
            await Wait(0.75f);
            Require(pair.HasEscaped && !visual.enabled, "The card-player escape completes and hides the pair.");
            actor.GetComponent<LevelProgressController>().Respawn();
            await Wait(0.15f);
            Require(!tunnel.IsRevealed && cover.activeSelf && !pair.HasTriggered && !pair.HasEscaped,
                "Checkpoint respawn conceals the tunnel and resets the card-player encounter.");
            Place(48f, 5.125f);
            await Wait(0.1f);
            Require(tunnel.IsRevealed, "Re-entry after respawn reveals the tunnel again.");
            ((IObserver<UniRx.Unit>)actor.GetComponent<PlatformerInput>().RestartPressed).OnNext(UniRx.Unit.Default);
            await Wait(0.15f);
            Require(!tunnel.IsRevealed && !pair.HasTriggered && body.position.x < 3f, "R restart conceals the tunnel and returns the character to the stage start.");

            string report = "PASS\n" + string.Join("\n", checks);
            File.WriteAllText("verification/d1-secret-tunnel/verification.txt", report);
            return report;
        }
        catch (Exception error)
        {
            File.WriteAllText("verification/d1-secret-tunnel/verification.txt", "FAIL\n" + string.Join("\n", checks) + "\n" + error);
            throw;
        }
        finally
        {
            body.gravityScale = originalGravity;
            body.constraints = originalConstraints;
            body.linearVelocity = Vector2.zero;
            actor.Motor.ReleaseMotion(owner);
            actor.Motor.Relocate(originalPosition);
        }
    }

    public static async Task<string> WalkFromCheckpoint()
    {
        var actor = Object.FindAnyObjectByType<CharacterAbilityController>();
        var tunnel = Object.FindAnyObjectByType<StageSecretTunnel>();
        var pair = Object.FindAnyObjectByType<TunnelCardPlayers>();
        actor.GetComponent<LevelProgressController>().Respawn();
        actor.Motor.Relocate(new Vector2(41f, 5.74f));
        Physics2D.SyncTransforms();
        await Wait(0.15f);
        var keyboard = Keyboard.current;
        try
        {
            InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.D));
            await Wait(2.6f);
            if (actor.Grade != 0 || !tunnel.IsRevealed || actor.Body.position.x < 50.5f || !pair.HasTriggered)
                throw new Exception("Normal D-key approach failed: " + Inspect());
            string report = $"PASS: Real D-key movement from the service landing reveals and enters the hidden tunnel while sober; position={actor.Body.position}; card players triggered={pair.HasTriggered}.";
            File.AppendAllText("verification/d1-secret-tunnel/verification.txt", "\n" + report);
            return report;
        }
        finally
        {
            InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        }
    }
}
