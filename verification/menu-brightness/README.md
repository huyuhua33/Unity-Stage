# Menu brightness verification

The shared Esc menu contains a 50%–200% brightness slider, with neutral brightness at its centre. `InstallMenuBrightness.Run` adds and connects the row without replacing existing menu buttons or events.

`VerifyMenuBrightness.Run` runs in Day1 Play Mode after `SnapshotPreference` has saved the original preference. It exercises the slider's pointer and keyboard handlers while paused, checks its label and bounds, checks pause/input restoration, and compares actual rendered world pixels at different brightness settings. It then loads Day2 and Day3 and verifies both persistence and rendered brightness. It restores the saved preference in a finally block.

Latest run: all checks passed in Day1, Day2 and Day3, with no runtime errors captured. See `play-verification.json`, `menu.png`, and the per-scene world captures. Unity compilation completed. The architecture check reported no errors and the same five pre-existing warnings.

`before/` preserves the menu prefab, menu script and dynamic font as they were before this task. The editor was returned to saved Day1 in Edit Mode, the original brightness preference was restored, and the dynamic font was restored from its snapshot after testing.
