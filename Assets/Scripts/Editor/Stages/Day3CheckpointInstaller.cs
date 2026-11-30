using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    public static class Day3CheckpointInstaller
    {
        private const string RoomFolder = "Assets/Prefabs/Day3/ReferenceRooms";
        private const string CheckpointPath = "Assets/Prefabs/Day3/Checkpoint.prefab";
        private const string RoomMarkerName = "Room Checkpoint";

        [MenuItem("Over My Dead Body/Day 3/Install Checkpoints")]
        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before editing the room prefabs.");

            int saved = 0;
            for (int number = 0; number <= 20; number++)
            {
                string path = $"{RoomFolder}/Room L3-{number}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!Apply(root.transform.Find("Spawn")))
                        continue;

                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                    if (!success)
                        throw new IOException($"Could not save {path}.");
                    saved++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return $"Updated {saved} Day 3 room prefabs.";
        }

        internal static bool Apply(Transform spawn)
        {
            if (spawn == null)
                throw new InvalidDataException("Day 3 room has no Spawn for its checkpoint.");

            Transform existing = spawn.Find(RoomMarkerName);
            if (existing != null && existing.GetComponent<LevelTrigger>().CheckpointSpawn == spawn)
                return false;

            var marker = existing != null ? existing.gameObject :
                (GameObject)PrefabUtility.InstantiatePrefab(EnsurePrefab(), spawn);
            marker.name = RoomMarkerName;
            if (existing == null)
                marker.transform.localPosition = Vector3.zero;
            var settings = new SerializedObject(marker.GetComponent<LevelTrigger>());
            settings.FindProperty("spawn").objectReferenceValue = spawn;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static GameObject EnsurePrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheckpointPath);
            if (prefab != null)
                return prefab;

            var root = new GameObject("Checkpoint", typeof(BoxCollider2D), typeof(LevelTrigger));
            try
            {
                var field = root.GetComponent<BoxCollider2D>();
                field.isTrigger = true;
                field.size = new Vector2(1.1f, 1.1f);
                field.offset = new Vector2(0f, -0.12f);

                var trigger = new SerializedObject(root.GetComponent<LevelTrigger>());
                trigger.FindProperty("kind").enumValueIndex = (int)LevelTrigger.Kind.Checkpoint;
                trigger.FindProperty("roomCheckpoint").boolValue = true;
                trigger.FindProperty("spawn").objectReferenceValue = root.transform;
                trigger.ApplyModifiedPropertiesWithoutUndo();

                prefab = PrefabUtility.SaveAsPrefabAsset(root, CheckpointPath);
                if (prefab == null)
                    throw new IOException($"Could not save {CheckpointPath}.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

        }
    }
}
