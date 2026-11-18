# Intro → D1 → D2 → D3

Verified in Unity 6000.5.5f1 on 2026-11-16. All four scenes stay separate and enabled, ordered first in Build Profiles. `Opening` now targets the renamed `Day1.unity`; Day1's elevator loads Day2, and Day2's street exit loads Day3. Day3 retains its completion screen.

Normal Editor Play starts at `Opening` by default. **Over My Dead Body > Stages > Stage Launcher** contains four Play buttons and four Open buttons. The toggle can restore playing the current edit scene. Direct Play temporarily selects a stage; stopping restores the normal intro start. Editor/development builds support F1 Intro, F2 D1, F3 D2, F4 D3 while the Game view has focus.

`play-verification.json` records the passing Play mode checks:

- Intro starts automatically, advances to the title, and waits for input.
- A synthetic Input System R press at the title enters Day1, verifying the previous replay-key exception was removed.
- Day1 respawn stays local; its real elevator collider loads Day2.
- Day2's real street-exit collider loads Day3.
- Previous scenes unload; each gameplay stage has one active player and camera.
- Day3 completion remains terminal and fires once.
- F1–F4 work from stages, the title, and the completion screen without duplicate shortcut controllers or competing loads.
- Stage Launcher changes stage during Play mode.
- No runtime errors or exceptions occurred during the check.

Separately, the launcher's **Play D3** action was invoked from edit mode and opened Day3 directly. Stopping restored the default Opening start. The window was opened and its eight buttons confirmed. The Editor was left out of Play mode with the original Day2 edit scene and Stage Launcher open.

The automated check creates and removes a virtual keyboard. It temporarily routes input to the Game view, then restores `PointersAndKeyboardsRespectGameViewFocus`. It waits for the title's input grace period. The exits are tested by relocating the real player into their colliders; this is not a full keyboard traversal of all maps.

Compilation passed. The Unity asset/GUID validator checked 2,831 files with zero errors or warnings. `before/` includes saved-scene snapshots plus `Day2-live.unity`, a copy of the open scene including its pre-task unsaved edits.

To repeat, stop Play mode and run:

```powershell
unity command editor set_auto_tick -- --enable true --interval_ms 16
unity command editor.playmode start
unity command script run --file verification/scene-flow-four-stages/VerifyFourStageFlow.cs --entry VerifyFourStageFlow.Run
unity command editor.playmode stop
```

Repairing links after rebuilding a scene is available through **Over My Dead Body > Stages > Repair Scene Links** (`GameFlowInstaller.Install`). Stage paths are centralized in `GameStages.cs`.
