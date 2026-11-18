using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    public static class CharacterHazardInstaller
    {
        private const string Art = "Assets/Art/Characters/Protagonist/";
        private const string Animation = "Assets/Animation/CharacterHazards";

        [MenuItem("Over My Dead Body/Character/Install Hazard Reactions")]
        public static void FromMenu() => Debug.Log(Install());

        public static string Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!AssetDatabase.IsValidFolder(Animation)) AssetDatabase.CreateFolder("Assets/Animation", "CharacterHazards");
            ImportArt("Electrocute");
            ImportArt("GlassDeath");
            // Individual frame durations from the supplied reference GIFs, including their final holds.
            var electric = Clip("Electrocute", "electrocute", new[] { .14f, .09f, .08f, .08f, .08f, .08f, .08f, .25f });
            var glass = Clip("GlassDeath", "step_death", new[] { .08f, .06f, .07f, .08f, .10f, .10f, .10f, .90f });
            ConfigureController(electric, glass);
            EditPrefab("Assets/Prefabs/Runner.prefab", root =>
            {
                var response = root.GetComponent<CharacterHazardResponse>() ?? root.AddComponent<CharacterHazardResponse>();
                Set(response, "visual", root.GetComponentInChildren<RunnerAnimator>(true));
                Set(response, "electrocute", electric);
                Set(response, "glassDeath", glass);
            });

            int hazards = 0;
            foreach (string folder in new[] { "Assets/Prefabs/StageOne/Hazards", "Assets/Prefabs/Day2/Hazards", "Assets/Prefabs/Day3/Rooms" })
            foreach (string file in Directory.GetFiles(folder, "*.prefab"))
                EditPrefab(file.Replace('\\', '/'), root => hazards += ConfigureHazards(root));

            var original = SceneManager.GetActiveScene();
            foreach (string name in new[] { "StageOne", "Day2", "Day3", "JumpPractice", "SkillSandbox" })
            {
                string path = "Assets/Scenes/" + name + ".unity";
                var scene = SceneManager.GetSceneByPath(path);
                bool owned = !scene.isLoaded;
                if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    foreach (var root in scene.GetRootGameObjects()) ConfigureHazards(root);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
            }
            SceneManager.SetActiveScene(original);
            AssetDatabase.SaveAssets();
            return $"Installed shared Runner reactions: electricity {electric.length:F2}s, broken glass {glass.length:F2}s; configured {hazards} source hazard zones and saved all five gameplay scenes.";
        }

        private static void ImportArt(string family)
        {
            foreach (string file in Directory.GetFiles(Art + family, "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        private static AnimationClip Clip(string family, string prefix, float[] durations)
        {
            string path = Animation + "/" + family + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip { name = family }; AssetDatabase.CreateAsset(clip, path); }
            clip.frameRate = 100f;
            var keys = new ObjectReferenceKeyframe[9];
            float time = 0f;
            for (int i = 0; i < 8; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = time,
                    value = AssetDatabase.LoadAssetAtPath<Sprite>(Art + family + "/" + prefix + "_" + (i + 1) + ".png") };
                time += durations[i];
            }
            keys[8] = new ObjectReferenceKeyframe { time = time - 1f / clip.frameRate, value = keys[7].value };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.stopTime = time;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void ConfigureController(AnimationClip electric, AnimationClip glass)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animation/Runner.controller");
            if (!controller.parameters.Any(p => p.name == "Hazard")) controller.AddParameter("Hazard", AnimatorControllerParameterType.Int);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.states.Single(s => s.state.name == "Idle").state;
            var air = machine.states.Single(s => s.state.name == "Air").state;
            foreach (var transition in machine.anyStateTransitions.Where(t => t.destinationState == air))
                if (!transition.conditions.Any(c => c.parameter == "Hazard")) transition.AddCondition(AnimatorConditionMode.Equals, 0f, "Hazard");
            foreach (var item in new[] { ("Electrocuted", electric, 1), ("Glass Death", glass, 2) })
            {
                var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == item.Item1)
                    ?? machine.AddState(item.Item1, new Vector3(650f, 300f + item.Item3 * 90f));
                state.motion = item.Item2;
                state.writeDefaultValues = true;
                var enter = machine.anyStateTransitions.FirstOrDefault(t => t.destinationState == state) ?? machine.AddAnyStateTransition(state);
                enter.conditions = Array.Empty<AnimatorCondition>();
                enter.AddCondition(AnimatorConditionMode.Equals, item.Item3, "Hazard");
                enter.hasExitTime = false;
                enter.duration = 0f;
                enter.canTransitionToSelf = false;
                var exit = state.transitions.FirstOrDefault(t => t.destinationState == idle) ?? state.AddTransition(idle);
                exit.conditions = Array.Empty<AnimatorCondition>();
                exit.AddCondition(AnimatorConditionMode.Equals, 0f, "Hazard");
                exit.hasExitTime = false;
                exit.duration = 0f;
            }
            EditorUtility.SetDirty(controller);
        }

        private static int ConfigureHazards(GameObject root)
        {
            int count = 0;
            foreach (var zone in root.GetComponentsInChildren<StageOneZone>(true))
            {
                var kind = zone.GetComponent<Day2ElectricHazard>() != null ? CharacterHazardKind.Electricity
                    : zone.name.StartsWith("Broken Glass", StringComparison.Ordinal) ||
                      (zone.transform.parent != null && zone.transform.parent.name == "Broken Glass")
                    ? CharacterHazardKind.BrokenGlass : CharacterHazardKind.Generic;
                if (kind == CharacterHazardKind.Generic) continue;
                var data = new SerializedObject(zone);
                if (data.FindProperty("hazard").intValue != (int)kind)
                {
                    data.FindProperty("hazard").intValue = (int)kind;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    if (PrefabUtility.IsPartOfPrefabInstance(zone)) PrefabUtility.RecordPrefabInstancePropertyModifications(zone);
                }
                count++;
            }
            return count;
        }

        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EditPrefab(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
