# The circuit

A way through the places that already exist, from the yard at Oxbarrow to the farm at Thornwick.
Free play stays as it is: every area, place, mode and difficulty stays open, and nothing there is locked
by playing something else. The circuit is a second way in from the title. The data and the save book are
in (`game/data/journey.jsonc`, `JourneyBook`). The title offers The circuit. A win of the open stop writes
`user://journey.json` when the round ends, and the summary offers Next. Both runs start from that screen.

Spec §9 (XP, a season, a mock store) is a different thing. The circuit gives no paint, no marker and no
edge. It only remembers how far you got.

## What a stop is

One round, in a place the game already has, on a mode, a size, a difficulty and an objective it already
offers. The bots, the clock and the pods are that difficulty's tier in `levels/areas.jsonc`. The size is
opponents when you play on your own, and players a side when you play with a side (`rules.jsonc`).
A place that has no case spots offers no retrieve, and one with no room to hold offers no hold; the stops
below are picked so the place already contains the objective.

You choose once, on the circuit's own screen: **On your own** or **With a side**. The two runs are kept
apart, so clearing a stop on your own leaves the same stop locked on the team run. Free-for-all stays in
free play. Flag is teams only, so the solo run of that stop is last one standing on the same ground.
Escort is not on the circuit. The playthrough put the VIP inside the hospital's perimeter brick, and a
stop there waits until the VIP stands clear of it.

## The ten stops

| | Stop | Area | Place | Objective | Tier | On your own | With a side |
|---|---|---|---|---|---|---|---|
| 1 | The yard | Oxbarrow Works | `yard` | Eliminate | Easy | 3 | 2 a side |
| 2 | The warehouse | Oxbarrow Works | `warehouse` | Eliminate | Easy | 4 | 2 a side |
| 3 | The case | Oxbarrow Works | `warehouse` | Retrieve | Easy | 4 | 2 a side |
| 4 | The wagons | The Rail Yard | `wagons` | Eliminate | Normal | 4 | 2 a side |
| 5 | The gantry | The Rail Yard | `engine_shed` | Hold | Normal | 6 | 3 a side |
| 6 | The chambers | The Cold Store | `store` | Eliminate | Normal | 6 | 3 a side |
| 7 | The gatehouse case | The Cold Store | `docks` | Retrieve | Normal | 6 | 3 a side |
| 8 | The theatre | The Hospital Wing | `wings` | Hold | Normal | 6 | 3 a side |
| 9 | Their flag | The Rail Yard | `whole` | Flag, or eliminate on your own | Normal | 6 | 3 a side |
| 10 | The farm | Thornwick Woods | `farm` | Eliminate | Hard | 6 | 3 a side |

The ramp is the one the menu already has. The first three stops are easy, short, and on one site, and the
first of them is the open yard with three opponents. The middle stops add a case, a room to hold, and the
normal bots. The last stop is the hard tier, on the farm, where two buggies already stand at the south gate.

Two things to settle before they become stops, found on the playthrough and in the data:

- Their flag is a flat board in a truck bed, and a player stands in that bed. Stop 9 can wait until that
  reads as a flag at a base.
- Thornwick's hold list names `signal box, upstairs`, `yard office` and `goods shed`, which are the rail
  yard's rooms. A hold at Thornwick waits until those names are rooms that exist there. Stop 10 is
  eliminate, which doesn't use them.

## Saving it

A new file, `user://journey.json`, beside `user://profile.json` and not inside it. The records stay the
records: a circuit round is a round of yours, so it still writes your best the way any round does.
A round with other people does not write the circuit, the same way it doesn't write your records.

```json
{
  "version": 1,
  "runs": {
    "solo":  { "cleared": ["yard", "warehouse"] },
    "teams": { "cleared": [] }
  }
}
```

`cleared` is the stop ids you have won, in order. The open stop is the first one missing from that list.
A win appends it, when the round ends, the same moment a record is written. A loss leaves the list as it
was, and so does quitting before the round ends. Playing a stop you have already won changes nothing.
Nothing you do locks a stop you have already cleared.

The ids are the stop ids in the table (`yard`, `warehouse`, `warehouse_case`, …), and they live in
`game/data/journey.jsonc` with the area, the place, the mode, the size, the tier and the objective. A
comment on each stop says why it is where it is. No gameplay number is hard-coded beside that file.

## The menu

The title gains **The circuit**, next to where you already pick an area. That screen shows the two runs,
then the stops in order.

