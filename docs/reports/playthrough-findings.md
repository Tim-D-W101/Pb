# A playthrough, before the next fixes

**Date:** 2026-12-03 · **Commit looked at:** `a9818b2` (the gaiter, on `cursor/character-gaiter-a5cd`)

Played through the committed game, then written down. Nothing here is a fix. The pictures are from that build, drawn with software Vulkan (lavapipe) under Xvfb, so the frame rate says nothing about a player's machine. Loads below are that machine's.

The marker grip is the one in that commit. A local capture line was in `MenuTouchDemo` so the menu steps could save a picture; it is not in this commit, and it changes no outcome.

## What was played

| Run | Where | Result |
|---|---|---|
| Eye-level look | Each of the five areas | Loaded and drew |
| Third person | Cold store, 19 steps | Smoke pass. The marker still crosses the body (below) |
| Walk, from the side | Oxbarrow Works | A walk, feet planting |
| Duel | Oxbarrow Works | You and the opponent go out. The hit-arc pixel check failed under lavapipe; HIT! was on screen |
| Retrieve | Cold store, solo | The case, in the office upstairs |
| Hold | Hospital wing, solo | The operating theatre, contested, outline on the floor |
| Capture the flag | Rail yard, teams | Their flag, on a truck (below) |
| VIP escort | Hospital wing, teams | The VIP is in the perimeter wall (below) |
| Buggy | Thornwick Woods | 174 m, the sounds heard, smoke pass |
| Menus by touch | Notch 1920×1080, wide 2400×1080, short 1600×720 | 14 steps, smoke pass on each |
| Desktop menu tour | 1600×900 | Title through the settings tabs |
| Round cards, desktop | Oxbarrow, solo, 4 opponents | Smoke pass: briefing, pause, settings, summary |
| Round cards, desktop | Cold store, free-for-all, 4 players | The scripted duel quit the tour (below) |
| Round cards, notch phone | Rail yard, teams 2 v 2 | Smoke pass. Elimination line ends at x 783, safe area 791 |
| Round cards, wide phone | Oxbarrow, teams, capture the flag | Smoke pass. Elimination line ends at x 1111, safe area 1119 |
| Round cards, short phone | Hospital wing, teams 5 v 5, hold | No duel target; the tour quit before the cards |
| Round cards, short phone | Rail yard, teams 2 v 2 | Smoke pass. Elimination line ends at x 1055, safe area 1067 |
| Touch, in a round | Thornwick, minimal, short phone 1600×720 | 64 steps, smoke pass |
| Touch, in a round | Thornwick, classic, notch phone 1920×1080 | 50 steps, smoke pass |

## 1. In third person the marker crosses the body, and one hand is off it

From behind, walking, sprinting, crouching and aiming, the marker's stock sits in the right shoulder and the chest. The support hand is on the barrel side. The trigger hand is off the grip, out beside the hopper. Aiming pulls the camera in over the shoulder and the barrel still runs through the upper arm.

The third-person demo on the cold store passes all 19 steps: the shots land under the crosshair (0.06 m and 0.08 m off, 0.23 m allowed), the refill tips a pod in, and the camera stops short of a wall. That demo's wrist figure, on the stand in the gait lane, is 0.0 cm off the grip. The check is the wrist against the grip it was given. The marker mesh still occupies the shoulder.

From the side the same walk reads as a walk. The barrel is at the shoulder and the clip is less obvious, which is why the behind view is the one to judge it by.

The same pose shows up in a phone round. On Thornwick, minimal layout, tapping VIEW puts you behind yourself beside a buggy. The marker runs through the right shoulder and on through the roll cage. The prompt on screen is "Third person".

First person is a different picture. On the retrieve, the hold, the flag and in the buggy, the viewmodel marker stays in the hands.

![Walking away, cold store: the stock in the shoulder, the trigger hand off the grip](playthrough-findings/marker-walk.jpg)

