using System;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class Day3Circuit : MonoBehaviour
    {
        [Serializable] public struct Gate
        {
            public GameObject content;
            public bool bridge;
        }
        [SerializeField] private BoxCollider2D[] sensors = Array.Empty<BoxCollider2D>();
        [SerializeField] private Gate[] gates = Array.Empty<Gate>();
        private readonly Collider2D[] hits = new Collider2D[32];
        private ContactFilter2D filter;
        public bool Sensed { get; private set; }
        private void Awake() => filter.useTriggers = false;
        private void FixedUpdate()
        {
            bool sensed = false;
            foreach (BoxCollider2D sensor in sensors)
            {
                int count = Physics2D.OverlapBox(sensor.bounds.center, sensor.bounds.size, 0f, filter, hits);
                for (int i = 0; i < count; i++)
                    if (hits[i] != null && (hits[i].GetComponentInParent<PlatformerMotor>() != null ||
                        hits[i].GetComponent<Day3BodyPlank>() != null || hits[i].GetComponentInParent<ShuttlePlatform2D>() != null)) sensed = true;
            }
            Sensed = sensed;
            foreach (Gate gate in gates)
            {
                if (gate.content == null) continue;
                bool desired = sensed == gate.bridge;
                if (desired && !gate.content.activeSelf && Occupied(gate.content)) continue;
                gate.content.SetActive(desired);
            }
        }
        private bool Occupied(GameObject content)
        {
            foreach (BoxCollider2D box in content.GetComponentsInChildren<BoxCollider2D>(true))
            {
                Vector2 size = Vector2.Scale(box.size, box.transform.lossyScale) - Vector2.one * 0.02f;
                int count = Physics2D.OverlapBox(box.transform.TransformPoint(box.offset), size, 0f, filter, hits);
                if (count == hits.Length) return true;
                for (int i = 0; i < count; i++)
                    if (!hits[i].transform.IsChildOf(content.transform) && hits[i].attachedRigidbody != null) return true;
            }
            return false;
        }
    }
}
