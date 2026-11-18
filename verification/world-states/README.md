# Shared sober/drunk world verification · 2026-11-15

Verified in the connected Unity 6000.5.5f1 Editor. Day2 is saved and left outside Play mode. The user confirmed that StageOne should use the existing `前景通道未開／前景通道開` images as its sober/drunk versions. No separate first-level changed-map source was substituted.

| Evidence | Result |
| --- | --- |
| `scene-audit.txt` | PASS: one shared actor and status HUD per gameplay scene; terrain observers bind to that scene's actor; no missing scripts or serialized object references; StageOne and Day2 objects remain connected Prefab instances |
| `StageOne-runtime.txt` | PASS: immediate actor/skill change, three-second world delay, actual collision change, safe duct closing while occupied, grades 2/3 execute, respawn cancels skills and resets actor/world |
| `Day2-runtime.txt` | PASS: eight terrain observers, immediate actor/skill change, delayed physical terrain change, grade 2 execution and respawn reset; existing maximum grade 2 retained |
| `Day3-runtime.txt` | PASS: existing authored sober/drunk layers follow the same delayed authority and change physical collision; grades 2/3 execute and reset |
| `JumpPractice-runtime.txt`, `SkillSandbox-runtime.txt` | PASS: shared state, input, skill restrictions, configured tiers and reset. JumpPractice has zero authored alternate-terrain observers; its generic report wording about terrain means the shared world-state transition, not additional map art |
| `../stage-one-repair/route-verification.txt` | PASS: continuous office-to-elevator traversal, drinks at the service checkpoint, waits for the duct world change, crosses the collapsing vent and completes/restarts the stage. Its historical phrase “vent opens the duct” refers to crossing the already opened drunk-state duct |
| `../day2/systems-verification.txt` | PASS rerun after integration: beer pickup, delayed world, safe occupied-road restoration, timed electricity, cart carry, checkpoint/fall recovery and completion/restart |
| `StageOne-sober.png`, `StageOne-drunk.png` | Native Game View captures inspected: closed/open duct and shared actor/world/skill HUD |
| `Day2-sober.png`, `Day2-drunk.png` | Native Game View captures inspected: raised/lowered road and settled shared state |
| `project-integrity.json` | Final GUID/meta/script-reference check |

All five runtime reports record zero runtime errors. The original `CharacterAbilityVerification.Run()` also passed all 46 architecture checks after the controller changes, including grade gating, per-actor isolation, delayed world state, lifecycle cleanup, safe materialization and manager rebinding. Final scene/HUD structure was audited again after the UI wording and checkpoint objective were saved.

`before/` contains 269 files copied before this integration. The five `*-baseline.json` files and `baseline-summary.json` record the initial scene state. The `stage1-source-*.png` and difference image document inspection of the existing source layers. Captures were copied out of `Assets` and their temporary imported assets removed through AssetDatabase.

The shared HUD says `已解鎖` for drunk-shadow grade eligibility; actual execution also checks physical clearance, airborne use and motion ownership. Each character owns runtime state; shared loadout/skill ScriptableObjects remain configuration. JumpPractice intentionally receives no invented alternate map.

Reproduce a structural audit outside Play mode:

```powershell
unity command script run --file verification/world-states/VerifySharedWorld.cs --entry VerifySharedWorld.Audit --result-only
```

For each gameplay scene (`StageOne`, `Day2`, `Day3`, `JumpPractice`, `SkillSandbox`), open it outside Play mode, start a fresh Play session, and run:

```powershell
unity command script run --file verification/world-states/VerifySharedWorld.cs --entry VerifySharedWorld.Runtime --timeout 90 --result-only
unity command editor.playmode stop --result-only
```

The runtime harness temporarily drives normal input events and places the actor at terrain fixtures; it is not a continuous route check. The separate first-level route harness uses normal movement without teleports. See `Docs/WorldStates.md` for setup and design details.
