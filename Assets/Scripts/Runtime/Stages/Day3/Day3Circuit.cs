using System;
using UnityEngine;

namespace OverMyDeadBody
{
    // Web sensors: a sensor holds while the character, a body or a live chair/guard is in it, and works the doors of its
    // own group (a room's "groups"; unlisted cells are group 0). A group's doors wait while the character stands in one.
    [DisallowMultipleComponent]
    public sealed class Day3Circuit : MonoBehaviour
    {
        [Serializable] public struct Gate
        {
            public GameObject content;
            public bool bridge;
            public int group;
            public Day3GateVisual visual;

            public void SetActive(bool active, bool immediate = false)
            {
                if (content == null) return;
                if (visual == null || !visual.ControlsCollision)
                    content.SetActive(active);
                if (visual != null) visual.SetClosed(active, immediate);
            }
        }
        [Serializable] public struct Sensor
        {
            public BoxCollider2D field;
            public int group;
            public StageSpriteLoop indicator;
            [Min(0)] public int litFrame;

            public void SetIndicator(bool active)
            {
                if (indicator == null) return;

                if (active)
                    indicator.HoldFrame(litFrame);
                else
                    indicator.SetLoopPlaying(true);
            }
        }
        [SerializeField] private Sensor[] sensors = Array.Empty<Sensor>();
        [SerializeField] private Gate[] gates = Array.Empty<Gate>();
        private readonly Collider2D[] hits = new Collider2D[32];
        private ContactFilter2D filter, senseFilter;
        private bool[] sensedBy = new bool[0];
        private bool keepExitGatesOpen;
        public bool Sensed { get; private set; }
        private void Awake() { filter.useTriggers = false; senseFilter.useTriggers = true; } // chairs and guards are triggers
        private void OnEnable() => ResetCircuit();
        public void ResetCircuit() => ResetCircuit(false);

        internal void ResetCircuit(bool keepExitGatesOpen)
        {
            this.keepExitGatesOpen = keepExitGatesOpen;
            int groups = 1;
            foreach (Sensor s in sensors) groups = Mathf.Max(groups, s.group + 1);
            foreach (Gate g in gates) groups = Mathf.Max(groups, g.group + 1);
            sensedBy = new bool[groups];
            foreach (Sensor sensor in sensors) sensor.SetIndicator(false);
            foreach (Gate g in gates) g.SetActive(GateActive(g, false), immediate: true);
            Sensed = false;
        }

        private bool GateActive(Gate gate, bool sensed) => gate.bridge ? sensed : !sensed && !keepExitGatesOpen;

        private void FixedUpdate()
        {
            for (int group = 0; group < sensedBy.Length; group++)
            {
                bool sensed = false, any = false;
                foreach (Sensor sensor in sensors)
                {
                    if (sensor.group != group || sensor.field == null) continue;
                    any = true;
                    int count = Physics2D.OverlapBox(sensor.field.bounds.center, sensor.field.bounds.size, 0f, senseFilter, hits);
                    for (int i = 0; i < count; i++)
                        if (hits[i] != null && (hits[i].GetComponentInParent<PlatformerMotor>() != null || hits[i].GetComponent<Day3BodyPlank>() != null ||
                            (hits[i].GetComponentInParent<Day3Patrol>() is Day3Patrol p && p.isActiveAndEnabled) ||
                            (hits[i].GetComponent<Day5Bin>() is Day5Bin bin && bin.Alive))) sensed = true;
                }
                if (!any || sensed == sensedBy[group]) continue;
                bool blocked = false;
                foreach (Gate gate in gates)
                    if (gate.group == group && gate.content != null && GateActive(gate, sensed) && !gate.content.activeSelf && Occupied(gate.content)) blocked = true;
                if (blocked) continue;
                foreach (Sensor sensor in sensors)
                    if (sensor.group == group) sensor.SetIndicator(sensed);
                foreach (Gate gate in gates)
                    if (gate.group == group) gate.SetActive(GateActive(gate, sensed));
                sensedBy[group] = sensed;
            }
            bool all = false; foreach (bool s in sensedBy) all |= s; Sensed = all;
        }
        // Web: only the character holds a door open (bodies and chairs do not).
        private bool Occupied(GameObject content)
        {
            foreach (BoxCollider2D box in content.GetComponentsInChildren<BoxCollider2D>(true))
            {
                Vector2 size = Vector2.Scale(box.size, box.transform.lossyScale) - Vector2.one * 0.02f;
                int count = Physics2D.OverlapBox(box.transform.TransformPoint(box.offset), size, 0f, filter, hits);
                for (int i = 0; i < count; i++)
                    if (!hits[i].transform.IsChildOf(content.transform) && hits[i].GetComponentInParent<PlatformerMotor>() != null) return true;
            }
            return false;
        }
    }
}
