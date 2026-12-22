# Pb (working title)

An original first-person tactical paintball game: physically simulated paintballs and one-hit
eliminations, played through abandoned industrial compounds you explore and clear, with up to
ten players a round. Built with Godot 4.7 (.NET / C#).

## Play it

**On Windows:** download `Pb-windows.zip` from a [numbered release](https://github.com/Tim-D-W101/Pb/releases), or
the [latest test build](https://github.com/Tim-D-W101/Pb/releases/download/test-build/Pb-windows.zip) (rebuilt on
every change to the main version). Unzip it anywhere and double-click **`Play.bat`**: no Godot or .NET needed, and `Play.bat` keeps the game
up to date. If Windows says it protected your PC, click **More info**, then **Run anyway** (the game isn't signed).

**On Android:** download [Pb.apk](https://github.com/Tim-D-W101/Pb/releases/download/test-build/Pb.apk) from the same
place as the Windows game (only the same build can play together) and install it on the phone: [how](docs/android.md). It's for 64-bit ARM phones with Android 7.0 or later, and plays by touch
(a stick under your left thumb, drag to look, buttons by your right) or with a game pad.

In the menu, choose **Play**, then pick an area and a mode, how many play and a difficulty, and **Start**. Thornwick
Woods is the big one, with buggies. **Play with others** hosts a game or joins one ([hosting](docs/hosting.md)).

The main keys:

| Key | Does |
|---|---|
| WASD and the mouse | Move and look |
| Left click | Fire |
| F | Doors, ladders and buggies |
| Esc | Pause |

The rest are under [Controls](#controls) and in the zip's `HOW-TO-PLAY.txt`.

**Status: Phase 3 is finished but for your play-test ([report](docs/reports/phase-3.md), [plan](docs/phase-3.md)):
four open areas, each with places to play in, doors, ladders, objectives, new opponents, sound with voiced callouts, full
settings; after your play-test (2026-10-06) every area is open with nothing to unlock, and the opponents plant their
steps; since then they look round, shift their weight, pull up from a run, keep out of their cover and put a hand up
when hit (M3.14), and you and they can climb every ladder (M3.15).** **Phase 4 (multiplayer: co-op against the bots and player
vs player for up to ten, hosted from the game or on a dedicated server) is finished but for your check
([report](docs/reports/phase-4.md), [plan](docs/phase-4.md), [hosting](docs/hosting.md)).** **After your play-test of
Phase 4 (2026-10-31): fewer callouts, a quiet start to the round, steadier characters, starts and roles that change
every round, bots that move about, objective rounds that play out, and no hitches from path finding
([report](docs/reports/play-test-fixes.md)).** **Phase 5 is under way ([plan](docs/phase-5.md), [report](docs/reports/phase-5.md)):
the feel of it first: a marker that sounds like one, balls whizzing past your head, hit markers that say what your ball
did, arcs that show where paint is coming from, and a moment when you're hit (HIT!, the screen, the ringing, then
watching yourself walk off with your hand up); then the characters' own animation set (walking, jogging, running,
sprinting and crouched each way, leaning, refilling, flinching, hands up), blended from how they move, their feet
held where they land; then two team modes, capture the flag and VIP escort, with bots that play them; and Thornwick
Woods, a woodsball site seven times the size of the works, with buggies to drive (bots drive them too).** **Phase 6, Pb on
Android, is built ([plan](docs/phase-6.md), [report](docs/reports/phase-6.md)): the Android build
([installing it](docs/android.md)), touch controls (on foot and at the wheel) and menus that work by touch, and a
graphics preset for phones on Godot's Compatibility renderer (OpenGL ES 3), held to a phone's budget on Thornwick
Woods.** **Phase 7 is built, as draft pull requests ([plan](docs/phase-7.md), [report](docs/reports/phase-7.md)): a phone screen
that's mostly the game (FIRE, AIM and JUMP, with the rest coming up when it's wanted, and a HUD drawn small along the top; the
old layout is still in Settings); a third-person camera, behind you and over your shoulder (H on a computer, VIEW on a
phone), with the ball still going where the crosshair is; and, for a phone, a held FIRE that keeps firing, a look that slows
on an opponent, a 3D view that's drawn smaller when the frame rate can't be held, a shorter wait for a round and a buzz when
you're hit.** **Phase 8 is built, as a draft pull request ([plan](docs/phase-8.md), [report](docs/reports/phase-8.md)): a clear, bright look
with a light of its own for each place; new grass, trees, walls, buildings, props and vehicles; an all-men cast in clothes that
show their side; and Front line, a team mode where each side starts behind a barrier with a set number of paintballs and a hit
sends you back to it, on a new inflatable field and three of the older places.** Phase 2 is built
([report](docs/reports/phase-2.md), [plan](docs/phase-2.md)). Phase 1 built the ballistics sandbox, a
range with real paintball ballistics, break/bounce, splats, a marker with loader, pods and air, and a 1,000-ball stress mode
([report](docs/reports/phase-1.md)). Phase 2 built the first compound, **Oxbarrow Works**: a
walkable derelict works yard with a warehouse, offices, pump house and guardhouse, built from a data
kit. You pick it, a mode, how many play and a difficulty from the menu, read the briefing, and play:
**solo** (clear the compound of a squad against the clock), **free-for-all** (up to ten players,
everyone against everyone) or **teams** (you and bot teammates against a bot team, up to 5 v 5),
picking up paint and air on the way. In solo and teams you can also play for an objective (Phase 3): **retrieve** (find
the case in the marked building and carry it out) or **hold** (keep the marked room for a minute in all); and in teams
(Phase 5) **capture the flag** (take theirs from their base and carry it home to yours, while they try for yours) or
**VIP escort** (one of your side is the VIP, unarmed and slower: bring them out through one of the far ways out, while
the other side guards those and hunts the VIP). Every area is
open from the start, and in each you pick where to play: the whole of it, or one part (a building, the tracks, a
courtyard), taped off all round, with the round kept inside. Besides Oxbarrow Works there's **the Rail Yard**: a goods yard left to rust, rakes of dead wagons on four tracks (you
can shoot under them, not crawl), an engine shed with a gantry, a goods shed with its platform, a signal box and a
footbridge over the lot, with Marksmen watching from the high places. Then **the Cold Store**: a refrigerated depot gone
dark, its floor a lorry's height above the yard, chambers of racking behind heavy doors off a long aisle, and trailers
backed onto the docks that you run through to get in. And the hardest, **the Hospital Wing**: three storeys of wards
and corridors in two wings round an overgrown courtyard that every window looks down on, an operating theatre, a lift
shaft open through every floor and the end of one wing fallen in. And the biggest by far, **Thornwick Woods**: a
woodsball site on old farmland, 344 × 244 m inside its timber fence (seven times Oxbarrow Works), with four woods of
trees close enough to hide behind, hedged fields with cover scattered over them, a timber fort with a lookout tower, a
farm, a camp of containers and huts and a scrapyard, and gravel tracks between them, with five **buggies** to drive
along them. The ground rolls: hills in the fields and the woods, the fort on a knoll, a sunken lane between banks, a
berm across the north field, a hollow in Rookery Wood, and a brook with a muddy bed that the tracks ford. Get in at a buggy's door with F (the driver's seat or the passenger's), drive with W/S and A/D (Space
pulls the handbrake), and get out with F once it's nearly stopped. A buggy rides on springs and grips as the ground lets
it: it squats pulling away, dives braking and leans in the corners, grips on the gravel tracks, drifts on grass and slides
in mud, with the engine and tyres to match and dust, grass and mud flying off the wheels. The driver can fire
one-handed, so less accurately: the marker hangs on its sling while you drive and comes up when you pull the trigger;
the passenger fires as usual.
Paint breaks on a buggy and never counts,
someone hit in one gets out and walks off, and a buggy never runs anyone down: it stops short of them. The ladders up the water towers (to a railed catwalk
12 m up, and on up the tank to its roof) and up the tank wagons' sides can be climbed, by you and by the bots, whose
paths go up them. The bots hold posts, patrol, hunt and rush, notice you by sight
and sound, and fight from cover; in free-for-all and teams they fight each other too. They shout where you are, so
their teammates know; Marksmen shoot carefully from far off and move after a few shots, and Flankers work round to
your side when a teammate calls you out. The match HUD
is in, and so is the art pass: photographic textures on every surface; every prop modelled (built in
code from its colliders, and generated models for the oil drum, the burnt-out car, the stacked tyres, the generator
and the sandbag walls); framed windows with broken glass; gutters, roof trusses, lamps and fittings
on the buildings; barbed wire on the perimeter wall and pylons on the skyline; oil, puddles, leaves,
litter, ivy and old paint from past games; worn paint markings in the warehouse and on the yard;
crows wheeling overhead and scattering at gunfire; dust kicked up underfoot, footprints in the dirt
(in paint, or wet, if you've trodden in some), ripples in the puddles, water dripping through the
holes in the roof, and litter, bags and torn roofing blowing in one wind; paint running down the
walls where it lands; the generated marker in your gloved hands, and your own shadow on the ground;
three rigged opponents who plant every step (feet that stay put on the ground whichever way they
move, a shooter's stance standing still, steps round when they turn, short last steps pulling up from a run),
glance round and look at a noise before they turn to it, shift their weight and breathe, keep their knees and elbows
out of the cover they tuck in behind, bring their markers up off a wall instead of pushing them through it, flinch when
a ball hits them, put the marker and a hand up to walk off when they're out, and refill from their pods in plain sight;
the compound itself behind the main menu; and the
training ground dressed to match, with netting, a timber backstop, inflatable bunkers and masked
dummies covered in old paint.

Every sound is synthesised in code: the marker's report in layers (the sear's click, the gas's crack and thump, the
barrel's ring, the ball's "fwip", the bolt knocking home) thinning as the tank empties, the loader feeding the next balls
and rattling as you run and land, balls whizzing past your head, paint breaking and bouncing off metal, glass, wood,
brick, tarp and bodies, footsteps on each floor (splashing in puddles),
doors by kind, refills, the hit marker, a soft cue as the round goes live and the referee's whistle at its end, all heard from where
they happen, muffled through walls and echoing in the halls; wind that rises with the gusts, crows,
distant traffic and trains outside, and each room's own sound inside (dripping water, pigeons in the
rafters, a draught through broken windows, the dead quiet of a cold store). The bots shout their callouts in six
voices, two for each of the three opponents, now and then rather than all the time (each bot waits between calls and
doesn't repeat itself, a side calls only every few seconds, and lines never overlap), and a referee calls what matters
in the round (going live, a minute left, the room changing hands once it's settled, the end), all subtitled too. When
a bot teammate within earshot spots an enemy, shouted aloud or not, a mark over that enemy shows on your HUD (playing
with others too).

The settings (in the main menu and the pause menu) come in five tabs: Controls, where every action can be bound to
two keys or mouse buttons and a pad button or stick, with clashes shown and swappable, and crouch and walk can be
toggles; Video (window mode, v-sync, frame cap, the graphics preset and each of its parts, render scale, field of
view); Audio (five volumes, subtitles); Gameplay (crosshair style, colour and size, hit markers, the incoming-fire arcs, how
strongly being hit takes over the screen, head-bob, camera jolt, paint on your mask); and Accessibility (two colourblind-safe team colour sets, HUD size).

## Run it

**Just want to play (Windows)?** Download the latest test build,
[Pb-windows.zip](https://github.com/Tim-D-W101/Pb/releases/download/test-build/Pb-windows.zip), unzip it
and double-click `Play.bat`. No Godot or .NET needed. `Play.bat` keeps the game up to date: each time,
it downloads only the files that changed since your version (under 1 MB for a code change; the art
comes in packs of its own, one per texture or model, so only new or changed art comes down), then
starts the game.
Windows may ask you to confirm ("More info" → "Run anyway") because the game isn't signed. Every change
to the main version is published there; a pull request gets a page of its own, `preview-<number>`, on the
[releases page](https://github.com/Tim-D-W101/Pb/releases). (Every CI run also keeps it as the "Pb-windows" artifact.) `tools/package/windows-build.sh`
makes the same build locally. Pushing a version tag (`git tag v0.5.0 && git push origin v0.5.0`) also makes a
**numbered release** of it, with the servers and `HOW-TO-PLAY.txt`, that stays as it is
([releases](https://github.com/Tim-D-W101/Pb/releases)).

**Playing together:** **Play with others** in the menu hosts a game or joins one, on your network or over the internet.
A dedicated server runs on its own, on your PC or a rented Linux machine. The release has both:
`Pb-server-windows.zip` and `Pb-server-linux.tar.gz` (`tools/package/server-build.sh` makes them locally). Port
forwarding, the firewall and the server's settings, step by step: [docs/hosting.md](docs/hosting.md).

To run it from Godot:

1. Install **Godot 4.7.2 – .NET** (the ".NET" download, not the standard one) and the
   **.NET 8 SDK** (or newer).
2. Open `game/project.godot` in Godot. The first open imports the project and builds the C# code.
3. Press **F5** (Run Project) for the main menu. **Play**, then pick an area, where in it to play (the whole of it or
   one of its parts: every area and place is open from the start), a mode, how many play, an objective and a
   difficulty, **Start**, and **Start** again on the briefing card. **Training ground** is the Phase 1 range.

Only want to play it? `tools/package/godot-project.sh` packs the game as one self-contained
project zip (`builds/Pb-godot-project.zip`). In Godot's Project Manager, click **Import**, choose
the zip and an empty folder to install it into, then follow its `HOW-TO-PLAY.txt`. GitHub's own
"Download ZIP" won't import that way: Godot unpacks only the `game` folder, which needs `src` beside it.

For the most accurate frame rate, export a release build: Project → Export → Windows Desktop.
The export presets already include the data files. The editor's F5 run uses a Debug build.

### Controls

| Action | Keyboard / mouse | Gamepad (Xbox / PlayStation) |
|---|---|---|
| Move / look | WASD / mouse | Left / right stick |
| Fire | Left mouse | RT / R2 |
| Sprint (blocks firing) | Shift | L3 |
| Crouch (stands up only where there's headroom) | Ctrl or C | B / Circle |
| Walk | Alt | – |
| Jump (a small hop) | Space | A / Cross |
| Lean left / right (stops at walls) | Q / E | LB / RB (L1 / R1) |
| Swap shoulder (the muzzle moves to the other side) | X or middle mouse | R3 |
| Slide (from a run; ends crouched) | V, or crouch while sprinting | B while sprinting |
| Refill loader from a pod (2.5 s) | R | X / Square |
| Open or shut the door you're facing (hold to ease it open) | F | X / Square, facing a door |
| Get on the ladder you're facing (or, facing out over its top, get on to climb down) | F | X / Square, facing a ladder |
| On a ladder: climb up / down; let go | W / S; Space | Left stick up / down; A / Cross |
| Get in a buggy at its door (driver's or passenger's seat), or out once it's nearly stopped | F | X / Square, beside one |
| Driving: go and brake (then reverse) / steer / handbrake | W / S; A / D; Space | Left stick; A / Cross |
| Semi ↔ ramping | B | Y / Triangle |
| Pause menu (settings, restart, quit) | Esc | Start / Options |

A ball fired while your barrel is behind a wall edge breaks on that wall, as it would in real
life: to shoot round a left-hand edge, swap to your left shoulder first. A break on any part of
you (mask, head, body, arms, legs, marker, loader or tank) puts you out; a bounce doesn't.

**Debug keys:**

- F1 help, F2 arc preview (predicted path and drop), F3 stress mode (1,000 live balls), F4 performance overlay.
- F5 head-bob, F6 reset gear and hit counters (range only), F7 crosshair, F8 v-sync.
- F9 reload data files, F10 invert Y, F11 fullscreen.
- `[` `]` field of view (70–110°), `-` `=` mouse sensitivity.

In the compound, F6 doesn't apply: a round has no gear reset, so you find pods and air lying
around instead. **F3** shows the bot debug overlay there (sight cones coloured by how close they
are to spotting you, their state, paths and cover points). F9 restarts the level from its data
files. **F12** cycles graphics presets (low / medium / high / ultra); the pause menu also has a
**render scale**, which draws the 3D view at a lower resolution and sharpens it back up, for slower
graphics cards. Besides the usual ambient occlusion,
shadows and fog, a preset sets how many weeds you see and how far, and whether sunbeams with
drifting dust shine through the windows and holes in the roof and daylight spills in around them.

### A round

Clear the compound: eliminate every opponent before the clock runs out. One hit and you're out,
and so are they. When the last opponent or you go out, the round waits a moment (at most 1.5 s)
for balls still in the air, so going out together is a trade. You start with a full loader and a
few spare pods; walk over a pod to put it in an empty pod slot, or over an air tank to refill
yours. The summary shows your time, shots, hits, accuracy, eliminations and pickups.

Played in part of an area, the round stays inside it: red-and-white tape on posts marks the edge
wherever you could walk across it (doorways included), and you can't walk past it, though paint
flies over. The briefing map shows the part you're in, with the rest dimmed.

### The HUD

Top centre, the clock, with an icon for you on the left and one per opponent on the right: filled
while they're in, greyed out with a cross once they're out. The kill feed (top right) names who
got whom, where and from how far. When an opponent shouts close by ("Contact!", "Hit!"), it shows
as a subtitle. Walk near a pod or air tank and a prompt under the crosshair says what it is, or
that you've no room for it.

**Hit markers** pop up round the crosshair and say what your ball did: a red X (and a confirm, and a line under the
crosshair with who, where, how far and how many are left) when it puts someone out; a thin grey one when it bounced off
them, which doesn't count; an amber one when it put out a teammate. **Arcs round the crosshair** show where paint is
coming from: pale for a ball whizzing past your head, amber for one breaking close to you, orange for one bouncing off
you, red for the one that got you. They point back along the ball's own flight, so they say where you're being shot
from, never where anyone is. **When you're hit**, you hear the thud and your ears ring while everything else goes
muffled, the screen drains of colour and the paint's colour floods in from the side it came from, and **HIT!** says who
got you; then the camera eases out of your eyes and you watch yourself put your hand and marker up and walk off the
field. Splats take the shape of the hit: round head-on, long streaks with spatter thrown on ahead at a glance; and a ball
that breaks on your marker, or close in front of it, leaves paint on the marker in your hands that runs as it dries. Your gear
(loader, pods, air) is bottom right; the paint count turns amber and says LOW when the loader is
nearly empty, and red with EMPTY when it is. Once you're out, a camera above and behind where you
stood shows you, marker up, and whoever got you.

### The opponents

Each opponent stands at a spawn whose roles give its behaviour: a **sentry** holds its post and
scans it a look at a time, a **patroller** walks a route, a **rusher** comes straight at you firing on the move. They
see where their head looks, and it turns before their body does.
They spot you faster up close, in daylight, standing or moving, and in the middle of their view;
they hear shots, balls breaking near them and your footsteps (crouch-walk to stay quiet), and
remember where you were. Once they've seen you they shoot, then take cover and peek round it,
refilling when they run low. Lost, they flank, push or search. The tier sets how quickly they
react, how well they aim and how bold they are.

Where everyone starts changes every round: you come in at another entry than last time (at Oxbarrow Works the gate,
the west breach or the north-east collapse), and the opponents start anywhere in the area, inside the buildings as
well as out (on every floor), out of your sight and out of sight of the first few metres in from your entry, none of
them where anyone started the round before, each with a role that isn't tied to the place. Nor do they stay put:
sentries move between posts near their start, Marksmen change vantage, patrols go either way round, and in solo a squad
that hasn't found you in a minute and a half comes looking. The game remembers each area's and place's last round to do
this, between games too, and so does a host or a dedicated server for everyone in its rounds.

In an objective round the bots play for it. In capture the flag each side keeps a few guards beside its base and sends
the rest for the other flag; they carry it home or cover whoever has it, send their own fallen flag home, and chase
whoever took it. In VIP escort the escorts lead the VIP to a far way out, the VIP keeps behind them and takes cover when
it's shot at, and the defenders guard the ways out from the start and hunt the VIP once they hear where it is. On
Thornwick Woods a bot with a long way to go (their flag, a case or a room across the site) takes a buggy standing empty
nearby when that's quicker, drives the tracks and gets out near where it's going. In a plain team round, bots with
nothing to go on head for the other side's end of the site, so they take the buggies there too. It fires from the wheel at enemies
it passes, slowing to aim, and gets out to fight one that comes close. In the
others, attackers make for the case or the room (opening doors on the way),
defenders keep near it, and a room both sides are in but neither can see the other in doesn't stay contested for long.
The case goes out only through a way out well away from where it lay, the HUD shows the case once you're inside its
building, and the marker says which floor an objective is on.

They're drawn by one of three rigged character models, posed every frame to match their hitboxes. Since Phase 5 they
move with an animation set made for them by script in Blender (`tools/anim/build_clips.py`): idle, walk, jog, run and
crouched walk each four ways, sprint, the lean's brace, the refill, a flinch and hands up, blended every frame from
their speed and direction, each clip at the speed it was made for so planted feet don't skate, and every foot that's
down held where it landed (turning on the spot, they step round). Both hands stay on the marker (the
same generated one you hold), one hand off it while they refill. Each
wears an armband in their team colour and a slightly different tint, and flinches when a ball hits.
Paint splats stick where the ball hit and move with them.

Settings changed in game are saved to `user://settings.json`, your key bindings as changes over the defaults in
[`game/data/input.jsonc`](game/data/input.jsonc); an older file loads with the new settings at their defaults.

## Tune it

Every gameplay number lives in [`game/data/`](game/data) as JSON with comments. Keys carry
their unit (`muzzleVelocity_mps`, `fillPressure_bar`, `diameter_mm`…), and every file explains
its values. Edit a file, then press **F9** in game to reload. A typo or out-of-range value is
reported with the file and key; the game won't silently use a wrong value.

| File | What it controls |
|---|---|
| `projectiles/paintball_68.jsonc` | Ball size, mass, drag, gravity |
| `markers/standard.jsonc` | Muzzle velocity, dispersion, rate cap, ramping, muzzle position |
| `loaders/standard.jsonc` | Loader and pod capacity, refill time and rules |
| `air/standard_1100ml_310bar.jsonc` | Tank size, pressure, per-shot use, low-air velocity drop |
| `break_model.jsonc` | Break-vs-bounce curve per surface |
| `movement.jsonc` | Walk/run/sprint/crouch speeds, eye heights, lean, slide, jump, footstep noise |
| `hitboxes.jsonc` | Player hitboxes and elimination rules, mask spray radius |
| `bots/archetypes.jsonc` | Bot behaviours: sentry, patroller, rusher |
| `bots/difficulty.jsonc` | Bot difficulty tiers: reaction, aim, tracking, sight, hearing, aggression |
| `bots/senses.jsonc` | What bots notice: field of view, detection meter, hearing, memory |
| `bots/brain.jsonc` | How bots fight: cover, peeking, searching, refilling, aim settling |
| `bots/navigation.jsonc` | The bots' navigation grid: cell size, clearance, headroom, step height |
| `ranges/phase1.jsonc` | Range layout: targets, props, distance markers |
| `kit/*.jsonc` | Level kit: surface materials, props, building templates |
| `levels/*.jsonc` | Compound levels (layout, spawns, patrols, pickups) |
| `levels/areas.jsonc` | The areas to play in, all open, in menu order, with their difficulty tiers (bot difficulty, time limits, starting pods, pickups), each area's roster for scripted runs, and what the records count. Where in an area to play is the level file's `places` |
| `rules.jsonc` | Round rules: mode, settle window for balls in the air, trades, pickup radius |
| `stress.jsonc` | Stress-mode ball count and cannons |
| `presentation.jsonc` | Team colours, FOV, ball visibility, splats, HUD, audio, lighting, weeds, sunbeams, dust, window light, graphics presets, character models and posing |
| `input.jsonc` | Key and gamepad bindings |
| `assets.jsonc` | Provenance of imported art: the Higgsfield job, prompt and source of each texture and model (written by `tools/art/import.sh`) |

## Test it

```bash
dotnet test                                          # 558 sim tests (ballistics vs spec, collision, gear, level kit, places, movement, hitboxes, rounds, bots, callouts, starts, hit feedback, the sounds' shapes, the animation set, capture the flag and VIP escort, buggies and bots driving them, Thornwick Woods and its rolling ground…) and 73 network tests — no Godot needed
dotnet run -c Release --project tools/Pb.Bench       # ballistics report, sim cost at 1k/2k/5k live balls and with 10 players, bot cost (each slowest tick's own CPU time beside its wall-clock time)
tools/ci/smoke-test.sh /path/to/godot                # headless end-to-end runs of the menu, the range, the compound, bot matches (a new seed each run, printed), Thornwick Woods with its buggies (bots driving, and --vehicle-demo), the characters' gait check and a match with the art on (at 120, 30 and 15 fps), and the art import (Linux/macOS)
```

CI (GitHub Actions) runs all three on every pull request.

## Layout

```
game/        Godot project (open game/project.godot). Scenes, presentation, input, data files
  data/      every tunable (.jsonc)
  core/      composition root, SimDriver (fixed 120 Hz tick), data loading, settings, input map
  player/    first-person controller, viewmodel, opponent bodies
  ai/        bot pilots and the bot debug overlay
  ballistics/ ball renderer, splat decals, impact FX, arc preview
  world/     range builder, targets, compound level builder, materials, lighting, pickups
  ui/        menus, briefing and summary screens, pause menu, HUD
  tools/     the art import (run headless; left out of exports)
  audio/ shaders/ scenes/
src/Pb.Sim/  engine-free simulation: ballistics, collision, gear, players, level kit, rounds, bots, data loading (plain C#, no Godot)
tests/       xUnit tests for Pb.Sim
tools/       Pb.Bench benchmark, CI scripts, art import (tools/art/import.sh)
docs/        spec, architecture, phase plans and reports
```

The [architecture](docs/architecture.md) explains the design. The [spec](docs/spec.md) is the
source of truth for requirements.
