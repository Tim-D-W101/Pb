# Starts off the wall, and the flag beside them

Two pictures in the playthrough ([playthrough-findings.md](playthrough-findings.md)) came from the same place.
A cover point stands a body's width from the wall it hides behind, and a start dealt from one stood on that
point. A teammate started there faces the way you face, so at the hospital's east breach they stood nose to
the perimeter brick. A flag's base was that start exactly, so on the rail yard it stood in a wagon's bed, with
the player who starts there standing in it too.

![Before: Lark and Ferret in the brick](playthrough-findings/escort-wall.jpg)

![Before: their flag in the truck](playthrough-findings/flag-truck.jpg)

## Where a start stands now

`rules.jsonc` → `spawning.coverStandOff_m` is 0.6. A start dealt from a cover point stands that far further
out from the face, on the nearest place of the bots' grid that is still on the same ground, inside the place
being played, with floor under it and a clear walk back to the point. Half of that, then a quarter, if that's
all the room there is; the point itself if even that won't fit. Named opponent spawns are unchanged.

Over 25 seeds of solo and teams, on each of the four built compounds, more than nine starts in ten moved out,
and a body fits at every one of them.

The same seed as the playthrough (the hospital, teams, three a side, in at the east breach) now has Lark and
Ferret standing on the ground in front of the brick, names over their heads.

![After: the VIP and a teammate in front of the wall](starts-clear/escort-clear.jpg)

## Where a flag stands now

`rules.jsonc` → `objectives.flag` adds `baseStandOff_m` (2.0) and `baseClearance_m` (0.7). The base is still
dealt from the start nearest the middle of that side's starts, and it still has to be inside the capture
radius of that start. It stands the stand-off away from it: beside whoever starts there, on the side the rest
of that side is, then the other side, then behind them, and in front of them last (a flag two metres in front
of your eyes is all you'd see of the start). The spot needs floor, the clearance all round, nobody standing
on it, and a clear walk from the start. Nearer than the stand-off, then with only a body's room, if that's
all there is. On the start itself if nowhere has even that.

On the same seed, their flag stands on the shed floor, the ring round it, with a clear place to stand and
look at it. The wagon is still in the shed. The flag is not in it.

![After: their flag on the shed floor](starts-clear/flag-floor.jpg)

Across the four compounds, two, three and five a side, twenty seeds each: every flag but two stood off its
start, and fewer than one in ten had only a body's room. The two that stayed put had nowhere beside them
with even that.

## How it's checked

`StartClearanceTests` fails the build if a cover start moves nearer its wall, off to one side of it, or into
a gap a body doesn't fit, and if fewer than nine in ten move out. It also walks the hospital's east wall and
fails if a teammate who starts there is within 0.7 m of the brick. The flag test fails if a base is further
than the stand-off from its own side, if someone starts on it, or if it has less than a body's room.

`--objective-demo` for the flag and the escort now prints `SMOKE PASS`, and `SMOKE FAIL` if there is nowhere
within 4.5 m to stand with a clear view of the flag or the VIP. CI runs both headless (`objective-flag`,
`objective-escort` in `tools/ci/smoke-test.sh`). Both passed headless, and both were filmed under lavapipe.

`dotnet test`: 597 sim tests and 73 net tests passed.

Setting either distance to 0 puts the starts and the flags back where they were, and the new tests fail.
