using UnityEngine;

namespace OverMyDeadBody
{
    internal sealed class EasyModePickupPrefabs : ScriptableObject
    {
        [SerializeField] private GameObject street;
        [SerializeField] private GameObject anchor;

        internal GameObject Street => street;
        internal GameObject Anchor => anchor;
    }
}
