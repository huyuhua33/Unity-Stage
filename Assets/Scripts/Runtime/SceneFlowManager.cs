using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class SceneFlowManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Scene name or path from the Build Profiles scene list.")]
        private string gameplayScene;

        private AsyncOperation loading;

        public void LoadGameplay()
        {
            if (loading != null)
                return;

            if (!Application.CanStreamedLevelBeLoaded(gameplayScene))
            {
                Debug.LogError($"Enable '{gameplayScene}' in the Build Profiles scene list.", this);
                return;
            }

            loading = SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
        }
    }
}
