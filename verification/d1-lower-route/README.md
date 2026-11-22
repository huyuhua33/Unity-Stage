# D1 lower conveyor route play-through

This test targets the route below the secret passage: west conveyor, West Tube, Glass 3120, east conveyor, East Tube, moving swivel chair and the stairwell checkpoint.

The final run passed continuously in the existing Play session. Starting inside the upper passage, it walked back to the breakaway vent, stood on it and dropped naturally to the lower route. It triggered each tube light, stepped back and waited for it to shatter; walked off the first conveyor and jumped the glass; then waited for the chair to move away and jumped over it from the ground after the second conveyor. It reached the stairwell checkpoint at approximately (62.78, 1.38).

Damage, lamp warnings/falls, conveyor movement, chair movement and story components stayed active. The final run used no teleport, ability, air jump, debug flight, death/respawn, scene reload or saved-scene edits. The script temporarily drove the normal input and restored player control afterward. Play Mode remains running at the stairwell checkpoint.

`verification.json` contains the successful final run and no new runtime errors. `first-chair-attempt.json` retains an earlier failed chair-jump timing attempt. `lower-route-start.png` and `lower-route-complete.png` show the route during the test.

An earlier approach from the flat ground also confirmed that the west conveyor's raised edge needs a normal jump to board. On the successful final run, the vent drop landed directly on that conveyor.

```powershell
unity command script run --file verification/d1-lower-route/TryLowerRoute.cs --entry TryLowerRoute.Run --timeout 55
```

The script expects a live D1 player near the vent, in the upper passage before its right exit, or on the ground immediately west of the first conveyor. It operates the existing gameplay session.
