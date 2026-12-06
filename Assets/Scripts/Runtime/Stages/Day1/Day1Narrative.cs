using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class Day1Narrative : LevelNarrative
    {
        [SerializeField] private StageSecretTunnel tunnel;
        [SerializeField] private TunnelCardPlayers cardPlayers;
        private bool wasRevealed;
        private bool wasEscaping;

        protected override void PollSignals()
        {
            bool revealed = tunnel != null && tunnel.IsRevealed;
            if (revealed && !wasRevealed) Request("day1.tunnel");
            wasRevealed = revealed;

            bool escaping = cardPlayers != null && cardPlayers.HasTriggered;
            if (escaping && !wasEscaping) Request("day1.cards");
            wasEscaping = escaping;
        }
    }
}
