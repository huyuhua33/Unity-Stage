using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class Day1Narrative : LevelNarrative
    {
        [SerializeField] private TunnelCardPlayers cardPlayers;
        private bool wasEscaping;
        protected override void PollSignals()
        {
            bool escaping = cardPlayers != null && cardPlayers.HasTriggered;
            if (escaping && !wasEscaping) Request("day1.cards");
            wasEscaping = escaping;
        }
    }
}
