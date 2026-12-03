using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    // Run before the title's any-key handler so a stage shortcut wins that frame.
    [DefaultExecutionOrder(-1000)]
    public sealed class StageJumpShortcuts : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (FindAnyObjectByType<StageJumpShortcuts>() != null) return;
            var shortcuts = new GameObject("Stage Jump Shortcuts");
            shortcuts.AddComponent<StageJumpShortcuts>();
            DontDestroyOnLoad(shortcuts);
        }

        private void Update()
        {
            if (SimpleGameMenu.BlocksGameplayInput) return;
            var keyboard = Keyboard.current;
            if (keyboard == null || !GameStages.IsGameScene(SceneManager.GetActiveScene().path)) return;

            if (keyboard.f1Key.wasPressedThisFrame) SceneFlowManager.TryLoadScene(GameStages.Path(GameStage.Intro));
            else if (keyboard.f2Key.wasPressedThisFrame) SceneFlowManager.TryLoadScene(GameStages.Path(GameStage.Day1));
            else if (keyboard.f3Key.wasPressedThisFrame) SceneFlowManager.TryLoadScene(GameStages.Path(GameStage.Day2));
            else if (keyboard.f4Key.wasPressedThisFrame) SceneFlowManager.TryLoadScene(GameStages.Path(GameStage.Day3));
            else if (keyboard.f5Key.wasPressedThisFrame) SceneFlowManager.TryLoadScene(GameStages.Path(GameStage.Day4));
            else if (keyboard.f6Key.wasPressedThisFrame) SceneFlowManager.TryLoadScene(GameStages.Path(GameStage.Day5));
        }
#endif
    }
}
