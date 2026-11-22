using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OverMyDeadBody.Editor
{
    // JSON edits update the existing sequence assets; scene wiring stays authored separately.
    [InitializeOnLoad]
    public sealed class StoryJsonPostprocessor : AssetPostprocessor
    {
        private static bool queued;

        static StoryJsonPostprocessor()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            QueueSync();
        }

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets.Contains(StoryNarrativeInstaller.SourcePath) ||
                movedAssets.Contains(StoryNarrativeInstaller.SourcePath))
                QueueSync();
        }

        private static void QueueSync()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += SyncWhenReady;
        }

        private static void SyncWhenReady()
        {
            queued = false;
            if (!File.Exists(StoryNarrativeInstaller.SourcePath)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                QueueSync();
                return;
            }
            // Keep an active conversation stable. Import edits after Play Mode ends.
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            TrySync();
        }

        private static bool TrySync()
        {
            try
            {
                StoryNarrativeInstaller.SyncDialogueData();
                return true;
            }
            catch (Exception error)
            {
                Debug.LogError("Story JSON could not be synced. Fix " + StoryNarrativeInstaller.SourcePath +
                    " and save it again.\n" + error.Message);
                return false;
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                QueueSync();
            else if (state == PlayModeStateChange.ExitingEditMode &&
                     File.Exists(StoryNarrativeInstaller.SourcePath) && !TrySync())
                EditorApplication.isPlaying = false;
        }
    }
}
