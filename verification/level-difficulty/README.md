# D1 / D2 jump difficulty, 2026-11-20

Required opening jumps now fit the saved no-air-jump loadouts. Hold Space for the full jump; releasing it early intentionally cuts the height.

- D1: four opening glass spans are 1.70 / 1.85 / 2.00 / 2.10 units wide. The five active cartons have wider landings, the initial ascent starts lower, and collapse warning is 0.55 seconds.
- D2: Training Wire / Raised Short Wire / East Street Wire damage widths are 2.00 / 2.10 / 2.15. Whole-obstacle scaling keeps the sprites and triggers aligned. `Day2Builder.PlaceHazard` retains the sizes on rebuild.
- Long glass, conveyors, carts, world-state routes, movement and ability settings retain their authored behavior. An exploratory tunnel-glass change was restored before final validation.

`before/` contains both scenes as they were before this task's geometry edits, including the user's existing edits. `before-audit.json` records the original measurements. `changes.json` lists the final adjustments. `Day1-jump.json` and `Day2-jump.json` record normal jump measurements in the actual loadouts (about 1.72 units of rise and 3.9 units of level-ground travel).

`Day1-verification.json` checks the four opening glass crossings individually and the carton ascent continuously from the office to Service Landing. `Day2-verification.json` checks the three short-wire jumps with damage continuously enabled. The checks use the normal motor and input, without an air jump or ability. They place the player before independent obstacle tests and suppress dialogue during those tests, so they do not prove full-level completion or dialogue flow.

Run the checks in fresh temporary Play sessions, then stop Play Mode to restore normal scene and dialogue state:

```powershell
unity command script run --file verification/level-difficulty/InspectDifficulty.cs --entry InspectDifficulty.Audit
unity command script run --file verification/level-difficulty/ApplyDifficulty.cs --entry ApplyDifficulty.Apply
unity command script eval 'OverMyDeadBody.Editor.StagePlayMode.Play(OverMyDeadBody.GameStage.Day1);'
unity command script run --file verification/level-difficulty/VerifyDifficulty.cs --entry VerifyDifficulty.Day1 --timeout 40
unity command editor.playmode stop
unity command script eval 'OverMyDeadBody.Editor.StagePlayMode.Play(OverMyDeadBody.GameStage.Day2);'
unity command script run --file verification/level-difficulty/VerifyDifficulty.cs --entry VerifyDifficulty.Day2 --timeout 40
unity command editor.playmode stop
unity command script run --file verification/level-difficulty/FinishDifficulty.cs --entry FinishDifficulty.VerifyBuilder
```

The builder check places only the three short wires in a temporary preview scene; it does not rebuild or overwrite Day2. Screenshots show the final opening glass, carton route, and D2 training platform. Unity was returned to Day1 in Edit Mode after verification.
