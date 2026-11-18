using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InspectStory
{
    public static string Run()
    {
        var reports = new System.Collections.Generic.List<string>();
        foreach (string path in new[] { "Assets/Scenes/Day1.unity", "Assets/Scenes/Day2.unity" })
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
                reports.Add(JsonConvert.SerializeObject(new
                {
                    path,
                    actors = all.Select(t => t.GetComponent<PlatformerMotor>()).Where(x => x != null).Select(x => new { x.name, pos = x.transform.position.ToString() }),
                    glass = all.Where(t => t.name.Contains("Glass")).Select(t => new { t.name, pos = t.position.ToString() }),
                    tunnels = all.Where(t => t.GetComponent<StageSecretTunnel>() != null || t.GetComponent<TunnelCardPlayers>() != null).Select(t => new { t.name, pos = t.position.ToString() }),
                    bottles = all.Where(t => t.GetComponent<Day3Bottle>() != null).Select(t => new { t.name, pos = t.position.ToString() }),
                    worlds = all.Select(t => t.GetComponent<WorldStageObject>()).Where(x => x != null).Select(x => new { x.name, pos = x.transform.position.ToString(), content = x.Content?.name, active = x.Content?.activeSelf }),
                    npcs = all.Where(t => t.name.Contains("Drunk") || t.name.Contains("Amitabha")).Select(t => new { t.name, pos = t.position.ToString(), components = t.GetComponents<Component>().Select(c => c.GetType().Name).ToArray() })
                }, Formatting.Indented));
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
        string result = "[" + string.Join(",", reports) + "]";
        System.IO.File.WriteAllText("verification/story-dialogue/inventory.json", result);
        return result;
    }
}
