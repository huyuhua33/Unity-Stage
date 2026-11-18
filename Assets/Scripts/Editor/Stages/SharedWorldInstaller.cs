using System;
using System.IO;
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
        public const string HudPrefab = "Assets/Prefabs/Abilities/Character State HUD.prefab";
        private const string DuctPrefab = "Assets/Prefabs/StageOne/Terrain/Duct Housing.prefab";

        [MenuItem("Over My Dead Body/World State/Connect All Gameplay Scenes")]
        public static void FromMenu() => Debug.Log(Install());

        public static string Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the current scene first.");
            BuildHudPrefab();
            EditPrefab(DuctPrefab, ConfigureDuct);
            foreach (string path in Directory.GetFiles("Assets/Prefabs/StageOne/Assemblies", "*.prefab"))
                EditPrefab(path.Replace('\\', '/'), root =>
                {
                    EnsureLevel(root);
                    ClearVentWorldEvents(root);
                });
            EditPrefab("Assets/Prefabs/Day2/Assemblies/Night Street.prefab", root => EnsureLevel(root));
            foreach (string path in Directory.GetFiles("Assets/Prefabs/Day3/Rooms", "*.prefab"))
                EditPrefab(path.Replace('\\', '/'), root => ConfigureDay3Room(root.GetComponent<Day3Room>()));
            EditPrefab("Assets/Prefabs/Day2/Presentation/Street HUD.prefab", DisableLegacyDay2Hud);

            var original = SceneManager.GetActiveScene();
            foreach (string name in new[] { "Day1", "Day2", "Day3", "JumpPractice", "SkillSandbox" })
            {
                string path = "Assets/Scenes/" + name + ".unity";
                var scene = SceneManager.GetSceneByPath(path);
                bool owned = !scene.isLoaded;
                if (owned) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var objects = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                    var actor = objects.SelectMany(g => g.GetComponents<CharacterAbilityController>()).Single();
                    GameObject level = name == "Day1" ? objects.Single(g => g.name == "01 - Night Office")
                        : name == "Day2" ? objects.Single(g => g.name == "02 - Night Street")
                        : name == "Day3" ? objects.Single(g => g.name == "Day 3 Map") : null;
                    if (level != null) Set(EnsureLevel(level), "character", actor);
                    if (name == "Day1") ClearVentWorldEvents(level);
                    AddStatusHud(scene);
                    foreach (var view in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CharacterStateHud>(true)))
                        Set(view, "character", actor);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                finally { if (owned) EditorSceneManager.CloseScene(scene, true); }
            }
            SceneManager.SetActiveScene(original);
            AssetDatabase.SaveAssets();
            return "Connected Day1, Day2, Day3, JumpPractice and SkillSandbox to shared character state and skill HUD; the office secret tunnel reveals on contact, while authored sober/drunk terrain follows the character's delayed world state.";
        }

        private static void EditPrefab(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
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

        private static void ClearVentWorldEvents(GameObject root)
        {
            foreach (var vent in root.GetComponentsInChildren<StageBreakaway>(true).Where(v => v.name == "Breakaway Vent"))
            {
                var data = new SerializedObject(vent);
                data.FindProperty("onSteppedOn.m_PersistentCalls.m_Calls").ClearArray();
                data.FindProperty("onReset.m_PersistentCalls.m_Calls").ClearArray();
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(vent);
            }
            var checkpoint = root.GetComponentsInChildren<LevelTrigger>(true).FirstOrDefault(z => z.name == "Service Checkpoint");
            if (checkpoint != null)
            {
                var data = new SerializedObject(checkpoint);
                data.FindProperty("nextObjective").stringValue = "碰觸隱藏通道即可揭開密道，穿過通風口前往樓梯。";
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(checkpoint);
            }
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

        private static void DisableLegacyDay2Hud(GameObject root)
        {
            var legacy = root.GetComponent<Day2WorldStatus>();
            if (legacy == null) return;
            var label = new SerializedObject(legacy).FindProperty("label").objectReferenceValue as UnityEngine.UI.Text;
            legacy.enabled = false;
            if (label != null) label.gameObject.SetActive(false);
        }

        public static void AddStatusHud(Scene scene)
        {
            if (scene.GetRootGameObjects().Any(g => g.GetComponent<CharacterStateHud>() != null)) return;
            var day3Hud = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Day3Hud>(true)).FirstOrDefault();
            if (day3Hud != null)
            {
                ConfigureWorldFeedback(day3Hud.gameObject, 90f);
                return;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab);
            if (prefab == null) BuildHudPrefab();
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab), scene);
        }

        public static void ConfigureWorldFeedback(GameObject canvas, float topInset = 26f)
        {
            var feedback = canvas.GetComponent<WorldStateFeedback>() ?? canvas.AddComponent<WorldStateFeedback>();
            Set(feedback, "font", AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Naikai/NaikaiFont-Bold.ttf"));
            Set(feedback, "outlineMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/CharacterAbilities/AbilityRibbons.mat"));
            var data = new SerializedObject(feedback);
            data.FindProperty("topInset").floatValue = topInset;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildHudPrefab()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Character State HUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(CharacterStateHud));
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 80;
                var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                var panel = Child("State Card", root.transform, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
                panel.color = new Color(0.02f, 0.015f, 0.06f, 0.84f);
                panel.raycastTarget = false;
                panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0f, 1f);
                panel.rectTransform.pivot = new Vector2(0f, 1f);
                panel.rectTransform.anchoredPosition = new Vector2(24f, -230f);
                panel.rectTransform.sizeDelta = new Vector2(850f, 115f);
                var label = Child("Character and World State", panel.transform, typeof(RectTransform), typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
                label.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Naikai/NaikaiFont-Bold.ttf");
                label.fontSize = 26;
                label.alignment = TextAnchor.MiddleLeft;
                label.raycastTarget = false;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(20f, 10f);
                label.rectTransform.offsetMax = new Vector2(-20f, -10f);
                label.text = "角色：清醒　世界：清醒\nJ 醉影：清醒時不可用　E 喝酒／K 清醒";
                Set(root.GetComponent<CharacterStateHud>(), "label", label);
                ConfigureWorldFeedback(root);
                PrefabUtility.SaveAsPrefabAsset(root, HudPrefab);
            }
            finally { Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