![Sprinting. The line on screen is the game's own: sprinting, can't fire](playthrough-findings/marker-sprint.jpg)

![Crouched. The camera comes down with you, and the marker stays across the chest](playthrough-findings/marker-crouch.jpg)

![Aiming, over the shoulder](playthrough-findings/marker-aim.jpg)

![The same walk from the side](playthrough-findings/gait-side.jpg)

![Third person, from a phone round at Thornwick: the marker through the shoulder and the cage](playthrough-findings/touch-third.jpg)

[Walking, sprinting and aiming, from behind](playthrough-findings/third-person.webm) · [the walk from the side](playthrough-findings/gait-walk.webm)

## 2. Put out, the hands go up and the marker stays in the air

On an elimination both hands are raised and the marker is left between them, or above them, not in either hand and not dropped. It happens to you and to the person who put you out. From above, at the end of the Oxbarrow duel, your marker hangs between the two raised hands and the opponent's hangs the same way, hopper up. The summary card has both of you like that behind it. In a live teams round on the wide phone, Badger is out in the alley with the marker floating over the raised hand, under the HIT!.

![Put out, from above: a marker between each pair of hands](playthrough-findings/hands-up.jpg)

![Both of you out, Oxbarrow summary: a marker between each pair of hands](playthrough-findings/hands-up-summary.jpg)

![Badger, out, in the alley. The marker is above the hand](playthrough-findings/hands-up-live.jpg)

[The duel, through to the hands going up](playthrough-findings/duel-hands.webm)

## 3. Hospital wing escort: the VIP is standing in the wall

From where you come in, the line is "ESCORT LARK (VIP) TO A WAY OUT" and the marker says Lark is 9 m off. Lark is in the brick of the perimeter wall, name and marker on the wall. Ferret is in the same wall. Stepping up to them finds no clear spot: the demo's search gives up and puts you on the VIP's own point (55.4 m, 1.0 m, −0.6 m), which is the eye inside the brick for the rest of the look. One frame is the exit chevron filling the view. After that it is brick, with Ferret's mask and barrel coming through it.

![Lark and Ferret in the perimeter wall](playthrough-findings/escort-wall.jpg)

![The step-in: the eye is in the brick](playthrough-findings/escort-inside.jpg)

## 4. Rail yard: their flag is on a truck, and so is a player

The flag round reads. "TAKE THEIR FLAG · YOURS IS HOME", the ring on the ground, "THEIR FLAG · 5 m". The flag itself is a flat blue board on a pole, planted in the bed of a truck, and a player is standing in that bed, body through the truck. The close-up has nowhere to stand that isn't the vehicle.

![Their flag, in the truck, with a player in the bed](playthrough-findings/flag-truck.jpg)

## 5. One elimination is drawn twice, and the second copy sits on the referee

The corner feed is the one the phone pass measured. On the notch it ends at x 783 of a safe area that ends at 791. On the wide phone it ends at x 1111 of 1119: "You ▸ Badger · body · 6 m", clear of the cutout, with "TAKE THEIR FLAG · YOURS IS HOME" under the clock.

Under the crosshair a second line is drawn for the same put-out: "HIT" and "Badger · body · 6 m · 1 left". It runs through "Referee: Game on!". The callout "Badger: Hit, hit!" is just above that, so three lines share the middle of the alley.

With the scoreboard held, that second line is still drawn on top of the card. On the notch phone and the short phone the scoreboard fills the width of the room, and "HIT", "Lark · body · 6 m · 1 left", "Lark: I'm hit!" and "Referee: Game on!" all sit on it. On the short phone the card is 1051 × 271. The corner feed stays above the card: 220 × 28, from x 835 to 1055, and the safe area ends at 1067.

![The corner feed is clear. The put-out line crosses the referee](playthrough-findings/feed-wide.jpg)

![Notch phone, scoreboard up: the same three lines through the card, the corner feed above it](playthrough-findings/feed-notch.jpg)

