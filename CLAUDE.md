# Notes for AI agents working on this repo

Read [docs/spec.md](docs/spec.md) (requirements, verbatim from the owner) and
[docs/architecture.md](docs/architecture.md) before changing anything. Each phase has a plan
(`docs/phase-N.md`) and ends with a report in `docs/reports/`.

## Ground rules (from the owner, non-negotiable)

- **Original IP only.** No real brand names, logos, licensed equipment or names of existing
  paintball games. Invent all gear, brands, currency and map names.
- **Metric units** in code and UI (m, m/s, g, bar, L). Data keys carry the unit as a suffix
  (`mass_g`, `muzzleVelocity_mps`). `Pb.Sim` converts to SI once on load; code never mixes units.
- **Every gameplay value lives in `game/data/*.jsonc`**, never hard-coded. Add a key (with a
  comment explaining it) rather than a constant.
- **Work phase by phase.** Plan first, wait for the owner's OK, and end each phase with a
  report: what was built, how to run it, known issues, what's next.
- **Tests for ballistics and match rules.**

## Architecture in one paragraph

`src/Pb.Sim` is plain C#, with no Godot references allowed, and decides every outcome:
ballistics, ball collision, gear, hitboxes, vehicles, match rules. It's deterministic for a given seed
and input stream. Hosts call `SimWorld.Step()` once per fixed tick with one `InputCommand` per
player, then read and clear `SimWorld.Events`. The Godot project in `game/` samples input,
does the collide-and-slide for walking, and renders. Presentation systems implement
`ISimEventListener` and never change outcomes. Bots (Phase 2) and network clients (Phase 4)
produce the same `InputCommand`s as humans. Since Phase 2 the game is explorable compound levels
(see `docs/architecture.md` §14): levels are built from a data kit of analytic primitives, so paint
collision never needs engine meshes. A level can have rolling ground (`terrain`, §18.7): one height field that paint,
sight, wheels, the bots' grid, walking and the drawn ground all share; heights in the level file are above it.

## Commands

```bash
dotnet build Pb.sln                                   # everything, including the Godot project
dotnet test                                           # Pb.Sim tests (fast, no engine)
dotnet run -c Release --project tools/Pb.Bench        # ballistics report + tick cost
tools/ci/import.sh godot && tools/ci/smoke-test.sh godot   # headless end-to-end check
tools/package/windows-build.sh godot                  # ready-to-run Windows build (CI artifact "Pb-windows"), art in art/*.pck
git tag v0.5.0 && git push origin v0.5.0              # CI makes a numbered GitHub Release of it (zip, servers, HOW-TO-PLAY.txt)
tools/package/server-build.sh godot                   # then the dedicated servers: Pb-server-linux.tar.gz, Pb-server-windows.zip
tools/package/android-build.sh godot                  # the Android build, builds/android/Pb.apk (CI artifact "Pb-android"; docs/android.md)
godot --headless --path game -- --server              # a dedicated server from the source (game/data/server.jsonc; docs/hosting.md)
tools/ci/net-round.sh godot                           # CI's networked rounds: a dedicated server and five players over UDP, two of them cheating
tools/ci/wine-join.sh builds/server/linux/Pb-server builds/windows/Pb   # the Windows build plays a round on the Linux server under Wine
tools/package/godot-project.sh                        # self-contained project zip for Godot's Import
python3 tools/levels/hospital_wings.py game/data/kit/buildings   # regenerate the hospital wings (edit the script, not the files)
python3 tools/levels/thornwick_woods.py game/data/levels        # regenerate Thornwick Woods, the big woodsball site (likewise)
blender -b --factory-startup -P tools/anim/build_clips.py -- game/art/models/clip_walk.glb game/art/models/anim_set.glb   # the characters' animation set (Blender 4.2), then godot --import
```

Every level load prints a `Load:` line with each part's time (the data, the bots' grid, the world's meshes, the
dressing, the rest), to tell a slow load apart. Dressing a graphics preset doesn't show (ground detail and old paint, on
the mobile preset and Low) isn't built until a preset that shows it is picked; `--preset-then=NAME` picks one two seconds
into a run, to check that.

