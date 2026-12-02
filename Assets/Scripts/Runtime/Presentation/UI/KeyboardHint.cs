using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent, RequireComponent(typeof(UnityEngine.UI.Text))]
    public sealed class KeyboardHint : MonoBehaviour
    {
        [SerializeField] private string actionPath;
        [SerializeField] private string compositePart;

        private UnityEngine.UI.Text glyph;

        private void Awake() => glyph = GetComponent<UnityEngine.UI.Text>();

        private void OnEnable()
        {
            ControlPrompts.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => ControlPrompts.Changed -= Refresh;

        private void Refresh()
        {
            string label = ControlPrompts.Label(actionPath, string.IsNullOrEmpty(compositePart) ? null : compositePart);
            if (!string.IsNullOrEmpty(label)) glyph.text = label;
        }
    }
}
