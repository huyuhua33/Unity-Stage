# Day2 verification · Unity 6000.5.5f1

Verified in the connected Editor on 2026-11-15. Final scene: `Assets/Scenes/Day2.unity`. Scene is saved and left outside Play mode.

| Evidence | Result |
| --- | --- |
| `scene-audit.txt` | PASS: 212 scene GameObjects after NPC, speech-bubble and shared character/world HUD integration belong to Prefab instances; no missing scripts or serialized references; eight camera frames target Runner; all eight world observers bound; 19 persistent reset callbacks; Build Profiles contains enabled Day2 |
| `systems-verification.txt` | PASS: real timed electric contact/respawn, eight-frame animation, beer auto-pickup, three-second delayed world change, occupied-road deferral with permanent lower support, jump-clear restoration, checkpoint/fall recovery, idle cart carry, completion and restart; no runtime errors |
| `route-verification.txt` | PASS: continuous start-to-exit traversal through all eight rooms using walking, jumps, air jumps and all four cart rides; seven checkpoints visited; no teleports or god mode; post-completion restart works; no runtime errors |
| `project-integrity.json` | PASS: 2,586 files checked; zero GUID/meta/script-reference errors or warnings |
| `room-1.png` … `room-8.png`, `overview.png` | Final saved scene rendered and visually inspected against the supplied street layers |
| `gameplay-hud.png` | Live Game View capture including controls, objectives and character/world status |

`VerifyDay2.cs` and `PlayDay2.cs` are verification scripts outside `Assets`, compiled in memory by Unity Pipeline. Systems checks deliberately place the character at fixtures; the route check uses normal input events throughout after R resets the level. These are automated gameplay checks; keyboard feel remains subjective.

The scene audit and systems check were rerun after the shared world-state integration. The continuous route report is from the preceding Drunk-contact update. Current cross-scene checks, screenshots and project integrity results are in `../world-states/`; the integrity count in this folder records the original Day2 build.

Reproduce from the project root with the Editor open:

```powershell
unity command script run --file verification/day2/VerifyDay2.cs --entry VerifyDay2.Audit --result-only
unity command editor.playmode start
unity command script run --file verification/day2/PlayDay2.cs --entry PlayDay2.Systems --timeout 90 --result-only
unity command script run --file verification/day2/PlayDay2.cs --entry PlayDay2.Route --timeout 240 --result-only
unity command editor.playmode stop
```

`prepare_assets.py` deterministically crops/resizes the user-imported images. `asset-manifest.json` records all 117 output PNGs and source provenance. `layout.json` is a preparation snapshot; the builder uses `Assets/Settings/Day2/Layout.json`.

Unity Console after verification: compilation failed=false, compiling=false, current errors=0, current warnings=0. Historical buffer warnings concerned existing StageOne deprecated editor APIs and the AI Toolkit account service; no Day2 runtime errors were emitted.
