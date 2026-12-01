using System.Linq;
using UnityEngine;

namespace OverMyDeadBody
{
    // Day5 lays 20 rooms side by side; only the room under the runner and its neighbours run (about half the frame time).
    // Position-based, so debug flight (G) into a far room wakes it too. Rooms are reset by Day3Route when entered.
    [DisallowMultipleComponent]
    public sealed class Day5RoomCulling : MonoBehaviour
    {
        [SerializeField, Min(0)] private int neighbours = 1;
        private Day3Room[] rooms;
        private int current = int.MinValue;

        private void LateUpdate()
        {
            rooms ??= FindObjectsByType<Day3Room>(FindObjectsInactive.Include).OrderBy(r => r.transform.position.x).ToArray();
            if (rooms.Length == 0) return;
            float x = transform.position.x;
            int index = 0;
            for (int i = 0; i < rooms.Length; i++) if (x >= rooms[i].transform.position.x) index = i;
            if (index == current) return;
            current = index;
            for (int i = 0; i < rooms.Length; i++)
            {
                bool on = Mathf.Abs(i - index) <= neighbours;
                if (rooms[i].gameObject.activeSelf != on) rooms[i].gameObject.SetActive(on);
            }
        }
    }
}
