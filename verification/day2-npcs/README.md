# NPC and Beer update · 2026-11-15

Only **Drunk** and **Amitabha Sister** were made into NPCs. The user's clarification identifies `主角/Fart` as a player ability, so no Fart NPC was created and the player ability/animation setup was left intact.

`source-verification.json` records byte-for-byte comparison of the linked Drive Beer and character PNGs with existing imports. The 25 compared originals include eight Fart frames inspected before that clarification; none were produced into NPC art. `asset-manifest.json` records only the 16 NPC output frames and shared Beer image.

Both NPCs use native Animator Controllers with eight supplied frames and source GIF timing (130 ms per frame). A common crop across each family preserves frame registration; feet use a bottom-center pivot at 64 PPU. The sister's visual rides 3.75 units right and back over 8.32 seconds and flips direction. The sister stays ambient; the Drunk now has a moving hazard trigger. Neither uses player input or solid blocking collision. Two instances are nested in the Day2 room Prefabs, retaining the map's existing camera, gameplay and user configuration.

The Drunk clip now adds a 20-second stop/start wander within local X -1.1 to +1.05. Five uneven short walks, including a backstep, have 1.2–2.6-second rests. Position easing varies walking speed; the sprite holds a rest pose during pauses while a small foot-pivot sway continues. Walking still uses the supplied eight frames at 130 ms intervals. `drunk-movement-observation.txt` records actual movement, pauses, facing, held-foot poses and sway from a complete live cycle without setting animation time or position.

Drunk contact was added using the existing Rigidbody2D/Collider2D system and shared `StageOneZone.Kind.Hazard` response. A kinematic body and 0.7 × 1.72 trigger live on the animated Visual; Fixed Animator updates keep the trigger aligned. Baseline before this change had no NPC collider; restore copies are in `before-contact/`. `drunk-contact-verification.txt` verifies that the stationary placement anchor stays safe when the actor has moved, genuine resting and walking contact each respawn once, drunkenness clears and the most recent checkpoint is restored. Temporary event logging was removed after verification.

Physics references checked: `create-2d-physics/references/legacy-2d-physics.md`, Unity 6000.5 [OnTriggerEnter2D](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/monobehaviour/ontriggerenter2d), [Rigidbody2D.bodyType](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/rigidbody2d/bodytype) and [Animator.animatePhysics](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/animator/animatephysics).

Day2's four and Day3's ten existing beer pickups now share `Assets/Art/Props/Beer.png`. Day3's visual height is preserved. Both level builders retain the shared-art choice on rebuild.

Validation in Unity 6000.5.5f1:

- `scene-audit.txt`: both NPC Prefabs and scene instances, all 209 GameObjects connected to Prefabs, moving Drunk trigger, eight frames per actor, source timing, Fart exclusion, shared sprite on all 14 Day2/Day3 pickups.
- `runtime-verification.txt`: both live native Animators show all eight frames; the bike moves and turns within its path, loops, and keeps its road baseline; no runtime errors.
- `../day2/systems-verification.txt`: rerun after integration; real beer pickup, delayed world change, safe geometry restoration, hazards, cart carry, checkpoints, completion and restart all pass without runtime errors.
- `../day2/route-verification.txt`: rerun after adding Drunk contact; waits for the moving obstacle, jumps clear, collects the beer and completes all eight rooms without teleports or god mode; no runtime errors.
- `gameplay.png`, `cyclist-gameplay.png`: native Game View screenshots with visible NPCs and shared Beer. `npc-contact-sheet.png` verifies every prepared sprite frame.
- `project-integrity.json`: 2,644 files checked, with zero GUID/meta/script-reference errors or warnings.

The sister Prefab also contains a world-space uGUI speech bubble saying `阿彌陀佛`, parented to the animated Visual so it follows the bicycle. It now repeats two seconds of speech and three seconds of silence, with 0.15-second fades, using its own Animator independently of the patrol. Only the SpriteRenderer flips; the UI text stays upright. `speech-bubble-gameplay.png` records the inspected visible appearance. Live inspection confirmed all four supported Chinese glyphs are generated, the bubble is enabled, and its positive scale remains unchanged by the NPC's facing direction. No runtime errors were reported.

`speech-timing-observation.txt` records live transitions without forcing animation time or alpha: visible at 0.00 s, hidden at 2.05 s, visible at 5.05 s, hidden at 7.00 s, visible again at 10.01 s. The Game was observed for two cycles with zero runtime errors.

Reproduce the structural check outside Play mode:

```powershell
unity command script run --file verification/day2-npcs/VerifyNpcs.cs --entry VerifyNpcs.Audit --timeout 60 --result-only
```

In Day2 Play mode, run `VerifyNpcs.Runtime` from the same file to observe actual animation and patrol. It leaves normal player input untouched.
