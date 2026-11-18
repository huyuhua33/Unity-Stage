# Unity project structure

This project uses Unity **6000.5.5f1**. Start with [the play and editing guide](../README.md) for scene controls, [Manager / OOP architecture](Architecture.md) for ownership and responsibilities, or [CharacterAbilities.md](CharacterAbilities.md) for skill configuration and extension points.

## Where things live

| Location | Responsibility |
| --- | --- |
| `Assets/Scenes/` | Playable scenes: `Opening`, `Day1`, `Day2`, `Day3`, `JumpPractice`, `IntroDemo`, and `SkillSandbox` |
| `Assets/Prefabs/` | Reusable authored objects, including `Runner`, stage objects, and ability variants/FX |
| `Assets/Prefabs/NPCs/`, `Assets/Animation/NPCs/` | Drunk moving contact obstacle and Amitabha Sister street character with source sprite animation; player Fart art is kept separate |
| `Assets/Art/Props/Beer.png` | Shared pickup image for Day2 and later stages; used by existing Day2/Day3 pickup Prefabs |
| `Assets/Settings/` | Input Actions and project configuration; `CharacterAbilities/` contains loadouts, actions, mechanics, and FX profiles |
| `Assets/Scripts/Runtime/Characters/` | Shared input, movement, animation and hazard response; `Abilities/` contains definitions/state and `Effects/` owns each actor's FX |
| `Assets/Scripts/Runtime/Levels/` | Shared `LevelProgressController`: checkpoints, restart, injury handoff and completion |
| `Assets/Scripts/Runtime/World/` | Shared platforms, pickups, `LevelTrigger`, and world-state terrain binding |
| `Assets/Scripts/Runtime/Cameras/` | Shared `RoomCameraController` and `ILevelBounds` contract |
| `Assets/Scripts/Runtime/Flow/` | Scene loading and stage identifiers |
| `Assets/Scripts/Runtime/Presentation/` | Shared HUD, viewport frame and sprite animation |
| `Assets/Scripts/Runtime/Debug/` | Stage shortcuts and the per-character debug-flight session |
| `Assets/Scripts/Runtime/Stages/` | Opening, Day1, Day2, Day3, practice and sandbox-specific behavior |
| `Assets/Scripts/Runtime/Compatibility/` | Retained legacy camera adapters and retired Day2 HUD component |
| `Assets/Scripts/Editor/` | `Abilities/`, `Characters/`, `Stages/` authoring tools and `Verification/` commands |
| `Assets/Scripts/Editor/Stages/Day3Importer.cs` | Imports the Web room layout into Unity assets |
| `Assets/Art/`, `Assets/Audio/`, `Assets/Animation/`, `Assets/Shaders/` | Visual, sound, animation, and rendering assets |
| `Assets/Plugins/` | Imported dependencies; keep their code and conventions separate from game code |
| `Docs/` | Design and maintenance guides |
| `_Reference/` | Source/reference material outside Unity's asset import tree |
| `verification/` | Verification reports and rendered evidence outside Unity's asset import tree |

`Library`, `Temp`, `Logs`, generated solution/project files, and build output are local artifacts. Use `Assets`, `Packages`, and `ProjectSettings` as the project source.

## How the runtime fits together

`Opening` uses `IntroStage` for presentation. Its **On Gameplay** event calls `SceneFlowManager.LoadGameplay`; the destination is an Inspector setting and must be enabled in Build Profiles.

The playable sequence is `Opening` → `Day1` → `Day2` → `Day3`, with each scene loaded separately. The intro plays automatically and its title waits for any key or a click before loading Day1. Day1's elevator and Day2's street exit call `LevelProgressController.Complete()`, whose **On Completed** event invokes the scene-local `SceneFlowManager.LoadGameplay`. Day3 retains its completion banner. Loading requests share a guard, so title input and a debug stage shortcut cannot start competing loads.

**Over My Dead Body > Stages > Stage Launcher** provides Play and Open buttons for all four stages. Normal Editor Play starts at the intro by default; the launcher's toggle can restore playing the current edit scene. A direct Play button temporarily selects that stage, and the default is restored when Play mode ends. F1–F4 jump to Intro/Day1/Day2/Day3 in the Editor and development builds. `GameStages.cs` holds stage paths; **Repair Scene Links** reconnects the three transitions and orders enabled build scenes after a scene rebuild.

All scene cameras use `RoomCameraController`, the shared version of Day3's room camera. Room frames and targets are scene configuration; transition, framing and bounds logic live in one component. See [CameraSystem.md](CameraSystem.md) for the scene layout and authoring API.

On a Runner, the shared input path is:

```text
InputSystem_Actions → PlayerInput → PlatformerInput
                                    ├─ movement/jump → PlatformerMotor → Rigidbody2D
                                    ├─ action names → CharacterAbilityController
                                    └─ restart/debug actions → the current room/stage manager
```

