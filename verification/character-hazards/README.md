# Character hazard reactions · 2026-11-15

Unity 6000.5.5f1; shared Runner Prefab and its variants. The supplied artwork is reused unchanged.

| Evidence | Result |
| --- | --- |
| `source-verification.json` | 18 imported originals (16 PNGs and both reference GIFs) compared byte for byte with connector-authenticated downloads from the two user-linked Drive folders |
| `asset-manifest.json` | 16 runtime PNGs remain byte identical to Import; 512 × 512, 100 PPU, center pivot, original frame registration; per-frame reference GIF durations recorded |
| `scene-audit.txt` | PASS: both native Animator states use all eight frames and do not loop; 0.88s electricity and 1.49s glass death; shared response on all five gameplay characters, 7 first-level glass zones, 11 Day2 electrical zones, 10 Day3 glass zones; no missing scripts or references |
| `StageOne-runtime.txt`, `Day2-runtime.txt`, `Day3-runtime.txt` | PASS: actual Collider2D contact chooses the correct state, interrupts a live skill and blocks control/grade input; all eight frames observed; exactly one checkpoint respawn, sober reset, R cancellation without a stale callback, disable/re-enable cleanup; zero runtime errors |
| `ability-architecture.txt` | PASS: all 46 existing ability architecture checks after integration |
| `contact-observation.json` | Temporary contact logs verified electricity and broken-glass causes. The logging line was removed from StageOneZone after observation |
| `contact-sheet.png` | All 16 supplied frames inspected together |
| `StageOne-reaction.png`, `Day2-reaction.png`, `Day3-reaction.png` | Actual Play-mode captures visually inspected; native injury state/HUD visible in the existing scenes |
| `project-integrity.json` | Final GUID/meta/script-reference checker; zero errors or warnings |
| `latest-character-readback.json` | Read-only confirmation that the current Day3 reference-map Runner inherits the enabled response, visual and both clips |

`before/` preserves 408 scene, Prefab, animation and script files from before this integration. `prepare_assets.py` copies the supplied PNGs without cropping, resizing or repainting. The source GIFs include unequal frame durations and a final hold; the clips preserve those values, rather than assigning one uniform frame rate to all eight poses.

The generic obstacle response remains immediate respawn; only explicit Electricity/BrokenGlass hazards invoke the new animations. The response belongs to each character; the level still owns checkpoint/reset behavior. The HUD displays the injury independently of intoxication. `Docs/CharacterHazards.md` documents authoring and the repeatable installer menu.

The Day3 scene-audit/runtime report records the authored room map present during collision verification. Its subsequently updated reference map also forwards Day3Danger glass and Day3Beam electrical contact through StageOneProgress.ReceiveHazard; the final readback confirms that its Runner inherits the same response. The reference-map layout itself is outside this focused animation verification.

The runtime fixture places feet at the glass trigger's top. Its initial version placed the body inside the floor, allowing static separation to move it away before contact in Day3; the corrected fixture passed in Day3 and StageOne. This required no gameplay collision changes. The existing EditMode architecture harness also now keeps the physics body's Transform aligned before SyncTransforms after its explicit ticks; this fixes fixture positioning without changing runtime skill rules.

Relevant skill references read: `unity-animation/SKILL.md`, `unity-csharp-scripting/SKILL.md`, `create-2d-physics/SKILL.md` and `create-2d-physics/references/legacy-2d-physics.md`. This project uses legacy Rigidbody2D/Collider2D, not the separate 2D Physics Core API. Official version-matched API references checked: [Rigidbody2D.simulated](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/rigidbody2d/simulated), [OnTriggerEnter2D](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/monobehaviour/ontriggerenter2d), [Animator.SetInteger](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/animator/setinteger).

Outside Play mode:

```powershell
unity command script run --file verification/character-hazards/VerifyCharacterHazards.cs --entry VerifyCharacterHazards.Audit --timeout 90 --result-only
```

Open StageOne, Day2 or Day3 and start a fresh Play session, wait until Editor status reports `playing`, then run:

```powershell
unity command script run --file verification/character-hazards/VerifyCharacterHazards.cs --entry VerifyCharacterHazards.Runtime --timeout 90 --result-only
unity command editor.playmode stop --result-only
```

The runtime harness temporarily takes control of the character and places it at actual checkpoint and hazard fixtures. It is a focused collision/state test, not a full continuous route run.
