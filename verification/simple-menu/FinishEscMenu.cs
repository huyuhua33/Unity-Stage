using System.IO;
using UnityEditor;
using UnityEngine.SceneManagement;

public static class FinishEscMenu
{
    public static string Run()
    {
        foreach (var name in new[] { "esc-gameplay.png", "esc-menu.png" })
            File.Copy("Assets/verification/simple-menu/" + name, "verification/simple-menu/" + name, true);
        // This folder contains only captures created by this menu verification.
        if (!AssetDatabase.DeleteAsset("Assets/verification/simple-menu"))
            throw new IOException("Could not remove temporary imported menu captures.");
        return "Restored Edit Mode in " + SceneManager.GetActiveScene().path
            + "; scene dirty=" + SceneManager.GetActiveScene().isDirty + "; captures saved outside Assets.";
    }
}
