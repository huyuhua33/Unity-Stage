using System;
using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody
{
    // Samples of successful room runs. All actors in the replay are sprites without colliders.
    internal sealed class RoomGhost : MonoBehaviour
    {
        internal string Room { get; private set; }
        private struct BodyPose
        {
            public Vector2 position;
            public bool flipped;
            public bool thrower;
        }
        private struct Frame
        {
            public Vector2 position;
            public Sprite sprite;
            public bool flipped;
            public BodyPose[] bodies;
        }
        private Frame[] frames;
        private float interval, elapsed;
        private SpriteRenderer picture;
        private readonly List<SpriteRenderer> bodies = new();
        private Sprite shadow, throwShadow;

        internal static RoomGhost Play(string room, RunnerPalette palette)
        {
            var asset = Resources.Load<TextAsset>("RoomGhosts/" + room);
            if (asset == null || palette == null) return null;
            var ghost = new GameObject("Room Ghost " + room).AddComponent<RoomGhost>();
            ghost.Room = room;
            var visual = new GameObject("Demonstrator");
            visual.transform.SetParent(ghost.transform, false);
            visual.transform.localPosition = palette.transform.localPosition;
            visual.transform.localScale = palette.transform.lossyScale;
            ghost.picture = visual.AddComponent<SpriteRenderer>();
            var source = palette.GetComponent<SpriteRenderer>();
            ghost.picture.sortingLayerID = source.sortingLayerID;
            ghost.picture.sortingOrder = source.sortingOrder - 1;
            ghost.picture.color = new Color(0.66f, 0.96f, 1f, 0.58f);
            ghost.shadow = palette.Find("fall_8", 1);
            ghost.throwShadow = palette.Find("fall_8", 2);
            ghost.ReadFrames(asset.text, palette);
            ghost.Draw(0);
            return ghost;
        }

        private static Vector2 Position(string[] row, int i) =>
            new Vector2(int.Parse(row[i]), int.Parse(row[i + 1])) * 0.01f;

        private void ReadFrames(string recording, RunnerPalette palette)
        {
            string[] lines = recording.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            interval = int.Parse(lines[0]) / 1000f;
            frames = new Frame[lines.Length - 1];
            var artwork = new Dictionary<(string, int), Sprite>();
            for (int i = 0; i < frames.Length; i++)
            {
                var row = lines[i + 1].TrimEnd().Split(' ');
                var key = (row[2], int.Parse(row[3]));
                if (!artwork.TryGetValue(key, out var sprite))
                    artwork[key] = sprite = palette.Find(key.Item1, key.Item2) ?? palette.Find("idle_1", key.Item2);
                int count = (row.Length - 5) / 3;
                var poses = count == 0 ? Array.Empty<BodyPose>() : new BodyPose[count];
                for (int j = 0; j < count; j++)
                {
                    int offset = 5 + 3 * j;
                    int flags = int.Parse(row[offset + 2]);
                    poses[j] = new BodyPose { position = Position(row, offset), flipped = (flags & 1) != 0, thrower = (flags & 2) != 0 };
                }
                frames[i] = new Frame { position = Position(row, 0), sprite = sprite, flipped = row[4] == "1", bodies = poses };
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float sample = elapsed / interval;
            if (sample >= frames.Length) { Destroy(gameObject); return; }
            Draw(sample);
        }

        private void Draw(float sample)
        {
            int index = (int)sample;
            var current = frames[index];
            var next = frames[Mathf.Min(index + 1, frames.Length - 1)];
            // Recalling a body warps Jimmy to a bottle in one physics step.
            transform.position = (next.position - current.position).sqrMagnitude > 4f ? current.position :
                Vector2.Lerp(current.position, next.position, sample - index);
            picture.sprite = current.sprite;
            picture.flipX = current.flipped;
            while (bodies.Count < current.bodies.Length)
            {
                var body = new GameObject("Demonstration body").AddComponent<SpriteRenderer>();
                body.transform.SetParent(transform, false);
                body.transform.localScale = Vector3.one * 0.46666667f;
                body.sortingLayerID = picture.sortingLayerID;
                body.sortingOrder = picture.sortingOrder - 1;
                body.color = picture.color;
                bodies.Add(body);
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i];
                body.enabled = i < current.bodies.Length;
                if (!body.enabled) continue;
                body.transform.position = current.bodies[i].position + Vector2.down * 0.17f;
                body.sprite = current.bodies[i].thrower ? throwShadow : shadow;
                body.flipX = current.bodies[i].flipped;
            }
        }
    }
}
