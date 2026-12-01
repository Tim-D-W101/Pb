# Phase 7 report — A cleaner phone screen, a third-person camera, and steady improvements

The plan is [phase-7.md](../phase-7.md); the design is
[architecture.md §20](../architecture.md#20-phase-7-a-cleaner-phone-screen-a-third-person-camera-and-steady-improvements).
Each part below is its own pull request, stacked on the one before; the first is on Phase 6's last (#22).

| Part | What | Pull request |
|---|---|---|
| M7.1 (A) | The phone screen: far fewer controls in the way | #23 |
| M7.3 (C) | Capture the flag and VIP escort start again | #24 |
| M7.2 (B) | The third-person camera | #25 |
| M7.4 (C) | A held FIRE keeps firing | #26 |
| M7.5 (C) | Aim help by touch | #27 |
| M7.6 (C) | The automatic render scale | #28 |
| M7.7 | CI: one build at a time on the test-build release | #29 |
| M7.8 (C) | What a graphics preset doesn't show isn't built | #30 |
| M7.9 (C) | A phone buzzes when you're hit | #31 |
| M7.10 (C) | The fire mode by touch | #32 |
| M7.11 (C) | A loading bar: the place built a part at a time | #33 |
| M7.12 (C) | A shorter first load: the dressing's pictures painted on other cores | #34 |
| M7.13 (C) | A phone's round pauses when the app is left | #35 |
| M7.14 (C) | A phone's still screens aren't drawn again | #36 |
| M7.15 (C) | Fewer draw calls on a phone: the buggies | #37 |
| M7.16 (C) | A round's own screens on a phone: the summary fits, no keys named | pushed; not opened yet |

They're listed in the order they stack (M7.3 was done out of turn, straight after A), each on the one above. Every one
is a draft; none is merged. The newest APK with all of it is the **Pb-android** artifact of the last one's CI run.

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

## M7.2 (B) — The third-person camera

**Branch:** `claude/eager-cannon-c05kkv-third-person` (on M7.3's, `claude/eager-cannon-c05kkv-briefings`)

### What was built

- **A second view: behind you and over your shoulder.** You see yourself, holding the marker, a little left of the
  middle of the screen, with the crosshair in the clear beside you. First person is still what the game starts in.
- **Changing view:**
  - on a computer, **H** (V was already the slide; it can be rebound in Settings, Controls);
  - on a phone, **VIEW**, behind **···** in the Minimal layout and in the top row in Classic;
  - **Settings, Gameplay, View** (first person or third). The key and the button change that setting, so the game
    comes back in the view you left it in.
- **The ball goes where the crosshair is.** Each tick the game finds what's under the crosshair along the camera's
  line and aims you at it, so the marker points there and the ball goes there (less its drop, as ever). You still move
  by the camera: forward is away from it.
- **Cover in the marker's way is shown.** The camera is above and beside you, so it sees over the crate you're
  crouched behind and round the corner your marker hasn't cleared. The ball still breaks on what's in its way, as in
  paintball. When that's so, a small red crossed ring is drawn where the ball will really break; step out until it goes.
- **The camera never goes through the level.** It's a small ball, swept from your head out to the side and then back;
  it stops short of walls, floors, ground, props, trunks, doors and buggies at once, and eases back out when there's
  room. With your back to a wall it ends up beside your head, looking past it. All but inside you, your body isn't drawn.
- **It follows smoothly.** It turns with your look at once (no lag in aiming) and follows your position on a short
  spring, so steps, the crouch and stairs don't jolt it.
- **AIM pulls it in** close over the shoulder, narrows the view and slows the look. AIM was touch's alone; a computer
  has it now too, held: the **right mouse button**, or a pad's left trigger.
- **Shoulder swap.** The camera is on the marker's side and crosses with it (X, the middle mouse button, a pad's right
  stick, as before). By touch it's new: **SWAP**, behind ···.
- **Your body is the game's own.** It's the character everyone else would see, in your side's colours, with the
  marker, loader and bottle in its hands, animated as the others are: walking, running, sprinting, crouching, leaning,
  sliding, refilling from a pod, climbing, sitting at a buggy's wheel. First person drew only its shadow.
- **Which character you are** is **Settings, Gameplay, Character** (the same choice Play with others has); alone, it
  was always the first.
- **A character that went black indoors is fixed.** Seeing your own body all the time showed up a fault in one of the
  three character models (the first, which is also a third of the bots): its file gives no "metallic" value, which the
  format reads as fully metal, so it had no colour of its own, only reflections. Under the sky that passed for cloth;
  inside a building it was drawn pure black. The game now treats a character's surface as cloth unless its file says
  otherwise, on a computer and a phone alike.
- **In a buggy** the camera sits behind and above it, further back, turning with it and still free to look round. You're
  drawn at the wheel, the marker coming up off its sling when you fire. The speed and gear, which were drawn under the
  crosshair (now over the buggy), go up under the top bar.
- **On a phone** it's the same touch controls as part A, with VIEW and SWAP added behind ···.
- **With others nothing changes for them.** It's your camera and your choice of aim point. The game sends the same
  commands as before and the host decides hits as before; no file of the sim or the netcode is touched.

### How to run it

```bash
godot --path game res://scenes/Level.tscn -- --third-person                       # a round, starting in third person (H changes it)
godot --path game res://scenes/Level.tscn -- --third-person --touch --dpi=200     # the same by touch (VIEW is behind the three dots)
godot --headless --path game res://scenes/Level.tscn -- --third-person-demo --level=thornwick_woods --no-art
# The demo drawn as a phone draws it, a picture of each step:
xvfb-run -a -s "-screen 0 2400x1080x24" godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es \
  --resolution 2400x1080 --fixed-fps 10 res://scenes/Level.tscn -- --third-person-demo --level=thornwick_woods \
  --preset=mobile --touch --dpi=400 --demo-shots=/tmp/shots
```

On a phone: install the APK from this pull request's CI run (**Pb-android**) over the last one; in a round, ··· and
then VIEW.

### Pictures

All drawn on software drivers, at the moments the demo checks. The first two sets are as a phone draws them (the
Compatibility renderer on Mesa's OpenGL ES, the mobile preset, 2400 × 1080, with part A's touch controls up); the last
is as a computer does (Forward+, 1600 × 900).

**Thornwick Woods, as a phone draws it.** On foot:

![Third person on Thornwick Woods: you, left of the middle, the marker up, the crosshair clear beside you](phase-7/b-thornwick-phone-foot.jpg)

Aiming: the camera in over the shoulder, the view narrower.

![Aiming: the camera close over the right shoulder](phase-7/b-thornwick-phone-aim.jpg)

In a buggy: the camera behind and above it, the speed up under the clock. Then firing from the wheel, the marker up
off its sling.

![The chase camera behind a buggy, driving](phase-7/b-thornwick-phone-buggy.jpg)

![Firing from the wheel](phase-7/b-thornwick-phone-buggy-fire.jpg)

Crouched behind a crate. The camera sees over it and the marker doesn't: the red ring on the crate is where the ball
would break.

![Behind a crate: a red ring on it shows where the ball will break](phase-7/b-thornwick-phone-cover.jpg)

Your back to a wall. The camera can't be behind you, so it's beside your head, the marker at the edge of the view.

![Back to a wall: the camera beside your head](phase-7/b-thornwick-phone-wall.jpg)

Refilling: the pod tipped in beside the loader.

![Refilling from a pod, seen from behind](phase-7/b-thornwick-phone-reload.jpg)

**The Cold Store, as a phone draws it.** In the yard; inside, on foot; and inside, aiming over a stack of pallets (the
ring again: the pallets are in the marker's way).

![The Cold Store's yard, on foot](phase-7/b-cold-phone-yard.jpg)

![Inside the cold store, on foot](phase-7/b-cold-phone-foot.jpg)

![Inside the cold store, aiming over pallets](phase-7/b-cold-phone-aim.jpg)

**As a computer draws it.** Inside the Cold Store, on foot and aiming; Thornwick Woods, on foot and in a buggy.

![Inside the cold store on a computer, on foot](phase-7/b-cold-desktop-foot.jpg)

![Inside the cold store on a computer, aiming](phase-7/b-cold-desktop-aim.jpg)

![Thornwick Woods on a computer, on foot](phase-7/b-thornwick-desktop-foot.jpg)

![Thornwick Woods on a computer, in a buggy](phase-7/b-thornwick-desktop-buggy.jpg)

The Cold Store has no buggies (only Thornwick Woods does), so the buggy's pictures are all from there.

### Checks

| Check | Result |
|---|---|
| `--third-person-demo`, a scripted hand at the controls | Passes on all five areas, and inside the Cold Store: 25 steps on Thornwick Woods (the buggy's are there), 19 elsewhere. On Thornwick Woods: the camera 2.40 m behind your eyes, 0.75 m to the right and 0.35 m above; walking forward goes away from the camera; crouching brings it down; AIM brings it to 1.30 m and narrows the view from 58.7° to 44.5°; a ball from each shoulder broke 0.06 m from where a ball aimed at the crosshair's point lands, 10 m off (0.23 m, the marker's spread, allowed); the shoulder swap crossed the camera; a refill ran with your body drawn; with your back to a wall the camera was 0.58 m behind and 0.75 m to the side, your head 48° off the middle of the view; behind low cover the mark was up and the ball broke 0.01 m from it, 36.6 m short of the crosshair's point; in the buggy the camera was 5.3 m behind its middle and 2.6 m above its floor, the speed's line up under the top bar; driven to 25 km/h, a ball fired from the wheel, out again; back to first person. In 2,954 frames in third person the level was never between your head and the camera. |
| The same, drawn | Passes drawn too, on both renderers (the pictures above): Thornwick Woods and the Cold Store as a phone draws them and as a computer does. |
| `--touch-demo` | Both layouts tap SWAP (the marker changes shoulder and back) and VIEW (the camera goes out and comes back), from either view: Minimal's 51 steps at three phone shapes and started in third person, Classic's 37. |
| `--menu-touch-demo` | Passes at the phone sizes with the new rows in Settings, Gameplay. |
| Other runs in third person | The duel demo (an elimination each way), the vehicle demo's drive, the range's smoke test and a 4 v 4 round with the art played by a bot all pass with `--third-person`; in the round no character's head or hands jumped more than 2.4 cm in a frame. |
| The character that went black | With the fix taken out, the third-person demo with the art fails ("your body's char1 is drawn as bare metal, which goes black indoors"); with it, it passes, and the pictures above show the same character lit inside the Cold Store. |
| `dotnet test` | 579 sim tests (8 new: the aim's geometry, from either shoulder; the view's setting) and 73 network tests pass. |
| Smoke runs | The whole of CI's suite passes here, 53 runs. Four are new: the third-person demo on Thornwick Woods without the art and in the Cold Store with it, the touch demo started in third person, and a 4 v 4 round with the art played by a bot in third person. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**), signed with the same debug key. |

### Known issues

- **Not tried by a thumb or on a phone's GPU.** As in part A, the touches are simulated and the screen is drawn on a
  software driver. Whether the camera's distance and the look's speed feel right on a phone, and what drawing your own
  body costs a mid-range phone's frame rate (it was only a shadow before; one more character of the dozen or so in a
  round), need Tim's phone. The distances are data (`presentation.jsonc` → `thirdPerson`).
- **Against other people it's an advantage.** A third-person view sees over and round cover that a first-person view
  can't. The mark stops you shooting through your own cover, but not seeing past it. The brief asks for the view as it
  is; a host's switch to forbid it can follow if it's wanted.
- **No gear locker yet, so no clothes to choose.** The brief says the gear locker's clothes should show. The locker is
  in the spec but no phase has built it: what there is to choose is the character (three of them), which now shows,
  with the marker, loader and bottle the game has.
- **VIEW is two taps away in Minimal** (··· and then VIEW), not always on the screen: you change view rarely, the game
  remembers it, and part A was about fewer buttons. Moving it into the top row is one line of the layout's data.
- **A pad has no button for the view** (they're all taken): Settings, Gameplay, View sets it.
- **The camera doesn't keep clear of other players** (only of the level), so a teammate pressed up behind you can be
  in its way. Leaves and hedges' tops don't stop it either, as they don't stop paint.
- **Aiming at something very close** (under two metres) turns you toward it rather than straight down the camera's
  line, by up to 40°: that's what makes the ball go where the crosshair is from a camera over your shoulder.

### What's next

Part C: improvements picked for their effect on a phone, each its own small pull request.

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

## M7.4 (C) — A held FIRE keeps firing

**Branch:** `claude/eager-cannon-c05kkv-hold-fire` (on M7.2)

### Why

The marker starts in semi-automatic: one ball for each pull of the trigger. On a computer that's a click a ball, and
a mouse button clicks fast. On a phone a held FIRE was one pull, so every ball needed its own tap on the glass, with
the same thumb that's turning you to follow the target. It was the first thing noted for part C while building the
touch layout, and it's the firing itself.

### What was built

- **Hold FIRE and it keeps firing.** While the button is held the game pulls the trigger for you, seven times a second
  (the first pull as your thumb lands, so a tap is still exactly one ball). Dragging on FIRE still turns you, so you can
  follow a target while you fire.
- **They're ordinary pulls.** Seven a second is under the marker's cap of 10.5; the loader, the air, a refill and a
  sprint stop the marker as ever, and a server sees nothing unusual. In ramping mode the pulls are fast enough to ramp.
- **Settings, Controls, Hold FIRE to keep firing**, on at first (and for settings saved before it). Off, a held FIRE
  is one ball, as it was.
- From a buggy's wheel and a passenger's seat it's the same button.

A second's hold in the touch demo, as a phone draws it: FIRE lit under the thumb, the balls on their way.

![FIRE held on a phone-shaped screen, balls in the air towards the crosshair](phase-7/c2-hold-fire.jpg)

### How to run it

```bash
godot --path game res://scenes/Level.tscn -- --touch --dpi=200     # hold FIRE
godot --headless --path game res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=400
```

### Checks

| Check | Result |
|---|---|
| `--touch-demo`, both layouts | A finger held on FIRE for a second sends 7 balls (the trigger pulled 7 times a second; the demo asks for most of the pulls and no more than them). With the setting turned off, a held touch sends exactly 1. Minimal passes its 53 steps at three phone shapes, and started in third person; Classic its 39. |
| `--menu-touch-demo` | Finds **Hold FIRE to keep firing** among the touch settings; passes at the phone sizes. |
| `dotnet test` | The settings test now holds the new setting to on unless it was saved off; 579 sim tests pass. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **Not felt under a thumb.** Whether seven a second is the right rate is for Tim's phone; it's one number in the data
  (`presentation.jsonc` → `touch.holdFire.pulls_hz`).
- A computer's mouse button is unchanged: one click, one ball.
- There's still no button for the fire mode (semi or ramping) by touch.

## M7.5 (C) — Aim help by touch

**Branch:** `claude/eager-cannon-c05kkv-aim-help` (on M7.4)

### Why

By touch the look has one speed, set so a thumb's swipe turns you round. At that speed a millimetre of thumb is three
degrees, which is a metre at 20 m: keeping a crosshair on someone that far off is fiddly in a way it isn't with a
mouse. Games played by touch all ease this somehow. The plainest way is to slow the look while it's on a target, and
that's what this does.

### What was built

- **Dragging turns you half as fast while your crosshair is on an opponent you can see**, or within 0.3 m of one, out
  to 40 m. Off them, the look is as fast as it was.
- **It only slows your own drag.** Nothing pulls the crosshair toward anyone and nothing is done to the ball: where
  you've aimed is where it goes. Behind cover (out of sight) an opponent doesn't slow anything, so it can't find
  people for you.
- It adds to AIM's slowing, and works in third person from where you're aiming.
- **Settings, Controls, Aim help**, on at first (and for settings saved before it).

The touch demo's check, as a phone draws it: an opponent 7 m off under the crosshair, where the same drag turns you half
as far.

![The crosshair on an opponent seven metres off, on a phone-shaped screen](phase-7/c3-aim-help.jpg)

### How to run it

```bash
godot --path game res://scenes/Level.tscn -- --touch --dpi=200
godot --headless --path game res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=400
```

### Checks

| Check | Result |
|---|---|
| `--touch-demo`, both layouts | The same half-millimetre drag turned you 50 % as far with the crosshair on an opponent 7 m off as it does elsewhere (the data's 50 %; 51 % started in third person); off them, all of it; on them with the setting off, all of it. Minimal passes its 57 steps at three phone shapes, and started in third person; Classic its 43. |
| `--menu-touch-demo` | Finds **Aim help** among the touch settings. |
| `dotnet test` | The settings test holds the new setting to on unless it was saved off. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **Not felt under a thumb.** Half speed, 0.3 m and 40 m are first guesses, each a number in the data
  (`presentation.jsonc` → `touch.aimHelp`).
- **With others:** it's a help a player on a computer doesn't have, though a mild one (a mouse needs it less). It can
  be turned off, but a host can't yet forbid it.

## M7.6 (C) — The automatic render scale

**Branch:** `claude/eager-cannon-c05kkv-auto-scale` (on M7.5)

### Why

A phone's frame rate is the one thing about this game nobody here can measure. The phone's preset is held to a budget
counted on a computer; what Tim's phone, or a slower one, makes of it is a guess, and a phone that has grown hot slows
itself down halfway through a round. Until now the only answer was to go into Settings and pick a lower render scale
by hand. A game that's juddering should ease off by itself.

### What was built

- **While the frame rate can't be held, the 3D view is drawn a little smaller** and scaled up: a tenth less each time
  frames have run more than 15 % long for two seconds, down to 60 % of the screen's resolution. The picture gets
  softer and the frames come back. The HUD, the touch controls and the menus stay sharp.
- **When things are easy again it tries a step sharper**, after 20 seconds of frames on time, and goes on up to the
  render scale chosen in Settings. If a step up brings the slow frames back, it steps down again and waits twice as
  long before the next try (40 s, 80 s … to five minutes), so it doesn't see-saw.
- **Smaller has to pay.** If the view is at 60 % and frames are still slow and less than a tenth shorter than they
  were at full size, the picture's size isn't what's slow (a phone held back by its processor): it goes back to full
  sharpness and leaves it there for five minutes.
- **A stall isn't a slow spell.** One long frame (a hitch, the game put in the background) counts as a few frames, and
  nothing is judged in the first four seconds in a place.
- **Settings, Video, Lower it when frames drop**: on at first on a phone (and for a phone's settings saved before
  it), off on a computer.
- The demos, CI, the pictures and the mobile benchmark draw at the scale they're given, so nothing measured before
  moves.

What the softer picture looks like: the same view on Thornwick Woods as a phone draws it, the middle of the screen at
its real size. Left at 100 %, right at 60 %, the lowest it goes.

![The same view at 100 % and at 60 % render scale: the right-hand one a little softer, its edges rougher](phase-7/c4-scale-100-60.jpg)

### How to run it

```bash
dotnet test --filter RenderScaleGovernor
# Watching it: a drawn round in real time on Mesa's software OpenGL ES, which is always far too slow.
xvfb-run -a -s "-screen 0 2400x1080x24" godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es \
  --resolution 2400x1080 res://scenes/Level.tscn -- --bot-match --time-limit=40 --mode=teams --size=4 \
  --level=thornwick_woods --preset=mobile --auto-scale
```

### Checks

| Check | Result |
|---|---|
| A drawn round in real time, with it on | A 4 v 4 round on Thornwick Woods, the mobile preset at 2400 × 1080 on the software renderer (hundreds of milliseconds a frame: no phone is this slow, which is the point). The view went 100 → 90 → 80 → 70 → 60 % in the round's first seconds and stayed there; frames took about 445 ms at 90 %, 429 at 80 %, 382 at 70 % and 302 at 60 %, a third shorter. The round played to its end. |
| The same before "smaller has to pay" judged by the frames' real length | It went down to 60 % and then back to 100 %: every frame was so far over that the gain didn't show in the capped average it compared. That's the fault the run found; the test below holds it. |
| `dotnet test`, the governor (9 tests) | On target, nothing changes (nor a little over). Slow: a step every two seconds, to 60 % and no lower. A five-second stall changes nothing. Fine again: back up, 20 s a step, to the chosen scale and no higher. A phone that holds 30 at 90 % and not at 100 %: tries 100 % after 20, 40, 80, 160 and then every 300 s. A try that holds puts the wait back; a new scale from Settings starts it again. A phone held back by its processor: down to 60 %, back to 100 %, left alone five minutes. Smaller helping but not enough: stays small. Frames of 800 ms against 300: still told apart. |
| `dotnet test`, settings | On at first on a phone and for a phone's older settings; off on a computer; a choice is kept. 588 sim tests pass in all. |
| The other runs | The touch demo, the menus' touch demo and the level's smoke test pass with it built in (scripted runs don't start it). |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **Not seen on a phone.** Whether a phone's GPU is what holds it back (when this helps) or its processor (when it
  goes back up after ten seconds of trying), and how the softer picture looks on a real screen, need Tim's phone. The
  `RENDER:` lines in the log say what it did.
- **A 3D view drawn smaller than the screen hasn't been seen on a real phone at all** (Phase 6 left a phone at full
  resolution for that reason, after an engine bug with one kind of scaling; this uses the plain kind). If the picture
  goes wrong when it steps down, turning the setting off stops it.
- It can't tell a phone with room to spare from one without except by trying a sharper step, so now and then it will
  spend two seconds finding out.

## M7.7 — Two builds publishing at once

**Branch:** `claude/eager-cannon-c05kkv-publish-lock` (on M7.6)

Not an improvement to the game: a fault in CI that this phase's stack of pull requests ran into.

### What was wrong

Every CI run ends its Windows job by publishing the build as the "latest test build" release, the one `Play.bat`
updates from. Two pull requests of this phase (M7.4 and M7.5) were opened a minute apart, their two runs reached that
step together, and each failed the other's uploads ("HTTP 422: Validation Failed"): both Windows jobs went red, though
both builds had exported and played their round under Wine. Run again one at a time, both passed. Worse than a red
job, two runs that didn't happen to fail could leave the release with files from two different builds.

### What was built

- **The publishing takes turns.** The step's lines moved into `tools/ci/publish-test-build.sh`, which first takes a
  lock on the release: a small file that can be added only if it isn't there. A run that finds it waits for it to go.
  A lock left by a run that died is taken down after a quarter of an hour.
- **A test of it** that needs no GitHub: `tools/ci/publish-test-build-test.sh` stands a folder in for the release and
  publishes several builds at once. CI's first job runs it.

### Checks

| Check | Result |
|---|---|
| Before, against the stand-in (`--old`) | Two builds published at once: 20 times in 20, one failed or the release was left mixed. |
| After | Three builds at once, 20 times: all three succeeded every time and the release was one build's files, whole. A dead run's lock was taken down. With the lock held throughout, the run gave up and left the release alone. |
| On GitHub | This pull request's own CI publishes through the script. |

### Known issues

- The stand-in refuses a second file of the same name as GitHub does, but it isn't GitHub: the first real proof is
  this pull request's own run, and the next time two runs meet.
- The earlier pull requests of the stack still publish the old way, so pushes to two of them at once can still
  collide until they're merged.

## M7.8 (C) — A shorter wait for a round on a phone

**Branch:** `claude/eager-cannon-c05kkv-loading` (on M7.7)

### Why

Loading time is on the brief's list. A place takes 7 to 10 seconds to load on the machine here and, by Phase 6's rule
of thumb for a phone's cores, perhaps three times that on a phone, behind a card that says LOADING. The `Load:` line
every load prints says where the time goes, and one part of it was plain waste on a phone: scenery built and then
hidden.

### What was built

- **What the graphics preset doesn't show isn't built.** The phone's preset (and Low) show neither the things lying on
  the ground and the floors, with the puddles' ripples and the drips from the roofs, nor the old paint on the walls.
  They were all built as the place loaded, and then hidden. Now they're left out.
- **Pick a preset that shows them and they're built then**, once, in under a second (Settings, Video, or F12): the
  same scenery as loading with that preset gives.
- **An unseen puddle no longer splashes.** On a phone the puddles weren't drawn, but walking through where one would
  be still splashed and rippled. No puddle, no splash.

### How to run it

```bash
godot --headless --path game res://scenes/Level.tscn -- --level=thornwick_woods --preset=mobile --bot-match --time-limit=1   # the Load: line
godot --headless --path game res://scenes/Level.tscn -- --bot-match --time-limit=8 --no-art --preset=mobile --preset-then=medium
```

### Checks

Timed here, headless, with the art, on the mobile preset; the dressing is the step that changed. Run to run the other
steps wander by half a second, so the whole load is given as it was seen.

| Place | Dressing before | Dressing after | The whole load, before and after |
|---|---|---|---|
| Thornwick Woods (three loads each) | 4.1, 3.8, 3.7 s | 3.0, 3.2, 3.3 s | 10.0, 9.7, 9.1 s → 8.6, 8.9, 9.8 s |
| The Cold Store (two each) | 3.7, 3.9 s | 2.8, 2.9 s | 8.4, 8.2 s → 7.1, 7.4 s |
| Oxbarrow Works | 3.6, 3.6 s | 2.7, 2.5 s | 8.0, 7.8 s → 6.8, 6.6 s |
| The Hospital Wing | 3.2, 3.4 s | 2.6, 2.6 s | 7.7, 7.8 s → 8.3, 7.1 s |
| The Rail Yard | 3.4, 3.4 s | 2.5, 2.6 s | 7.9, 7.4 s → 8.3, 6.7 s |

| Check | Result |
|---|---|
| Medium picked two seconds into a round begun on the mobile preset | Built then, in 868 ms: 770 things on the ground, 835 on the floors indoors and 2,137 old paint splats on Oxbarrow Works, the same counts as a round loaded on Medium. CI's smoke suite now runs this (`match-preset-change`) and fails if what the preset shows wasn't built. |
| A round loaded on Medium, as before | The same dressing as ever: 770, 835 and 2,137 on Oxbarrow Works. The art match (5 v 5), the level's walk-through and the splat demo pass. |
| The mobile preset's benchmark | Unmoved. Here, before and after: the drive 751 draw calls at the 95th percentile, the round 828 (the budget is 850; CI's machine plays that round out a little differently and has drawn 741 on every commit of this stack), and the game's own work 2.4 and 2.6 ms a frame. |

### Known issues

- **It's 0.7 to 1.0 s of 7 to 10**, a tenth of the wait, not a transformation. The rest is the place itself: its
  meshes (2 to 3 s), the dressing that is shown (2.5 to 3 s: the weeds, creepers, markings, damp and graffiti), the
  characters and bots (1.5 s), the bots' map (0.7 s) and reading the data (0.9 s).
- **Still no sign of progress while it loads.** The card can't move while the place is built in one go; a bar that
  fills would mean taking the loading apart into steps, which is a bigger change than belongs in a small one.
- **Not timed on a phone.** The saving there should be the same share, so two or three seconds.
- Reading the game's data again for every round (0.9 s here) could be saved by keeping what the menu already read.
  Left alone for now: a round must not be able to change what the next one reads, and that needs checking first.

## M7.9 (C) — A buzz when you're hit

**Branch:** `claude/eager-cannon-c05kkv-haptics` (on M7.8)

### Why

The feel of hits is on the brief's list. On a computer a hit is a flash, a word and a sound in headphones. On a phone
the screen is small, your thumbs are over part of it and the sound is often off. A phone can do one thing a computer
can't: buzz in your hands.

### What was built

- **A buzz when a ball puts you out** (160 ms, as strong as the phone goes).
- **A short, light one when your ball puts someone else out** (40 ms, half strength): the hit marker, felt.
- **Nothing for each shot you fire.** Held, FIRE sends seven balls a second: that would be a drone, and a drain on
  the battery.
- **Settings, Controls, Vibration**, on at first (and for settings saved before it).
- The Android build now asks for the permission to vibrate. It's an ordinary permission: Android doesn't prompt for
  it, and the APK still installs over the last one.

### How to run it

```bash
godot --headless --path game res://scenes/Level.tscn -- --duel-demo --no-art     # counts the buzzes it asks for
```

### Checks

| Check | Result |
|---|---|
| `--duel-demo` | You put an opponent out, then you're put out: exactly one buzz asked for each ("buzzes asked: 1 for your hit, 1 for theirs"); the demo now fails otherwise. A computer is asked for none (it has nothing to shake) but counts them the same. |
| `--menu-touch-demo` | Finds **Vibration** among the touch settings. |
| `dotnet test` | The settings test holds the setting to on unless saved off. |
| The APK | CI's Android job now fails if the APK lacks the VIBRATE permission; this pull request's run builds one with it. |

### Known issues

- **Not felt.** That the phone really buzzes, and whether 160 and 40 ms at those strengths feel right, need Tim's
  phone. They're numbers in the data (`presentation.jsonc` → `touch.haptics`). Some phones ignore the strength and
  buzz at one level.
- A phone with its own vibration turned off, or in a power-saving mode, won't buzz.

## M7.10 (C) — The fire mode by touch

**Branch:** `claude/eager-cannon-c05kkv-fire-mode` (on M7.9)

### Why

The marker has two fire modes, semi-automatic and ramping, and a computer changes between them with B. A phone had no
way to. That mattered little while a held FIRE was one ball. Since M7.4 a held FIRE pulls the trigger seven times a
second, which is exactly what ramping wants: a touch player in ramping mode fires half as fast again by holding the
same button. So a phone needs the choice.

### What was built

- **A button for the fire mode**, saying the mode the marker is in: **SEMI** or **RAMP**. A tap changes it, as B does.
  In Minimal it's behind ···; in Classic it's a small button above USE.
- **In ramping mode a small RAMP shows by the air** in the phone's paint and air strip, brighter with two chevrons while
  the marker is at its full rate. The strip had no room for the big panel's mode line.
- Nothing about the modes themselves changes: after three pulls at five a second or faster the marker fires at its cap
  of 10.5 a second, for as long as the pulls keep coming.

![FIRE held with the marker in ramping mode: the row behind the three dots is open, its mode button lit and saying RAMP, and the strip by the air says RAMP with two chevrons](phase-7/c5-fire-mode.jpg)

The row behind ··· with the mode button lit, FIRE held, and the strip's RAMP at the marker's full rate (2400×1080, the
phone's renderer on Mesa).

### How to run it

```bash
godot --path game res://scenes/Level.tscn -- --touch --dpi=200     # the three dots, then SEMI; hold FIRE
godot --headless --path game res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=400
```

### Checks

| Check | Result |
|---|---|
| `--touch-demo`, both layouts | A tap on the button puts the marker in ramping mode and the button says RAMP; a 1.6 s hold on FIRE then sends 16 balls for about 11 pulls of the trigger, the marker ramping; a second tap is semi again and the button says SEMI. The new button is clear of the others and of the notch at every phone shape tried. Minimal passes its 60 steps at three shapes, Classic its 46 at two. |
| Drawn, as a phone draws it | The same demo at 2400×1080 on the Compatibility renderer (Mesa's OpenGL ES), the mobile preset: all 60 steps pass, and the picture above is its step "hold FIRE in ramping mode". |
| A layout without the button | The data's check refuses a layout that doesn't place `mode` once, or puts it among the wheel's buttons. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **Ramping empties the loader and the air half as fast again.** That's the marker's rule, the same on a computer.
- Where Classic's small button sits (above USE) is a first guess, like the rest of that layout's places.

## M7.11 (C) — A loading bar: the place built a part at a time

**Branch:** `claude/eager-cannon-c05kkv-loading-bar` (on M7.10)

### Why

A place takes seven to ten seconds to build on a computer and more on a phone, and for all of it the screen stood
still: on the menu's card saying what was loading, or, starting a round again, on the last frame of the round before.
Nothing said the game hadn't stopped. M7.8 left it as "would need the loading taken apart into steps".

### What was built

- **The place is built in ten parts, with a frame drawn before each.** The loading card has a bar that fills as they're
  done and a word on the one being built ("Mapping the ground for the bots", "Old paint and creepers", ...).
- **The card shows the place:** the menu's picture of it, its name and the round in a line.
- **The menu's card and the level's are the same card**, so one is taken for the other: the bar starts on the menu's
  and moves on the level's. A round started again (the pause menu's Restart, the summary's Retry) and a round
  with others get the card too, where they had a frozen frame.
- **A round is otherwise built exactly as before.** While the parts are built the level is paused and nothing of it is
  drawn; the last part (everyone in the round, the HUD, the sound, the round itself) runs in one frame, in its old
  order. A round with a seed plays out tick for tick as it did.
- **The menu's backdrop stops building once a round is loading**, and no longer leaves its sky and sun behind when a
  round is started in its first frames (a small old leak this turned up).

![The loading card on a phone-shaped screen: the place's picture, LOADING, Oxbarrow Works, the round in a line, a bar half filled and "Old paint and creepers" under it](phase-7/c6-loading.jpg)

Half way through a load, started from the menu's Start (2400×1080, the phone's renderer on Mesa).

### How to run it

```bash
godot --path game                                              # the menu: Play, Start
godot --path game res://scenes/Main.tscn -- --menu-play --bot-match --time-limit=20     # the same by script, a bot playing
# The card at each part, saved as a phone draws it:
xvfb-run -a -s "-screen 0 2400x1080x24" godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es \
  --resolution 2400x1080 res://scenes/Main.tscn -- --menu-play --touch --dpi=400 --preset=mobile --bot-match --time-limit=5 --load-shots=/tmp/load
```

Each load's `Load:` line now ends with what the frames between the parts took.

### Checks

| Check | Result |
|---|---|
| The whole headless smoke suite (55 runs) | Passes. Every level run in it now builds its place in parts; the new `menu-play` run starts a round from the menu's Start button and fails if the menu's card and the level's name different rounds. Its first run failed six of them, usefully: with the characters made a frame before the level un-paused, the pose checks (`--max-pop`, the gait check) saw their hands jump 30 cm to the marker. They're now made in the last part's single frame, as before. CI's run then failed one more, the gait check at 30 fps, by 0.02 cm: the round began one tick later in its frame than a round always had, and that check has no room (3.99 cm against a limit of 4.0). The last part now begins at a physics step, the second after the card's last frame, which puts a frame's ticks where they were: the check reads 3.9 here, and the same as before at 120 and 15 fps. |
| A seeded round, before and after | `--bot-match --seed=7` on Thornwick Woods (capture the flag, 4 v 4): the bot's position every ten seconds, the flags and the result are the same to the last digit as on the branch below; only the frame count is ten higher. |
| The networked rounds (`tools/ci/net-round.sh`) | Pass: a dedicated server and five players over UDP, four rounds on four areas, every copy ending each round with the server's result. And by hand, a game hosted by a player with one joined: two rounds, both copies agreeing; the second, in the same place, loaded in 2.2 s on each. |
| Drawn as a phone draws it | 2400×1080 and 1600×720 on the Compatibility renderer (Mesa's OpenGL ES), started from the menu's Start: the card and its bar at each of the ten parts, the picture fitted to the shorter screen with a margin above and below. |
| Drawn on the desktop's renderer | Forward+ on lavapipe, filmed from the menu's Start: the menu's card and the level's first frame are the same picture to the pixel; the bar moves through the parts; the next frame is the round, lit and whole. |
| A round started again | The card is up from the first frame, saying the same round, and the place loads in 2.1 s (8.1 s the first time). |
| A level that can't start | `--place=nope` and `--touch-layout=nope`: the card comes down and the reason is on the screen as before; headless, the run fails with it. |
| What the frames cost | Headless, 33 ms a load (ten frames) on loads of 8.2 s on average. Drawn on software OpenGL at 2400×1080, 0.6 s; with the place drawn behind the card it was 2.3 s, which is why it isn't. |
| The mobile benchmark | Passes as before (the drive and the round, drawn and timed): the load isn't part of what it measures. |
| `dotnet test` | 588 sim tests and 73 network tests pass. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **The bar moves in ten steps, not smoothly,** and not evenly: a part is a share of the wait measured on this
  computer (the biggest a fifth). A phone's shares will differ.
- **It stops at four fifths.** The last part, bringing everyone on, is built in the same frame the round starts in, so
  the bar never shows it done: the card gives way to the round.
- **The frames cost a little:** ten frames more per load. On software OpenGL here that's 0.2 to 0.6 s of 7 to 10 s; a
  phone's GPU draws the card in a few milliseconds a frame.
- **After the first round the wait is short** (about 2 s here, against 8): the painted textures and the characters'
  animation sets are kept between rounds. The first round's wait is still the long one; see What's next.
- Started from the command line without the menu, the card has no name or picture until the data is read.
- **The gait check at 30 fps has no margin** (3.9 to 4.0 cm against 4.0, depending on which ticks a frame shows): it's
  the one that caught this part out, rightly, but a hair more and it would fail on nothing. Its limit is Phase 5's and
  wasn't touched.

## M7.12 (C) — A shorter first load: the dressing's pictures painted on other cores

**Branch:** `claude/eager-cannon-c05kkv-paint-ahead` (on M7.11)

### Why

M7.11 showed where the first place's wait goes. A quarter to a third of it was painting: the worn markings, creepers,
damp, graffiti, old paint and stains are cards cut from pictures painted in code as the place loads, on the main
thread, in the middle of the dressing. They're kept once painted, which is why a second round loads so much faster,
but the first round after starting the game is the one everyone waits for.

### What was built

- **The pictures are painted on other cores while the main thread builds the place.** Painting is plain arithmetic and
  needs nothing of the place but its name, so it starts as soon as the level knows which place it is. By the time the
  dressing wants a picture, it's done.
- **Not on every core.** All but two paint (two of this machine's four; at most four), the first wanted first. Painting
  on all of them at once crowded the main thread, and half the gain went on everything else getting slower.
- **If a picture isn't done when it's wanted, the main thread paints too** rather than stand and wait. So on a
  two-core phone it's still better than before, though by less.
- **The pictures are the same to the byte.** A check (`--paint-check`) paints each again the old way and compares; CI
  runs it.
- The loading bar has eight parts now, not ten: with the painting gone, what's left of the dressing is two.

### Measured

The first load after starting the game, art on, headless, on this four-core machine:

| Place, preset | Before | After | Saved |
|---|---|---|---|
| Thornwick Woods, mobile | 9.7 s | 8.2 s | 1.5 s (16 %) |
| Oxbarrow Works, mobile | 8.0 s | 5.7 s | 2.2 s (28 %) |
| Hospital Wing, mobile | 7.7 s | 6.2 s | 1.5 s (20 %) |
| Cold Store, mobile | 7.8 s | 5.9 s | 1.9 s (24 %) |
| Rail Yard, mobile | 8.2 s | 5.6 s | 2.6 s (32 %) |
| Thornwick Woods, High | 10.6 s | 7.8 s | 2.8 s (26 %) |
| Oxbarrow Works, High | 8.7 s | 5.7 s | 3.0 s (34 %) |

The dressing itself went from about 3 to 4.4 s to about 0.7 to 1.1 s, and never waited for a picture. With one
painting core instead of two (Oxbarrow at High), the load was 6.3 s: the main thread painted five of the ten pictures
itself. A second load in the same session is unchanged (about 2 s: nothing to paint).

### How to run it

```bash
godot --headless --path game res://scenes/Level.tscn -- --bot-match --time-limit=5 --level=thornwick_woods --preset=high
#   the "Level dressing:" line ends with what was painted where; the "Load:" line has the times
godot --headless --path game res://scenes/Level.tscn -- --bot-match --time-limit=5 --preset=high --paint-check --paint-cores=1
```

### Checks

| Check | Result |
|---|---|
| The pictures, byte for byte (`--paint-check`) | Thornwick Woods, the Cold Store and Oxbarrow Works at High: all ten pictures painted ahead are the same as painted in place. With one painting core, the five the main thread painted itself and the five from the other core too. CI's smoke suite runs both. |
| The whole headless smoke suite (57 runs) | Passes, with the two paint checks in it. |
| Drawn | Oxbarrow Works at High on the desktop's renderer (Forward+ on lavapipe): the stencilled bay numbers, the creepers, the old paint and the damp are where they were (the picture below). |
| The networked rounds, `dotnet test` | Pass: four rounds with a dedicated server and five players; 588 sim tests and 73 network tests. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

![A warehouse front at Oxbarrow Works: BAY 2 and BAY 3 stencilled over its doors, creepers at the foot of the wall, old paint splats on the brick](phase-7/c7-painted-ahead.jpg)

Oxbarrow Works with its markings, creepers and old paint painted on other cores while the place was built.

### Known issues

- **Only the first load of a place gains.** Later ones had nothing to paint already.
- **A phone's gain is unknown.** It has more cores than this machine, and slower ones; the painting is the same work.
  The log's `Level dressing:` line says how long the dressing waited for its pictures.
- **More memory for a moment.** Up to ten pictures' pixels are held at once while they wait to be made into textures
  (about 40 MB at High), where they were painted and handed over one at a time.
- What still makes the first load long is on the main thread and tied to the engine: the world's meshes, the bots'
  map of the place, and fitting the characters' animations to their models (1.3 s, also kept after the first round).

## M7.13 (C) — A phone's round pauses when the app is left

**Branch:** `claude/eager-cannon-c05kkv-app-left` (on M7.12)

### Why

A phone's game is interrupted all the time: a call, the home button, the notifications pulled down for a look. Only the
touch controls took notice (they let go of every finger). A round of your own carried on behind whatever had come up,
so you came back out, or to a round that had moved on without you; sent to the background, it froze and picked up
mid-fight the instant the game was back on the screen.

### What was built

- **On a phone, leaving the game pauses a round of your own**, and it waits at the pause menu: Resume when you're
  ready. "Leaving" is the app sent to the background, or something coming up over it.
- **A round with others isn't paused:** it can't wait for one player. It's as it was: your fingers are let go.
- **A briefing or a summary is left as it is:** nothing's running to pause.
- **A computer is unchanged:** switching to another window pauses nothing, as before.

![The pause menu over a stopped round on a phone-shaped screen: Paused, with Resume, Settings, Restart and Quit to menu](phase-7/c8-app-left.jpg)

A round of your own after the game was told the app had been left: stopped, the pause menu waiting (2400×1080, the
phone's renderer on Mesa).

### How to run it

```bash
godot --headless --path game res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=400
#   its steps "the app is left on the briefing", "the app is left: the round is paused" and "back in it, tap Resume"
```

### Checks

| Check | Result |
|---|---|
| `--touch-demo`, both layouts and in third person | Told the app has been left during the briefing, nothing opens over it. Told so mid-round, the pause menu is up and the round stopped; a tap on Resume puts you back in control. Minimal passes its 63 steps, Classic its 49. |
| Drawn, as a phone draws it | The same demo at 2400×1080 on the Compatibility renderer (Mesa's OpenGL ES), the mobile preset: all 63 steps pass; the picture above is its step "the app is left: the round is paused". |
| The whole headless smoke suite | Passes (57 runs), and `dotnet test`. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **Not tried on a phone.** The demo sends the game the notice a phone sends; that a real call or the home button
  sends it, and that the menu is there on coming back, needs Tim's phone. On some phones the notification shade may
  not count as leaving.
- A round with others carries on while you're away, as before: you may come back out.

## M7.14 (C) — A phone's still screens aren't drawn again

**Branch:** `claude/eager-cannon-c05kkv-idle-drawing` (on M7.13)

### Why

Heat and battery are on the brief's list, and a phone spends a lot of its time on screens where nothing moves: the
menu, the lobby, a round paused because a call came in (M7.13). The engine drew all of them again every frame all the
same: the whole screen, 30 times a second, and for a paused round the whole place behind the menu.

### What was built

- **A menu nobody is touching isn't drawn again.** On a phone the menus and the lobby are drawn only when something on
  them changes: a tap, a scroll, a list filling in.
- **A paused round is a picture.** The screen as it stood is kept under the pause menu and nothing of the place is
  drawn until Resume. (Asking the engine to draw only on changes wasn't enough here: a 3D view asks for the next frame
  by itself, paused or not.)
- **A round is drawn every frame, as before**, and so is everything on a computer.

![The pause menu over the round as it stood: the same paused screen as before, now a picture](phase-7/c9-paused-still.jpg)

A paused round on a phone-shaped screen. It looks as it did; what's behind the menu is now a picture of the round, and
in the second this was up nothing was drawn (2400×1080, the phone's renderer on Mesa).

### Measured

Drawn on Mesa's OpenGL ES, the phone's preset:

| Screen, left alone | Frames drawn, before | After |
|---|---|---|
| The title screen, 5 s | 304 | 0 |
| A paused round, a second of the touch demo (10 frames at the run's rate) | 10 | 0 |

### How to run it

```bash
xvfb-run -a -s "-screen 0 1600x720x24" godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es \
  --resolution 1600x720 --fixed-fps 30 res://scenes/Main.tscn -- --menu-touch-demo --dpi=300
#   "the title stood still for 60 frames and was drawn N times" (with the mobile preset saved: none)
```

### Checks

| Check | Result |
|---|---|
| Drawn: the menu touch demo with the phone's preset | The title, left alone for 60 frames, is drawn 0 times; the taps and drags that follow all still do their jobs (14 steps). With a preset that has the place behind the menus, all 60 are drawn, as they should be. |
| Drawn: the touch demo at 2400×1080 | A paused round stands a second and is drawn 0 times (10 before); the picture under the menu is the round without the touch buttons; Resume brings the live round back. All 64 steps pass. |
| What keeps a paused round drawing | Found by switching things off one at a time while paused: every node of the level hidden, still drawn every frame; the 3D pass off, never. So the pass goes off and a picture stands in. |
| Headless (CI) | Nothing is drawn headless, so the demos check the switches there: idle in the menus and while paused, not in a round; and the menu's own check fails a computer whose menus are idle. |
| The whole headless smoke suite, `dotnet test` | Pass: 57 runs; 588 sim tests and 73 network tests. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **What it saves on a phone isn't measured:** there's no phone here to read a battery or a temperature from. What's
  measured is that the frames aren't drawn.
- **Settings changed from a paused round show when you resume:** the picture behind the pause menu is the round as it
  stood. On a computer they still show at once.
- **On a phone the pause menu comes up a frame later** than it did: the touch buttons go first, a frame is drawn
  without them, and the picture is that frame. (Taken at once, the picture had the buttons in it, dimmed under the
  menu, a pause button among them that did nothing.)
- A phone on a preset with the place behind the menus (not the one it starts on) draws its menus every frame: the
  camera there keeps moving.

## M7.15 (C) — Fewer draw calls on a phone: the buggies

**Branch:** `claude/eager-cannon-c05kkv-draw-calls` (on M7.14)

### Why

Frame rate and heat on a mid-range phone are the first thing on the brief's list for this part. What a phone's GPU is
asked for can be counted here, though its frame rate can't: the phone's preset is held to 850 draw calls a frame on
the busiest place (Phase 6), and a team round on Thornwick Woods asked for 828 at its worst twentieth. That's inside
the budget with nothing to spare, so before anything is added it was worth knowing what the draw calls are spent on.

### What was found

The mobile bench's team round (4 v 4, seed 7), with one group of things hidden at a time:

| Hidden | Draw calls, median | 95th percentile | That group's share |
|---|---|---|---|
| nothing | 514 | 828 | |
| the world: buildings, props, ground, woods, horizon | 263 | 366 | 251 / 462 |
| **the buggies and their tracks** | 409 | 694 | **105 / 134** |
| doors, pickups, the objective | 485 | 772 | 29 / 56 |
| the dressing (all 17 kinds) | 500 | 802 | 14 / 26 |
| the woods alone | 489 | 806 | 25 / 22 |
| the characters | 503 | 817 | 11 / 11 |
| the weeds | 509 | 824 | 5 / 4 |

Five buggies were a fifth of the frame: more than every character, weed, door and piece of dressing together. Each
wheel and each damper was its own draw, twice over with its shadow: 44 draws a buggy.

### What was built

- **A buggy's four wheels are drawn at once, and its four dampers.** 16 draws a buggy where there were 44.
- **The dampers and the steering wheel cast no shadow.** They're thin, up under the arches and inside the cage.
- **A tyre's dust isn't drawn when there isn't any.** A parked buggy's four sprays were each a draw of nothing.
- A buggy looks as it did.

![A buggy at 31 km/h on the gravel track, seen from close behind: wheels, body and cage as before](phase-7/c10-buggy.jpg)

### Measured

The same round, drawn as a phone draws it (the Compatibility renderer on Mesa):

| | Draw calls, median | 95th percentile | Most | Triangles, median |
|---|---|---|---|---|
| Before | 514 | 828 | 916 | 476,000 |
| After | 458 | 748 | 832 | 476,000 |

That's 56 fewer at the median and 80 at the 95th percentile (a tenth), with the budget's headroom gone from 22 to 102.

### How to run it

```bash
tools/ci/mobile-bench.sh godot          # CI's four runs: the drive and the round, drawn and timed
# The round with something hidden, to see what it costs (--bench-hide takes node names, * for any):
xvfb-run -a -s "-screen 0 1280x720x24" godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es \
  --audio-driver Dummy --resolution 1280x720 --fixed-fps 5 res://scenes/Level.tscn -- --level=thornwick_woods --mobile-bench \
  --bot-match --fast --time-limit=90 --mode=teams --size=4 --seed=7 --bench-hide=Vehicles,Tracks
```

### Checks

| Check | Result |
|---|---|
| The mobile bench, all four runs | Pass. Drawn: the round 458 draw calls at the median and 748 at the 95th percentile (514 and 828 before); the drive 479 and 715 (507 and 764). Timed headless: the game's own work 2.6 ms a frame in the round (2.9 before: fewer nodes to place) and 2.4 ms on the drive. |
| A buggy, filmed before and after | The vehicle demo from close behind on the phone's renderer: parked and at low speed the two films are the same to the pixel; at speed they differ only where the tyres' dust is, which is different every run (two films of the same build differ as much). |
| The whole headless smoke suite, `dotnet test` | Pass: 57 runs (the vehicle demo, the third-person and touch demos' drives and the rounds bots drive in among them); 588 sim tests and 73 network tests. |
| The APK | Built by CI's Android job for this pull request (**Pb-android**). |

### Known issues

- **Draw calls aren't frame rate.** Fewer is less work for a phone's GPU driver and its CPU, but what it's worth in
  frames a second or degrees needs a phone.
- **The world is the other half** (251 of the 514, 462 at the 95th percentile): its buildings and props are a mesh for
  each material in each 24 m square. Hidden a part at a time (after the change above: 458 / 748): the props and
  building details built in code are 98 / 184, the walls' and floors' meshes 53 / 110, the ground with what's round
  it and the horizon 61 / 115. Bigger squares would be fewer draws and more triangles off the screen's edge; which a
  phone's GPU would rather have needs the phone, so that's left.

## M7.16 (C) — A round's own screens on a phone

**Branch:** `claude/eager-cannon-c05kkv-round-cards` (on M7.15)

### Why

Phase 6 and Part A looked at the menus on a phone's screen, and at the round while you play it. Nobody had looked at
the round's own cards there: the briefing, the pause menu and its settings, the buttons for watching the others once
you're out, the summary. Taken as pictures at a phone's shapes, two of them were wrong:

- **The summary ran off the bottom of the screen.** It's laid out for a computer, in one column some 590 of the
  interface's pixels tall; a phone's screen is 480 to 560 of them. The numbers stopped part-way down and the buttons
  (Retry, Level select, Main menu) were below the screen's edge, to be found by dragging the card up. After every round.
- **Buttons named keys a phone hasn't got:** "Next player (Space)" and "Skip to summary (Enter)" while you watch the
  others, and "(Enter; Esc to leave it)" on the line a chat message is typed in.

### What was built

- **The summary fits a phone's screen.** Where the screen is too short for one column, the numbers go beside the
  verdict: where and which round across the top, the verdict on the left with the buttons under it, the numbers on the
  right. The verdict's side takes what the numbers leave of the screen's width: its words wrap, and its buttons go on
  to a second line, where that's narrow. A number too long for its share wraps too, so the card is never wider than
  the screen. A computer's summary is as it was, and a tablet's (its screen is tall enough for the column).
- **No keys named on a phone.** The buttons say "Next player" and "Skip to summary" (a tap anywhere else is the next
  player too, as a click is on a computer), and the chat line says "To everyone" or "To your side".
- **A check, so it stays so.** The round tour (`--round-tour`: a round's screens from briefing to summary) now checks
  each screen as it leaves it, and ends with SMOKE PASS or FAIL: every button on the screen (the settings' may be in
  the page that scrolls to them), nothing past the right edge, and on a phone no words on show that name a key. CI
  runs it at three phone shapes. The menus' touch demo looks for key names in the menus too (it found none).
- **The round tour works on rounds whose opponents all start indoors** (a VIP escort in the hospital wing, a case to
  retrieve at the works). Its scripted duel wanted an opponent out in the open and, finding none, ended the run as it
  began. It now takes one indoors where there's none outside, and the ball that puts you out comes from nearer where
  walls are close.
- **`--demo-shots=DIR` on the round tour** saves each of its screens at the window's own size (a film is always
  1600 × 900, so a phone-shaped picture comes from this).

![The round summary on a small phone's screen, before and after: before, a tall card cut off at the bottom with no buttons in sight; after, a wide card with the verdict and Retry, Level select and Main menu on the left and the numbers on the right](phase-7/c11-summary.jpg)

The summary on a small phone's screen (1600 × 720 at 300 dpi, the phone's renderer on Mesa). Above, as it was: the card
is taller than the screen, and Retry, Level select and Main menu are below its edge. Below, now.

![Watching a teammate from behind after being put out, on a phone-shaped screen: "Watching Ferret", and two buttons, Next player and Skip to summary](phase-7/c11-watching.jpg)

Watching the others once you're out: the buttons name no keys.

### How to run it

```bash
# A round's screens checked at a phone's shape, headless (CI's three are in tools/ci/smoke-test.sh, "round-phone"):
godot --headless --path game res://scenes/Level.tscn -- --round-tour --touch --no-art --dpi=300 --screen=1600x720 \
  --mode=teams --size=4 --objective=flag --level=thornwick_woods
# The same drawn as a phone draws it, each screen saved at the window's size:
xvfb-run -a -s "-screen 0 1600x720x24" godot --path game --rendering-method gl_compatibility --rendering-driver opengl3_es \
  --resolution 1600x720 --fixed-fps 30 res://scenes/Level.tscn -- --round-tour --touch --dpi=300 --preset=mobile \
  --mode=teams --size=4 --objective=flag --level=thornwick_woods --demo-shots=/tmp/cards
```

### Checks

| Check | Result |
|---|---|
| The round tour at a phone's shapes, headless | A team round for the flag on Thornwick Woods at 1600 × 720; a free-for-all and a retrieve at the works at 1920 × 1080 (16:9, the narrowest a phone's interface gets: 853 across); a VIP escort in the hospital wing at 2400 × 1080; a room to hold in the cold store; a solo round at the rail yard. Each passes, every screen. CI runs the first, the free-for-all and the escort. |
| The same with the summary and the spectating buttons put back as they were | Fails, as it should: "summary: off the screen: Retry, Level select, Main menu" and "watching the others: names a key". |
| Drawn, as a phone draws it | The tour at 1600 × 720, 2400 × 1080 and 1920 × 1080 on the Compatibility renderer (Mesa's OpenGL ES), the mobile preset, with a team round, a free-for-all (the placing's row) and an escort: passes, and the summary is all on the screen in each. The pictures above are from the first. |
| The longest words | Put in by hand for one run: the longest headline, a sentence of three lines, a way out's name for a number, a line of note and the two buttons of a game with others. At the narrowest shape (853 × 480) the headline and the number wrap and the card is 458 of the 480 tall; at 1067 × 480 it's shorter. All of it on the screen in both. |
| A computer's screens | The tour at 1600 × 900, drawn and headless: passes. The summary is the same card as in the build before: laid over each other, its pixels differ by at most 4 parts in 765 (the scene behind shows faintly through it, a moment apart). |
| The whole headless smoke suite | Passes (60 runs: the three new ones, and the menus' touch demo now looking for key names), and `dotnet test` (588 and 73). |

### Known issues

- **Not tried on a phone.** The pictures are a phone's shapes and a phone's renderer, on a computer. Whether the summary
  reads well at arm's length, and its buttons are comfortable (6 mm tall, as every menu button is), is for Tim's phone.
- **The briefing is still longer than a phone's screen.** Its Start and Back come first (Phase 6) and the rest scrolls:
  a paragraph on the place, five to seven lines of rules, and the plan.
- **The summary of a game with others wasn't seen from a hosted game by touch.** Its note and its two buttons were put
  into the card by hand for one run (the longest words, in the checks above); the card is built by the same code
  either way.
- A tablet keeps the computer's summary, in one column: its screen is tall enough for it.

## What couldn't be tested without a real device

As in Phase 6: there's no phone here, no Android emulator and no GPU. The touch controls are driven by simulated
touches (the events a phone sends), the screen is drawn as a phone draws it on Mesa's software OpenGL ES, and the APK is
built and checked, not run. What only Tim's phone can show for this phase is listed under each part's known issues.
In short, in the order it would be noticed:

- whether the smaller, fainter buttons are found by thumb, and the swipe down from JUMP (M7.1);
- how third person feels: the camera's distance, the look's speed, VIEW being behind ··· (M7.2);
- whether holding FIRE at seven a second, and the look slowing on an opponent, feel right (M7.4, M7.5);
- that the phone buzzes when you're hit, and how hard (M7.9);
- that a call, the home button or the notifications pause your round, with the pause menu there when you're back
  (M7.13);
- how much cooler and longer-lived the phone is in the menus and paused (M7.14);
- what a tenth fewer draw calls is worth in frames a second (M7.15);
- whether the summary, its numbers now beside the verdict, reads well at arm's length (M7.16);
- how long a place takes to load on it, whether the bar's steps come evenly, and how much painting on its other
  cores saves (M7.11, M7.12). The log's `Load:` and `Level dressing:` lines have each part's time;
- whether the frame rate holds, and if not, whether the view stepping down is what brings it back, and how the softer
  picture looks (M7.6). The log's `RENDER:` lines say what it did.

## What's next

Things this phase found and left, for Tim to pick from:

- **The numbers above, once they've been felt on a phone.** Each is a line of data.
- **The rest of the first round's wait** (M7.12 took a sixth to a third off it). What's left is tied to the engine
  and the main thread: the characters' animations fitted to their models (1.3 s, once a session), the world's meshes,
  and the bots' map of the place, which could be made on another core beside the world.
- **A host's say** over what a player may turn on in a game with others: third person, aim help, auto-fire.
- **The gear locker** the spec has and no phase has built: the brief for third person expected its clothes to show.
- **Publishing the test build only from one place.** Every pull request's CI run replaces the "latest test build"
  that `Play.bat` updates from, so it's whichever draft finished last (M7.7 stopped two of them colliding; it didn't
  change who publishes).