`PlatformerMotor` owns normal physical movement. A skill temporarily acquires motion through `TryAcquireMotion` and releases it on completion or interruption. Keep that ownership path when adding movement abilities so two systems cannot drive the character simultaneously.

`CharacterAbilityController` owns the character's granted skills, live mechanic instances, active skill, and published grade/world state. ScriptableObject definitions contain configuration; their `SkillExecution` and `CharacterMechanic` instances contain each character's timers and mutable state.

`DrunkGradeMechanicDefinition` validates grade changes. `DelayedWorldMechanicDefinition` listens for them and commits the world grade after its configured delay. `WorldStageObject` observes the world grade and can defer occupied geometry. `DrunkStatusManager` exposes this same state to UI and UnityEvents; it delegates changes through the controller.

`CharacterAbilityFx` consumes events from the controller and uses `AbilityFxProfile` and `AbilityFxPool` for presentation. Add a cue in the profile when an existing effect is sufficient; keep rendering details in the FX layer.

Stage-specific progress and hazards live beside their stage scripts. `LevelWorldState` binds map variants to the same character authority; `CharacterStateHud` presents actor/world state and skill unlocks. StageOne's duct, Day2's roads/bridge and Day3's authored variable layers share this path. See [WorldStates.md](WorldStates.md) for scene configuration and safe terrain changes.

`LevelProgressController` composes a plain C# `CharacterDebugFlight` session. The session owns flight movement, collision-safe exit and temporary physics control; the level controller owns permission, checkpoint/restart decisions and objective text. Existing serialized flight parameters remain on the level controller to preserve scene configuration.

Day3 supplies `Day3Loadout`, `Day3BodySkillDefinition` and `Day3LoopMechanicDefinition`. Its one-grade body placement/recall and queued world transitions are distinct from the normal multi-grade shadow sequence and pending-change lock. See [Day3.md](Day3.md) before changing the shared character rules.

The 2026-11-16 organization preserves script GUIDs, namespaces, serialized field names and the `Assembly-CSharp` identity. `StageOneProgress`, `StageOneZone` and `Day3Shuttle` became `LevelProgressController`, `LevelTrigger` and `ShuttlePlatform2D`, with `MovedFrom` metadata. Current builders and verification helpers use the new names. Earlier `verification/**/before/` snapshots retain their original paths and names.

Game-owned assembly definitions are deferred: DOTween's C# integration modules currently compile in Unity's predefined plugin assembly. A later assembly migration must account for those modules and persistent UnityEvent assembly names together.

## Readability conventions

- Match the existing `OverMyDeadBody` namespace and use `OverMyDeadBody.Abilities` or `OverMyDeadBody.Editor` for those systems. Give attachable components and asset definitions matching file/type names.
- Keep each component focused on one responsibility. Add shared abstractions when multiple systems actually need them; use an existing component or definition extension point first.
- Use four spaces, opening braces on their own line, and one statement per line. Keep simple property accessors and forwarding methods concise. The root `.editorconfig` applies these formatting preferences to `Assets/Scripts`.
- Group serialized configuration, runtime state, public properties/events, lifecycle methods, and related operations so a reader can find each quickly. Use early returns for invalid requests and visible blocks for cleanup or exception handling.
- Expose designer parameters with `[SerializeField] private` and useful Inspector labels/tooltips. Describe units or constraints where they affect authoring.
- Cache required components during initialization. Subscribe in `OnEnable` and unsubscribe in `OnDisable`; release active executions and temporary motion ownership when interrupted.
- Keep gameplay changes in the current input and physics paths. Input bindings belong in Input Actions; physical advancement belongs in the existing fixed-step motor/skill tick.
- Explain ordering, ownership, or lifecycle constraints in comments. Prefer clear names and methods for ordinary operations.

## Making changes safely

Keep an asset and its `.meta` together when moving or renaming it. Preserve GUIDs and serialized field names; if a field must be renamed, migrate its serialized name so existing scenes and Prefabs retain their values. Use Unity's asset tools for scene/Prefab changes and check references after import.

For an ability change, run **Over My Dead Body > Abilities > Verify Runtime Architecture** outside Play mode. It creates an isolated temporary scene and restores the previous scene. To check actual E/J input, world timing, and cancellation, enter `SkillSandbox` Play mode and run **Verify Input In Play Mode**. That command temporarily controls the sandbox character.

For command-line architecture checks with the installed Unity CLI, run from the project root:

```powershell
unity run . --timeout 300 -- -nographics -executeMethod OverMyDeadBody.Editor.CharacterAbilityVerification.RunBatch
```

The batch entry point opens the saved sandbox before running the same architecture checks and prints the results to the Editor log. It only runs in batch mode; the menu command continues to preserve interactive scene setup. This check does not exercise keyboard feel or rendered FX.

For office feedback changes, the existing **Stage One > Verify Feedback In Play Mode** command exercises the first-stage objects. Run the verification relevant to the change, check the Console, and record any checks that could not run.
