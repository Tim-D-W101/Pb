# Phase 7 report — A cleaner phone screen, a third-person camera, and steady improvements

The plan is [phase-7.md](../phase-7.md); the design is
[architecture.md §20](../architecture.md#20-phase-7-a-cleaner-phone-screen-a-third-person-camera-and-steady-improvements).
Each part below is its own pull request, stacked on the one before; the first is on Phase 6's last (#22).

## M7.1 (A) — The phone screen: far fewer controls in the way

**Branch:** `claude/eager-cannon-c05kkv-phone-screen` (on M6.4, `claude/eager-cannon-c05kkv-android-fix`)

### What was built

- **Two layouts for the touch controls**, chosen in Settings, Controls. A phone starts on **Minimal**; **Classic** is
  Phase 6's, unchanged. A phone that saved its settings with Phase 6's build gets Minimal too.
- **Minimal: three buttons always up, where there were six and a ring.**
  - **FIRE**, **AIM** and **JUMP** by the right thumb, each smaller than before (FIRE 13 mm across from 15; AIM and JUMP
    9 mm from 11).
  - **The stick shows only under your thumb.** Nothing is drawn on the left until a thumb lands there.
  - **Crouching is a swipe:** a finger put on JUMP and drawn down crouches you (a small arrow under the button hints at
    it), and the button then says **STAND**. Drawn down while you sprint, you slide and end up crouched. A tap jumps.
  - **USE** still comes up only with something in reach, saying what it'll do (GET IN, OPEN, CLIMB).
  - **RELOAD comes up when the loader is low** (under a fifth, when the count turns amber) and goes while you refill.
    A tap on the paint and air readout refills at any time.
  - **Pause and ···** in the top corner, smaller (7.5 mm from 9). **···** opens a row with **SCORES** (held), **CROUCH**,
    **RELOAD** and, playing with others, **CHAT**; it shuts at a second tap, or by itself after four seconds.
  - **In a buggy the stick drives:** forward to go, sideways to steer, back to brake and then reverse. That leaves two
    buttons, **FIRE** and a small **HANDBRAKE**, where there were five, and frees the right thumb to look round and shoot
    while you drive. In Classic the right thumb is on GAS, so shooting from the wheel meant letting go of it.
- **Buttons that keep out of the way.** Minimal draws them at three quarters of the opacity set in Settings. A button
  left alone for 3.5 seconds fades to under half of that; a touch brings it back. A button that is held or on (AIM,
  STAND) stays solid, and one that has just come up (GET IN, RELOAD) starts solid.
- **A smaller HUD on a phone** (in Minimal):
  - **Paint and air** are one strip beside pause and ···: the loader and its count, a bar for each pod, the air as a
    bar. It takes 190 × 34 interface pixels where the panel took 300 × 150.
  - **The top bar** (the clock and everyone's in/out dot) is two thirds the size and sits against the top edge.
  - **Lines of text** are fewer and lower: the line under the crosshair no longer repeats what the button says
    ("GET IN · get in the buggy (drive)"); in a buggy it shows only the speed and gear; "sprinting (can't fire)" is
    gone; subtitles, toasts and warnings sit lower and narrower, between the thumbs.
- **The developer's read-out is off on a phone.** A real round on a phone drew six lines of figures (frame time, the
  sim's tick, balls, splats, draw calls, field of view) over the top corner, across pause and SCORES, and a phone has no
  F4 to put them away. Phase 6's pictures didn't show it because they came from the demo, which hides it; the "before"
  pictures below are a round as it was really drawn. Settings, Video now has **Show frame rate**, a small "30 fps" in
  the top right corner, off at first.
- **Tap to fire and auto-fire**, in Settings, Controls, both off at first. Tap to fire: a quick tap on the looking side
  fires a ball. Auto-fire: while your crosshair is on an opponent you can see within 30 m, the game pulls the trigger
  for you, seven times a second. Both make ordinary trigger pulls, so the marker's rate cap, loader and air still rule.
- **A hint for the first three rounds:** as the round starts, one line under the top bar for eight seconds says how to
  crouch and reload and where the rest is.
- **CROUCH at a sprint now slides in Classic too**, as the crouch key does on a computer. Phase 6's controls dropped
  the crouch while the stick was past its ring, so the button did nothing there.

### How to run it

```bash
godot --path game res://scenes/Level.tscn -- --touch --dpi=200                    # a round by touch on a computer, Minimal
godot --path game res://scenes/Level.tscn -- --touch --dpi=200 --touch-layout=classic
godot --headless --path game res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=400
# What a phone draws, at a phone's shape, a picture of each of the demo's steps (apt-get install xvfb libegl1 libgles2 libegl-mesa0):
xvfb-run -a -s "-screen 0 2400x1080x24" godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es \
  --resolution 2400x1080 --fixed-fps 10 res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --preset=mobile \
  --dpi=400 --touch-shots=/tmp/shots
```

On a phone: install the APK from this pull request's CI run (**Pb-android**) over the last one. Settings, Controls has
the layout, tap to fire and auto-fire.

### Before and after

All drawn here as a phone draws them (the Compatibility renderer on Mesa's OpenGL ES, the mobile preset), at the
phone's own shape, at the same moments of the same scripted round.

**2400 × 1080 (a 6.5-inch phone), on foot.** Before: a round as Phase 6's build really drew it.

![Before, 2400 × 1080: the developer's read-out over pause and SCORES, the big paint and air panel, the stick's ring, six buttons](phase-7/a-before-2400-foot.jpg)

After, as the round starts. The two lines under the top bar are the hint, there for the first eight seconds of your
first three rounds:

![After, 2400 × 1080: pause, three dots and a small paint and air strip in the corner, a thin top bar, FIRE, AIM and JUMP](phase-7/a-after-2400-foot.jpg)

After, later in the round, with the buttons left alone for a few seconds (here beside a buggy, so GET IN is up too):

![After, 2400 × 1080, the buttons faded](phase-7/a-after-2400-faded.jpg)

**1600 × 720 (a small phone), on foot.**

![Before, 1600 × 720](phase-7/a-before-1600-foot.jpg)

![After, 1600 × 720, as the round starts](phase-7/a-after-1600-foot.jpg)

After, with a thumb down: the stick is drawn under it (pushed out past its ring here, sprinting) and nowhere else.

![After, 1600 × 720: the stick under the left thumb, the buttons faded](phase-7/a-after-1600-stick.jpg)

**In a buggy, 2400 × 1080.** Before: GAS, BRAKE, HANDBRAKE, FIRE and a line of text. After: the stick drives, FIRE and
HANDBRAKE, the speed.

![Before, driving: five buttons, the read-out and the panel](phase-7/a-before-2400-driving.jpg)

![After, driving: the stick under the left thumb, FIRE and HANDBRAKE, the speed and gear](phase-7/a-after-2400-driving.jpg)

**What comes up when it's wanted** (after, 2400 × 1080): RELOAD with the loader low; GET IN at a buggy's door; the row
that ··· opens.

![RELOAD comes up when the loader is low, its count amber](phase-7/a-after-2400-reload.jpg)

![GET IN at a buggy's door](phase-7/a-after-2400-get-in.jpg)

![The three dots open SCORES, CROUCH and RELOAD](phase-7/a-after-2400-more.jpg)

**Classic is still there** (Settings, Controls, Layout), as Phase 6 had it, without the read-out:

![The Classic layout, 2400 × 1080](phase-7/a-classic-2400-foot.jpg)

### Checks

| Check | Result |
|---|---|
| `--touch-demo`, Minimal | Passes all 47 steps on Thornwick Woods by simulated fingers, at three phone shapes (2400 × 1080 at 400 dpi with a notch either side; 1920 × 1080 at 480 dpi with a notch on one side; 1600 × 720 at 300 dpi). Beyond Phase 6's steps: only FIRE, AIM, JUMP, pause and ··· are up, and no stick is drawn without a thumb; a tap on JUMP jumps; a finger drawn down from it crouches without a jump and the button says STAND; a tap stands you; a swipe at a sprint slides and ends crouched; FIRE is solid while held; a tap on the paint readout starts a refill with RELOAD away; RELOAD comes up solid with the loader low and starts a refill; the stick alone drives (up to 21 km/h, 45° round in 2.5 s) while a second finger fires from the wheel, the buggy still moving; the stick drawn back stops it; AIM left alone is drawn at 45 % and a tap brings it back; ··· opens its row clear of everything, SCORES held shows the scoreboard, CROUCH there crouches, a second tap shuts it and it shuts itself left alone; a tap on the looking side fires nothing until tap to fire is on, then one ball; with the crosshair on an opponent 7 m off nothing fires until auto-fire is on, then it fires, and stops when you look away. |
| `--touch-demo --touch-layout=classic` | Passes its 35 steps (Phase 6's 30, tap to fire and auto-fire) at 2400 × 1080 and 1600 × 720. |
| `--menu-touch-demo` | Passes at the three phone sizes, now also finding Layout, Tap to fire and Auto-fire among the touch settings. |
| Drawn as a phone draws it | The pictures above: both layouts at 2400 × 1080, Minimal at 1600 × 720, every step of the demo. |
| `dotnet test` | 571 sim tests (one new: settings saved before the layouts take Minimal, a chosen layout stays, tap to fire, auto-fire and the frame rate start off) and 73 network tests pass. |
| Smoke runs | The whole of CI's suite passes here, 49 runs (the menu, the range, every area's walk-through and bot matches, the demos, the art match, the touch and menu-touch demos), two of them new (the touch demo on the small phone, and in Classic). |
| The APK | CI's Android build job builds, checks and uploads **Pb-android** for this pull request, signed with the same debug key and numbered higher, so it installs over the last. (It isn't built here: this container has no Android SDK.) |

### Known issues

- **Not tried by a thumb.** Every touch is simulated. Whether the smaller, fainter buttons are found without looking,
  whether the swipe from JUMP is comfortable, and how steering and the pedals feel on one stick, need Tim's phone. Size
  and opacity are in Settings, and Classic is a tap away.
- **JUMP jumps as the finger lifts** in Minimal, not as it lands: it has to wait to know it isn't a swipe. That's a
  tenth of a second or so later than Classic's.
- **Holding FIRE still fires one ball.** The marker starts in semi-automatic (one ball a pull), and a held button is
  one pull, so by touch you tap FIRE for each ball; there's no button for the fire mode either. It was the same in
  Phase 6. It's on the list for part C.
- **Auto-fire is a setting to know about when playing with others:** it only pulls the trigger while the crosshair is
  on someone, at a rate below the marker's cap, but it is a help that a player on a computer doesn't have. It's off
  unless turned on.
- The top row doesn't swap sides with Left-handed (the stick and the buttons do).

### What's next

M7.2: the third-person camera.

## M7.3 (C) — Capture the flag and VIP escort start again

**Branch:** `claude/eager-cannon-c05kkv-briefings` (on M7.1)

Done out of turn, straight after A: it's a few lines, and without it two modes can't be played at all.

### What was wrong

Picking **Capture the flag** or **VIP escort** and pressing Start ended in "The round couldn't start:
NullReferenceException" (since Phase 6; before that, a grey screen), on a computer and a phone alike, alone or with
others. The briefing card writes out the round's goal, and it had words for retrieve and hold only: for the two newer
objectives it fell into hold's and asked for a room that isn't there. It has been so since the modes were added in
Phase 5. Nothing caught it because every run of those modes in CI is a bot match or a demo, and those skip the card.

### What was built

- **The two briefings.** Capture the flag: where the flags are, taking theirs home, that a carrier can't sprint and
  drops it when hit, what sends a fallen flag home (from the rules' own values), and that time up is nobody's win. VIP
  escort, by which side you're on: who your VIP is and which ways out count (the far ones), or that you're the VIP, or
  that it's theirs to stop.
- **Bot matches build the card too** (unseen), so CI's bot matches in every mode and objective now fail if a card can't
  be built.

![Capture the flag's briefing](phase-7/c1-flag-briefing.jpg)

![VIP escort's briefing: who the VIP is, and the ways out that count](phase-7/c1-escort-briefing.jpg)

### How to run it

```bash
godot --path game res://scenes/Level.tscn -- --mode=teams --size=4 --objective=flag       # or --objective=escort
```

### Checks

| Check | Result |
|---|---|
| Before | `--mode=teams --size=4 --objective=flag` (and `escort`), headless, on Phase 6's build and on M7.1: "The round couldn't start: System.NullReferenceException … RoundScreens.Goal", exit 1. |
| After | Both reach their briefing and wait for Start (pictures above, drawn on a computer). |
| Bot matches, each now building its card | Capture the flag, VIP escort, retrieve and hold (3 v 3 on Oxbarrow Works) pass; CI runs these and the rest of its bot matches. |

### Known issues

- The round tour (`--round-tour`) and the menus' own smoke test still don't start a flag or escort round as a person
  does; the bot matches' card is the check.

## What couldn't be tested without a real device

As in Phase 6: there's no phone here, no Android emulator and no GPU. The touch controls are driven by simulated
touches (the events a phone sends), the screen is drawn as a phone draws it on Mesa's software OpenGL ES, and the APK is
built and checked, not run. What only Tim's phone can show for this phase is listed under each part's known issues.
