using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    // Board walls (X) and broken glass: a thrown Jimmy smashes through; they come back when the room restarts.
    [DisallowMultipleComponent]
    public sealed class Day5Breakable : MonoBehaviour
    {
        private static readonly List<Day5Breakable> all = new();
        [SerializeField] private Color chip = new(0.69f, 0.48f, 0.25f);
        public bool Broken { get; private set; }
        public Color Chip => chip;
        private void Awake() => all.Add(this);
        private void OnDestroy() => all.Remove(this);
        public void Break()
        {
            if (Broken) return;
            Broken = true; Toggle(false);
        }
        public void Restore()
        {
            if (!Broken) return;
            Broken = false; Toggle(true);
        }
        private void Toggle(bool on)
        {
            foreach (var c in GetComponentsInChildren<Collider2D>(true)) c.enabled = on;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        }
        public static void RestoreAll() { foreach (var b in all) b.Restore(); }
    }
}
