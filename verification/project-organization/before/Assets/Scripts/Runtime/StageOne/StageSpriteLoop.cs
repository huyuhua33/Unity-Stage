using UnityEngine;

namespace OverMyDeadBody
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class StageSpriteLoop : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField, Min(1f)] private float framesPerSecond = 10f;

        private SpriteRenderer visual;
        private float frameTime;

        private void Awake() => visual = GetComponent<SpriteRenderer>();

        private void Update()
        {
            if (frames.Length < 2)
                return;

            frameTime = Mathf.Repeat(frameTime + Time.deltaTime * framesPerSecond, frames.Length);
            visual.sprite = frames[(int)frameTime];
        }
    }
}