![Short phone, scoreboard up: the put-out line, the callout and the referee drawn through the card](playthrough-findings/feed-short.jpg)

## 6. Two scripted tours quit before the cards

On the cold store, free-for-all, the scripted duel put Lark out at tick 48 and then reported that HIT! never came up, no hit arc was added, and the buzz for their hit was never asked. The check quit the tour. The briefing is the only card saved. The same duel on Oxbarrow did draw HIT! and the solo tour reached its summary; the hit-arc pixel test on that one still failed under lavapipe (the arc "not on screen" at a point where the pictures show the banner).

On the short phone, hospital wing, teams 5 v 5, hold: "no target out in the open". The duel never fired and the tour quit. The briefing card there measured 760 × 967 in a room 1051 across (taller than the room, so the rest is a drag, as on the other phones). The short phone's cards were taken again on the rail yard, teams 2 v 2, and that tour finished: 283 frames, smoke pass. Briefing 760 × 908 in a room 1051 across (the rest of the text is a drag), pause 968 × 425, summary 660 × 286 inside a room 1051 × 472 and a safe area 1067 × 480. Start, Back, Retry, Level select and Main menu are on screen.

## 7. The title still says Phase 4

The main menu, desktop and every phone, ends with "Working title · Phase 4 build". The build being played is the phase 7 phone work plus the gaiter.

![Desktop title](playthrough-findings/menu-desktop.jpg)

## What held up

**The five areas load, and the places read.** Oxbarrow Works was ready 6.7 s after the start (load 5.1 s), the rail yard 6.7 s (5.1 s), the cold store 6.4 s (4.8 s), the hospital wing 6.7 s (5.1 s), Thornwick Woods 7.8 s (6.2 s, the ground and the woods are the extra). Oxbarrow's dressing on that load: 48 961 weed tufts, 45 worn paths, 4 467 cracks, 90 cobwebs, 23 graffiti, 24 birds, 32 sunbeams. The loading card names the part it is on ("The woods and the horizon" while that part builds) and shows the place.

![Loading Oxbarrow: the picture, the bar, and the part being built](playthrough-findings/loading.jpg)

The gate at Oxbarrow, the pad at the rail yard (the stencil reads NO SHUNTING from the gate), the cold store's docks, the hospital courtyard and Thornwick from the buggy's seat are all one place each, with a ground, a sky and props that sit on the ground. These gate shots are from eye height at a start, so your own marker is in the foreground of the Oxbarrow and rail-yard ones.

![Oxbarrow Works, from the gate](playthrough-findings/place-oxbarrow.jpg)

![The rail yard, from the gate](playthrough-findings/place-rail.jpg)

![The cold store, the docks](playthrough-findings/place-cold.jpg)

![The hospital wing, the courtyard](playthrough-findings/place-hospital.jpg)

![Thornwick Woods, from the buggy](playthrough-findings/vehicle.jpg)

**Retrieve, hold, and the flag's words.** Retrieve: "FIND THE CASE · THE DEPOT OFFICE, UPSTAIRS", the case on the office floor with its light, the way out named once you have it (the gate). Hold: "THE OPERATING THEATRE IS CONTESTED · 0 / 60 s", the yellow outline, Ferret's "They're holding it, go!". The flag's words are in the section above; the failure there is where the flag is planted.

![The case, in the office](playthrough-findings/retrieve-case.jpg)

![The operating theatre](playthrough-findings/hold-room.jpg)

**The buggy.** In at the driver's door, 174 m along the tracks, fastest 10.4 m/s, leaning up to 22.9°, no knocks. Heard: engine 24 s, tyres on gravel 13.3 s, grass 2.0 s, mud 0.5 s, hard ground 8.3 s, a squeal 0.8 s, scrub 3.8 s. The prompt on screen is speed in km/h, gear, and which key does what. The marker comes up off its sling to fire and goes back.

