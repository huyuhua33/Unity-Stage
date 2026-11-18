using System;
using System.IO;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace OverMyDeadBody.Editor
{
    public static class WebAbilityInstaller
    {
        public const string Root = "Assets/Settings/CharacterAbilities";
        public const string SandboxPath = "Assets/Scenes/SkillSandbox.unity";

        [MenuItem("Over My Dead Body/Abilities/Install Web Prototype Skills")]
        public static void Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Install outside Play mode.");
            Directory.CreateDirectory(Root);
            AssetDatabase.Refresh();
            var toss = Asset<ThrowActionDefinition>("ThrowAction");
            var fart = Asset<FartActionDefinition>("FartAction");
            var charge = Asset<ChargeActionDefinition>("ChargeAction");
            var ascend = Asset<AscendActionDefinition>("AscendAction");
            var grade = Asset<DrunkGradeMechanicDefinition>("DrunkGrade", so => Identity(so, "drunk-grade", "grade"));
            var delay = Asset<DelayedWorldMechanicDefinition>("DelayedWorld", so => Identity(so, "delayed-world", "world-stage"));
            var airJump = Asset<AirJumpMechanicDefinition>("AirJump", so => Identity(so, "air-jump", "air-jump"));
            var shadow = Asset<SequenceSkillDefinition>("DrunkShadow", so =>
            {
                SkillIdentity(so, "drunk-shadow", "醉影", "Shadow");
                SerializedProperty sequences = so.FindProperty("sequences");
                sequences.arraySize = 3;
                Sequence(sequences.GetArrayElementAtIndex(0), 1, fart);
                Sequence(sequences.GetArrayElementAtIndex(1), 2, charge, toss);
                Sequence(sequences.GetArrayElementAtIndex(2), 3, ascend, charge, toss);
            });
            Asset<SequenceSkillDefinition>("StandaloneThrow", so =>
            {
                SkillIdentity(so, "throw", "丟", "ThrowSkill");
                so.FindProperty("sequences").arraySize = 1;
                Sequence(so.FindProperty("sequences").GetArrayElementAtIndex(0), 0, toss);
            });
            Asset<SequenceSkillDefinition>("StandaloneCharge", so =>
            {
                SkillIdentity(so, "charge", "衝", "Bodyguard");
                so.FindProperty("sequences").arraySize = 1;
                Sequence(so.FindProperty("sequences").GetArrayElementAtIndex(0), 0, charge);
            });
            Asset<SequenceSkillDefinition>("StandaloneAscend", so =>
            {
                SkillIdentity(so, "ascend", "升天", "AscendSkill");
                so.FindProperty("sequences").arraySize = 1;
                Sequence(so.FindProperty("sequences").GetArrayElementAtIndex(0), 0, ascend);
            });
            var web = Asset<CharacterLoadout>("WebPuzzleLoadout", so =>
            {
                References(so.FindProperty("skills"), shadow);
                References(so.FindProperty("mechanics"), grade, delay);
            });
            var runner = Asset<CharacterLoadout>("RunnerLoadout", so =>
            {
                References(so.FindProperty("skills"), shadow);
                // Preserve the existing Runner's second jump; designers can revoke it at runtime.
                References(so.FindProperty("mechanics"), grade, delay, airJump);
            });
            Material particles = FxMaterial("AbilityParticles", 1f);
            Material ribbons = FxMaterial("AbilityRibbons", 0f);
            var fxProfile = Asset<AbilityFxProfile>("DefaultAbilityFx", so =>
            {
                so.FindProperty("particleMaterial").objectReferenceValue = particles;
                so.FindProperty("ribbonMaterial").objectReferenceValue = ribbons;
            });
            AbilityFxPool fxPool = AbilityPrefabBuilder.EnsurePool(fxProfile);
            CharacterAudioFxInstaller.Install();
            InstallInputActions();
            GameObject prefab = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Runner.prefab");
            try
            {
                var controller = prefab.GetComponent<CharacterAbilityController>() ?? prefab.AddComponent<CharacterAbilityController>();
                var so = new SerializedObject(controller);
                so.FindProperty("initialLoadout").objectReferenceValue = runner;
                so.ApplyModifiedPropertiesWithoutUndo();
                var fx = prefab.GetComponent<CharacterAbilityFx>() ?? prefab.AddComponent<CharacterAbilityFx>();
                var fxSo = new SerializedObject(fx);
                if (fxSo.FindProperty("profile").objectReferenceValue == null)
                    fxSo.FindProperty("profile").objectReferenceValue = fxProfile;
                if (fxSo.FindProperty("poolPrefab").objectReferenceValue == null)
                    fxSo.FindProperty("poolPrefab").objectReferenceValue = fxPool;
                fxSo.ApplyModifiedPropertiesWithoutUndo();
                var status = prefab.GetComponent<DrunkStatusManager>() ?? prefab.AddComponent<DrunkStatusManager>();
                var statusSo = new SerializedObject(status);
                if (statusSo.FindProperty("target").objectReferenceValue == null)
                    statusSo.FindProperty("target").objectReferenceValue = controller;
                statusSo.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(prefab, "Assets/Prefabs/Runner.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AbilityPrefabBuilder.EnsurePackages(web, fxProfile);
            if (!File.Exists(SandboxPath)) BuildSandbox(web, shadow, airJump);
            AssetDatabase.SaveAssets();
            Debug.Log("Web abilities installed on Runner. Open " + SandboxPath + " to test dynamic grants.");
        }

        private static T Asset<T>(string name, Action<SerializedObject> configure = null) where T : ScriptableObject
        {
            string path = Root + "/" + name + ".asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset; // Repeat installation preserves authored tuning.
            asset = ScriptableObject.CreateInstance<T>();
            var so = new SerializedObject(asset);
            configure?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
        private static Material FxMaterial(string name, float roundness)
        {
            string path = Root + "/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/AbilityFx.shader");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Ability FX shader is missing or failed compilation.");
            var material = new Material(shader) { name = name };
            material.SetFloat("_Roundness", roundness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
        private static void Identity(SerializedObject so, string id, string channel)
        {
            so.FindProperty("id").stringValue = id;
            so.FindProperty("exclusiveChannel").stringValue = channel;
        }
        private static void SkillIdentity(SerializedObject so, string id, string name, string action)
        {
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("inputAction").stringValue = action;
        }
        private static void Sequence(SerializedProperty sequence, int grade, params UnityEngine.Object[] actions)
        {
            sequence.FindPropertyRelative("minimumGrade").intValue = grade;
            References(sequence.FindPropertyRelative("actions"), actions);
        }
        private static void References(SerializedProperty array, params UnityEngine.Object[] assets)
        {
            array.arraySize = assets.Length;
            for (int i = 0; i < assets.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = assets[i];
        }

        internal static void InstallInputActions()
        {
            const string path = "Assets/Settings/InputSystem_Actions.inputactions";
            var asset = InputActionAsset.FromJson(File.ReadAllText(path));
            try
            {
                InputActionMap player = asset.FindActionMap("Player", true);
                Binding(player, "Shadow", "<Keyboard>/j", "<Gamepad>/rightShoulder");
                Binding(player, "Drink", "<Keyboard>/e", "<Gamepad>/dpad/up");
                Binding(player, "Sober", "<Keyboard>/k", "<Gamepad>/dpad/down");
                Binding(player, "LeaveBody", "<Keyboard>/b", "<Gamepad>/buttonWest");
                Binding(player, "Bodyguard", "<Keyboard>/l", "<Gamepad>/leftShoulder");
                if (player.FindAction("ThrowSkill") == null) player.AddAction("ThrowSkill", InputActionType.Button);
                if (player.FindAction("AscendSkill") == null) player.AddAction("AscendSkill", InputActionType.Button);
                File.WriteAllText(path, asset.ToJson());
                AssetDatabase.ImportAsset(path);
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }
        private static void Binding(InputActionMap map, string name, string keyboard, string gamepad)
        {
            InputAction action = map.FindAction(name);
            if (action != null) return;
            action = map.AddAction(name, InputActionType.Button);
            action.AddBinding(keyboard, groups: "Keyboard&Mouse");
            action.AddBinding(gamepad, groups: "Gamepad");
        }

        private static void BuildSandbox(CharacterLoadout loadout, SkillDefinition shadow, MechanicDefinition airJump)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var camera = new GameObject("Sandbox Camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
                camera.orthographic = true;
                camera.orthographicSize = 7f;
                camera.transform.position = new Vector3(0f, 4f, -10f);
                camera.backgroundColor = new Color(0.045f, 0.06f, 0.10f);
                camera.gameObject.AddComponent<RoomCameraController>().ConfigureFixedFrame(new Vector2(0f, 4f), new Vector2(14f * 16f / 9f, 14f));
                var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Global;
                light.intensity = 1f;
                Block("Floor", new Vector2(0f, -0.5f), new Vector2(30f, 1f), new Color(0.19f, 0.27f, 0.31f));
                Block("Low Platform", new Vector2(-2f, 2f), new Vector2(3f, 0.5f), new Color(0.32f, 0.39f, 0.44f));
                Block("High Platform", new Vector2(4f, 4f), new Vector2(3f, 0.5f), new Color(0.32f, 0.39f, 0.44f));
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab");
                var runner = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                runner.transform.position = new Vector3(-8f, 1.1f, 0f);
                var character = runner.GetComponent<CharacterAbilityController>();
                var controllerSo = new SerializedObject(character);
                controllerSo.FindProperty("initialLoadout").objectReferenceValue = loadout;
                controllerSo.ApplyModifiedPropertiesWithoutUndo();
                var motorSo = new SerializedObject(runner.GetComponent<PlatformerMotor>());
                motorSo.FindProperty("moveSpeed").floatValue = 370f / 64f;
                motorSo.FindProperty("acceleration").floatValue = 3200f / 64f;
                motorSo.FindProperty("groundJumpSpeed").floatValue = 660f / 64f;
                motorSo.ApplyModifiedPropertiesWithoutUndo();
                runner.GetComponent<Rigidbody2D>().gravityScale = (2000f / 64f) / Mathf.Abs(Physics2D.gravity.y);
                var spawn = new GameObject("Spawn").transform;
                spawn.position = runner.transform.position;
                var crate = Block("Breakable Crate", new Vector2(0f, 0.7f), new Vector2(1f, 1.4f), new Color(0.67f, 0.42f, 0.25f));
                var impact = crate.AddComponent<SkillImpactTarget>();
                var impactSo = new SerializedObject(impact);
                References(impactSo.FindProperty("surfaces"), crate.GetComponent<Collider2D>());
                References(impactSo.FindProperty("visuals"), crate.GetComponent<Renderer>());
                impactSo.ApplyModifiedPropertiesWithoutUndo();
                var watcher = new GameObject("Delayed Platform Observer");
                var platform = Block("Delayed Platform", new Vector2(8f, 2f), new Vector2(3f, 0.5f), new Color(0.55f, 0.36f, 0.83f));
                platform.transform.SetParent(watcher.transform);
                var world = watcher.AddComponent<WorldStageObject>();
                var worldSo = new SerializedObject(world);
                worldSo.FindProperty("character").objectReferenceValue = character;
                worldSo.FindProperty("content").objectReferenceValue = platform;
                worldSo.ApplyModifiedPropertiesWithoutUndo();
                platform.SetActive(false);
                var sandbox = new GameObject("Sandbox Controls").AddComponent<AbilitySandbox>();
                var sandboxSo = new SerializedObject(sandbox);
                sandboxSo.FindProperty("character").objectReferenceValue = character;
                sandboxSo.FindProperty("shadow").objectReferenceValue = shadow;
                sandboxSo.FindProperty("airJump").objectReferenceValue = airJump;
                sandboxSo.FindProperty("spawn").objectReferenceValue = spawn;
                References(sandboxSo.FindProperty("breakables"), impact);
                sandboxSo.ApplyModifiedPropertiesWithoutUndo();
                LevelMusicInstaller.EnsureScene(scene);
                EditorSceneManager.SaveScene(scene, SandboxPath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            }
        }
        private static GameObject Block(string name, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var collider = go.AddComponent<BoxCollider2D>();
            collider.size = size;
            var visual = go.AddComponent<SpriteRenderer>();
            visual.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Day3/Placeholder/white.png");
            visual.drawMode = SpriteDrawMode.Sliced;
            visual.size = size;
            visual.color = color;
            return go;
        }
    }
}
