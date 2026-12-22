# Phase 8 report — A brighter, more detailed Pb, men only, and the front line

The plan is [phase-8.md](../phase-8.md); the design is
[architecture.md §21](../architecture.md#21-phase-8-a-brighter-more-detailed-pb-men-only-and-the-front-line). Everything
below is one pull request, [Tim-D-W101/Pb#54](https://github.com/Tim-D-W101/Pb/pull/54). Nothing was paid for: the new
photos and models are public domain (Poly Haven and ambientCG, CC0), and the rest is made in code or Blender by scripts in
this repository.

| You asked for | What you got |
|---|---|
| More bright, more clear | A clear blue sky and sunlight, a light of its own for each place, lighter rooms |
| Better grass, walls, buildings, vehicles | All four made again, and the trees, the props and the far country with them |
| A team mode with barriers, so many paintballs, and going back when you're hit | **Front line**, on a new inflatable field and three of the places the game had |
| Men only | Three men; the woman and her two voices are gone |
| Improve whatever you can | A quicker way into the next round, a speed test, "New best", hands that hold the marker, slides and jumps |

## Front line, the new mode

Two sides of two to five. Everyone starts behind their own barrier with a set number of paintballs: **50, 100 or 200**,
picked in the menu.

- **Move up, cover to cover.** Get someone behind the other side's barrier and hold it for 3 seconds, with none of them
  there to stop you, for a **point**. First to **3 points** wins. After 10 minutes it's whoever has more points.
- **Hit, you go back.** After 3 seconds you're behind your own barrier again, with a full load. Paint can't touch you for 3
  more seconds, until you fire or cross the barrier.
- **Run low and you walk back** behind your barrier to be filled up.
- **Bots play it properly:** they go up by lanes, some hold back at first, they break off fights that settle nothing, go back
  to fill up, and turn round for whoever has got behind their barrier.
- **Where:** the new Sports Ground (two layouts), Oxbarrow Works' yard, the Rail Yard and Thornwick Woods' farm. The Sports
  Ground opens on it in the menu.
- **On your own with bots or with others:** the lobby and the dedicated server have it, with the number of balls.

**One rule was added that you didn't ask for.** With five a side on the small field, two sides of bots could hold each other
off for the whole ten minutes. So the longer nobody scores, the longer you're out: a second more for every 30 seconds, up to
10. A point puts it back to 3. With it, all 40 test matches on every map ended with a winner, most in two to ten minutes. The
numbers are `frontLine` in `rules.jsonc`.

## The new field

The **Sports Ground** is a club's 36 × 45 m field of sewn inflatable bunkers, orange at one end and blue at the other, with
mown grass, painted lines, nets, banners, floodlights and a scoreboard. It began as the field in pull request 9.

![The Sports Ground on a PC](phase-8/sports-ground.jpg)

![The same field as a phone draws it](phase-8/sports-ground-phone.jpg)

## Brighter and clearer

Every place shared one grey late afternoon. Each now has a clear sky and its own light, and rooms are light enough to see
into.

![Before and now: the light](phase-8/light.jpg)

## Grass, trees and ground

- **Real blades of grass** round you, thick at your feet, moving in the wind and pushed aside by whoever walks through,
  with daisies, dandelions, ferns and nettles. Nothing is tall enough to hide in, since the bots see through it.
- **Trees with crowns of leaves**, bark with moss, hedges with leaves, and hills and fields beyond the bounds.
- **Photographed ground** (grass, leaf floor, mud, dirt) that doesn't show its repeat, with ragged edges where one meets
  another.

![Before and now: the woods](phase-8/woods.jpg)

## Buildings, props and vehicles

- **Buildings:** photographed paint, brick, cladding, tiles and slates; pitched roofs over eleven of them; sills, door
  surrounds, gutters, vents and cooling units; clean painted rooms where there was brown murk.
- **Props:** containers with ribs and barred doors, boxes on racking, yellow skips full of rubble, and most of the rest.
- **Vehicles:** ten standing ones (wagons, a shunter, a lorry and its trailer, an ambulance, a forklift, a burnt-out car)
  and **the buggy**, a proper two-seat side-by-side with lamps that light, suspension that moves and your hands on its wheel.
- **Paint breaks where it did:** every new shape fills the solid that was there.

![Before and now: the Rail Yard](phase-8/rail-yard.jpg)

![Before and now: the hospital](phase-8/hospital.jpg)

![The old buggy and the new one](phase-8/buggy.jpg)

Every place, from the spots the menu's pictures are taken at (the menu shows the new ones):

![Before and now: every place](phase-8/places.jpg)

## The players

- **Three men**, in clothes that show their side: the jersey, the headgear, the armband and the marker's loader are all in
  the side's colour, so you can tell friend from foe at a glance.
- **Hands that hold the marker**, wherever it's aimed, and new moves for sliding, jumping and landing.
- **First person:** modelled gloves and sleeves in your side's colour, and a marker with some weight to it. None of it moves
  your aim, and the head bob setting turns it down.

![The players](phase-8/players.jpg)

## Quicker, and easier to trust

- **Once you're out, any key or tap** goes straight on. **Retry** goes straight into the round, with no briefing.
- **"New best"** on the summary when a round beats your record there.
- **New players start in a smaller part** of each big area. The whole of it is there to choose.
- **The title screen says which build you have.** A PC and a phone with the same line have the same game.
- **A speed test** (title screen, and Settings, Video): about a minute, then what your PC or phone manages and one button
  for the settings that would suit it better. Nothing is sent anywhere.
- **`Play.bat` only gets finished work now.** An open pull request has a preview of its own instead.

## How to run it

The pull request's **preview** release on GitHub has the Windows zip and the Android app, ready to play. From the source:

```bash
godot --path game                                                            # the menu; Sports Ground, Front line
godot --path game res://scenes/Level.tscn -- --level=sports_ground --mode=frontline --size=4 --balls=100
godot --path game res://scenes/Level.tscn -- --line-up --mode=ffa --size=8   # the players, near and far
godot --path game res://scenes/Level.tscn -- --hands-demo                    # your own hands, move by move
```

## What was checked

On the final code, on the build machine (which has no graphics card):

- **839 tests** of the rules, the ballistics, the bots, the data and the network code: all pass.
- **80 scripted runs of the game**: all pass. They play whole rounds in every mode and place, work every menu and card at
  three phone shapes, and drive the new parts: a front line on each of its fields and by touch, the pause while you're sent
  back, the speed test, the hands, the ladders.
- **Networked rounds**: a server and five players at 100 ms, two of them cheating, played five rounds, the last a front
  line. Every copy ended with the
  server's result, and both cheats were caught.
- **A phone's budget** (850 draw calls and 750,000 triangles a frame, counted at the busy end; 6 ms of the game's own work):

  | | Draw calls | Triangles | The game's work |
  |---|---|---|---|
  | Driving the buggy through the woods | 667 | 636,000 | 2.5 ms |
  | A 4 v 4 team round in the woods | 728 | 674,000 | 3.8 ms |
  | A 4 v 4 front line on the farm | 738 | 717,000 | 2.5 ms |

  The farm was over it at first (948 and 912,000). The players' shadows were the biggest part, so on a phone they're cast by
  plainer shapes now, and CI holds the farm to the budget from here on.
- **Graphics memory** on a PC, in the hospital on Medium: 702 MB. It was 1,114 MB until the engine's store for reflections
  was cut to the size the game uses.
- **40 front lines between bots**, while the mode was being tuned: every one had a winner, in 2 to 10 minutes.
- **An independent review of all the code** found 16 faults, all put right. The worst: a match
  that ended while you were sent back never showed its summary.

## Known issues, and what only you can tell

- **Frame rates.** There's no graphics card here, so nobody has seen this build at full speed. The speed test is there for
  that: run it on your PC and your phone and send me what its card says. If either is slow, a lower preset in Settings,
  Video is the quick answer, and the numbers will say what to cut.
- **How the front line feels against people** rather than bots: 3 seconds out, 3 to hold, 100 balls. Each is a number in
  `rules.jsonc`.
- **The third man's voices** are the second man's own takes, made higher in code. They pass, but a listener may tell.

## What's next

From the plan, for you to pick from: **smarter bots** and leaning by touch (step 5), **a menu that looks like a game** and
teaches a new player (step 7), and **your own kit** (step 8).
