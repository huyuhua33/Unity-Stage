using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Editor
{
    // Runs in an isolated temporary scene. No open scene is saved or replaced.
    [InitializeOnLoad]
    public static class CharacterAbilityVerification
    {
        private const string RequestPath = "Temp/CharacterAbilities.request";
        private const string ResultPath = "Temp/CharacterAbilities.result.json";
        static CharacterAbilityVerification()
        {
            EditorApplication.delayCall += RunRequested;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += RunRequested;
            };
        }

        private static void RunRequested()
        {
            if (!File.Exists(RequestPath) || EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(RequestPath);
            try
            {
                WebAbilityInstaller.Install();
                string report = Run();
                File.WriteAllText(ResultPath, JsonUtility.ToJson(new Report { passed = true, message = report }, true));
                Debug.Log(report);
            }
            catch (Exception exception)
            {
                File.WriteAllText(ResultPath, JsonUtility.ToJson(new Report { passed = false, message = exception.ToString() }, true));
                Debug.LogException(exception);
            }
        }
        [Serializable] private sealed class Report { public bool passed; public string message; }

        // Batch startup can have an untitled scene, which cannot host an additive test scene.
        public static void RunBatch()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Use the menu command outside batch mode to preserve open scenes.");

            EditorSceneManager.OpenScene(WebAbilityInstaller.SandboxPath, OpenSceneMode.Single);
            Debug.Log(Run());
        }

        [MenuItem("Over My Dead Body/Abilities/Verify Runtime Architecture")]
        public static string Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Run verification outside Play mode.");
            var checks = new List<string>();
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var shadow = Load<SequenceSkillDefinition>("DrunkShadow");
                var grade = Load<DrunkGradeMechanicDefinition>("DrunkGrade");
                var delay = Load<DelayedWorldMechanicDefinition>("DelayedWorld");
                float worldDelay = new SerializedObject(delay).FindProperty("delaySeconds").floatValue;
                var air = Load<AirJumpMechanicDefinition>("AirJump");
                var character = MakeCharacter("Verification Character", new Vector2(1000f, 1000f));
                character.ApplyLoadout(Load<CharacterLoadout>("WebPuzzleLoadout"));
                Check(!character.TryUseSkill(shadow.Id) && !character.Motor.HasMotionControl, "sober grade refuses shadow without acquiring movement", checks);
                Check(shadow.ActionsForGrade(1).Length == 1 && shadow.ActionsForGrade(1)[0] is FartActionDefinition && shadow.ActionsForGrade(2).Length == 2 &&
                    shadow.ActionsForGrade(3).Length == 3 && shadow.ActionsForGrade(3)[0] is AscendActionDefinition &&
                    shadow.ActionsForGrade(3)[1] is ChargeActionDefinition && shadow.ActionsForGrade(3)[2] is ThrowActionDefinition,
                    "grade 1 fart and grade 2/3 shadow action sequences", checks);
                character.HandleAction("Drink");
                Check(character.Grade == 1 && character.WorldGrade == 0 && character.IsWorldPending, "grade changes immediately while world remains old", checks);
                character.HandleAction("Sober");
                Check(character.Grade == 0 && character.IsWorldPending, "K can spend grade while the world is still changing", checks);
                character.Tick(worldDelay);
                Check(character.WorldGrade == 0 && !character.IsWorldPending, "world delay follows the latest lower grade", checks);
                character.HandleAction("Drink");
                character.Tick(worldDelay - 0.1f);
                Check(character.WorldGrade == 0, "world stays unchanged before its configured delay", checks);
                character.Tick(0.1f);
                Check(character.WorldGrade == 1 && !character.IsWorldPending, "world follows after its configured delay", checks);
                float gravity = character.Body.gravityScale;
                Check(character.TryUseSkill(shadow.Id) && character.Grade == 1 && character.Motor.HasMotionControl, "shadow preserves grade and acquires exclusive movement", checks);
                character.Tick(0.02f);
                Check(character.Grade == 1 && character.WorldGrade == 1 && character.Body.linearVelocity.y >= 8.75f,
                    "grade-one fart propels upward without changing actor or world grade", checks);
                character.HandleAction("Drink");
                Check(character.Grade == 1, "grade changes are blocked while a sequence runs", checks);
                character.RevokeSkill(shadow.Id);
                Check(character.ActiveSkillId == null && !character.Motor.HasMotionControl && Mathf.Approximately(character.Body.gravityScale, gravity),
                    "revoking an active fart restores gravity and movement", checks);
                Check(!character.TryUseSkill(shadow.Id) && character.GrantSkill(shadow) && !character.GrantSkill(shadow), "revoke/grant and duplicate-ID rejection", checks);
                character.ResetRuntime();
                character.HandleAction("Drink");
                Check(character.TryUseSkill(shadow.Id) && character.WorldGrade == 0, "new-grade skill can start during the old-world delay", checks);
                character.SetSkillEnabled(shadow.Id, false);
                Check(!character.TryUseSkill(shadow.Id) && !character.Motor.HasMotionControl, "disabling a running skill cancels it", checks);
                character.SetSkillEnabled(shadow.Id, true);
                character.ResetRuntime();
                character.HandleAction("Drink");
                character.RemoveMechanic(delay.Id);
                for (int i = 0; i < 40; i++) character.Tick(0.1f);
                Check(!character.IsWorldPending && character.WorldGrade == 0, "removing a delayed-world mechanic cancels its pending callback", checks);
                character.AddMechanic(delay);
                Check(character.WorldGrade == character.Grade, "a newly added world mechanic synchronizes with current grade", checks);
                Check(!character.Motor.AirJumpEnabled && character.AddMechanic(air) && character.Motor.AirJumpEnabled, "dynamically grant air jump", checks);
                character.SetMechanicEnabled(air.Id, false);
                Check(!character.Motor.AirJumpEnabled, "disable an individual mechanic", checks);
                character.SetMechanicEnabled(air.Id, true);
                character.RemoveMechanic(air.Id);
                Check(!character.Motor.AirJumpEnabled, "re-enable then remove an individual mechanic", checks);
                var extra = Load<SequenceSkillDefinition>("StandaloneCharge");
                character.GrantSkill(extra);
                Invoke(character, "OnDisable");
                Invoke(character, "OnEnable");
                Check(character.IsSkillEnabled(extra.Id) && character.IsSkillEnabled(shadow.Id), "disable/enable preserves dynamically granted skill inventory", checks);
                character.HandleAction("Drink");
                var other = MakeCharacter("Second Verification Character", new Vector2(1020f, 1000f));
                other.ApplyLoadout(Load<CharacterLoadout>("WebPuzzleLoadout"));
                Check(other.Grade == 0 && character.Grade == 1, "actors sharing assets do not share runtime grade", checks);
                character.ResetRuntime();
                Check(character.Grade == 0 && character.WorldGrade == 0 && !character.IsWorldPending && character.ActiveSkillId == null,
                    "respawn reset clears skills and pending world state", checks);
                character.HandleAction("Drink");
                character.TryUseSkill(shadow.Id);
                character.Motor.Respawn(new Vector2(1000f, 1000f));
                Check(character.Grade == 0 && !character.Motor.HasMotionControl && character.ActiveSkillId == null,
                    "real motor respawn invokes ability cleanup", checks);
                character.HandleAction("Drink");
                for (int i = 0; i < 30; i++) character.Tick(0.1f);
                var throwSkill = Load<SequenceSkillDefinition>("StandaloneThrow");
                character.GrantSkill(throwSkill);
                character.TryUseSkill(throwSkill.Id);
                character.Tick(0.25f);
                Vector2 velocityBeforeSober = character.Body.linearVelocity;
                character.HandleAction("Sober");
                Check(character.Grade == 0 && character.ActiveSkillId == throwSkill.Id && character.Body.linearVelocity == velocityBeforeSober,
                    "grade reduction is a control, preserves velocity, and is permitted after throw release", checks);
                character.ResetRuntime();
                // Explicit ticks move the physics body without an Editor player-loop step.
                // Keep its authoring Transform aligned before SyncTransforms updates the scene.
                character.transform.position = character.Body.position;
                var ceiling = new GameObject("Verification Ceiling");
                ceiling.transform.position = character.Body.position + Vector2.up * 1.2f;
                ceiling.AddComponent<BoxCollider2D>().size = new Vector2(3f, 0.2f);
                Physics2D.SyncTransforms();
                character.HandleAction("Drink");
                Check(!character.TryUseSkill(throwSkill.Id) && !character.Motor.HasMotionControl, "ceiling rejects lifting before consuming movement control", checks);
                UnityEngine.Object.DestroyImmediate(ceiling);
                character.ResetRuntime();
                TestDeferredWorld(character, checks);
                var input = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/Settings/InputSystem_Actions.inputactions");
                Check(input.FindAction("Player/Shadow") != null && input.FindAction("Player/Drink") != null && input.FindAction("Player/Sober") != null,
                    "existing PlayerInput asset includes migrated actions", checks);
                Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab").GetComponent<CharacterAbilityController>() != null &&
                    File.Exists(WebAbilityInstaller.SandboxPath), "Runner prefab and playable sandbox are wired", checks);
                VerifyStatusManager(character, other, grade, checks);
                var day3 = MakeCharacter("Day3 Grade Control Verification", new Vector2(1040f, 1000f));
                day3.ApplyLoadout(AssetDatabase.LoadAssetAtPath<CharacterLoadout>("Assets/Settings/Day3/Day3Loadout.asset"));
                day3.TrySetGrade(1);
                day3.Body.linearVelocity = new Vector2(2f, -3f);
                int day3SkillCues = 0;
                day3.FxRequested += _ => day3SkillCues++;
                Check(day3.HandleAction("Sober") && day3.Grade == 0 && day3.Body.linearVelocity == new Vector2(2f, -3f),
                    "Day3 grade reduction preserves velocity instead of launching a skill", checks);
                Check(day3SkillCues == 0 && day3.ActiveSkillId == null && !day3.Motor.HasMotionControl,
                    "Day3 grade reduction does not emit skill cues or acquire movement", checks);
                day3.Tick(3f);
                Check(day3.WorldGrade == 0 && !day3.IsWorldPending, "Day3 independent world queue still resolves after grade reduction", checks);
                VerifyPrefabs(checks);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            }
            return $"PASS: {checks.Count} ability architecture checks\n" + string.Join("\n", checks);
        }

        private static void VerifyStatusManager(CharacterAbilityController character, CharacterAbilityController other,
            DrunkGradeMechanicDefinition grade, List<string> checks)
        {
            character.ResetRuntime();
            other.ResetRuntime();
            float worldDelay = new SerializedObject(Load<DelayedWorldMechanicDefinition>("DelayedWorld")).FindProperty("delaySeconds").floatValue;
            var manager = character.gameObject.AddComponent<DrunkStatusManager>();
            Invoke(manager, "Awake");
            Invoke(manager, "OnEnable");
            Check(manager.Target == character && manager.CurrentState == DrunkState.Sober, "status manager binds its own actor and reads Sober", checks);
            Check(manager.TrySetState(DrunkState.Drunk2) && character.Grade == 2 && character.WorldGrade == 0,
                "manager can select Drunk2 directly while the world remains Sober", checks);
            character.Tick(worldDelay - 0.1f);
            Check(manager.TrySetState(DrunkState.Drunk2), "same-state selection is idempotent during a pending transition", checks);
            character.Tick(0.1f);
            Check(manager.WorldState == DrunkState.Drunk2 && !manager.IsTransitioning, "idempotent status selection does not extend the configured delay", checks);
            manager.SetSober();
            Check(manager.TrySetState(DrunkState.Drunk3) && character.Grade == 3 && character.WorldGrade == 2,
                "increasing grade is immediate while a world transition is pending", checks);
            character.Tick(worldDelay - 0.1f);
            Check(character.WorldGrade == 2 && manager.IsTransitioning, "rapid grade changes preserve the world delay", checks);
            character.Tick(0.1f);
            Check(manager.WorldState == DrunkState.Drunk3 && !manager.IsTransitioning, "world follows the latest increased grade after the configured delay", checks);
            manager.SetSober(); character.Tick(3f);
            manager.SetDrunk1(); character.Tick(3f);
            Check(manager.CurrentState == DrunkState.Drunk1 && manager.WorldState == DrunkState.Drunk1, "named UnityEvent methods select Drunk1", checks);
            manager.SetDrunk2(); character.Tick(3f);
            Check(character.TryUseSkill("drunk-shadow") && !manager.TrySetState(DrunkState.Drunk3), "manager respects active skill grade-change locks", checks);
            character.ResetRuntime();
            manager.SetDrunk3(); character.Tick(3f);
            Check(manager.CurrentState == DrunkState.Drunk3 && manager.WorldState == DrunkState.Drunk3, "named UnityEvent method selects Drunk3", checks);
            Check(!manager.TrySetState((DrunkState)99) && character.Grade == 3, "invalid named states cannot corrupt the grade", checks);
            character.ResetRuntime();
            character.RemoveMechanic(grade.Id);
            Check(!manager.TrySetState(DrunkState.Drunk1), "status manager cannot bypass removal of the grade mechanic", checks);
            character.AddMechanic(grade); character.ResetRuntime();
            manager.BindTarget(other);
            int notifications = 0;
            manager.StateChanged += _ => notifications++;
            character.HandleAction("Drink");
            Check(notifications == 0 && manager.CurrentState == DrunkState.Sober, "rebinding detaches the previous actor's state events", checks);
            manager.SetDrunk1();
            Check(notifications == 1 && other.Grade == 1 && character.Grade == 1, "scene-style manager changes only its explicit target", checks);
            manager.enabled = false; Invoke(manager, "OnDisable");
            Check(!manager.TrySetState(DrunkState.Drunk2), "disabled status manager cannot change its target", checks);
            manager.enabled = true; Invoke(manager, "OnEnable");
            notifications = 0;
            other.Tick(3f);
            manager.SetDrunk2();
            Check(notifications == 1 && other.Grade == 2, "status manager re-enable does not duplicate event subscriptions", checks);
            manager.BindTarget(character);
            character.ResetRuntime(); other.ResetRuntime();
        }

        private static void VerifyPrefabs(List<string> checks)
        {
            var poolAsset = AssetDatabase.LoadAssetAtPath<GameObject>(AbilityPrefabBuilder.PoolPath);
            var pool = poolAsset != null ? poolAsset.GetComponent<AbilityFxPool>() : null;
            Check(pool != null && pool.IsValid, "FX pool prefab contains its authored particle, trail, pulse and afterimage references", checks);
            var runner = AssetDatabase.LoadAssetAtPath<GameObject>(AbilityPrefabBuilder.RunnerPath);
            var controller = runner != null ? runner.GetComponent<CharacterAbilityController>() : null;
            Check(controller != null && runner.GetComponent<DrunkStatusManager>().Target == controller &&
                runner.GetComponent<CharacterAbilityFx>().PoolPrefab == pool && PrefabUtility.GetPrefabAssetType(runner) == PrefabAssetType.Regular,
                "shared Runner prefab wires status manager and FX prefab to its own actor", checks);
            var manager = AssetDatabase.LoadAssetAtPath<GameObject>(AbilityPrefabBuilder.ManagerPath);
            Check(manager != null && manager.GetComponent<DrunkStatusManager>().Target == null, "standalone manager prefab leaves target assignment explicit", checks);
            foreach (string name in new[] { "FX_Throw", "FX_Charge", "FX_Ascend" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AbilityPrefabBuilder.Root + "/" + name + ".prefab");
                ParticleSystem particles = prefab != null ? prefab.GetComponentInChildren<ParticleSystem>() : null;
                Check(particles != null && particles.main.playOnAwake && !particles.main.loop,
                    name + " is an independent one-shot particle prefab", checks);
            }
        }

        private static void TestDeferredWorld(CharacterAbilityController character, List<string> checks)
        {
            var observer = new GameObject("Verification World Observer");
            var content = new GameObject("Verification Materialising Cell");
            content.transform.SetParent(observer.transform);
            content.transform.position = character.Body.position;
            content.AddComponent<BoxCollider2D>().size = new Vector2(2f, 2f);
            content.SetActive(false);
            var world = observer.AddComponent<WorldStageObject>();
            var so = new SerializedObject(world);
            so.FindProperty("character").objectReferenceValue = character;
            so.FindProperty("content").objectReferenceValue = content;
            so.ApplyModifiedPropertiesWithoutUndo();
            Invoke(world, "Awake");
            Physics2D.SyncTransforms();
            world.SetStage(1);
            Check(world.IsDeferred && !content.activeSelf && character.IsWorldPending, "occupied world cell waits instead of materialising through an actor", checks);
            character.Body.position += Vector2.right * 4f;
            character.transform.position = character.Body.position;
            Physics2D.SyncTransforms();
            world.TryApply();
            Check(!world.IsDeferred && content.activeSelf && !character.IsWorldPending, "deferred cell appears after the actor leaves", checks);
        }
        private static CharacterAbilityController MakeCharacter(string name, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.AddComponent<CapsuleCollider2D>().size = new Vector2(0.8f, 1.48f);
            var character = go.AddComponent<CharacterAbilityController>();
            Invoke(go.GetComponent<PlatformerInput>(), "Awake");
            Invoke(go.GetComponent<PlatformerMotor>(), "Awake");
            character.Initialize();
            Invoke(character, "OnEnable");
            character.Body.position = position;
            character.Body.gravityScale = 3.2f;
            return character;
        }
        private static void Invoke(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        private static T Load<T>(string name) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(WebAbilityInstaller.Root + "/" + name + ".asset") ?? throw new Exception("Missing asset " + name);
        private static void Check(bool condition, string name, List<string> checks)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            checks.Add(name);
        }
    }
}
