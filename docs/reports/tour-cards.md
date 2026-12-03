# The card tours finish

The playthrough ([playthrough-findings.md](playthrough-findings.md), §6) ran two scripted tours that quit at the
duel's report, with only the briefing saved.

- Cold store, free-for-all, four players, seed 20260930. You put the target out. The ball past your head and the one
  on your mask both hit a wall, so the duel waited, printed SMOKE FAIL and quit. The summary never came up.
- Hospital wing, teams, five a side, hold, the short phone, the same seed. Every opponent was indoors, the duel
  wants someone out in the open, and it quit on the first tick with "no target out in the open".

Standing clear of the cover ([starts-clear.md](starts-clear.md)) moved those starts, and on that seed both tours now
find someone and the scripted balls land. The quit was still in the duel: any later layout where the shot hits a
wall, or where everyone is indoors, would take the tour down before the cards. The tour is the thing that ends the
run.

## What it does now

The duel still prefers someone out in the open. If nobody is, it stands you in front of an opponent indoors, and
closer than six metres when the room is that small. A scripted ball whose line is blocked is fired from another
side, or from closer; an open line is the same shot as before, so the arc on the yard does not move.

`--duel-demo` still prints its report and quits. A round tour does not. If the scripted ball never puts you out, one
more is fired from just in front of the face, and the spectator view and the summary come up anyway.

## How it's checked

Both tours, headless, on seed 20260930, reach the summary and print SMOKE PASS. So does `--duel-demo`. CI runs the
two tours with the other card tours (`cards-ffa`, `cards-hospital`).
