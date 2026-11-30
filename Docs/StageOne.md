# Stage One map and asset guide

Open `Assets/Scenes/Day1.unity` and press Play in Unity 6000.5.5f1, or use **Over My Dead Body > Stages > Stage Launcher > Play D1**. Click the Game view to give it keyboard focus. Move with A/D or the arrow keys, jump with Space/W/Up, and release and press jump again for the air jump. E drinks, K lowers drunkenness, and J uses the unlocked drunk-shadow skill. R restarts the whole stage; G toggles debug flight. The elevator exit loads Day2.

The secret tunnel uses the existing `前景通道未開／前景通道開` artwork. It stays concealed until the character touches its entrance or enters its passage, reveals immediately while the character overlaps its trigger, and hides again after the character leaves. Drinking and sobering do not control the tunnel. The permanent floor and ceiling remain in place, and the vent still collapses when stepped on. The Service Checkpoint objective explains the contact reveal. See [WorldStates.md](WorldStates.md) for the separate shared character state system.

`Duct Housing > Secret Tunnel Reveal` holds a `StageSecretTunnel` component and a BoxCollider2D trigger covering the passage, extended 0.1 units beyond each entrance so contact reveals it before the concealed blocker stops the character. The closed cover is a separate child; the trigger stays active when that cover is hidden. Respawn and restart conceal the tunnel again. Reapply the saved prefab setup with `ApplyD1Tunnel.Apply` and run `VerifyD1Tunnel.Run` from `verification/d1-secret-tunnel` through Pipeline `script run`.

Keep `Duct Cover (Closed) > SpriteRenderer` enabled in the saved scene: `StageSecretTunnel` controls the entire cover object's active state. The 2026-11-20 repair removed a scene override that disabled this renderer and exposed the passage before contact. Normal walking into the entrance, card-player visibility, exit concealment and checkpoint reset were checked in Play Mode; screenshots and the report are in `verification/tunnel-wall-reveal/`.

## Asset layout

Tunnel visibility and conversation now use independent areas. `Secret Tunnel Reveal` retains its entrance-overlap reveal and passability behavior. `Day1 Story > Tunnel Dialogue Trigger` is a separate, inset BoxCollider2D that waits for the player's complete collider to enter before requesting the conversation. Move or resize that object to adjust dialogue timing; changing it does not move the mechanism trigger. The installer preserves an existing dialogue area's authored geometry.

The document-authored arrival, glass warning, tunnel reveal and card-player escape conversations are wired in `Day1.unity`. The arrival walks 0.55 units from a slightly earlier start on the same platform, then stops before the glass and shows an exclamation. Completed lines stay read across checkpoint respawns; R restarts their progress. See [Narrative.md](Narrative.md) for source text, trigger mapping and the installation command.

| Location | Purpose |
| --- | --- |
| `Assets/Import/第一關/` | Incoming source exports. Importing files here does not automatically update the playable scene. |
| `Assets/Art/StageOne/Background/` | Current layered office artwork, including open and closed duct states and independently controlled light regions. |
| `Assets/Art/StageOne/Terrain/OfficeSurfaces.png` | Seven restored, named walkable surface sprites. Keep this atlas separate from background replacements. |
| `Assets/Art/StageOne/Objects/` | Runtime art for cartons, glass, conveyors, stairs, the moving platform, vent and chair. |
| `Assets/Art/StageOne/Reference/StageOne.png` | Complete visual layout reference; do not add this flattened picture over the interactive scene. |
| `Assets/Prefabs/StageOne/` | Reusable configured gameplay objects. |
| `Assets/Scripts/Runtime/Stages/Day1/` | Office-specific lights, tunnel and card-player behavior. Shared progress lives in `Runtime/Levels/`; triggers and platforms in `Runtime/World/`; cameras in `Runtime/Cameras/`. |

The November 14 foreground exports contain transparent holes where the office floors, pedestal and approach platforms used to be. The scene's sprite references and colliders still existed, leaving those surfaces invisible. `OfficeSurfaces.png` preserves the original artwork for Office Entry, Office Floor 02, Office Floor 03, Raised Pedestal, Office Landing, Between Walkways and Stairwell Approach. It is recovered from the project's pre-update foreground backup. The updated backgrounds and other object art remain in use.

