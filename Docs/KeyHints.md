# Animated map key hints

The keycaps use the game's muted indigo socket, warm ivory face, amber pressed edge, painted pixel texture, and Naikai font. They continuously press and release, with the glyph moving with the face. No input or click handler is required.

Drag a world prefab from `Assets/Prefabs/Presentation/KeyHints/` directly into a 2D map:

- `Key Hint Left`, `Right`, `Up`, `Down`: arrow keys.
- `Key Hint Jump`: Space.
- `Key Hint Drink`, `Sober`, `Skill`, `Restart`: E, K, J, R.

Each prefab contains a world-space Canvas, initially 0.8 world units across with sorting order 40. Position the root above the relevant platform or object. Change the child `Animated Key/Glyph` Text to relabel it; use a prefab variant for another key. Adjust root scale to change map size. The generated art is unlit so the hint remains readable in dark rooms.

`UI Key Hint.prefab` is the same animation without its own Canvas; place it under an existing HUD Canvas at 128 x 128 reference pixels and edit `Glyph`. All graphics have raycast targeting disabled.

Day2's first-drink tutorial reuses this linked UI prefab under `Day2 Story > Dialogue Canvas > Safe Area > First Drink Prompt > Key Press`. The sprite loops its press/release animation while waiting for K; its glyph follows the actor's current input binding. The key row appears only at the input prompt and hides when the player presses the key or the tutorial ends.

The Animator uses unscaled time and loops automatically in Play mode. `Assets/Animation/KeyHints/KeyPressLoop.anim` contains the four sprite phases and synchronized glyph positions. The loop lasts about 0.8 seconds: raised pause, half press, pressed pause, release. Adjust Animator speed for another tempo.

The 128 x 128 transparent frame PNGs and 2 x 2 sheet are in `Assets/Art/UI/KeyHints/`. Source generation, exact prompt, cleanup metadata, transparent GIF, and labeled preview GIF are in `_Reference/UI/KeyPressHint/`.

`Day1.unity` inherits four looping Space jump hints from `Night Office.prefab` under `01 - Night Office > Jump Hints`. Their positions match the supplied office screenshot. The group is a nested `Assets/Prefabs/StageOne/Presentation/Office Jump Hints.prefab`, containing four linked `Key Hint Jump` instances. It uses `Assets/Fonts/Naikai/NaikaiFont-Regular.ttf`, matching the stage labels, at 25 reference pixels. Edit an individual hint's Transform in the group prefab to adjust placement. The group contains presentation only; terrain, hazards, checkpoints, and gameplay components are unchanged.

Verified in Unity 6000.5.5f1: native asset import, font and sprite references, loop flag, two Animator playback cycles, glyph alignment, and isolated preview rendering. Sprite cleanup passed strict edge, empty-frame, and clipping checks. Reports and repeatable build/export scripts are in `verification/key-press-hints/`. The active Day2 scene remained open, outside Play mode.

D1 placement was first saved at the original cube marker locations; that historical report and backup are in `verification/key-press-hints/d1/`. The final integration lives in the stage assembly, with no Cube wrapper objects. Its preserved live-scene snapshot, assembly backup, before/after map comparison, loop checks, and four camera renders are in `verification/key-press-hints/d1-stage-integration/`. All existing map settings compared equal. D1 is saved and left open outside Play mode.

To recreate the native assets after processing the art:

```powershell
unity command script run --file verification/key-press-hints/BuildKeyPressHints.cs --entry BuildKeyPressHints.Build
unity command script run --file verification/key-press-hints/BuildKeyPressHints.cs --entry BuildKeyPressHints.RenderPreview
python verification/key-press-hints/export_preview.py
```

To recreate or verify the D1 stage integration while D1 is open outside Play mode:

```powershell
unity command script run --file verification/key-press-hints/IntegrateD1JumpHints.cs --entry IntegrateD1JumpHints.Inspect
unity command script run --file verification/key-press-hints/IntegrateD1JumpHints.cs --entry IntegrateD1JumpHints.Apply
```
