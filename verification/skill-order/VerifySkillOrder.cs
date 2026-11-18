using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public static class VerifySkillOrder
{
    private static void Require(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    public static string UpdateDay3Controls()
    {
        Require(!EditorApplication.isPlaying, "Update the controls in Edit Mode.");
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath("Assets/Scenes/Day3.unity");
        bool owned = !scene.isLoaded;
        if (owned) scene = EditorSceneManager.OpenScene("Assets/Scenes/Day3.unity", OpenSceneMode.Additive);
        try
        {
            Require(!scene.isDirty, "Preserve unsaved Day3 changes before updating the controls.");
            var label = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UnityEngine.UI.Text>(true)).Single(text => text.name == "Controls");
            Undo.RecordObject(label, "Unify map skill controls");
            label.text = Day3Hud.ControlsHint;
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Could not save the updated controls.");
            return "Day3 controls now show shared J fart, independent B body interaction, and E/K grade controls.";
        }
        finally
        {
            if (owned) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }

    public static string Audit()
    {
        Require(!EditorApplication.isPlaying, "Run the map audit in Edit Mode.");
        const string commonPath = "Assets/Settings/CharacterAbilities/DrunkShadow.asset";
        var common = AssetDatabase.LoadAssetAtPath<SequenceSkillDefinition>(commonPath);
        Require(common != null && common.InputAction == "Shadow", "Missing shared J skill.");
        Require(common.ActionsForGrade(0) == null, "Sober J unexpectedly grants a skill.");
        Require(common.ActionsForGrade(1).Select(a => a.GetType()).SequenceEqual(new[] { typeof(FartActionDefinition) }), "Wrong grade-one order.");
        Require(common.ActionsForGrade(2).Select(a => a.GetType()).SequenceEqual(new[] { typeof(ChargeActionDefinition), typeof(ThrowActionDefinition) }), "Wrong grade-two order.");
        Require(common.ActionsForGrade(3).Select(a => a.GetType()).SequenceEqual(new[] { typeof(AscendActionDefinition), typeof(ChargeActionDefinition), typeof(ThrowActionDefinition) }), "Wrong grade-three order.");

        var loadouts = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:CharacterLoadout", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var loadout = AssetDatabase.LoadAssetAtPath<CharacterLoadout>(path);
            CheckLoadout(loadout, common, path);
            loadouts.Add(path);
        }

        var actors = new List<object>();
        var nonPlayerScenes = new List<string>();
        Scene previous = SceneManager.GetActiveScene();
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Scene scene = SceneManager.GetSceneByPath(path);
                bool owned = !scene.isLoaded;
                if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var sceneActors = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CharacterAbilityController>(true)).ToArray();
                    if (sceneActors.Length == 0) nonPlayerScenes.Add(path);
                    foreach (var actor in sceneActors)
                    {
                        var loadout = new SerializedObject(actor).FindProperty("initialLoadout").objectReferenceValue as CharacterLoadout;
                        CheckLoadout(loadout, common, path + ": " + actor.name);
                        var playerInput = actor.GetComponent<PlayerInput>();
                        Require(playerInput != null && playerInput.actions != null && playerInput.defaultActionMap == "Player", "Invalid player input: " + path);
                        Require(playerInput.actions.FindAction("Player/Shadow", true).bindings.Any(binding => binding.path == "<Keyboard>/j"), "J binding missing: " + path);
                        if (loadout.Skills.Any(skill => skill.Id == "day3-body"))
                        {
                            Require(playerInput.actions.FindAction("Player/LeaveBody", true).bindings.Any(binding => binding.path == "<Keyboard>/b"), "B binding missing: " + path);
                            var controls = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UnityEngine.UI.Text>(true)).Single(text => text.name == "Controls");
                            Require(controls.text == Day3Hud.ControlsHint, "Stale Day3 controls hint: " + path);
                        }
                        actors.Add(new { scene = path, actor = actor.name, loadout = loadout.name, sharedSequence = commonPath });
                    }
                }
                finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
            }
        }
        finally { if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
        Require(actors.Count >= 5, "Expected at least five gameplay map players.");
        Directory.CreateDirectory("verification/skill-order");
        File.WriteAllText("verification/skill-order/audit.json", JsonConvert.SerializeObject(new
        {
            passed = true,
            sequence = new[] { "1: Fart", "2: Charge > Throw", "3: Ascend > Charge > Throw" },
            loadouts,
            actors,
            nonPlayerScenes
        }, Formatting.Indented));
        return $"PASS: {loadouts.Count} loadouts and {actors.Count} map players share the same J sequence; {nonPlayerScenes.Count} scenes have no modular player. Day3 body interaction uses B.";
    }

    private static void CheckLoadout(CharacterLoadout loadout, SequenceSkillDefinition common, string context)
    {
        Require(loadout != null, "Missing loadout: " + context);
        SkillDefinition[] skills = loadout.Skills;
        Require(skills.All(skill => skill != null), "Null skill: " + context);
        Require(skills.Count(skill => skill.InputAction == "Shadow") == 1 && skills.Single(skill => skill.InputAction == "Shadow") == common,
            "J must reference the single shared sequence: " + context);
        Require(skills.Select(skill => skill.InputAction).Distinct().Count() == skills.Length, "Duplicate action binding: " + context);
        Require(skills.Where(skill => skill.Id == "day3-body").All(skill => skill.InputAction == "LeaveBody"), "Body skill overrides J: " + context);
    }
}
