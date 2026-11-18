# D2 reference layout · 2026-11-16

Updated `Assets/Scenes/Day2.unity` and its eight room Prefabs to match the supplied 10240 × 720 street image's ten beer pickups and two NPC anchors. Existing platforms and street geometry already followed the image. The four cart ferries, player, and cycling speech bubble remain functional.

The authored positions live in `Assets/Settings/Day2/Layout.json` under `beers` and `npcs`. Coordinates use image pixels from the bottom-left origin at 64 PPU. The beer Prefab scale is 58 / 64, matching the reference's displayed sprite size. NPC roots retain their original scale and foot height. Room builders read the positions; asset preparation preserves the authored fields.

- `scene-audit.txt`: PASS for all twelve placements and room parents, ten pickups, twenty-five reset callbacks, connected placement Prefabs, missing-script/reference checks, eleven electric hazards, four carts, and eight camera rooms.
- `runtime-verification.txt`: PASS for actual physics pickup and grade increase at all ten positions, complete pickup restoration on respawn, the moved Drunk's contact and checkpoint 5 recovery, and the final-room cyclist's native animation and road-bounded patrol. No runtime errors during the check.
- `after-layout.png`, `after-1.png` … `after-4.png`, `overview.jpg`: actual Unity camera renders inspected against the supplied reference.
- `before/` and `before-layout.png`: pre-change scene, room Prefabs, layout, builders, docs and preparation script.
- `current-live.unity`: recoverable scene copy made after the interrupted verification session, before the final save.

Runtime checks use fixture placements to test the actual colliders. They do not constitute a new continuous start-to-exit route verification.

Re-run the saved-scene audit outside Play mode:

```powershell
unity command script run --project-path 'D:/Workspace/Unity Stage' --result-only --file verification/day2-reference/ReferenceLayout.cs --entry ReferenceLayout.Audit
```

For the runtime check, start D2 with **Over My Dead Body > Stages > Play D2**, then run:

```powershell
unity command script run --project-path 'D:/Workspace/Unity Stage' --timeout 60 --result-only --file verification/day2-reference/RuntimeCheck.cs --entry RuntimeCheck.Run
```

`ReferenceLayout.Apply` is the one-time migration helper; it moves existing complete nested Prefab instances between rooms, adds the six missing pickups, and rebinds pickup reset callbacks without regenerating unrelated level content.
