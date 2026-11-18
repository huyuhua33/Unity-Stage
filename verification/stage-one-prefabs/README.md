# Stage One Prefab conversion

Created 27 Prefab assets and converted the existing StageOne objects in place, preserving object identities, placement, hierarchy, collision, animation and UnityEvent wiring. The original six gameplay Prefab assets remain at their existing paths.

- All 87 scene GameObjects belong to Prefab instances, with 49 connected instance roots including nested instances.
- All 16,174 authored property values match the pre-conversion scene after saving and reloading. Object reference comparisons use hierarchy paths and asset GUIDs; temporary Unity pointer IDs are excluded.
- All 27 new Prefab assets load at local origin zero, without missing scripts or references.
- The continuous start-to-exit traversal and restart passed after reloading the Prefab-based scene.
- Glass/fall respawn, moving-platform carry and debug-flight restart passed.
- Existing Play-mode carton, falling-stair, conveyor and light feedback checks passed.
- Project metadata validation found zero errors and zero warnings.

`created-prefabs.txt` lists the new assets, and `scene-prefab-instances.txt` maps scene objects to their sources. `before/StageOne.unity` preserves the original scene. The state snapshots and `conversion-differences.txt` record the in-place conversion check. `prefab-audit.txt` and `asset-audit.txt` record the checks after reload.

The standalone builder and audit scripts are outside Unity's asset import tree. To audit the saved scene outside Play mode:

```powershell
unity command script run --file verification/stage-one-prefabs/BuildStagePrefabs.cs --entry BuildStagePrefabs.Audit
unity command script run --file verification/stage-one-prefabs/BuildStagePrefabs.cs --entry BuildStagePrefabs.AuditAssets
```

See `Docs/StageOne.md` for the asset catalog and scene-specific bindings when reusing standalone lamps or vents.
