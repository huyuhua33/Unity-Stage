using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UniRx;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyLevelProgress
{
    private static readonly List<string> checks = new();

    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        checks.Add(message);
    }

    private static void Press(IObservable<Unit> input) => ((IObserver<Unit>)input).OnNext(Unit.Default);

    private static async Task Wait(float seconds)
    {
        float end = Time.time + seconds;
        double timeout = EditorApplication.timeSinceStartup + seconds + 8f;
        while (Time.time < end)
        {
            if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Player loop stopped advancing.");
            await Task.Delay(15);
        }
    }

    public static async Task<string> Run()
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play mode first.");
        checks.Clear();
        int firstFrame = Time.frameCount;
        try
        {
            foreach (string stage in new[] { "Day1", "Day2", "Day3" })
            {
                string scenePath = "Assets/Scenes/" + stage + ".unity";
                if (SceneManager.GetActiveScene().path != scenePath)
                {
                    AsyncOperation load = SceneManager.LoadSceneAsync(scenePath);
                    while (!load.isDone) await Task.Delay(15);
                }
                await Wait(0.15f);
                var progress = Object.FindAnyObjectByType<LevelProgressController>();
                var motor = progress.GetComponent<PlatformerMotor>();
                var input = progress.GetComponent<PlatformerInput>();
                var actor = progress.GetComponent<CharacterAbilityController>();
                var playerInput = progress.GetComponent<PlayerInput>();
                var body = progress.GetComponent<Rigidbody2D>();
                GameObject obstacle = null;
                playerInput.DeactivateInput();
                try
                {
                    Press(input.RestartPressed);
                    await Wait(0.1f);
                    Transform initialCheckpoint = progress.Checkpoint;
                    Press(input.GodModePressed);
                    Check(progress.IsDebugFlightActive && !motor.enabled && !body.simulated, stage + ": flight exclusively owns physical movement.");
                    Check(!actor.TrySetGrade(1), stage + ": flight blocks character status changes.");

                    motor.Relocate(FindClearPosition(motor));
                    Physics2D.SyncTransforms();
                    Vector2 flightStart = motor.Position;
                    typeof(PlatformerInput).GetProperty("Direction").SetValue(input, Vector2.right);
                    await Wait(0.1f);
                    typeof(PlatformerInput).GetProperty("Direction").SetValue(input, Vector2.zero);
                    Check(motor.Position.x > flightStart.x + 0.1f, stage + ": flight advances with the real player loop.");

                    obstacle = new GameObject("Organization flight-exit blocker");
                    obstacle.transform.position = motor.Position;
                    obstacle.AddComponent<BoxCollider2D>().size = new Vector2(4f, 4f);
                    Physics2D.SyncTransforms();
                    Press(input.GodModePressed);
                    Check(progress.IsDebugFlightActive && !body.simulated, stage + ": occupied geometry prevents unsafe flight exit.");
                    obstacle.SetActive(false);
                    Object.Destroy(obstacle);
                    obstacle = null;
                    motor.Relocate(FindClearPosition(motor));
                    Physics2D.SyncTransforms();
                    Press(input.GodModePressed);
                    Check(!progress.IsDebugFlightActive && motor.enabled && body.simulated, stage + ": clear space restores normal control.");

                    // Start to the left of an authored checkpoint and move through its trigger with simulation disabled.
                    var destination = Object.FindObjectsByType<LevelTrigger>()
                        .Where(trigger => trigger.CheckpointSpawn != null && trigger.CheckpointSpawn != initialCheckpoint)
                        .OrderBy(trigger => trigger.transform.position.x).First();
                    var destinationField = destination.GetComponent<BoxCollider2D>().bounds;
                    var playerShape = motor.GetComponent<BoxCollider2D>();
                    Vector2 approach = (Vector2)destinationField.center - playerShape.offset -
                        Vector2.right * (destinationField.extents.x + playerShape.size.x / 2f + 0.4f);
                    Press(input.GodModePressed);
                    motor.Relocate(approach);
                    typeof(PlatformerInput).GetProperty("Direction").SetValue(input, Vector2.right);
                    await Wait(0.2f);
                    typeof(PlatformerInput).GetProperty("Direction").SetValue(input, Vector2.zero);
                    Check(progress.IsDebugFlightActive && !body.simulated && progress.Checkpoint == destination.CheckpointSpawn,
                        stage + ": moving through a checkpoint saves it during flight.");
                    var day3Route = progress.GetComponent<Day3Route>();
                    if (day3Route != null)
                        Check(day3Route.CurrentRoomSpawn == destination.CheckpointSpawn &&
                            !destination.GetComponentsInChildren<SpriteRenderer>().Any(renderer => renderer.enabled),
                            stage + ": flying to another room updates its route through a hidden checkpoint.");

                    progress.ReceiveHazard(CharacterHazardKind.Electricity);
                    progress.Complete();
                    Check(progress.IsDebugFlightActive && !progress.IsReacting && !progress.IsCompleted,
                        stage + ": flight remains immune to hazards and level completion.");

                    Press(input.RestartPressed);
                    Check(actor.Grade == 0 && !actor.IsWorldPending, stage + ": R clears ability and world state before the next physics step.");
                    await Wait(0.15f);
                    Check(!progress.IsDebugFlightActive && motor.enabled && body.simulated &&
                        progress.Checkpoint == destination.CheckpointSpawn &&
                        Mathf.Abs(motor.Position.x - destination.CheckpointSpawn.position.x) < 0.2f,
                        stage + ": R exits flight and respawns at the latest checkpoint.");

                    Press(input.GodModePressed);
                    progress.enabled = false;
                    Check(!progress.IsDebugFlightActive && motor.enabled && body.simulated, stage + ": disabling the level controller releases flight physics.");
                    progress.enabled = true;
                    Press(input.GodModePressed);
                    Check(progress.IsDebugFlightActive, stage + ": re-enable keeps exactly one flight input subscription.");
                    Press(input.RestartPressed);
                    await Wait(0.1f);
                    Check(actor.TrySetGrade(1), stage + ": character status remains usable after flight cleanup.");
                    var animator = progress.GetComponentInChildren<RunnerAnimator>().GetComponent<Animator>();
                    float originalSpeed = animator.speed;
                    int respawns = 0;
                    bool completedInjury = false;
                    void RecordInjuryRespawn()
                    {
                        respawns++;
                        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                        completedInjury = state.IsName("Electrocuted") && state.normalizedTime >= 1f &&
                            motor.enabled && body.simulated && actor.Grade == 0 && !actor.IsWorldPending;
                    }

                    motor.Respawned += RecordInjuryRespawn;
                    try
                    {
                        animator.speed = 0.5f;
                        progress.ReceiveHazard(CharacterHazardKind.Electricity);
                        Check(!motor.enabled && !body.simulated, stage + ": injury presentation freezes control before respawn.");
                        Press(input.RestartPressed);
                        await Wait(1.1f);
                        AnimatorStateInfo injury = animator.GetCurrentAnimatorStateInfo(0);
                        Check(respawns == 0 && progress.IsReacting && !body.simulated && injury.IsName("Electrocuted") && injury.normalizedTime < 1f,
                            stage + ": R and nominal clip length do not interrupt the playing injury.");
                        await Wait(1.0f);
                        Check(respawns == 1 && completedInjury && !progress.IsReacting && progress.Checkpoint == destination.CheckpointSpawn,
                            stage + ": the completed injury restores control and clears status at the saved checkpoint.");
                    }
                    finally
                    {
                        motor.Respawned -= RecordInjuryRespawn;
                        animator.speed = originalSpeed;
                    }

                    var serialized = new SerializedObject(progress);
                    foreach (string field in new[] { "onRespawn", "onCompleted" })
                    {
                        SerializedProperty calls = serialized.FindProperty(field + ".m_PersistentCalls.m_Calls");
                        for (int i = 0; i < calls.arraySize; i++)
                        {
                            SerializedProperty call = calls.GetArrayElementAtIndex(i);
                            Object target = call.FindPropertyRelative("m_Target").objectReferenceValue;
                            string method = call.FindPropertyRelative("m_MethodName").stringValue;
                            Check(target != null && UnityEngine.Events.UnityEventBase.GetValidMethodInfo(target, method, Type.EmptyTypes) != null,
                                stage + ": persistent level event resolves " + method + ".");
                        }
                    }
                }
                finally
                {
                    if (obstacle != null) Object.Destroy(obstacle);
                    playerInput.ActivateInput();
                }
            }
            Check(Time.frameCount > firstFrame + 30, "Verification observed advancing frames.");
            string report = JsonConvert.SerializeObject(new { passed = true, firstFrame, lastFrame = Time.frameCount, checks }, Formatting.Indented);
            File.WriteAllText("verification/project-organization/level-progress-play.json", report);
            return "PASS: " + checks.Count + " level progression / debug-flight checks.";
        }
        catch (Exception error)
        {
            File.WriteAllText("verification/project-organization/level-progress-play.json",
                JsonConvert.SerializeObject(new { passed = false, checks, error = error.ToString() }, Formatting.Indented));
            throw;
        }
    }

    private static Vector2 FindClearPosition(PlatformerMotor motor)
    {
        var shape = motor.GetComponent<BoxCollider2D>();
        var camera = Object.FindAnyObjectByType<RoomCameraController>();
        var filter = new ContactFilter2D { useTriggers = false };
        var hits = new Collider2D[8];
        Vector2 size = Vector2.Scale(shape.size, motor.transform.lossyScale);
        foreach (float y in new[] { 4f, 6f, 8f, -2f })
        foreach (float x in new[] { 0f, 2f, -2f, 4f })
        {
            Vector2 candidate = camera.ClampToLevel(motor.Position + new Vector2(x, y), size * 0.5f);
            if (Physics2D.OverlapBox(candidate + (Vector2)motor.transform.TransformVector(shape.offset), size, 0f, filter, hits) == 0)
                return candidate;
        }
        throw new Exception("No clear flight test position in this room.");
    }
}
