using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine.SceneManagement;

public static class OrganizeProject
{
    private const string ReportRoot = "verification/project-organization";

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Organize scripts in Edit mode.");
        if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Preserve unsaved scene changes before reorganizing scripts.");

        JObject baseline = JObject.Parse(File.ReadAllText(ReportRoot + "/baseline.json"));
        JArray moves = (JArray)baseline["moves"];
        JObject renames = (JObject)baseline["renames"];
        // Validate all identities and authored scene data before the first mutation.
        foreach (JObject entry in moves)
        {
            string oldPath = (string)entry["old"];
            string newPath = (string)entry["new"];
            if (File.Exists(oldPath) == File.Exists(newPath))
                throw new InvalidOperationException("Ambiguous asset location: " + oldPath);
            string current = File.Exists(oldPath) ? oldPath : newPath;
            string guid = Regex.Match(File.ReadAllText(current + ".meta"), "(?m)^guid: ([a-fA-F0-9]{32})").Groups[1].Value;
            if (guid != (string)entry["guid"] || Hash(current) != (string)entry["sha256"])
                throw new InvalidOperationException("Preflight identity/content mismatch: " + current);
        }
        foreach (JProperty asset in ((JObject)baseline["serializedAssets"]).Properties())
            if (Hash(asset.Name) != (string)asset.Value)
                throw new InvalidOperationException("Authored scene or asset changed: " + asset.Name);
        int moved = 0;
        int rewritten = 0;
        foreach (string folder in moves.OfType<JObject>()
            .Select(e => Path.GetDirectoryName((string)e["new"]).Replace('\\', '/')).Distinct())
            EnsureFolder(folder);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.DisallowAutoRefresh();
        EditorApplication.LockReloadAssemblies();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (JObject entry in moves)
            {
                string oldPath = (string)entry["old"];
                string newPath = (string)entry["new"];
                if (!oldPath.StartsWith("Assets/", StringComparison.Ordinal) ||
                    !newPath.StartsWith("Assets/Scripts/", StringComparison.Ordinal))
                    throw new InvalidOperationException("Unexpected migration path.");
                EnsureFolder(Path.GetDirectoryName(newPath).Replace('\\', '/'));
                if (!File.Exists(oldPath) && File.Exists(newPath)) continue;
                string error = AssetDatabase.MoveAsset(oldPath, newPath);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
                string actualGuid = Regex.Match(File.ReadAllText(newPath + ".meta"), "(?m)^guid: ([a-fA-F0-9]{32})").Groups[1].Value;
                if (actualGuid != (string)entry["guid"])
                    throw new InvalidOperationException("GUID changed: " + newPath);
                moved++;
            }

            foreach (string path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles("verification", "*", SearchOption.AllDirectories)
                    .Where(p => p.EndsWith(".cs") &&
                        !p.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                            .Any(part => part.StartsWith("before", StringComparison.OrdinalIgnoreCase)))))
            {
                string original = File.ReadAllText(path);
                string updated = original;
                foreach (JProperty rename in renames.Properties())
                    updated = Regex.Replace(updated, "\\b" + Regex.Escape(rename.Name) + "\\b", (string)rename.Value);
                foreach (JObject entry in moves)
                    updated = updated.Replace((string)entry["old"], (string)entry["new"]);

                if (path.Replace('\\', '/').StartsWith("Assets/Scripts/", StringComparison.Ordinal))
                {
                    foreach (JProperty rename in renames.Properties())
                    {
                        string declaration = "    public sealed class " + (string)rename.Value + " :";
                        if (!updated.Contains(declaration)) continue;
                        if (updated.Contains("[MovedFrom(true, \"OverMyDeadBody\", \"Assembly-CSharp\", \"" + rename.Name + "\")]")) continue;
                        updated = updated.Replace("using UnityEngine;", "using UnityEngine;\nusing UnityEngine.Scripting.APIUpdating;");
                        updated = updated.Replace(declaration,
                            "    [MovedFrom(true, \"OverMyDeadBody\", \"Assembly-CSharp\", \"" + rename.Name + "\")]\n" + declaration);
                    }
                }
                if (updated == original) continue;
                File.WriteAllText(path, updated, new UTF8Encoding(false));
                rewritten++;
            }

            foreach (string oldFolder in moves.OfType<JObject>()
                .Select(e => Path.GetDirectoryName((string)e["old"]).Replace('\\', '/'))
                .Distinct().OrderByDescending(p => p.Length))
            {
                if (Directory.Exists(oldFolder) && !Directory.EnumerateFileSystemEntries(oldFolder).Any())
                    AssetDatabase.DeleteAsset(oldFolder);
            }
            File.WriteAllText(ReportRoot + "/migration-result.json",
                new JObject { ["movedScripts"] = moves.Count, ["movedThisRun"] = moved, ["rewrittenFiles"] = rewritten, ["preservedGuids"] = true }.ToString());
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorApplication.UnlockReloadAssemblies();
            AssetDatabase.AllowAutoRefresh();
            AssetDatabase.Refresh();
        }
        return "Moved " + moved + " scripts with their existing GUIDs; updated " + rewritten + " source/helper files.";
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static string Hash(string path)
    {
        using (SHA256 hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
    }
}