A level is built a part at a time (Phase 7; `LevelMain.Setup`, `NextPart`), a frame drawn between the parts so the
loading card's bar moves (`game/ui/LoadingCard.cs`); the tree is paused and the 3D pass off until the last part, which
runs in one frame as the whole used to. So every run of a level, headless too, starts with eight frames of the card
(the `Load:` line says what they took), and a film of one starts with them. `--load-shots=DIR` saves the screen as each
part begins (drawn runs), and `-- --menu-play` on the main scene starts the level list's round by its Start button, as a
click would, with the level's own options (`--bot-match`, say): the way a person gets into a round, which CI runs.

The dressing's pictures (markings, creepers, damp, graffiti, old paint: painted in code, `game/world/*Painter.cs`) are
painted on other cores while the level builds (`game/world/PaintAhead.cs`; the `Level dressing:` line says what was
painted where and whether the dressing had to wait). A painter must stay plain arithmetic on its own arrays, with no
shared state and nothing of the engine's: `-- --paint-check` paints each again in place and fails if a byte differs
(CI runs it, and again with `--paint-cores=1`, one painting core, where the dressing paints some itself).

The menu's picture of each place (`game/ui/places/LEVEL_PLACE.jpg`) is taken in the game, from the viewpoint the level
file's place names in `"still"`; retake a level's after changing it (under lavapipe, below), then import:
`xvfb-run -a -s "-screen 0 1600x900x24" godot --path game --rendering-driver vulkan res://scenes/Level.tscn -- --level=ID
--place-stills=res://ui/places` and `godot --headless --path game --import`.

The Windows build needs the export templates: `tools/package/fetch-templates.py 4.7.2 windows_release_x86_64.exe
windows_release_x86_64_console.exe` pulls just those from the 1.2 GB release archive. Exported builds always
start on the main menu; `-- --level=ID` (with the level's other options, and `--place=ID` for one of the level's
`places`) skips it once. The game's own pack leaves
`art/` out: `tools/package/art-packs.sh` exports it as one pack per asset (`art/Pb-art-<id>.pck`), which `ArtFiles`
mounts in exported builds, and the release lists every game file's SHA-256 so `Play.bat` downloads only what changed.
The Windows build runs headless under Wine (`apt-get install wine`), the way to catch faults only the Windows .NET
runtime has: `WINEDLLOVERRIDES=dinput8=d wine Pb.exe --headless -- --level=ID --bot-match --no-art` (Wine's DirectInput
crashes Godot; exported builds take no scene path, and the menu's `--smoke-test` comes first).

The Android build (Phase 6) needs `tools/package/fetch-templates.py 4.7.2 android_release.apk`, the Android SDK's build
tools (`ANDROID_HOME`; `sdkmanager "build-tools;35.0.0" platform-tools`), a JDK and the .NET 9 SDK: Godot's Android
template only takes net9.0, so `game/Pb.csproj` targets it when Godot builds for Android (the desktop stays on .NET 8;
`global.json` rolls forward to the newest SDK installed). The project imports every texture in its phone formats
(ETC2/ASTC) as well, and the APK carries the art (no packs beside it). It's Godot's release template signed with
`tools/package/android/debug.keystore` (password `android`), so each build installs over the last.

Touch (Phase 6): on a phone the touch controls are up from the start (`game/ui/TouchControls.cs`; sizes in millimetres,
presentation.jsonc `touch`) and the interface is drawn bigger by the screen's density (`TouchUi.ScaleInterface`).
`-- --touch` makes a computer act as a phone (`--dpi=N` its density, `--safe-area=L,T,R,B` a notch in screen pixels; headless,
`--screen=WxH`, 2400x1080 by default). `-- --touch-demo --level=thornwick_woods` plays a round by simulated fingers (the
stick, looking, every button, a buggy driven and left, pause, the back button and the app being left) and `-- --menu-touch-demo` (on the main
scene) works the menus by taps and drags; both print SMOKE PASS or FAIL, and CI runs them at three phone shapes.
The buttons come in layouts (Phase 7; `touch.layouts`, Settings, Controls): **minimal**, a phone's first (FIRE, AIM and JUMP
always up, the rest when it's wanted or behind MORE, a swipe down from JUMP to crouch, the stick driving at the wheel,
buttons fading when left alone, the HUD drawn small along the top), and **classic**, Phase 6's. `--touch-layout=ID` plays
one whatever's saved (CI's touch demo runs both). In both a held FIRE keeps firing (the trigger pulled `touch.holdFire`
times a second) and a drag turns you slower with the crosshair on an opponent in sight (`touch.aimHelp`); Settings, Controls
turns each off. A phone buzzes when you're hit and when your ball puts someone out (`game/core/Haptics.cs`, `touch.haptics`;
the duel demo counts the requests). Drawn, `--touch-shots=DIR` saves the screen at each of the demo's steps
at the window's own size: Movie Maker films at the project's 1600x900 whatever `--resolution` says, so a phone-shaped
picture comes from this (`xvfb-run -a -s "-screen 0 2400x1080x24" godot --path game --rendering-method gl_compatibility
--rendering-driver opengl3_es --resolution 2400x1080 --fixed-fps 10 res://scenes/Level.tscn -- --touch-demo
--level=thornwick_woods --preset=mobile --dpi=400 --touch-shots=/tmp/shots`). A phone's still screens aren't drawn again
(`game/core/IdleDrawing.cs`: the engine's low-processor mode in the menus, and a paused round kept as a picture with the 3D
pass off, `PauseMenu.Freeze`); both touch demos check it, counting drawn frames when they're run drawn. The developer's read-out (F4) starts
off everywhere; Settings, Video has the frame rate alone.

