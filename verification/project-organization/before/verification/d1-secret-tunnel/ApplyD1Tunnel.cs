using System;
using System.Linq;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using OverMyDeadBody.Editor;
using UnityEditor;
using UnityEngine;

public static class ApplyD1Tunnel
{
    public static string Apply()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play mode before updating the tunnel.");
        const string ductPath = "Assets/Prefabs/StageOne/Terrain/Duct Housing.prefab";
        var duct = PrefabUtility.LoadPrefabContents(ductPath);
        try
        {
            SharedWorldInstaller.ConfigureDuct(duct);
            if (duct.GetComponentInChildren<WorldStageObject>(true) != null)
                throw new Exception("The secret tunnel still follows drunkenness.");
            var reveal = duct.GetComponentInChildren<StageSecretTunnel>(true);
            if (reveal == null || !reveal.GetComponent<BoxCollider2D>().isTrigger)
                throw new Exception("The secret tunnel reveal trigger is missing.");
            PrefabUtility.SaveAsPrefabAsset(duct, ductPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(duct); }

        const string assemblyPath = "Assets/Prefabs/StageOne/Assemblies/Night Office.prefab";
        var assembly = PrefabUtility.LoadPrefabContents(assemblyPath);
        try
        {
            var checkpoint = assembly.GetComponentsInChildren<StageOneZone>(true).Single(z => z.name == "Service Checkpoint");
            var data = new SerializedObject(checkpoint);
            data.FindProperty("nextObjective").stringValue = "碰觸隱藏通道即可揭開密道，穿過通風口前往樓梯。";
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(checkpoint);
            if (assembly.GetComponentsInChildren<StageSecretTunnel>(true).Length != 1)
                throw new Exception("The office must contain exactly one contact-based secret tunnel.");
            PrefabUtility.SaveAsPrefabAsset(assembly, assemblyPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(assembly); }
        AssetDatabase.SaveAssets();
        return "D1 tunnel prefab now reveals on player contact, hides on exit, and has no drunk-world observer. Checkpoint instructions updated.";
    }
}
