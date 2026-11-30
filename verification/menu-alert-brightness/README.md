# Alert brightness

The shared Esc menu now has a separate ALERT BRIGHTNESS slider below BRIGHTNESS. Both use 50%–200%, with 100% at the centre. The second slider changes only hazard outline colour intensity through a per-renderer shader property; it retains the existing hue family, geometry, collision, and blink timing.

`InstallAlertBrightness.Run` adds the row using the existing slider's appearance, connects both UI references, expands the card, and connects all seven controls to keyboard navigation. `VerifyAlertBrightness.Snapshot` records the current preferences before testing; do not overwrite that snapshot during retries.

`VerifyAlertBrightness.Run` checks actual rendered pixels at 50% and 200% in Day1, Day2 and Day3, independent scene/alert preferences, pointer and keyboard input while paused, menu bounds, preference persistence across scene loads, D1/D3 synchronized blinking, D2's non-blinking policy, and unchanged collision counts. In D2, the capture frames an active electric hazard because the starting camera room contains no active outline. Both samples use the same frozen pose and camera.

Latest result: passed in all three stages, with no runtime errors captured. See `play-verification.json`, `menu.png`, and per-stage images. Unity C# compilation completed, the shader is supported with no shader compilation errors, and the architecture check has no errors and its five existing warnings.

The test restores both preferences in a finally block. The owned Play test was stopped, saved Day1 was restored in Edit Mode, and the dynamic font was restored from `before/font.asset`. The other files in `before/` preserve the exact scripts, shader and shared menu before this change.