The atlas imports at **64 pixels per unit**, without mipmaps or compression. Its seven named slices use their original 5120 × 720 source coordinates. Do not automatically reslice or replace its `.meta` file; that changes the sprite references.

`StageBreakaway` also ignores upward-moving contacts before checking for a rider. A capsule brushing a stair corner during ascent can otherwise report a top-facing normal and start the collapse before landing. Cartons and the vent still arm on a real landing, and stepping away after that does not cancel the collapse.

## Secret-tunnel card players

The two card players are one animated encounter at **(52.5, 4.375)** inside the secret tunnel. Their reusable Prefab is `Assets/Prefabs/NPCs/Tunnel Card Players.prefab`, nested under `Night Office > Gameplay Objects`. The original source frames remain in `Assets/Import/角色/打牌的人` and `打牌的人跑走`; configured runtime copies live in `Assets/Art/StageOne/Characters/TunnelCardPlayers`.

They repeat the eight card-playing frames at 180 ms per frame. When the player enters the approach area, the eight escape frames play once at 80 ms per frame, ending with the supplied disappearance frame. The default approach area extends two Unity units horizontally from the pair and only covers the tunnel's walking height, so passing above or below does not activate it. The closed duct cover hides the pair and blocks activation. Death, checkpoint respawn and R restart restore the encounter.

Select the encounter to edit `Tunnel Card Players > Proximity Center`, `Proximity Size` and frame timings; the selected-object gizmo outlines the approach area. The prefab binds to its containing `Level World State` player, or an explicit `Player` assignment. Its `Closed Tunnel Cover` reference is configured on the assembly instance. The Runner's existing `Stage One Progress > On Respawn` event calls `ResetEncounter`.

`verification/tunnel-card-players` retains the original encounter's artwork and animation verification. The current contact-driven reveal, drunkenness independence, card-player escape and reset checks are in `verification/d1-secret-tunnel/verification.txt`; use `VerifyD1Tunnel.Run` in Play mode on Day1.

## Editing the stage

The `01 - Night Office` hierarchy separates `Backgrounds`, `Terrain Sections (40 px Grid)`, `Gameplay Objects`, `Stage Flow` and the presentation-only `Jump Hints` group. Move a terrain GameObject to move its art and collision together. The 40-pixel authoring grid equals 0.625 Unity units. Select a checkpoint under `Stage Flow` to move both its trigger and spawn transform.

`Jump Hints` is the nested `Presentation/Office Jump Hints.prefab`: four looping Space keycaps positioned above the opening office gaps as in the placement reference. Labels use the existing `Assets/Fonts/Naikai/NaikaiFont-Regular.ttf`. The group has no collision or input behavior. It is saved into the Night Office assembly so instantiated stages include the hints. See [KeyHints.md](KeyHints.md) for animation, placement and verification details.

The camera now uses the same room system as Day3: four 20 × 11.25 frames, with a 0.35-second pan between neighbouring rooms and a cut on respawn. Its settings are on `Main Camera > Room Camera Controller`. See [CameraSystem.md](CameraSystem.md) for the shared camera configuration used throughout the project.

For an artwork update, copy the relevant image into its existing canonical art path while retaining that destination's `.meta`. Check that each named sprite slice still contains visible pixels: a resolved sprite reference can still render nothing if its source rectangle is transparent. Keep the flattened map as reference, since it includes objects and lighting that the scene animates separately.

## Prefabs

The Day1 scene uses connected Prefab instances for the Night Office assembly, Runner, Stage HUD, Main Camera and the shared Gameplay HUD. Day1 disables the shared Gameplay HUD instance. The stage canvas displays the completion banner, and the map retains its contextual jump hints. The Night Office assembly keeps props and terrain as nested Prefab instances that can be edited through their source assets.

