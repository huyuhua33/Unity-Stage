using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class SceneFlowManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Scene name or path from the Build Profiles scene list.")]
        private string gameplayScene;
        [SerializeField] private LevelSelectionMap transitionMap;

        private static AsyncOperation loading;
        private static LevelSelectionMap travelling;
        public static bool IsLoading => (loading != null && !loading.isDone)
            || (travelling != null && travelling.IsTravelling);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoading()
        {
            loading = null;
            travelling = null;
        }

        public void LoadGameplay()
        {
            if (IsLoading) return;
            var map = transitionMap != null ? Instantiate(transitionMap) : null;
            TryLoadScene(gameplayScene, map);
            if (map != null && !map.IsTravelling) Destroy(map.gameObject);
        }

        public static bool TryLoadScene(string scenePath) => TryLoadScene(scenePath, null);

        internal static bool TryLoadScene(string scenePath, LevelSelectionMap map)
        {
            if (IsLoading) return false;

            if (string.IsNullOrWhiteSpace(scenePath) || !Application.CanStreamedLevelBeLoaded(scenePath))
            {
                Debug.LogError($"Enable '{scenePath}' in the Build Profiles scene list.");
                return false;
            }

            if (map != null && map.TryTravel(SceneManager.GetActiveScene().path, scenePath, () => StartLoad(scenePath)))
            {
                travelling = map;
                return true;
            }

            return StartLoad(scenePath);
        }

        private static bool StartLoad(string scenePath)
        {
            travelling = null;
            loading = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
            return loading != null;
        }
    }
}
