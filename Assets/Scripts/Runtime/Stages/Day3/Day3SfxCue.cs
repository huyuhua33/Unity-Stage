using UnityEngine;

namespace OverMyDeadBody
{
    // A UnityEvent target inside prefabs, which cannot reference the scene's Day3Sfx directly.
    public sealed class Day3SfxCue : MonoBehaviour
    {
        public void Play(string cue) => Day3Sfx.Play(cue);
    }
}
