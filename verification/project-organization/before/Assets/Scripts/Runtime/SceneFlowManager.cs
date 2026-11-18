using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class SceneFlowManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Scene name or path from the Build Profiles scene list.")]
        private string gameplayScene;

        private static AsyncOperation loading;
        public static bool IsLoading => loading != null && !loading.isDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoading() => loading = null;

        public void LoadGameplay()
        {
            TryLoadScene(gameplayScene);
        }

        public static bool TryLoadScene(string scenePath)
        {
            if (IsLoading) return false;

            if (string.IsNullOrWhiteSpace(scenePath) || !Application.CanStreamedLevelBeLoaded(scenePath))
            {
                Debug.LogError($"Enable '{scenePath}' in the Build Profiles scene list.");
                return false;
            }

            loading = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
            return loading != null;
        }
    }
}
