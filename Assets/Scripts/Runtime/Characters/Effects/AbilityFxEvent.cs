using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    public readonly struct AbilityFxEvent
    {
        public string Cue { get; }
        public Vector2 Position { get; }
        public Vector2 Direction { get; }
        public AbilityFxEvent(string cue, Vector2 position, Vector2 direction)
        {
            Cue = cue;
            Position = position;
            Direction = direction.normalized;
        }
    }

    public static class AbilityFxCues
    {
        public const string Jump = "jump", AirJump = "jump.air", Land = "land", Death = "death";
        public const string BodyLeave = "body.leave", BodyRecall = "body.recall", Teleport = "body.teleport";
        public const string BreakChips = "terrain.chips";
        public const string Fart = "fart.start";
        public const string Lift = "throw.lift", Throw = "throw.release";
        public const string Charge = "charge.start", ChargeEnd = "charge.end", Ascend = "ascend.start";
        public const string GradeUp = "grade.up", GradeDown = "grade.down", WorldShift = "world.shift", Impact = "impact";
    }
}
