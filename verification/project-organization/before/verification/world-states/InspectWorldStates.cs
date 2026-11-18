using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectWorldStates
{
    public static string Run()
    {
        var names = new[] { "StageOne", "Day2", "Day3", "JumpPractice", "SkillSandbox" };
        var summary = new System.Collections.Generic.List<object>();
        foreach (string name in names)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool owned = !scene.isLoaded;
            if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                var data = objects.Select(g => new
                {
                    path = AnimationUtility.CalculateTransformPath(g.transform, null),
                    active = g.activeSelf,
                    position = g.transform.position.ToString(),
                    source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g),
                    components = g.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).ToArray(),
                    fields = g.GetComponents<MonoBehaviour>().Where(c => c != null && (c is StageBreakaway || c is CharacterAbilityController || c is WorldStageObject || c is Day3Room))
                        .Select(c => new { type = c.GetType().Name, fields = EditorJsonUtility.ToJson(c) }).ToArray(),
                    colliders = g.GetComponents<BoxCollider2D>().Select(c => new { size = c.size.ToString(), offset = c.offset.ToString(), c.isTrigger, c.enabled }).ToArray(),
                    sprites = g.GetComponents<SpriteRenderer>().Select(s => new { s.enabled, source = AssetDatabase.GetAssetPath(s.sprite), sprite = s.sprite == null ? null : s.sprite.name, s.sortingOrder }).ToArray()
                }).ToArray();
                File.WriteAllText("verification/world-states/" + name + "-baseline.json", JsonConvert.SerializeObject(data, Formatting.Indented));
                var actors = objects.SelectMany(g => g.GetComponents<CharacterAbilityController>()).ToArray();
                summary.Add(new { scene = name, actors = actors.Length, loadouts = actors.Select(a => AssetDatabase.GetAssetPath(new SerializedObject(a).FindProperty("initialLoadout").objectReferenceValue)).ToArray(),
                    observers = objects.Sum(g => g.GetComponents<WorldStageObject>().Length), legacyRooms = objects.Sum(g => g.GetComponents<Day3Room>().Length),
                    duct = name == "StageOne" ? data.Where(d => d.path.Contains("Duct") || d.path.Contains("Vent")).ToArray() : null });
            }
            finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
        }
        string result = JsonConvert.SerializeObject(summary, Formatting.Indented);
        File.WriteAllText("verification/world-states/baseline-summary.json", result);
        return result;
    }
}
