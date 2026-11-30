using System;
using System.Linq;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace OverMyDeadBody.Editor
{
    public static class SharedWorldInstaller
    {
        public const string HudPrefab = "Assets/Prefabs/Presentation/Gameplay HUD.prefab";
        private static readonly string[] GameplayScenes = { "Day1", "Day2", "Day3", "Day4", "JumpPractice", "SkillSandbox" };

        [MenuItem("Over My Dead Body/World State/Connect All Gameplay Scenes")]
        public static void FromMenu() => Debug.Log(Install());

        public static string Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            var paths = GameplayScenes.Select(name => $"Assets/Scenes/{name}.unity").ToArray();
            foreach (string path in paths)
                if (SceneManager.GetSceneByPath(path).isDirty)
                    throw new InvalidOperationException("Save changes before connecting " + path);

            var original = SceneManager.GetActiveScene();
            int changed = 0;
            try
            {
                foreach (string path in paths)
                    if (ConnectScene(path)) changed++;
            }
            finally
            {
                if (original.isLoaded && SceneManager.GetActiveScene() != original)
                    SceneManager.SetActiveScene(original);
            }
            return $"Checked the gameplay HUD and world bindings in {paths.Length} scenes. Updated {changed} scenes.";
        }

        private static bool ConnectScene(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var actor = roots.SelectMany(root => root.GetComponentsInChildren<CharacterAbilityController>(true)).Single();
                bool changed = AddStatusHud(scene);
                foreach (var level in roots.SelectMany(root => root.GetComponentsInChildren<LevelWorldState>(true)))
                {
                    if (level.Character != null) continue;
                    Set(level, "character", actor);
                    changed = true;
                }
                if (!changed) return false;

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save world bindings in " + path);
                return true;
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void Set(Object owner, string field, Object value)
        {
            var data = new SerializedObject(owner);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(owner);
            if (PrefabUtility.IsPartOfPrefabInstance(owner)) PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
        }

        private static GameObject Child(string name, Transform parent, params Type[] types)
        {
            var go = new GameObject(name, types);
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            return go;
        }

        public static LevelWorldState EnsureLevel(GameObject root) => root.GetComponent<LevelWorldState>() ?? root.AddComponent<LevelWorldState>();

        private static void ConfigureVariant(GameObject content, string name, int minimum, int maximum)
        {
            if (content == null) return;
            var state = content.transform.parent.GetComponent<WorldStageObject>();
            if (state == null)
            {
                var holder = Child(name, content.transform.parent);
                content.transform.SetParent(holder.transform, false);
                state = holder.AddComponent<WorldStageObject>();
            }
            var data = new SerializedObject(state);
            data.FindProperty("content").objectReferenceValue = content;
            data.FindProperty("character").objectReferenceValue = null;
            data.FindProperty("minimumGrade").intValue = minimum;
            data.FindProperty("maximumGrade").intValue = maximum;
            data.ApplyModifiedPropertiesWithoutUndo();
            content.SetActive(minimum == 0);
        }

        public static void ConfigureDuct(GameObject root)
        {
            root.GetComponent<SpriteRenderer>().enabled = true;
            var closed = root.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Duct Cover (Closed)").gameObject;
            var holder = closed.transform.parent.gameObject;
            var worldState = holder.GetComponent<WorldStageObject>();
            if (worldState != null) Object.DestroyImmediate(worldState);
            holder.name = "Secret Tunnel Reveal";
            var blocker = closed.GetComponent<BoxCollider2D>();
            var trigger = holder.GetComponent<BoxCollider2D>();
            if (trigger == null) trigger = holder.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.offset = blocker.offset;
            // Reveal before the capsule reaches the concealed wall at either entrance.
            trigger.size = blocker.size + new Vector2(0.2f, 0f);
            var reveal = holder.GetComponent<StageSecretTunnel>();
            if (reveal == null) reveal = holder.AddComponent<StageSecretTunnel>();
            Set(reveal, "closedTunnelCover", closed);
            closed.SetActive(true);
        }

        public static void ConfigureDay3Room(Day3Room room)
        {
            if (room == null) return;
            foreach (var content in new[] { room.soberLayers, room.drunkLayers })
            {
                if (content == null) continue;
                // Dynamic tile layers use authored per-cell boxes so occupied geometry can be deferred safely.
                foreach (var collider in content.GetComponentsInChildren<TilemapCollider2D>(true))
                {
                    var map = collider.GetComponent<Tilemap>();
                    foreach (var cell in map.cellBounds.allPositionsWithin)
                    {
                        if (!map.HasTile(cell) || map.GetColliderType(cell) == Tile.ColliderType.None) continue;
                        if (map.GetColliderType(cell) != Tile.ColliderType.Grid)
                            throw new InvalidOperationException("Variable terrain requires full grid collision: " + room.id);
                        var box = map.gameObject.AddComponent<BoxCollider2D>();
                        box.size = map.layoutGrid.cellSize;
                        box.offset = map.GetCellCenterLocal(cell);
                        box.usedByEffector = collider.usedByEffector;
                        box.sharedMaterial = collider.sharedMaterial;
                    }
                    Object.DestroyImmediate(collider);
                }
            }
            ConfigureVariant(room.soberLayers, "Sober World State", 0, 0);
            ConfigureVariant(room.drunkLayers, "Drunk World State", 1, 3);
        }

        public static bool AddStatusHud(Scene scene)
        {
            if (scene.GetRootGameObjects().Any(root => root.GetComponentInChildren<GameplayHud>(true) != null)) return false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab);
            if (prefab == null || prefab.GetComponent<GameplayHud>() == null)
                throw new InvalidOperationException("Missing shared gameplay HUD: " + HudPrefab);
            PrefabUtility.InstantiatePrefab(prefab, scene);
            return true;
        }
    }
}
