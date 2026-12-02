# Phase 7 — A cleaner phone screen, a third-person camera, and steady improvements: plan

> **Status: built (2026-11-30), as nine draft pull requests, #23 to #31, none merged; the [report](reports/phase-7.md)
> lists them.** Tim's brief for this phase (below) says what to build and in what order,
> so it's taken as the go-ahead, with the defaults chosen here; each part lands as its own draft pull request, stacked on
> the one before (the first on Phase 6's last, #22), with its own part of the [report](reports/phase-7.md). Technical
> design: [architecture.md §20](architecture.md#20-phase-7-a-cleaner-phone-screen-a-third-person-camera-and-steady-improvements).
> Everything in [spec.md](spec.md) still applies: the sim decides every outcome, metric units, original IP, data files,
> tests. Nothing is merged, no v0.5.0 tag, no store or iPhone work, and the desktop game plays as it did.

## Your direction

The brief, verbatim (2026-11-30):

> **A. The phone screen: far fewer controls in the way (top priority).** Tim plays on an Android phone and says there
> are too many controls and they take over the screen. Make the round mostly the game, not buttons:
> - Cut what's always on screen to the essentials: move stick (appears where the left thumb lands, invisible otherwise),
>   look by dragging on the right, FIRE, and one or two more at most (e.g. AIM and JUMP). Everything else becomes
>   contextual (the use button only when there's something to use; RELOAD only when the loader is low or by tapping the
>   ammo readout; CROUCH by a swipe down or a small button) or moves into a compact expandable cluster.
> - Smaller, more see-through buttons by default; less HUD clutter on a phone (the ammo/air panel smaller and tucked
>   into a corner, top bar thinner). Buttons fade further when untouched for a few seconds.
> - Optional: tap-to-fire on the right side or auto-fire when the crosshair is on an opponent, as a setting (default
>   off), if it fits cleanly.
> - Keep Settings > Controls for size, opacity, left-handed, and add a "layout" choice (Minimal default / Classic, which
>   is today's).
> - Show before/after screenshots at a phone shape (e.g. 2400x1080 and 1600x720) in the report.
>
> **B. A third-person camera (GTA-style over-the-shoulder).** Tim wants a camera view like GTA 6: behind and over the
> shoulder of the player, who is visible holding the paintball marker.
> - A camera toggle (desktop key, e.g. V; a small camera button on the phone; a setting for the default view). First
>   person stays the default unless Tim later says otherwise.
> - Over-the-shoulder offset (right shoulder, swap shoulder option), camera collision with walls so it never clips
>   through, smooth follow, aim mode pulls the camera in closer. Shots still go where the crosshair points (raycast from
>   the camera to find the aim point, fire from the marker toward it, handle the case where a wall is between the marker
>   and the target).
> - The player's own body and marker must render and animate properly in third person (walk, run, crouch, aim, reload,
>   in a buggy with its own chase-camera framing). Use the existing character and gear art (the gear locker clothes
>   should show).
> - Works on the phone too (the touch controls stay as in part A). Multiplayer: what other players see is unchanged;
>   it's only the local camera.
> - Screenshots on Thornwick Woods and the cold store, on foot, aiming and in a buggy.
>
> **C. Keep improving the game.** After A and B, pick the improvements with the biggest effect on how the game feels
> and plays, especially on a phone (frame rate and heat on a mid-range phone, loading time, readability, bots, game
> feel of firing and hits). Do them as small separate PRs, each verified in the game, with a short note of why.

With it: start from `claude/eager-cannon-c05kkv-android-fix` (draft PR #22), one draft PR per part with green CI and the
Pb-android APK (the same debug key, so it installs over the last); verify every change in the running game, with
screenshots in the report; update [android.md](android.md), this plan and the report as it goes; finish and push each
part before starting the next.

## A. The phone screen (M7.1)

How I've read it:

| You said | What it becomes |
|---|---|
| Too many controls, they take over the screen | Two **layouts** for the touch controls, in the data (`presentation.jsonc` → `touch.layouts`): **Minimal**, the one a phone now starts on, and **Classic**, Phase 6's, unchanged. Minimal has three buttons always up (it had six, and the stick's ring) and a HUD drawn in a strip along the top. |
| The stick invisible until the thumb lands | In Minimal there's no ring where the stick waits: it's drawn only under your thumb, wherever on the left it lands. |
| FIRE and one or two more (AIM and JUMP) | **FIRE**, **AIM** and **JUMP** by the right thumb; a small **pause** and **···** (more) in the top corner. Each is smaller than Classic's (FIRE 13 mm from 15, the others 9 from 10–12). |
| USE only when there's something to use | As before: it comes up saying what it'll do (GET IN, OPEN, CLIMB) and goes again. In Minimal the line of text under the crosshair that said the same is left out. |
| RELOAD only when the loader's low, or by tapping the ammo readout | RELOAD comes up when the loader is below the HUD's "low" mark (a fifth) with paint left in a pod, and goes while you refill. A tap on the ammo readout refills at any time. |
| CROUCH by a swipe down or a small button | A finger put on JUMP and drawn down crouches you (a chevron under JUMP hints at it); the button then says STAND, and a tap stands you up. Drawn down while you sprint, you slide. JUMP jumps as the finger lifts (it can't know it's a tap sooner). CROUCH is also behind ···. |
| A compact expandable cluster | **···** opens a row under the top corner: **SCORES** (held), **CROUCH**, **RELOAD** and, playing with others, **CHAT**. It shuts at a second tap, or by itself after 4 s left alone. |
| Smaller, more see-through, fading when untouched | Minimal draws its buttons at 75 % of the settings' opacity. A button left alone for 3.5 s fades over a second to 45 % of that; touching it brings it back, a button that's held or on (AIM, STAND) stays solid, and one that has just come up (USE, RELOAD) starts solid. |
| The ammo/air panel smaller, in a corner; the top bar thinner | In Minimal the panel is a strip beside pause and ···: the loader and its count, the pods, the air as a bar (190 × 34 interface pixels against 300 × 150). The clock and the in/out icons are two thirds the size, hard against the top edge; the kill feed and the objective's line move up under them; subtitles, toasts and warnings are narrower and lower, between the thumbs. |
| Less HUD clutter on a phone | A real round on a phone also drew the developer's read-out (frame time, the sim's tick, balls, splats, draw calls) over the top corner, with no F4 to put it away: Phase 6's pictures came from the demo, which hides it. It's off on a phone now; Settings, Video has **Show frame rate** for a small "30 fps" in the corner instead. |
| At the wheel | Not in the brief, but the same complaint: Classic has five buttons there, and its GAS under the right thumb leaves nothing to look round or fire with. In Minimal the stick is the pedals too (forward to go, back to brake and then reverse, sideways to steer), which leaves **FIRE** and a small **HANDBRAKE**, and the right thumb to look and shoot as you drive. GET OUT comes up once you're slow enough. |
| Optional: tap-to-fire, auto-fire, default off | Both, in Settings, Controls, both off at first. **Tap to fire**: a quick tap on the looking side fires a ball. **Auto-fire**: while your crosshair is on an opponent you can see within 30 m (further, a ball has dropped too far to land where the crosshair is), the trigger is pulled for you seven times a second. They're pulls like a finger's: the marker's rate cap, loader and air rule as ever, and a server sees ordinary commands. |
| Settings: size, opacity, left-handed, and a layout choice | Kept, with **Layout** (Minimal or Classic) first. Settings saved before there were layouts take Minimal, so the next build Tim installs starts on it. |
| A new player won't know the gestures | Your first three rounds by touch start with a line under the top bar, for eight seconds: "Draw a finger down from JUMP to crouch. Tap the ammo to reload. The three dots have more." |
| Before/after at 2400 × 1080 and 1600 × 720 | The touch demo (`-- --touch-demo`) saves the screen at each of its steps (`--touch-shots=DIR`), drawn as a phone draws it (the Compatibility renderer on Mesa's OpenGL ES, the mobile preset), at both shapes, from Phase 6's build and from this one. |

Checks: the touch demo plays both layouts (CI runs Minimal at three phone shapes and Classic at one); the menus' touch
demo finds the new settings; a sim test covers the new settings and a file saved before them.

## B. The third-person camera (M7.2)

How I've read it:

| You said | What it becomes |
|---|---|
| A camera behind and over the shoulder, the player visible holding the marker | A second view, **third person**: the camera sits behind your eyes, to the marker's side and a little above (the distances are data, `presentation.jsonc` → `thirdPerson`), looking where you look. Your own body is the one the game already makes for your shadow and for the spectator's camera: the character you picked, in your side's colours, with the marker, loader and bottle in its hands, posed and animated like everyone else's (walking, running, crouching, leaning, sliding, refilling from a pod, climbing, sitting in a buggy). In third person it's drawn whole, and the first-person marker isn't. |
| The gear locker's clothes should show | There's no gear locker yet (it's in the spec; no phase has built it), so there are no clothes to choose. What there is to choose is the character, one of three, and until now only in Play with others: alone you were always the first. **Settings, Gameplay, Character** now picks it for both, and it's who you see. |
| A toggle: a desktop key (e.g. V), a camera button on the phone, a setting for the default view; first person the default | **H** on a computer (V is the slide), **VIEW** behind ··· on a phone (in Classic, in the top row), and **Settings, Gameplay, View** (first person or third). The key and the button change the setting, so the game comes back in the view you left it in; a new player starts in first person. `--third-person` starts a run in it. |
| Over the right shoulder, with a swap | The camera is on the side the marker's on. The game already has a shoulder swap (X, the middle mouse button, the pad's right stick; it matters for shooting round left-hand corners): the camera crosses with the marker. By touch, **SWAP** behind ···. |
| Camera collision, so it never clips through | The camera is a small ball swept against the level the paint and the bots meet (walls, floors, ground, props, trunks, doors, buggies), from your head out to the side and then back to its place: it stops short of anything in the way, at once, and eases back out when there's room. With your back to a wall that leaves it beside your head, looking past it (a straight line from head to place would bring it in behind your head, which would fill the view). All but inside you, your body isn't drawn. |
| Smooth follow | The camera turns with your look at once (no lag in aiming) and follows your eyes' position on a short spring, so steps, the crouch and stairs don't jolt it. |
| Aim mode pulls the camera in | **AIM** (a tap by touch, as now; held on a computer: the right mouse button or the pad's left trigger, new) brings the camera in closer over the shoulder, narrows the view and slows the look, as AIM already does in first person. Nothing the sim decides changes. |
| Shots go where the crosshair points | The sim is untouched: it still fires from the marker's muzzle toward what the *eye's* ray meets. In third person the game finds what's under the crosshair along the camera's ray (the level and other players, from level with your eyes on, so nothing between the camera and you counts), and sends, as your aim, the direction from your eyes to that point. The body turns to it, the marker points at it, and the ball goes there. Moving stays relative to the camera. Bots and joined players get ordinary commands: what others see is unchanged. |
| A wall between the marker and the target | The camera, above and beside you, can see what your marker can't reach: over the cover you're crouched behind, or past a corner your marker is still behind. The sim's rule is paintball's: the ball breaks on what's in its way. So the HUD shows it: when the ball's path from the muzzle ends somewhere other than under the crosshair, a small mark is drawn where it will break. |
| In a buggy, its own chase-camera framing | Behind and above the buggy, further back, turning with it as the first-person view does, still free to look round; the view widens with speed as it does from the seat; the seat's head sway and shake are left out. You're drawn at the wheel (hands on it, the marker on its sling until you fire). The speed and gear, drawn under the crosshair from the seat, would be over the buggy: from behind they go up under the top bar. |
| Works on the phone, the touch controls as in part A | The same touch controls; VIEW and SWAP join what ··· opens. |
| Multiplayer unchanged for others | It's the local camera and the local choice of aim point. A joined copy sends the same commands; hits are the server's as before. |
| Screenshots on Thornwick Woods and the cold store, on foot, aiming and in a buggy | `-- --third-person-demo`: a scripted walk in third person (stand, walk, run, crouch, aim, fire at a wall and check the ball lands under the crosshair on both shoulders, refill, back up to a wall, fire over cover, get in a buggy and drive), which also checks every frame that nothing stands between your head and the camera. It runs headless in CI, and drawn for the pictures. Only Thornwick Woods has buggies, so the buggy's pictures are from there. |

One thing to say plainly: a third-person view sees over and round cover that a first-person view can't, so against
other people it's an advantage for whoever uses it. The brief asks for it as it is; a host's switch to forbid it can
come later if it's wanted.

## C. Improvements (M7.3 on)

Picked after A and B, each its own small pull request with a note of why. Found while working on A, for that list:

- **Capture the flag and VIP escort couldn't be started by a person (M7.3, fixed straight after A, out of turn).** The
  briefing card had no words for their goal and threw as it was built, so the round stopped with "The round couldn't
  start" (before Phase 6, a grey screen). It has been so since the two modes were added in Phase 5: every CI run of them
  is a bot match or a demo, which skips the card. It's a fix of a few lines to two whole modes, on a computer and a
  phone alike, so it didn't wait behind the camera.

- **Holding FIRE fires one ball (M7.4, done).** The marker starts in semi-automatic, one ball a pull, and on a touch
  screen a held button is one pull: to keep firing you must tap FIRE several times a second (a mouse button is easier
  to click fast than glass is to tap). Now a held FIRE pulls the trigger for you, seven times a second, unless you turn
  that off in Settings. And since M7.10 a phone has a button for the fire mode: in ramping mode those pulls bring the
  marker up to its full rate.

- **A thumb overshoots (M7.5, done).** A drag that swings the view round fast enough to turn and run is too fast to
  hold a crosshair on someone 20 m off: a thumb is a blunter thing than a mouse. Every shooter played by touch slows
  the look near a target; this one does it the plain way, with no pull: while the crosshair is on an opponent you can
  see, or just beside one, the same drag turns you half as far. A setting, on at first.

- **A phone that can't keep up judders (M7.6, done).** The phone's preset is held to a budget counted on a
  computer; what a given phone makes of it nobody here can measure, and a phone that has grown hot slows itself down
  mid-round. So the game now watches its own frame rate, and while it can't be held draws the 3D view a step smaller
  (down to 60 %), trying sharper again when it can. On at first on a phone; a setting.

- **The wait for a round (M7.8, done in part).** A place takes 7 to 10 seconds to load on a computer, perhaps three
  times that on a phone. Nearly a second of it built scenery the phone's preset never shows; that's no longer built.
  The rest of the wait is the place itself (its meshes, the bots' map of it, the dressing that is shown).

- **A still screen while a place loads (M7.11, done).** For those seven to ten seconds, more on a phone, nothing on the
  screen moved: the menu's card, or the round just ended, with no sign the game hadn't stopped. Now the place is built
  a part at a time and a bar on the loading card fills as it goes, with the place's picture and a word on what's being
  built.

- **The first round's wait (M7.12, done in part).** After the first round a place loaded in a quarter of the time:
  what's painted in code for its dressing was kept. The first time, that painting was two to three seconds on the main
  thread. It needs nothing of the engine, so other cores now do it while the main thread builds the place, and the
  first load is a sixth to a third shorter. The pictures are the same to the byte.

- **A round that carries on when you're called away (M7.13, done).** A phone's game is interrupted all the time: a
  call, the home button, the notifications. A round of your own used to carry on behind whatever had come up, or pick
  up mid-fight when you came back. Now it pauses, and waits at the pause menu.

- **A phone that works while nothing happens (M7.14, done).** The engine draws every frame whether anything changed
  or not: a menu left alone, a round paused because a call came in. On a phone that's battery and heat for nothing.
  Now a still menu isn't drawn again, and a paused round is a picture under the pause menu.

- **What a phone is asked to draw (M7.15, done for the buggies).** The phone's preset is held to 850 draw calls a
  frame on the busiest place, and a team round there asked for 828 at its worst twentieth. Measuring what they went on
  found the five buggies were a fifth of them: every wheel and damper its own draw, twice with shadows. Drawn four at
  a time they're 80 fewer.

- **A hit you can't feel (M7.9, done).** On a phone your eyes are on a small screen and your thumbs are over part of
  it. The hit's moment is a flash and a word; a phone can also buzz, which reaches you whatever you're looking at. So:
  a buzz when you're put out, and a short light one when your ball puts someone else out.

- **The round's cards on a phone (M7.16, done).** The summary was a desktop card, so on a phone its buttons sat below
  the fold, and the briefing ran under a notch. The summary now fits the screen (the numbers four across, the buttons
  in one row), the scoreboard and the settings card stay clear of a notch, and nothing you can see names a keyboard
  key while you play by touch. The elimination line and the objective's words end at the safe area too, so a notch
  doesn't cover the last of them.

## What can't be tested here

As in Phase 6: there's no phone, no Android emulator and no GPU. Touches are simulated (the same events a phone sends),
the screen is drawn as a phone draws it on a software OpenGL ES driver, and the APK is built and checked, not run. How
the new layout feels under a real thumb (whether the smaller buttons are found without looking, the swipe from JUMP,
steering and the pedals on one stick) is for Tim's phone.
