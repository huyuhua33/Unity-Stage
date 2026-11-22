# D1 final stairwell access

The moving platform's original top was 4.421875. The lower stairs end at 2.53125, leaving a 1.890625-unit rise, beyond the current normal jump's approximately 1.72-unit rise.

The scene instance now has:

- A platform top at 3.75, reducing the boarding rise to 1.21875.
- A landing width of 2.50 instead of 1.921875, with art and collision scaled together.
- 3-second travel legs instead of the scene's 2.4 seconds, with 0.8-second endpoint pauses instead of 0.55.

The authored 4.5-unit horizontal travel, other stairs, elevator floor and exit connections retain their settings. No movement or ability code changed.

Day1 had unsaved authoring edits at the start. `before/Day1.previous-saved.unity` preserves the former disk file. Those live edits were saved before adjustment, and `before/Day1.unity` preserves that complete scene. Comparing the latter against the final scene shows only the moving platform's scale, height, travel timing and endpoint pause changed.

`play-verification.json` passes the continuous route from one initial placement at the final checkpoint, up the lower stairs, onto the moving platform, along the upper stairs and into the real elevator completion trigger. Normal input, one ground jump at a time, platform motion, breakaway stairs and hazards remain active. No air jump, ability, debug flight or later teleport is used. Dialogue and loading Day2 are suppressed only during the temporary Play test; exiting Play Mode restores them.

`after.png` shows the final section. The test proves this section's ascent and completion trigger, not a full uninterrupted Day1 run or the subsequent Day2 load. Unity was restored to Day1 Edit Mode.

```powershell
unity command script run --file verification/d1-stairwell/AdjustStairwell.cs --entry AdjustStairwell.Apply
unity command script eval 'OverMyDeadBody.Editor.StagePlayMode.Play(OverMyDeadBody.GameStage.Day1);'
unity command script run --file verification/d1-stairwell/VerifyStairwell.cs --entry VerifyStairwell.Run --timeout 45
unity command editor.playmode stop
```