| Prefab folder under `Assets/Prefabs/StageOne/` | Contents |
| --- | --- |
| `Props/` | `Rolling Swivel Chair` with its 1.6× scale, animation and moving hazard collider; `Breakaway Vent` with its grille and collapse behavior |
| `Hazards/` | `Broken Glass 120`, `200`, `920` and `1000`, including matching damage triggers; one shared `Falling Tube Light` |
| `Terrain/` | Fourteen terrain and boundary pieces, each with its authored art and collision. `Duct Housing` includes the closed cover. |
| `Flow/` | One shared `Checkpoint` and `Elevator Exit` |
| `Presentation/` | `Office Backgrounds`, `Stage HUD`, `Stage Camera` and `Office Jump Hints` |
| `Assemblies/` | `Night Office`, the complete environment with its nested props, terrain and checkpoints |
| StageOne folder itself | Existing `Carton`, `Conveyor`, `Lower Stair`, `Upper Stair`, `Falling Stair` and `Moving Platform` assets retain their original paths |

The seven glass placements use four source assets according to sprite width. All three lamps share one source; their placed positions, drop distances, player and glow bindings are instance overrides. The three checkpoints likewise share a source while retaining their own order, objective text and spawn references. Prefab asset roots are positioned at their local origin; the scene retains all original placements.

Edit a Prefab asset to update every instance that inherits that property. For a placement-specific setting, edit the scene instance. Keep scene-specific references as instance overrides: a standalone falling tube needs its Player and Backdrop Glow assigned. Duct states bind through the assembly's Level World State; leave the vent's old direct duct step/reset events empty. These connections are already configured in StageOne, including the Runner's obstacle reset events.

The original Prefab conversion preserved all 16,174 authored property values after saving and reloading, comparing object references by scene hierarchy or asset GUID rather than Unity's temporary storage IDs. Its inventory and verification results are in `verification/stage-one-prefabs/`. The later shared-world integration adds the state observer/HUD and changes the duct events and checkpoint objective as described above.

## Verification

The 2026-11-20 difficulty pass sizes the opening glass for the saved loadout's normal jump (about 1.72 units high; no free air jump). The four opening damage spans are 1.70, 1.85, 2.00 and 2.10 units wide, with their artwork scaled together. The first three carton tops are 1.875, 3.125 and 4.375; the next two remain at 5.0. Their landing widths are 1.65 / 1.65 / 1.65 / 1.40 / 1.40, and they warn for 0.55 seconds before collapsing. These are scene instance overrides. The conveyor encounter and long glass routes retain their authored geometry.

The later tunnel-spike adjustment reduces `Glass 3120`, between the two conveyors beneath the secret tunnel, from 2.40625 × 0.46875 to 1.20 × 0.234375 units. The whole object is scaled, keeping the artwork and damage aligned and its base at floor height 0.625. Normal held jumps pass in both directions with the real conveyors and damage active; reports and the before-scene backup are in `verification/tunnel-spikes/`. The tunnel's wall-contact reveal remains in place.

The final stairwell's moving platform now sits at top height 3.75 with a 2.50-unit landing width, 3-second travel legs and 0.8-second endpoint pauses. This reduces the boarding rise from the lower stair's 2.53125-unit top to 1.21875 units, within the normal jump. The saved 4.5-unit horizontal travel and the other stairs remain in place. `verification/d1-stairwell/play-verification.json` passes a continuous ascent from the final checkpoint through the moving platform and upper stairs to the elevator using normal jumps, with no air jump or ability.

`verification/level-difficulty/` contains before-scene backups, measured jump results and Play Mode checks for the four active-glass crossings plus a continuous normal-jump carton ascent to Service Landing. These targeted checks do not establish full-level completion.

The repair and verification scripts live outside Unity's import tree in `verification/stage-one-repair/`. Run these through the installed Unity Pipeline CLI from the project root:

```powershell
unity command script run --file verification/stage-one-repair/RepairStageMap.cs --entry RepairStageMap.Audit
unity command editor.playmode start
unity command script run --file verification/stage-one-repair/PlayStage.cs --entry PlayStage.Route --timeout 90
unity command editor.playmode stop
```

The route check controls the player through the existing movement and jump callbacks. It uses the saved starting point and plays through the office, carton route, vent corridor and stair ascent to the elevator, then tests restart. Run it in a fresh StageOne Play session; it temporarily takes over player input. The existing **Over My Dead Body > Stage One > Verify Feedback In Play Mode** command separately tests collapsing objects, belts and lights. Stop Play mode between these checks.

Reports and screenshots are stored in `verification/stage-one-repair/`. The pre-repair scene backup is in its `before/` folder.
