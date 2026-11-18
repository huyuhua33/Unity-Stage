using UnityEngine;

namespace OverMyDeadBody
{
    // Keeps free-flying (god mode) positions inside the playable level.
    public interface ILevelBounds
    {
        Vector2 ClampToLevel(Vector2 position, Vector2 padding);
    }
}
