using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.UI.Button))]
    public sealed class LevelMapLocation : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        [SerializeField] private LevelSelectionMap map;
        [SerializeField] private UnityEngine.UI.RawImage artwork;
        [SerializeField] private Texture2D unlit;
        [SerializeField] private Texture2D lit;
        [SerializeField] private string scenePath;
        internal bool MatchesScene(string destination) => !string.IsNullOrEmpty(scenePath)
            && (scenePath == destination || Path.GetFileNameWithoutExtension(scenePath) == destination);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!string.IsNullOrEmpty(scenePath) && !SceneFlowManager.IsLoading && eventData.selectedObject != gameObject)
                eventData.selectedObject = gameObject;
        }

        public void OnSelect(BaseEventData eventData) => map.Preview(this);

        public void Enter()
        {
            if (!ControlPrompts.UsingGamepad && !string.IsNullOrEmpty(scenePath))
                SceneFlowManager.LoadFromTitleMap(scenePath, map);
        }

        internal void SetLit(bool active) => artwork.texture = active ? lit : unlit;
    }
}
