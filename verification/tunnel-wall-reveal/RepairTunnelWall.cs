using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OverMyDeadBody;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RepairTunnelWall
{
    private static GameObject Cover(Component tunnel) => tunnel.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Duct Cover (Closed)").gameObject;
    private static GameObject ReadCover(UnityEngine.Object owner) => new SerializedObject(owner).FindProperty("closedTunnelCover").objectReferenceValue as GameObject;
    private static object Describe(string source, GameObject root)
    {
        var tunnel = root.GetComponentInChildren<StageSecretTunnel>(true);
        var cover = Cover(tunnel);
        var players = root.GetComponentInChildren<TunnelCardPlayers>(true);
        return new
        {
            source, coverBound = ReadCover(tunnel) == cover, coverActive = cover.activeSelf,
            coverRendererEnabled = cover.GetComponent<SpriteRenderer>().enabled,
            blockerEnabled = cover.GetComponent<BoxCollider2D>().enabled,
            triggerEnabled = tunnel.GetComponent<BoxCollider2D>().enabled,
            triggerIsTrigger = tunnel.GetComponent<BoxCollider2D>().isTrigger,
            cardPlayersCoverBound = players == null ? (bool?)null : ReadCover(players) == cover
        };
    }

    public static string Inspect()
    {
        var report = new List<object>();
        foreach (string path in new[] { "Assets/Prefabs/StageOne/Terrain/Duct Housing.prefab", "Assets/Prefabs/StageOne/Assemblies/Night Office.prefab" })
            report.Add(Describe(path, AssetDatabase.LoadAssetAtPath<GameObject>(path)));
        var tunnel = UnityEngine.Object.FindAnyObjectByType<StageSecretTunnel>();
        report.Add(Describe(SceneManager.GetActiveScene().path, tunnel.transform.root.gameObject));
        string json = JsonConvert.SerializeObject(report, Formatting.Indented);
        Directory.CreateDirectory("verification/tunnel-wall-reveal");
        File.WriteAllText("verification/tunnel-wall-reveal/inspection.json", json);
        return json;
    }

    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Run in Edit Mode.");
        if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty)) throw new Exception("Preserve unsaved scene changes first.");
        const string scenePath = "Assets/Scenes/Day1.unity";
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var report = new List<object>();
        try
        {
            string backup = "verification/tunnel-wall-reveal/before/" + scenePath;
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if (!File.Exists(backup)) File.Copy(scenePath, backup);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var tunnel = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<StageSecretTunnel>(true)).Single();
            var cover = Cover(tunnel);
            if (ReadCover(tunnel) != cover) throw new Exception("Tunnel cover reference must be intact.");
            var renderer = cover.GetComponent<SpriteRenderer>();
            // Remove the scene's disabled-renderer override and inherit the concealed wall from the prefab.
            var data = new SerializedObject(renderer);
            PrefabUtility.RevertPropertyOverride(data.FindProperty("m_Enabled"), InteractionMode.AutomatedAction);
            if (!renderer.enabled) throw new Exception("Source prefab does not enable the wall cover.");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.Add(Describe(scenePath, tunnel.transform.root.gameObject));
            string json = JsonConvert.SerializeObject(report, Formatting.Indented);
            File.WriteAllText("verification/tunnel-wall-reveal/repair.json", json);
            return json;
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }
}
