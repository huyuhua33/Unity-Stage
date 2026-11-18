using UnityEngine;

namespace OverMyDeadBody
{
    // Ground that carries whoever stands on it (belts, moving platforms, carts).
    public interface IPlatformSurface
    {
        Vector2 Velocity { get; }
    }
}
