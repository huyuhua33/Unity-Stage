# Interactive intro stage

Open `Assets/OverMyDeadBody/Scenes/IntroDemo.unity` and press Play. Click the Game view to give it keyboard focus.

The reference is `Comp 1 (1) (1).mp4` (20 seconds, 24 fps). This prefab recreates the office zoom, dialogue typing, camera drift, closing bars, blackout, title pulse and seven-frame running character from the supplied source art. The title waits for input instead of using the movie's fixed timing. The gameplay office uses the available Scene 01 illustration; it differs from the wide office background in the movie. No soundtrack is included.

## Controls

The title page includes two independently flickering street lights, with warm bulb halos, soft light beams and matching ground illumination. Select `Presentation/Title Street Lights` to adjust `Intensity`, `Flicker Interval` (default 4.8 seconds) and bulb positions on `TitleStreetLights`. The effect appears only during the title phase, follows the prefab root, and uses procedural UI geometry without extra textures or render-pipeline dependencies. `Over My Dead Body > Update Title Street Lights` adds it to an existing generated prefab without rebuilding the demo.

- Enter / left click: reveal the current line, then advance the intro.
- Esc: skip to title. Any key / click at title: begin gameplay.
- A/D or arrows: walk. Space/W/up: jump.
- E / Enter / click near the right edge: finish and invoke On Exit.
- R: replay from the beginning.

## Drop into another scene

Drag `Prefabs/OMDB_InteractiveIntro.prefab` into the Hierarchy. Its world-space Canvas occupies 19.2 × 10.8 Unity units at root scale 1. Move, rotate or uniformly scale the prefab root to place the complete stage. An existing camera must face its front; the demo uses an orthographic camera at (0,0,-10), size 5.65. The prefab contains no camera, lighting, EventSystem, audio listener, or global time changes. Adjust Canvas sorting order for your scene.

`IntroStage` exposes On Title, On Gameplay and On Exit UnityEvents in the Inspector. Connect On Exit to your existing scene loader or enable the next scene's root. It fires once per playthrough. The prefab can coexist with additive scenes; there are no hardcoded scene names or scene searches in runtime code. Disable `keyboardControl` for additional instances or an external controller, then call `SetMove(float)` continuously (including zero on release), `Jump()`, `Advance()`, `SkipToTitle()`, `BeginGameplay()` or `Replay()`. An external UI can call the same methods.

Movement is a local, kinematic presentation controller with a floor, horizontal bounds and jump gravity. It does not use Rigidbody2D or collide with the host scene's terrain. For an existing platformer, connect On Gameplay to activate that player and hide this stage or its Controllable Runner. Tune walk speed, jump speed, gravity, ground and bounds on IntroStage. Unity's Input System package is required.

## Rebuild / export

The prefab and demo are already generated. `Over My Dead Body > Build Intro Prefab and Demo` rebuilds them from source artwork (overwriting generated prefab/demo assets). It opens the demo additively and leaves existing scenes intact. The adjacent `OMDB_InteractiveIntro.unitypackage` includes dependent artwork, font, runtime code, prefab and demo; import into a Unity 6 project with Input System and Unity UI installed.

## Verification

Verified in the connected Unity 6000.5.5f1 Editor: script compilation, prefab generation, title and gameplay camera renders, local movement/bounds after translating the root, jump/landing, replay, phase transitions and completion event. Movement verification explicitly stepped the runtime Update method because the unfocused Editor did not advance the Game view. Keyboard feel and scene-specific collision integration still require a focused Game view playthrough.
