using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Compilation;

public static class PumpCompilation
{
    public static object Tick()
    {
        var assembly = typeof(CompilationPipeline).Assembly;
        var type = assembly.GetType("UnityEditor.Scripting.ScriptCompilation.EditorCompilationInterface");
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var options = type.GetMethod("GetAdditionalEditorScriptCompilationOptions", flags, null, new[] { typeof(AssembliesType) }, null)
            .Invoke(null, new object[] { AssembliesType.Editor });
        var result = type.GetMethod("TickCompilationPipeline", flags).Invoke(null,
            new[] { options, (object)EditorUserBuildSettings.activeBuildTarget, (int)EditorUserBuildSettings.standaloneBuildSubtarget, Array.Empty<string>(), false });
        return new { options = options.ToString(), result = result.ToString() };
    }
}
