using UnityEngine;

namespace OverMyDeadBody
{
    // Ground that throws whoever lands on it back up (sofas). The motor applies it on the step of landing,
    // as the web build does, so no ground friction is spent first.
    public interface IBounceSurface
    {
        float BounceSpeed(float landingSpeed, float gravity);
        void OnBounced();
    }
}
