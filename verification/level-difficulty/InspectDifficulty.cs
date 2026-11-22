using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectDifficulty
{
    private static string PathOf(Transform item) => item.parent == null ? item.name : PathOf(item.parent) + "/" + item.name;
    private static float ReadFloat(UnityEngine.Object item, string field) => new SerializedObject(item).FindProperty(field).floatValue;

    public static string Audit()
    {
        if (EditorApplication.isPlaying) throw new Exception("Run in Edit Mode.");
        var initial = EditorSceneManager.GetSceneManagerSetup();
        if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new Exception("Preserve unsaved scenes before auditing another scene.");
        try
        {
            var report = new[] { "Day1", "Day2" }.Select(day =>
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + day + ".unity", OpenSceneMode.Single);
                Physics2D.SyncTransforms();
                var roots = scene.GetRootGameObjects();
                var motor = roots.SelectMany(r => r.GetComponentsInChildren<PlatformerMotor>(true)).Single();
                var loadout = (CharacterLoadout)new SerializedObject(motor.GetComponent<CharacterAbilityController>()).FindProperty("initialLoadout").objectReferenceValue;
                var all = roots.SelectMany(r => r.GetComponentsInChildren<Collider2D>(true)).ToArray();
                var obstacles = all.Where(c => c.GetComponent<LevelTrigger>() != null || c.GetComponent<StageBreakaway>() != null || c.GetComponent<ShuttlePlatform2D>() != null)
                    .Select(c => new
                    {
                        path = PathOf(c.transform), type = c.GetComponent<LevelTrigger>() != null ? "trigger" : c.GetComponent<StageBreakaway>() != null ? "breakaway" : "cart",
                        prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(c.gameObject),
                        active = c.gameObject.activeInHierarchy, enabled = c.enabled, trigger = c.isTrigger,
                        oneWay = c.usedByEffector,
                        x = c.bounds.center.x, y = c.bounds.center.y, width = c.bounds.size.x, height = c.bounds.size.y,
                        scaleX = c.transform.lossyScale.x, scaleY = c.transform.lossyScale.y,
                        boxSize = c is BoxCollider2D box ? new[] { box.size.x, box.size.y } : null,
                        position = new[] { c.transform.position.x, c.transform.position.y },
                        source = c.GetComponent<LevelTrigger>() != null ? EditorJsonUtility.ToJson(c.GetComponent<LevelTrigger>()) : ""
                    }).ToArray();
                var terrain = all.Where(c => !c.isTrigger && c.GetComponentInParent<PlatformerMotor>() == null)
                    .Select(c => new { path = PathOf(c.transform), active = c.gameObject.activeInHierarchy, enabled = c.enabled,
                        minX = c.bounds.min.x, maxX = c.bounds.max.x, top = c.bounds.max.y, bottom = c.bounds.min.y, oneWay = c.usedByEffector }).ToArray();
                return new
                {
                    day, loadout = loadout.name, skills = loadout.Skills.Select(s => s.name).ToArray(), mechanics = loadout.Mechanics.Select(m => m.name).ToArray(),
                    move = ReadFloat(motor, "moveSpeed"), groundJump = ReadFloat(motor, "groundJumpSpeed"), airJump = ReadFloat(motor, "airJumpSpeed"),
                    gravity = motor.GetComponent<Rigidbody2D>().gravityScale * -Physics2D.gravity.y,
                    collider = new[] { motor.GetComponent<Collider2D>().bounds.size.x, motor.GetComponent<Collider2D>().bounds.size.y },
                    obstacles, terrain
                };
            }).ToArray();
            string json = JsonConvert.SerializeObject(report, Formatting.Indented);
            Directory.CreateDirectory("verification/level-difficulty");
            File.WriteAllText("verification/level-difficulty/current-audit.json", json);
            return "Audited D1 and D2: verification/level-difficulty/current-audit.json";
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(initial); }
    }
}
