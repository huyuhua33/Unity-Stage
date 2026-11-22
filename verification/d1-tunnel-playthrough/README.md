# D1 secret tunnel live play-through

Tested in the user's already-running Day1 session, starting at the revealed left entrance at (43.82, 5.13). No scene reload, saved-scene edit, initial teleport, debug flight or ability was used.

The test walked the real player through the passage with story components enabled, advanced the real dialogue, triggered and completed the card-player escape, walked out through the right entrance, and checked that the wall concealed the tunnel again. It then used the normal checkpoint respawn, verified that the wall and encounter reset, and walked from the service checkpoint back into the left entrance while sober.

`verification.json` passed all checks with no new runtime errors. Play Mode was left running, normal input restored, and the player left near the left entrance at (44.43, 5.13). The existing session's completed dialogue remains read across the checkpoint respawn, as designed.

`current.png` records the initial Game view. `card-player-escape.png`, `concealed-after-exit.png` and `ready-at-entrance.png` capture the corresponding checkpoints during the traversal.

This script expects an existing Day1 Play session at the left tunnel entrance and operates its live player:

```powershell
unity command script run --file verification/d1-tunnel-playthrough/TryTunnel.cs --entry TryTunnel.Run --timeout 50
```
