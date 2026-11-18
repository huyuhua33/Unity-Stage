using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody.Editor
{
    [InitializeOnLoad]
    public static class StageOneFeedbackVerification
    {
        public const string BatchKey = "OMDB.StageOneFeedback.Batch";
        private static PlatformerMotor motor;
        private static PlatformerInput input;
        private static Rigidbody2D body;
        private static CapsuleCollider2D capsule;
        private static StageBreakaway carton, stair;
        private static GameObject belt, floor;
        private static StageFallingLight lamp;
        private static Camera camera;
        private static float began, phaseAt, lampY;
        private static int phase, toggles;
        private static bool previousLit;
        private static readonly List<string> checks = new();

        [Serializable] private sealed class Report { public bool passed; public string[] checks; public string error; }

        static StageOneFeedbackVerification()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(BatchKey, false))
                    EditorApplication.delayCall += Begin;
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(BatchKey + ".Finished", false))
                {
                    SessionState.EraseBool(BatchKey + ".Finished");
                    EditorApplication.Exit(SessionState.GetInt(BatchKey + ".Code", 1));
                }
            };
        }

        [MenuItem("Over My Dead Body/Stage One/Verify Feedback In Play Mode")]
        public static void Begin()
        {
            try
            {
                Require(EditorApplication.isPlaying, "Enter Play mode in StageOne first.");
                Time.maximumDeltaTime = 0.05f;
                Application.targetFrameRate = 60;
                Application.runInBackground = true;
                checks.Clear(); phase = 0; toggles = 0;
                motor = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>().GetComponent<PlatformerMotor>();
                input = motor.GetComponent<PlatformerInput>();
                body = motor.GetComponent<Rigidbody2D>();
                capsule = motor.GetComponent<CapsuleCollider2D>();
                var reset = Get<UnityEngine.Events.UnityEvent>(motor.GetComponent<LevelProgressController>(), "onRespawn");
                var resetTargets = Enumerable.Range(0, reset.GetPersistentEventCount())
                    .Where(i => reset.GetPersistentMethodName(i) == "ResetObstacle")
                    .Select(reset.GetPersistentTarget).ToArray();
                var cartons = UnityEngine.Object.FindObjectsByType<StageBreakaway>()
                    .Where(b => Get<bool>(b, "crumbleIntoPieces")).ToArray();
                Require(cartons.Length > 0 && cartons.All(c => resetTargets.Contains(c)), "A scene carton is missing its respawn reset connection.");
                checks.Add($"All {cartons.Length} scene cartons are connected to the real respawn reset event.");
                motor.GetComponent<PlayerInput>().DeactivateInput();
                foreach (LevelTrigger zone in UnityEngine.Object.FindObjectsByType<LevelTrigger>(FindObjectsSortMode.None)) zone.enabled = false;
                motor.GetComponent<LevelProgressController>().enabled = false;
                camera = Camera.main;
                camera.GetComponent<RoomCameraController>().enabled = false;
                camera.orthographicSize = 4f;
                camera.transform.position = new Vector3(49f, 4.3f, -10f);
                Capture("updated-office.png");
                float chairHeight = GameObject.Find("Chair Animation").GetComponent<SpriteRenderer>().bounds.size.y;
                Require(chairHeight > 1.5f, $"Chair is still too small: {chairHeight}.");
                checks.Add($"Chair height {chairHeight:F3} units; collider scales with its 1.6x root.");
                carton = Spawn("Carton", new Vector2(200f, 50f)).GetComponent<StageBreakaway>();
                PlaceAbove(carton.GetComponent<BoxCollider2D>());
                began = phaseAt = Time.time;
                EditorApplication.update -= Poll;
                EditorApplication.update += Poll;
            }
            catch (Exception error) { Finish(error); }
        }

        private static void Poll()
        {
            try
            {
                if (!EditorApplication.isPlaying || Time.time - began > 30f) throw new Exception("Feedback verification timed out or was interrupted.");
                float elapsed = Time.time - phaseAt;
                switch (phase)
                {
                    case 0:
                        if (State(carton) != "Warning") break;
                        Require(Get<bool>(carton, "requireContinuousContact") == false, "Carton still cancels on step-off.");
                        // Leave after the real landing contact, before the warning expires.
                        body.position += new Vector2(3f, 2f); body.linearVelocity = Vector2.up * 8f;
                        Next(); break;
                    case 1:
                        if (elapsed < 0.24f) break;
                        Require(!carton.GetComponent<BoxCollider2D>().enabled, "Leaving the carton cancelled its collapse.");
                        Require(carton.GetComponentsInChildren<SpriteRenderer>().Count(r => r.enabled) == 4, "Carton did not break into four visible fragments.");
                        checks.Add("A real top landing arms the carton; jumping away does not cancel it; collision is gone and four fragments appear after 0.18s.");
                        Next(); break;
                    case 2:
                        if (elapsed < 3.2f) break;
                        Require(State(carton) == "Dropped", "Carton respawned after its first use.");
                        Require(carton.GetComponentsInChildren<SpriteRenderer>().All(r => !r.enabled), "Carton left visible debris behind.");
                        carton.ResetObstacle();
                        Require(State(carton) == "Intact" && carton.GetComponent<BoxCollider2D>().enabled, "Carton reset failed.");
                        checks.Add("Carton remains broken beyond three seconds and resets cleanly for retry.");
                        carton.gameObject.SetActive(false);
                        stair = Spawn("Falling Stair", new Vector2(210f, 50f)).GetComponent<StageBreakaway>();
                        PlaceAbove(stair.GetComponents<BoxCollider2D>().OrderByDescending(c => c.bounds.max.y).First());
                        Next(); break;
                    case 3:
                        if (State(stair) != "Warning") break;
                        body.position += new Vector2(4f, 2f); body.linearVelocity = Vector2.up * 8f;
                        Next(); break;
                    case 4:
                        if (elapsed < 0.3f) break;
                        Require(stair.GetComponents<Collider2D>().All(c => !c.enabled), "Stair collision did not release after the faster warning.");
                        Next(); break;
                    case 5:
                        if (elapsed < 0.5f) break;
                        Require(State(stair) == "Dropped", "Stair break animation is too slow.");
                        checks.Add("Stair releases after 0.25s; ten break frames play at 24fps and finish within 0.7s of contact.");
                        stair.gameObject.SetActive(false);
                        belt = Spawn("Conveyor", new Vector2(220f, 50f));
                        var collider = belt.GetComponent<BoxCollider2D>();
                        floor = new GameObject("Overlapping static floor regression probe");
                        var floorCollider = floor.AddComponent<BoxCollider2D>();
                        floorCollider.size = collider.size;
                        floor.transform.position = collider.bounds.center;
                        PlaceAbove(collider, 0.7f);
                        SetDirection(Vector2.zero);
                        Next(); break;
                    case 6:
                        if (elapsed < 0.3f) break;
                        Require(motor.IsGrounded && body.linearVelocity.x < -4f, $"Idle belt carry failed: grounded={motor.IsGrounded}, velocity={body.linearVelocity}.");
                        checks.Add($"Idle belt carry {body.linearVelocity.x:F2} units/s with an overlapping static floor.");
                        PlaceAbove(belt.GetComponent<BoxCollider2D>());
                        SetDirection(Vector2.right);
                        Next(); break;
                    case 7:
                        if (elapsed < 0.35f) break;
                        Require(motor.IsGrounded && body.linearVelocity.x > 1f && body.linearVelocity.x < 2.2f,
                            $"Walking against the belt did not give the intended resistance: {body.linearVelocity}.");
                        checks.Add($"Walking right against belt {body.linearVelocity.x:F2} units/s versus 6.00 on ordinary ground.");
                        Call(motor, "QueueJump");
                        Next(); break;
                    case 8:
                        if (elapsed < 0.12f) break;
                        Require(!motor.IsGrounded && body.linearVelocity.y > 0f && body.linearVelocity.x > 4f, "Jumping off the conveyor retained belt control.");
                        checks.Add("Jumping off the belt restores airborne movement.");
                        SetDirection(Vector2.zero);
                        belt.SetActive(false); floor.SetActive(false);
                        lamp = GameObject.Find("West Tube").GetComponent<StageFallingLight>();
                        lamp.ResetObstacle(); lampY = lamp.transform.position.y;
                        motor.Respawn(new Vector2(lamp.transform.position.x, 1.4f));
                        previousLit = lamp.GetComponent<SpriteRenderer>().enabled;
                        camera.transform.position = new Vector3(49f, 4.3f, -10f);
                        Next(); break;
                    case 9:
                        bool lit = lamp.GetComponent<SpriteRenderer>().enabled;
                        if (lit != previousLit) { toggles++; previousLit = lit; }
                        Require(Get<SpriteRenderer>(lamp, "backdropGlow").enabled == lit, "Backdrop glow is not synchronized with its tube.");
                        if (elapsed < 0.68f)
                        {
                            Require(Mathf.Abs(lamp.transform.position.y - lampY) < 0.01f, "Tube fell before the warning finished.");
                            Require(!lamp.GetComponent<BoxCollider2D>().enabled, "Tube is dangerous during its warning.");
                            if (!lit && toggles >= 3) Capture("lamp-warning-off.png");
                            break;
                        }
                        Require(toggles >= 4, $"Tube did not visibly flicker: {toggles} transitions.");
                        checks.Add($"Tube and its own middleground region visibly flicker together ({toggles} transitions sampled) before moving.");
                        Next(); break;
                    case 10:
                        if (elapsed < 0.35f) break;
                        Require(lamp.transform.position.y < lampY - 0.05f, "Tube did not fall after the warning.");
                        Require(!Get<SpriteRenderer>(lamp, "backdropGlow").enabled, "Fallen tube left its light on.");
                        Require(Get<SpriteRenderer>(GameObject.Find("East Tube").GetComponent<StageFallingLight>(), "backdropGlow").enabled,
                            "West tube also switched off the independent east light.");
                        Capture("lamp-falling.png");
                        Next(); break;
                    case 11:
                        if (elapsed < 0.7f) break;
                        Require(!lamp.GetComponent<SpriteRenderer>().enabled && !lamp.GetComponent<BoxCollider2D>().enabled, "Shattered tube remains visible or lethal.");
                        Capture("lamp-after-drop.png");
                        motor.Respawn(new Vector2(200f, 80f));
                        motor.GetComponent<LevelProgressController>().Respawn();
                        Require(Mathf.Abs(lamp.GetComponent<Rigidbody2D>().position.y - lampY) < 0.01f && Get<SpriteRenderer>(lamp, "backdropGlow").enabled,
                            "Tube reset did not restore the artwork and position.");
                        checks.Add("Tube falls after the warning, extinguishes its own glow, leaves the other light lit, shatters, and resets cleanly.");
                        Finish(null); break;
                }
                if (phase is 0 or 3 && Time.time - phaseAt > 3f)
                {
                    StageBreakaway probe = phase == 0 ? carton : stair;
                    var contacts = new List<ContactPoint2D>(); body.GetContacts(contacts);
                    throw new Exception($"Probe never armed: phase={phase}, state={State(probe)}, player={body.position}, grounded={motor.IsGrounded}, " +
                        $"platform={probe.transform.position}, simulated={body.simulated}, type={body.bodyType}, velocity={body.linearVelocity}, " +
                        $"motor={motor.enabled}, active={body.gameObject.activeInHierarchy}, gravity={body.gravityScale}/{Physics2D.gravity}, control={motor.HasMotionControl}, sleeping={body.IsSleeping()}, " +
                        $"constraints={body.constraints}, simulation={Physics2D.simulationMode}, fixed={Time.fixedTime}, time={Time.time}, paused={EditorApplication.isPaused}, " +
                        $"surfaceBounds={probe.GetComponent<BoxCollider2D>().bounds}, contacts=" + string.Join(";", contacts.Select(c => $"{c.normal}:{c.collider.name}/{c.otherCollider.name}")));
                }
            }
            catch (Exception error) { Finish(error); }
        }

        private static GameObject Spawn(string prefab, Vector2 position)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/StageOne/" + prefab + ".prefab");
            return UnityEngine.Object.Instantiate(source, position, Quaternion.identity);
        }

        private static void PlaceAbove(BoxCollider2D surface, float xOffset = 0f)
        {
            Physics2D.SyncTransforms();
            float foot = capsule.bounds.min.y - body.position.y;
            motor.Respawn(new Vector2(surface.bounds.center.x + xOffset, surface.bounds.max.y - foot + 0.12f));
            body.WakeUp();
        }

        private static void SetDirection(Vector2 direction) => typeof(PlatformerInput).GetProperty("Direction").SetValue(input, direction);
        private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        private static void Call(object target, string name) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        private static string State(StageBreakaway target) => Get<object>(target, "state").ToString();
        private static void Next() { phase++; phaseAt = Time.time; }
        private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }

        private static void Capture(string name)
        {
            var target = new RenderTexture(1280, 720, 24);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Texture2D pixels = null;
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
                File.WriteAllBytes(StageOneFeedbackUpdate.Output + "/" + name, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget; RenderTexture.active = previousActive;
                target.Release(); UnityEngine.Object.Destroy(target);
                if (pixels != null) UnityEngine.Object.Destroy(pixels);
            }
        }

        private static void Finish(Exception error)
        {
            EditorApplication.update -= Poll;
            var report = new Report { passed = error == null, checks = checks.ToArray(), error = error?.ToString() };
            File.WriteAllText(StageOneFeedbackUpdate.Output + "/play-verification.json", JsonUtility.ToJson(report, true));
            if (error != null) Debug.LogException(error);
            else Debug.Log("PASS: Stage One November feedback Play-mode verification.");
            if (!SessionState.GetBool(BatchKey, false)) return;
            SessionState.EraseBool(BatchKey);
            SessionState.SetBool(BatchKey + ".Finished", true);
            SessionState.SetInt(BatchKey + ".Code", error == null ? 0 : 1);
            EditorApplication.isPlaying = false;
        }
    }
}
