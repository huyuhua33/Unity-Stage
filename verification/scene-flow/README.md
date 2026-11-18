# Intro → Day 1 → Day 2

Historical check from 2026-11-15. The current four-stage flow, renamed Day1 scene, launcher, and verification instructions are documented in [scene-flow-four-stages](../scene-flow-four-stages/README.md). The commands below refer to the earlier scene layout.

The scenes remain separate. Start `Assets/Scenes/Opening.unity`, skip or finish the intro, then start from the title. The Day 1 elevator automatically loads `Day2`; Day 2 retains its completion banner.

`StageOneProgress.onCompleted` fires after the first successful completion and resets with the stage's existing restart path. `StageOne.unity` connects this event to its scene-local `SceneFlowManager.LoadGameplay`, with `Assets/Scenes/Day2.unity` as the destination. The existing Opening → StageOne connection and enabled build scene list are retained.

Verified in Unity 6000.5.5f1 Play mode:

- Opening's player loop advances.
- Skipping the intro reaches the title; repeated start requests load StageOne once.
- Day 1 respawn stays in Day 1.
- Entering the actual elevator trigger loads Day2 and unloads the preceding scene.
- Each gameplay scene has one active player and camera, with no duplicate audio listeners.
- Entering Day 2's actual exit shows completion once; restart restores the stage and permits another completion.
- No errors or exceptions were logged during the sequence.

The check teleports the player into the real exit colliders; it is not a full keyboard traversal of both maps. Results are in `play-verification.json`. The project asset/GUID validator also passed: 2,827 files, zero errors or warnings. The Editor was returned to playing Day3 after verification.

`before/StageOne.unity` preserves the pre-task scene. The scene edit adds 61 lines and removes none relative to that snapshot.

To repeat with the installed Unity Pipeline CLI, stop Play mode first:

```powershell
unity command script run --file verification/scene-flow/LinkSceneFlow.cs --entry LinkSceneFlow.Run
unity command script run --file verification/scene-flow/VerifySceneFlow.cs --entry VerifySceneFlow.Prepare
unity command editor set_auto_tick -- --enable true --interval_ms 16
unity command editor.playmode start
unity command script run --file verification/scene-flow/VerifySceneFlow.cs --entry VerifySceneFlow.Run
unity command editor.playmode stop
unity command script run --file verification/scene-flow/VerifySceneFlow.cs --entry VerifySceneFlow.Restore
```