Third person (Phase 7; `game/player/PlayerController.cs` `PlaceCamera` and `Aim`, the distances in presentation.jsonc
`thirdPerson`): the camera behind you and over the marker's shoulder, your own body drawn; H, touch's VIEW, or Settings,
Gameplay, View (`--third-person` / `--first-person` for one run, `--look=N` for the character you are). It's presentation
and a choice of aim: each tick the point under the crosshair is found along the camera's line and the command's yaw and
pitch are the line from your eyes to it, so the sim (nothing under `src/` knows of cameras) sends the ball there; cover in
the marker's way gets a mark where the ball will break. `-- --third-person-demo` (on any level; `--level=thornwick_woods`
adds the buggy) walks, aims, fires from each shoulder, refills, backs up to a wall, fires from behind cover and drives,
printing SMOKE PASS or FAIL, and fails if the level is ever between your head and the camera; `--demo-shots=DIR` saves the
screen at each step, as `--touch-shots` does.

A phone draws with Godot's Compatibility renderer (OpenGL ES 3: project.godot's `.mobile` overrides, which also turn MSAA
and occlusion culling off there; the desktop stays on Forward+) and starts on the `mobile` graphics preset (presentation.jsonc
`graphics`: one shadow split, the woods' ranges cut by `viewScale`, `lodThreshold_px`, no menu backdrop), at full resolution
(a lower render scale is scaled up plainly there, never with FSR) and capped at 30 fps. Shaders that differ under it test
`CURRENT_RENDERER == RENDERER_COMPATIBILITY` (instance uniforms are scarce there, and blending is in sRGB). To see what a
phone draws without one: `xvfb-run ... godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es
...` (Mesa's OpenGL ES; `apt-get install xvfb libegl1 libgles2 libegl-mesa0`). Each start prints a `RENDER:` line (the
renderer, the GPU, the 3D view's scale and how it's scaled up). Only `game/core/GcModes.cs` sets the collector's modes:
Android's runtime (Mono) throws at any but its own, and a sim test holds every other file to that. If the level can't
start, it says why on the screen and goes back to the menu at a tap (headless, the run fails).
The automatic render scale (Phase 7; `RenderScaleGovernor`, plain C# and tested; `AutoRenderScale` drives it; presentation.jsonc
`graphics.autoScale`) draws the 3D view a step smaller while frames come slower than the frame cap wants, and tries sharper
again when they don't: Settings, Video, on at first on a phone. Scripted runs draw at the scale they're given unless
`--auto-scale` asks; to watch it, play a drawn round in real time (no `--fixed-fps`) on Mesa, which is always slow:
`xvfb-run ... godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es res://scenes/Level.tscn --
--bot-match --time-limit=40 --level=thornwick_woods --preset=mobile --auto-scale` prints a `RENDER:` line at each change.
`--mobile-bench` on a Thornwick Woods run measures the mobile preset against `graphics.mobileBudget` as the run quits: drawn
(`--rendering-method gl_compatibility --rendering-driver opengl3_es`) it counts draw calls and triangles, headless it times
the game's own work a frame (`--bench-hide=NAME,...` hides nodes to see what they cost). `tools/ci/mobile-bench.sh godot`
runs CI's six (the vehicle demo's drive, a team round and a front line on the farm, each drawn on Mesa's OpenGL ES and timed
headless); a drawn one names the views its heaviest frames were seen from, as `--views` takes them.

