using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    // Physical marker shared by sensors, beams and patrol obstruction queries.
    public sealed class Day3BodyPlank : MonoBehaviour
    {
        public static readonly List<Day3BodyPlank> Active = new();
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
    }
}