**The walk, as a walk.** From the side, Ferret walks a lane at Oxbarrow. On the stand that leads into it: feet slide 0.9 cm/s while down, ankles within 0.1 cm of their marks, head and hands move at most 1.0 cm in a frame. The gaiter is on all three models (necks 11.0 cm, 9.8 cm and 8.1 cm round).

**Menus.** Desktop: title, Play, the areas, Play with others, and each settings tab, in one tour. By touch, all three phones passed 14 steps: the title fits and a still menu is drawn once, Play, the level select fits across, a place, a drag down to Start, Back, Settings, the touch-screen page, the Video tab, Play with others, the name, Back. On the notch phone the touch-screen page shows Layout and Look speed; Button size and Button opacity are a scroll further down. The wide phone shows those rows with Look speed. On the short phone the place list continues below the fold (The warehouse is the next row) and the drag reaches Start.

![Notch phone, the title, inset from the cutout](playthrough-findings/menu-notch.jpg)

![Wide phone, the areas on one page](playthrough-findings/menu-wide-levels.jpg)

![Short phone, the place list continues below the fold](playthrough-findings/menu-short-levels.jpg)

![Notch phone, touch settings: Button size and Button opacity are below Look speed](playthrough-findings/menu-notch-settings.jpg)

**Round cards that finished.** Desktop solo: briefing with the map and Start, then pause and settings (opened, the log names both), then the summary with time, eliminations, shots, hits, accuracy, pickups, and Retry, Level select, Main menu. Notch phone, rail yard teams: briefing with Start and Back at the top and the card inset from the notch (713 × 937 of text in a room 713 wide, so the rest is a drag, as the phase 7 report already has it), scoreboard 713 × 271 inside the room, pause 713 × 426, summary 660 × 286 with the three buttons on screen. Wide phone, flag round: the same shape of card, and the summary adds Flag: not captured. The phone briefing card is translucent enough that the objective line and the ammo readout show through the title.

![Desktop briefing, Oxbarrow, solo](playthrough-findings/briefing-desktop.jpg)

![Notch phone, you're out, the three buttons on screen](playthrough-findings/summary-notch.jpg)

![Wide phone, a flag round's summary](playthrough-findings/summary-wide.jpg)

![Short phone, the rail yard, you're out](playthrough-findings/summary-short.jpg)

![Short phone, the briefing: Start and Back, the rest of the card a drag](playthrough-findings/briefing-short.jpg)

![Watching Ferret, scoreboard held, no key names on the buttons](playthrough-findings/watching-notch.jpg)

**Touch, in a round.** Both layouts on Thornwick passed every step. Minimal, on the short phone (1600 × 720, 7.9 px a millimetre, the safe area the whole 1067 × 480): 64 steps. The stick stays down until a thumb lands, FIRE, AIM and JUMP stay clear of each other, a swipe down from JUMP crouches and another slides, the ammo readout refills, USE says GET IN and the wheel's own buttons (FIRE, HANDBRAKE, GET OUT) stay clear. Buttons left alone fade, and a touch brings one back. Classic, on the notch phone (1920 × 1080, 8.4 px a millimetre, safe area ending at x 791 of 853): 50 steps, the same drive and the same pause. On both, leaving the app pauses the round and it is drawn 0 times over that second; the back button opens and closes the pause card; Resume comes back in. Left-handed swaps the sides. With the crosshair on an opponent a drag turns at 50% (aim help 50%), and with aim help off it turns at full speed. A tap on the looking side fires nothing until tap-to-fire is on. With auto-fire on, one ball goes out while the crosshair is on someone, and looking away stops it. In ramping mode a 1.6 s hold sent 16 balls for about 11 pulls. First person on both layouts keeps the viewmodel marker in the hands; the third-person tap is the one in the first section.

![Minimal, short phone: FIRE, AIM and JUMP, the stick down until a thumb lands](playthrough-findings/touch-minimal.jpg)

![Classic, notch phone: the full set, clear of the cutout, first person](playthrough-findings/touch-classic.jpg)