Playing with others from the command line (Phase 4; the menu's Play with others does the same):
- **Hosting and joining:** `-- --host` (on `--port=N`, with `--password=WORD`) or `-- --join=ADDRESS`, as `--name=NAME`
  playing character `--look=N`.
- **In the lobby:** `--host-wait=N` starts the first countdown once N people are in (the next ones with whoever's in), `--ready` readies you up, `--say=TEXT`
  says something in the chat, and `--rounds=N` has a `--bot-match` copy play N rounds before it quits.
- **A worse connection on purpose:** `--net-lag=MS` (round trip), `--net-jitter=MS`, `--net-loss=PCT`; and
  `--no-lag-compensation` on the host.
- **CI's cheats:** `--net-cheat=fire` flips the trigger every tick; `--net-cheat=fast` runs a joining copy's ticks twice
  as fast.
- **The dedicated server:** `-- --server` (with `--server-config=PATH`).
- **Every networked copy** prints a `NET RESULT` line per round, so CI can compare them. `--snap-every=S` (with
  `--snap-dir`) saves the screen every S seconds of a networked round, and `--show-scoreboard` holds the scoreboard up.

Godot 4.7.2 .NET is expected on PATH as `godot` (CI installs it with `tools/ci/install-godot.sh`).
Build `game/Pb.csproj` before running Godot headless.

The front line (Phase 8; `Pb.Sim/Match/FrontLine.cs`, `rules.jsonc` `frontLine`, architecture §21.1): `--mode=frontline --size=2..5
--balls=50|100|200`, on a level whose file has a `frontLine` (`--level=sports_ground`, `--place=crossfire` for its other layout;
`rail_yard`; `thornwick_woods`; Oxbarrow Works with `--place=yard`). Which place and mode the menu starts a new player on is
`areas.jsonc`'s `firstPlace` and `firstMode`. The title's Speed test runs from its Start button with `-- --speed-test` on the main
scene; a drawn run prints what the graphics card holds as it quits (`RENDER: graphics memory`).

## Importing art

Art comes from two places: generated for the game with Higgsfield (which costs credits: only when the owner says so), or
from the free public-domain libraries Poly Haven and ambientCG (CC0 only):

```bash
tools/art/cc0.py texture <material-id> ambientcg:Grass001 [--size=1024] [--ao=0.5]      # the photo's own maps, ready to tile
tools/art/cc0.py model <prop-id> polyhaven:wooden_crate_01 [--tris=4000] [--height=M]   # needs Blender 4.2 ($BLENDER) and $GODOT
```

Some art is built by scripts of our own, and a hand import over it would be lost at the next build: the players
(`tools/art/players.sh`), your own gloves and sleeves (`tools/art/hands.sh`), the vehicles (`tools/art/vehicles/build.py`),
the leaves and plants (`tools/art/foliage.py`) and the surfaces' fine grain (`tools/art/surface_grain.py`). Edit the script,
not its files. `tools/art/texture-memory.py` adds up what the models' pictures take on the graphics card.

A generated result is imported once it's finished:

```bash
tools/art/import.sh texture <material-id> <job-id> <generator> <url> "<prompt>"   # tiling albedo + normal + roughness maps
tools/art/import.sh model <prop-id> <job-id> <generator> <url> "<prompt>"         # GLB; prints its measured size
tools/art/import.sh clip <clip-id> <job-id> <generator> <url> "<prompt>"          # a rigged GLB's movement clip, cut down to rig + animation
tools/art/import.sh voice <voice-id> <job-id> <generator> <url> "<script>"        # one TTS take of a voice's lines, cut into a file per line (ffmpeg)
```

Each import records its provenance (job, generator, prompt, URL, files) in `game/data/assets.jsonc`, and a
sim test fails if the kit or the characters use a texture or model without a record. Then point the
material's `albedo`, `normal` and `roughnessMap` (`kit/materials.jsonc`), the prop's `model`
(`kit/props.jsonc`) or a character model or movement clip (`presentation.jsonc` → `characters`, `characters.clips`) at the files.
A voice's script is the exact lines of `presentation.jsonc` `hud.callouts` (or `hud.referee` for the referee), one per line:
`tools/art/voice-script.py callouts` (or `referee`) prints it, for the generator and for the import's last argument. Its
files are found by their words, so nothing needs pointing at them. Then check the cut lines with
`tools/art/voice-check.py <voice-id>...` (a speech recogniser; `pip install faster-whisper` in a virtual environment): a
take that says a line twice, or runs another line's words into one, is imported again with `--keep-first="LINE"` or
`--keep-last="LINE"` after the script (several lines joined with `|`), which keep that line's first or last part. Characters
must use the generator's biped rig (the bone names `CharacterPoser` binds). One generation can hold four
materials (a 2 × 2 sheet): cut each with `--region=x,y,w,h`. Cut a regular pattern (bricks, planks,
corrugations) to whole repeats and pass `--repeats=across,down` (and `--stretch` for a cut that isn't
square), so its seams blend in step with it; set `tile_m` to the cut's real size. Give materials without a
regular pattern `"breakUpRepeat": true`, so their repeat doesn't show over a yard. The game loads art through
`ArtFiles`: anything missing falls back to the procedural look, greybox or hitbox boxes, and
`-- --no-art` ignores all of it (CI's bot match), so the game and CI never depend on art.

## Sound

Every effect is synthesised in code when the game starts (`game/audio/SoundBank.cs`); there are no recorded sounds
but the voices. To listen to them outside the game: `godot --headless --path game res://tools/ArtImport.tscn --
--sounds=/tmp/sounds` writes every variation as a WAV file. Headless runs build and count every sound but start none.

## Verifying visuals without a GPU

A cloud container can render with Mesa's software Vulkan (lavapipe) under Xvfb (`apt-get install
mesa-vulkan-drivers` if `vulkaninfo` finds no device; without it Godot falls back to OpenGL, which
isn't what a computer's players see; a phone's are drawn that way, see the Phase 6 notes above). Godot's Movie Maker
writes frames you can inspect:

```bash
# The compound level: hold each of the level's viewpoints for 10 frames, then quit.
xvfb-run -a -s "-screen 0 1600x900x24" godot --path game --rendering-driver vulkan \
  --write-movie /tmp/cap/f.png --fixed-fps 30 res://scenes/Level.tscn -- --shots=10
# The Phase 1 range (the training ground): a scripted tour (game/core/DemoTour.cs), or its viewpoints with --shots.
xvfb-run -a -s "-screen 0 1600x900x24" godot --path game --rendering-driver vulkan \
  --write-movie /tmp/cap/f.png --fixed-fps 30 --quit-after 450 res://scenes/Range.tscn -- --demo
```

The main scene is the menu (`scenes/Main.tscn`), so name the scene for anything else. Viewpoints
live in the level file (`viewpoints`), and the range's in `ranges/phase1.jsonc`; `--views="x,y,z>tx,ty,tz;…"` (or `x,y,z,yaw,pitch`) replaces them
for close-ups of anything in the level. On `Level.tscn`, through the player's own camera,
`-- --posture-demo` runs a short scripted shoulder swap / lean / muzzle-in-cover sequence,
`-- --hands-demo` your own hands and marker through every move, `-- --line-up=N` (with `--mode=ffa --size=8`) the players in
pairs at 10, 30 and 60 m and then each of the cast close up, N frames each (2 or more),
`-- --duel-demo` an elimination each way (callout, splat on a character, hit marker, a ball past your head, one breaking
close by, mask spray, the hit moment and walking off; add `--duel-distance=2` for a close-up), `-- --splat-demo` shots at
the nearest long enough wall at a glance (streaks) and square on (round splats); both print SMOKE PASS or FAIL (CI runs
them headless) and, drawn, look on the screen for each incoming-fire arc and splat. A capture's sound (Movie Maker's
`f.wav`) has the game's sounds in it. `-- --round-tour` a round's screens from briefing to summary, and `-- --bot-demo` bots
fighting you from cover with the F3 overlay, and `-- --gait-demo` one opponent standing, walking, running,
sprinting, pulling up, strafing, backing off, walking crouched, turning on the spot both ways and looking round, seen from
the side (the animation set; the planted steps with `characters.legs` = `"steps"`, the old movement clips with
`"clips"`), printing how far the planted feet slid, how far they were held off their clips' paths and how many steps
they took standing (`PB_ANIM_DEBUG=1` prints the blend and the left foot every frame; `--gait-only=NAME`
plays only the moves starting with NAME; `--gait-check` fails it, headless too, past the slide, jerk and miss limits in
`GaitDemo.cs`, as CI's smoke test does at 120, 30 and 15 fps). `-- --cover-demo` tucks an opponent in behind low cover, stands it up to shoot
over and tucks it in again, printing how far its knees and elbows got into the cover (`--cover-at=X,Z` picks the cover
nearest that point); it runs headless too, for the numbers alone. `-- --ladder-demo` has an opponent climb the level's
tallest ladder, step off at the top, turn round and climb down, filmed from behind and to the side (`--ladder=N` for another;
Oxbarrow Works and `--level=rail_yard` have ladders).
`-- --vehicle-demo --level=thornwick_woods` gets you into a buggy at its driver's door, drives it along the tracks round
the crossroads (a burst fired from the wheel, and the handbrake pulled on the farmyard's concrete and again on gravel) and
gets you out to look back at it, failing it if the engine, the tyres, the squeal on hard ground or the scrub on loose
weren't heard (it prints each sound's time on; `--vehicle=N` for another, checked for a squeal only if its way has hard ground;
it runs headless too, as CI's smoke test, and `--fast` at a low `--fixed-fps` films it in few frames; `--chase` films it
from behind and beside instead, `--chase=near` close by the driver, `--chase=side` square to their side); a bot match's `--min-drives=N` fails it if bots took
the wheel fewer than N times.
`-- --role-demo=marksman` (on `--level=rail_yard`) and `-- --role-demo=flanker` (on `--level=hospital_wing`) show a
Marksman or a Flanker at work with the F3 overlay; they run on the sim's clock, so capture them at `--fixed-fps 6` for
fewer frames. `-- --bot-match` (CI) has a bot play your slot until
the round ends, on a new seed each run, starting away from the last round's starts (`user://spawn_history.json`;
`--seed=N` replays one exactly). It fails if a round cue (the start cue, the whistle) was dropped; `--max-pop=CM`, with
the art on, fails it if any character's head or hands jump further than that in a frame (at 30 fps and above: below,
the checks allow for the body's own motion, `CharactersDef.FrameLimit`), and `--min-contact-marks=N` if fewer of your bot
teammates' contacts reached your HUD; `--fast --show-summary` at `--fixed-fps 1` films it through to its summary, a
second of the round a frame. `--mode=solo|ffa|teams|frontline`, `--size=N` (opponents in solo, everyone in free-for-all, a side
in teams), `--objective=eliminate|retrieve|hold|flag|escort` (the last two with `--mode=teams`) and `--place=ID` pick the mode, size,
objective and where in the area (the menu's choices; they're in `rules.jsonc` and the level file's `places`), e.g.
`-- --round-tour --mode=ffa --size=6 --place=warehouse`; `--render-scale=0.25` (with `--preset=low`) makes long lavapipe
runs quicker; and
`-- --objective-demo --objective=retrieve` (or `hold`, or `flag` or `escort` with `--mode=teams`) shows the objective
through your eyes: its marker, the case, the room, their flag or your VIP, the ways out. `-- --menu-tour` on the
main scene shows each menu screen. Frame rates under lavapipe mean nothing; only the owner's
hardware can confirm the 60 fps target.

## Conventions

- C# 12, nullable enabled, file-scoped namespaces. `Pb.Sim` builds with warnings as errors.
- Godot scripts: one class per file, file name = class name, `partial`.
- Hot paths (anything per ball or per tick) must not allocate. A test enforces this for `SimWorld.Step`. Measure with
  `Allocations.During` (tests' `TestSupport.cs`), not a bare `GC.GetAllocatedBytesForCurrentThread()`: another thread's
  collection can add a few phantom bytes to the count, which fails such tests at random on CI.
- The sim uses System.Numerics. Convert with `Pb.Game.Core.Conv` (`ToGodot()` / `ToSim()`).
- Coordinates match Godot: Y up, yaw 0 faces −Z, positive yaw turns left, positive pitch looks up.
- `game/Pb.csproj` keeps tiered PGO and quick JIT for loops off. With them on, the .NET 8 JIT on Windows x64 crashes
  the game, and Linux runs never show it (architecture §14.7, Shipping).
