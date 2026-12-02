using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace OverMyDeadBody.Editor
{
    [InitializeOnLoad]
    public static class StagePlayMode
    {
        private static string PreferenceKey => "OMDB.StartFromIntro." + Application.dataPath;
        public static bool StartFromIntro
        {
            get => EditorPrefs.GetBool(PreferenceKey, false);
            set
            {
                EditorPrefs.SetBool(PreferenceKey, value);
                ApplyDefaultStart();
            }
        }

        static StagePlayMode()
        {
            EditorApplication.delayCall += ApplyDefaultStart;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) ApplyDefaultStart();
            };
        }

        public static void ApplyDefaultStart()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSceneManager.playModeStartScene = StartFromIntro
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>(GameStages.Path(GameStage.Intro)) : null;
        }

        public static void Play(GameStage stage)
        {
            string path = GameStages.Path(stage);
            if (EditorApplication.isPlaying)
            {
                SceneFlowManager.TryLoadScene(path);
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (scene == null) throw new InvalidOperationException("Scene is missing: " + path);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        public static void Open(GameStage stage)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(GameStages.Path(stage));
        }
    }

    public sealed class StageLauncherWindow : EditorWindow
    {
        [MenuItem("Over My Dead Body/Stages/Stage Launcher", false, 0)]
        public static void ShowWindow()
        {
            var window = GetWindow<StageLauncherWindow>();
            window.titleContent = new GUIContent("Stage Launcher");
            window.minSize = new Vector2(330, 300);
        }

        [MenuItem("Over My Dead Body/Stages/Play Full Game", false, 20)]
        public static void PlayFullGame() => StagePlayMode.Play(GameStage.Intro);
        [MenuItem("Over My Dead Body/Stages/Play D1", false, 21)]
        public static void PlayDay1() => StagePlayMode.Play(GameStage.Day1);
        [MenuItem("Over My Dead Body/Stages/Play D2", false, 22)]
        public static void PlayDay2() => StagePlayMode.Play(GameStage.Day2);
        [MenuItem("Over My Dead Body/Stages/Play D3", false, 23)]
        public static void PlayDay3() => StagePlayMode.Play(GameStage.Day3);
        [MenuItem("Over My Dead Body/Stages/Play D4", false, 24)]
        public static void PlayDay4() => StagePlayMode.Play(GameStage.Day4);
        [MenuItem("Over My Dead Body/Stages/Play D5", false, 25)]
        public static void PlayDay5() => StagePlayMode.Play(GameStage.Day5);

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = 12;
            root.style.paddingTop = root.style.paddingBottom = 12;
            var title = new Label("Intro → D1 → D2 → D3 → D4 → D5");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 12;
            root.Add(title);

            var start = new Toggle("Normal Play starts from Intro") { value = StagePlayMode.StartFromIntro };
            start.RegisterValueChangedCallback(change => StagePlayMode.StartFromIntro = change.newValue);
            start.style.marginBottom = 10;
            root.Add(start);

            foreach (GameStage stage in Enum.GetValues(typeof(GameStage)))
            {
                GameStage target = stage;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginBottom = 6;
                var play = new Button(() => StagePlayMode.Play(target)) { text = "Play " + GameStages.Label(target) };
                play.style.flexGrow = 1;
                play.style.height = 32;
                row.Add(play);
                var open = new Button(() => StagePlayMode.Open(target)) { text = "Open" };
                open.style.width = 58;
                row.Add(open);
                row.schedule.Execute(() =>
                {
                    play.SetEnabled(!EditorApplication.isCompiling && (EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode));
                    open.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
                }).Every(250);
                root.Add(row);
            }

            var hint = new Label("While playing (Editor / development builds):\nF1 Intro   ·   F2 D1   ·   F3 D2   ·   F4 D3   ·   F5 D4   ·   F6 D5");
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginTop = 8;
            root.Add(hint);
            var status = new Label();
            status.style.marginTop = 12;
            status.schedule.Execute(() => status.text = "Current: " + SceneManager.GetActiveScene().name).Every(250);
            root.Add(status);
        }
    }
}
