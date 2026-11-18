using System;
using System.IO;
using System.Linq;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace OverMyDeadBody.Editor
{
    [InitializeOnLoad]
    public static class AbilityPlayVerification
    {
        private const string Request = "Temp/CharacterAbilities.play.request";
        private const string Result = "Temp/CharacterAbilities.play.result.json";
        private static CharacterAbilityController character;
        private static Vector2 spawn;
        private static float started, skillStarted, gravity;
        private static int phase;
        private static CharacterAbilityFx fx;
        private static int firstCueCount;

        static AbilityPlayVerification()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && File.Exists(Request))
                {
                    File.Delete(Request);
                    EditorApplication.delayCall += Run;
                }
                if (state == PlayModeStateChange.ExitingPlayMode) EditorApplication.update -= Poll;
            };
        }

        [MenuItem("Over My Dead Body/Abilities/Verify Input In Play Mode")]
        public static void Run()
        {
            EditorApplication.update -= Poll;
            try
            {
                Require(EditorApplication.isPlaying, "Enter Play mode in SkillSandbox first.");
                character = UnityEngine.Object.FindObjectsByType<CharacterAbilityController>()
                    .Single(actor => actor.gameObject.scene.path == WebAbilityInstaller.SandboxPath);
                var player = character.GetComponent<PlayerInput>();
                Require(player.currentActionMap != null && player.currentActionMap.enabled, "Player action map is not enabled.");
                Require(Keyboard.current != null, "No keyboard is available for input verification.");
                spawn = character.Body.position;
                gravity = character.Body.gravityScale;
                character.ResetRuntime();
                fx = character.GetComponent<CharacterAbilityFx>();
                Require(fx != null, "Runner is missing the ability FX listener.");
                firstCueCount = fx.ReceivedCueCount;
                Press(Key.E);
                Require(character.Grade == 1 && character.WorldGrade == 0 && character.IsWorldPending,
                    $"Drink did not route through PlayerInput: grade={character.Grade}, map={player.currentActionMap.name}, behavior={player.notificationBehavior}, active={player.inputIsActive}.");
                Require(fx.ReceivedCueCount > firstCueCount && fx.LastCue == AbilityFxCues.GradeUp, "Grade FX did not respond to Drink.");
                started = Time.time;
                phase = 0;
                EditorApplication.update += Poll;
            }
            catch (Exception exception) { Finish(false, exception.ToString()); }
        }

        private static void Poll()
        {
            try
            {
                if (!EditorApplication.isPlaying || character == null) throw new Exception("Play verification was interrupted.");
                float elapsed = Time.time - started;
                if (elapsed > 12f) throw new Exception("Play verification timed out.");
                if (phase == 0 && elapsed >= 0.25f)
                {
                    Require(character.WorldGrade == 0 && character.IsWorldPending, "World stage changed too early.");
                    phase = 1;
                }
                if (phase == 1 && elapsed >= 3.1f)
                {
                    Require(character.WorldGrade == 1 && !character.IsWorldPending, "World stage did not follow after three seconds.");
                    Require(fx.LastCue == AbilityFxCues.WorldShift, "World FX did not respond to the delayed stage event.");
                    Press(Key.J);
                    Require(character.ActiveSkillId == "drunk-shadow" && character.Motor.HasMotionControl, "Shadow did not route through PlayerInput.");
                    skillStarted = Time.time;
                    phase = 2;
                }
                if (phase == 2 && Time.time - skillStarted >= 0.3f)
                {
                    Require(character.Body.position.y > spawn.y + 0.5f && character.Grade == 1, "Grade-one fart did not propel the actor while preserving grade.");
                    Require(fx.ReceivedCueCount >= firstCueCount + 3 && fx.LastCue == AbilityFxCues.Fart, "Fart FX did not fire during the actual skill.");
                    CaptureFxPreview();
                    character.ResetRuntime();
                    character.RevokeSkill("drunk-shadow");
                    Require(!character.Motor.HasMotionControl && Mathf.Approximately(character.Body.gravityScale, gravity), "Revocation did not restore movement/gravity in Play mode.");
                    Require(!fx.HasLiveEffects, "Revocation left particles, rings, trails or afterimages behind.");
                    character.GrantSkill(AssetDatabase.LoadAssetAtPath<SkillDefinition>(WebAbilityInstaller.Root + "/DrunkShadow.asset"));
                    VerifyAdditionalFx();
                    VerifyStatusManager();
                    Finish(true, "PASS: E/J input, world delay, grade-one fart propulsion without grade consumption, prefab-based FX reuse and cleanup, and DrunkStatusManager direct Drunk1/2/3 controls with world and skill locks.");
                }
            }
            catch (Exception exception) { Finish(false, exception.ToString()); }
        }

        private static void Press(Key key)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            InputSystem.Update();
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            InputSystem.Update();
        }
        private static void VerifyAdditionalFx()
        {
            AbilityFxPool originalPool = fx.LivePool;
            Require(originalPool != null && originalPool.IsValid && originalPool != fx.PoolPrefab, "FX did not instantiate the authored pool prefab.");
            foreach (string assetName in new[] { "StandaloneCharge", "StandaloneAscend" })
            {
                character.ResetRuntime();
                SkillDefinition skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(WebAbilityInstaller.Root + "/" + assetName + ".asset");
                Require(character.GrantSkill(skill) && character.TryUseSkill(skill.Id), "Could not execute " + assetName + " for FX verification.");
                string expected = assetName == "StandaloneCharge" ? AbilityFxCues.Charge : AbilityFxCues.Ascend;
                Require(fx.LastCue == expected && fx.HasLiveEffects, expected + " did not produce a visible effect.");
                character.Motor.Respawn(spawn);
                Require(!fx.HasLiveEffects, "Respawn left live FX behind.");
                character.RevokeSkill(skill.Id);
            }
            character.RequestFx(AbilityFxCues.Impact, character.Body.position, Vector2.up);
            Require(fx.LastCue == AbilityFxCues.Impact && fx.HasLiveEffects, "Impact burst was not emitted.");
            fx.enabled = false;
            Require(!fx.HasLiveEffects, "Disabling FX did not clear the pool.");
            int before = fx.ReceivedCueCount;
            fx.enabled = true;
            character.RequestFx(AbilityFxCues.Impact, character.Body.position, Vector2.up);
            Require(fx.ReceivedCueCount == before + 1, "Re-enabling FX duplicated the cue subscription.");
            character.ResetRuntime();
            Require(!fx.HasLiveEffects, "Runtime reset did not clear FX.");
            Require(fx.LivePool == originalPool, "FX reset or re-enable unnecessarily instantiated another pool.");
        }
        private static void VerifyStatusManager()
        {
            var manager = character.GetComponent<DrunkStatusManager>();
            Require(manager != null && manager.Target == character, "Runner is missing its bound status manager.");
            Require(manager.CurrentState == DrunkState.Sober && manager.TrySetState(DrunkState.Drunk2), "Cannot switch directly from Sober to Drunk2.");
            Require(manager.WorldState == DrunkState.Sober && manager.IsTransitioning && !manager.TrySetState(DrunkState.Drunk3), "Status controls bypassed the delayed-world lock.");
            character.Tick(3f);
            Require(manager.WorldState == DrunkState.Drunk2, "Manager world state did not follow the existing mechanic.");
            Require(manager.TrySetState(DrunkState.Drunk3), "Cannot select Drunk3 after the world settles.");
            character.Tick(3f);
            Require(character.TryUseSkill("drunk-shadow") && !manager.TrySetState(DrunkState.Sober), "Status manager bypassed an active action lock.");
            character.Motor.Respawn(spawn);
            Require(manager.CurrentState == DrunkState.Sober && !manager.IsTransitioning && !fx.HasLiveEffects, "Respawn failed to reset named status, world or FX.");
        }
        private static void CaptureFxPreview()
        {
            Camera camera = UnityEngine.Object.FindObjectsByType<Camera>()
                .Single(view => view.gameObject.scene == character.gameObject.scene);
            var target = new RenderTexture(1280, 720, 24);
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture previousTarget = camera.targetTexture, previousActive = RenderTexture.active;
            Vector3 previousPosition = camera.transform.position;
            float previousSize = camera.orthographicSize;
            try
            {
                camera.transform.position = new Vector3(character.Body.position.x + 1.2f, character.Body.position.y - 0.2f, previousPosition.z);
                camera.orthographicSize = 3.2f;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                texture.Apply();
                Directory.CreateDirectory("verification/abilities-fx");
                File.WriteAllBytes("verification/abilities-fx/fart.png", texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.transform.position = previousPosition;
                camera.orthographicSize = previousSize;
                RenderTexture.active = previousActive;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
        private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
        private static void Finish(bool passed, string message)
        {
            EditorApplication.update -= Poll;
            File.WriteAllText(Result, JsonUtility.ToJson(new Report { passed = passed, message = message }, true));
            if (passed) Debug.Log(message); else Debug.LogError(message);
        }
        [Serializable] private sealed class Report { public bool passed; public string message; }
    }
}
