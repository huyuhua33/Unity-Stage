# Lower secret-tunnel spikes

Adjusted `Glass 3120`, the glass strip between the two conveyors beneath the Day1 secret tunnel. Its damage bounds were 2.40625 units wide and 0.46875 high. They are now 1.20 wide and 0.234375 high: half the height, with more takeoff room after leaving the opposing conveyor.

The complete obstacle transform scales its artwork and trigger together. Its bottom stays at y=0.625. Only this scene instance's scale and vertical position changed. The tunnel wall still starts concealed and reveals on player contact.

`before/Day1.unity` preserves the scene before this task. `change.json` records the final sizing operation. `play-verification.json` passes both left-to-right and right-to-left crossings. Each crossing starts on the actual conveyor and uses normal movement plus one held jump, with damage and conveyor carry active. No ability, air jump or teleport is used during a crossing. Dialogue was suppressed only during the temporary Play session; this is not a full-level completion test.

`after.png` shows the resized strip. Unity was returned to Day1 Edit Mode, with the tunnel concealed, no unsaved scene changes and no current console errors.

```powershell
unity command script run --file verification/tunnel-spikes/TunnelSpikeDifficulty.cs --entry TunnelSpikeDifficulty.Apply
unity command script eval 'OverMyDeadBody.Editor.StagePlayMode.Play(OverMyDeadBody.GameStage.Day1);'
unity command script run --file verification/tunnel-spikes/TunnelSpikeDifficulty.cs --entry TunnelSpikeDifficulty.Verify
unity command editor.playmode stop
```
