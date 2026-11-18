using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody.Editor
{
    public static class PlaytestFeedbackUpdate
    {
        [MenuItem("Over My Dead Body/Narrative/Apply Playtest Feedback")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            foreach (var setup in EditorSceneManager.GetSceneManagerSetup())
                if (SceneManager.GetSceneByPath(setup.path).isDirty) throw new InvalidOperationException("Save scene changes first: " + setup.path);
            EditPrefab(NarrativeInstaller.PrefabPath, root => Layout(root.GetComponentInChildren<DialogueView>(true)));
            EditPrefab("Assets/Prefabs/OMDB_InteractiveIntro.prefab", root =>
            {
                var text = root.GetComponent<IntroStage>().dialogue;
                text.alignByGeometry = true;
                text.rectTransform.anchoredPosition = new Vector2(-20, -399);
            });
            StoryNarrativeInstaller.Install();
        }

        private static void EditPrefab(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Layout(DialogueView view)
        {
            var panel = (RectTransform)view.transform;
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = new Vector2(1, 0);
            panel.pivot = new Vector2(0.5f, 0);
            panel.offsetMin = new Vector2(38, 40);
            panel.offsetMax = new Vector2(-36, 242);
            var body = view.Body;
            body.rectTransform.anchorMin = Vector2.zero;
            body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.offsetMin = new Vector2(90, 46);
            body.rectTransform.offsetMax = new Vector2(-120, -46);
            body.alignment = TextAlignmentOptions.MidlineLeft;
            var speaker = panel.Find("Speaker").GetComponent<RectTransform>();
            speaker.offsetMin = new Vector2(90, 154);
            speaker.offsetMax = new Vector2(-90, -8);
            foreach (var value in new UnityEngine.Object[] { panel, body, body.rectTransform, speaker }) Record(value);
        }

        public static void ApplyStage(Scene scene)
        {
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            foreach (var view in all.Select(t => t.GetComponent<DialogueView>()).Where(v => v != null)) Layout(view);
            foreach (var hud in all.Select(t => t.GetComponent<CharacterStateHud>()).Where(h => h != null))
            {
                var settings = new SerializedObject(hud);
                settings.FindProperty("showDetails").boolValue = false;
                var label = (UnityEngine.UI.Text)settings.FindProperty("label").objectReferenceValue;
                label.transform.parent.gameObject.SetActive(false);
                settings.ApplyModifiedPropertiesWithoutUndo();
                Record(hud);
                Record(label.transform.parent.gameObject);
            }
            foreach (var item in all.Where(t => t.name == "Objective Card" || t.name == "Controls"))
            {
                item.gameObject.SetActive(false);
                Record(item.gameObject);
            }
            if (scene.name == "Day1")
            {
                foreach (var obstacle in all.Select(t => t.GetComponent<StageBreakaway>()).Where(o => o != null &&
                    (o.name == "Breakaway Vent" || o.name == "Breakaway Middle Stair")))
                {
                    var settings = new SerializedObject(obstacle);
                    settings.FindProperty("warningSeconds").floatValue = obstacle.name == "Breakaway Vent" ? 1.5f : 1.1f;
                    settings.FindProperty("requireContinuousContact").boolValue = true;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    Record(obstacle);
                }
                return;
            }
            var roads = all.Where(t => t.GetComponent<WorldStageObject>() != null).Select(t => t.GetComponent<WorldStageObject>()).ToArray();
            var surfaces = all.SelectMany(t => t.GetComponents<Collider2D>()).Where(c => !c.isTrigger &&
                c.GetComponentsInParent<Transform>(true).Any(t => t.name == "Terrain") && c.GetComponentInParent<Day2ElectricHazard>() == null).ToArray();
            foreach (var npc in all.Where(t => t.GetComponent<Animator>() != null && (t.name == "Drunk" || t.name == "Amitabha Sister")))
            {
                var follower = npc.GetComponent<Day2RoadFollower>();
                if (follower == null) follower = npc.gameObject.AddComponent<Day2RoadFollower>();
                var settings = new SerializedObject(follower);
                settings.FindProperty("feet").objectReferenceValue = npc.Find("Visual");
                var list = settings.FindProperty("roadSurfaces");
                list.arraySize = surfaces.Length;
                for (int i = 0; i < surfaces.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = surfaces[i];
                settings.ApplyModifiedPropertiesWithoutUndo();
                Record(follower);
            }
            foreach (var obstacle in roads.SelectMany(r => r.GetComponentsInChildren<Day2ElectricHazard>(true)))
            {
                var settings = new SerializedObject(obstacle);
                settings.FindProperty("powerOnWorldRestore").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Record(obstacle);
            }
        }

        private static void Record(UnityEngine.Object value)
        {
            EditorUtility.SetDirty(value);
            if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
        }
    }
}