- A cleared stop shows its place and offers Again.
- The open stop offers Start.
- A later stop shows its place and what you would do there, and does not start.

Start stores the stop in `GameSession` the way the level list already stores an area, a place, a mode, a
size, a tier and an objective, and adds the stop id. The briefing card is the one that already exists.
On the summary, a circuit round offers Next when you won and a stop is still to open, and Again when you
lost. Winning the last stop, on either run, shows Circuit complete: that's the last stop, Again replays
the farm, and Back returns to the list, which says the run is finished. The other run is not finished
by it. First person stays the default; third person stays the setting it already is.

On a phone the list scrolls inside the safe area, and Start stays on screen. The open stop's line is in its
row, and the same line sits with Start only while that row is scrolled off the list, so it isn't written twice
and Start still says what it starts. The list ends on a whole row, so a stop's Again isn't left cut in half
above Start. The three layouts from the playthrough are the ones to check: the notch phone (1920 × 1080), the wide
phone (2400 × 1080) and the short phone (1600 × 720).

A circuit round's briefing hides the clock, the pods and the objective line. The card is see-through, and they
were reading through its title. They come back when the round starts.

A circuit round's briefing Back returns to the circuit, and so does its pause menu (Back to the circuit).
Free play's briefing still goes back to the level list, and its pause menu still quits to the title.

## Playing it through

`--circuit-tour` plays both runs from the yard to the farm. It starts from a clear save, opens the circuit
and presses the buttons a person would: Start, Back, Again, Next. The first stop of each run is lost once,
so Again must leave that run's list alone, and the yard's briefing Back is pressed before that round starts.
Every other stop is won. The opponents leave as the round goes live, which the rules already count as a win
(putting them all out wins a case, a room and a flag too). The tour is checking the list, the cards and the
save, not a fight. Winning the farm says the circuit is complete, and the other run is still where it was
until it is played. Nothing is written to the records. The art can stay off (`--no-art`).

The three phones, headless:

```bash
godot --headless --path game res://scenes/Main.tscn -- --circuit-tour --touch --no-art --preset=low \
  --dpi=300 --screen=1600x720
godot --headless --path game res://scenes/Main.tscn -- --circuit-tour --touch --no-art --preset=low \
  --dpi=480 --screen=1920x1080 --safe-area=0,0,140,0
godot --headless --path game res://scenes/Main.tscn -- --circuit-tour --touch --no-art --preset=low \
  --dpi=400 --screen=2400x1080 --safe-area=110,0,110,50
```

Each prints `CIRCUIT TOUR SMOKE PASS`. `--circuit-shots=DIR`, drawn rather than headless, saves the list,
the yard's briefing, the loss, Next, their flag, both finishes and the finished list.

## How to build it

1. **The data and the book.** `game/data/journey.jsonc`, and a plain C# book next to `RecordBook` that
   reads it and reads `user://journey.json`. Tests, with no Godot: a stop that names an area, a place, a
   mode, a size, a tier or an objective the game doesn't have fails to load; a retrieve or a hold whose
   place contains no spot fails too; stop 2 stays locked until stop 1 is won; a loss does not append;
   winning a stop again does not move the list; the solo run and the team run don't unlock each other.
   Nothing on the menu changes in this step.
2. **The screen.** The circuit button, the list, and Next on the summary. The menu's smoke test counts
   the ten stops and checks Start sits in the safe area on the three phones. This is the slice people
   play: stop 1 starts, a win unlocks stop 2, and stop 3 stays locked.
3. **The two runs, and the flag's stand-in.** On your own, stop 9 is eliminate on the whole yard. With a
   side, it is the flag.

Step 2 is the screen, the save written when a circuit round ends, and Next on a win
(`docs/reports/circuit-screen.md`). Step 3 is both runs of stop 9: on your own it is eliminate on the
whole rail yard, and with a side it is the flag. Clearing one run does not clear the other. The pictures
are in `docs/reports/circuit-runs.md`. The farm is the last stop, eliminate on the hard tier, six
opponents on your own and three a side. A win of it finishes that run: the summary says the circuit is
complete, and there is no Next (`docs/reports/circuit-finish.md`). Free play stays open.

## Open questions

- Is "The circuit" the name, or is there another?
- A circuit round writes your records as well as the journey file. Say if it should leave the records alone.
- Their flag is stop 9: eliminate on your own, the flag with a side. Escort stays off the circuit.
