using UnityEngine;

namespace OverMyDeadBody
{
    public sealed class Day1Narrative : LevelNarrative
    {
        [SerializeField] private StageSecretTunnel tunnel;
        [SerializeField] private TunnelCardPlayers cardPlayers;
        private bool wasRevealed, wasEscaping;
        protected override void PollSignals()
        {
            bool revealed = tunnel != null && tunnel.IsRevealed;
            bool escaping = cardPlayers != null && cardPlayers.HasTriggered;
            if (revealed && !wasRevealed) Request("day1.tunnel");
            if (escaping && !wasEscaping) Request("day1.cards");
            wasRevealed = revealed;
            wasEscaping = escaping;
        }
    }
}
