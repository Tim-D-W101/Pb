#!/usr/bin/env bash
# Runs each scene headless with its scripted smoke test and fails on a non-zero exit, a missing
# "SMOKE PASS" line, or any engine/script error in the log:
#   menu   (game/ui/MainMenu.cs): builds every screen and checks every area offers all its places, all open
#   range  (game/core/SmokeTest.cs): autopilot, 1,000-ball stress mode and a hot reload
#   level  (game/core/LevelSmokeTest.cs): walk in through the compound gate, sweeping and firing, up every
#          flight of stairs and ramp, through a door and a duel; then the same on the Rail Yard, the Cold Store,
#          the Hospital Wing and the Sports Ground (up the field between the bunkers, and the duel)
#   match  (--bot-match): a bot plays your slot against Normal bots until the round ends, with random
#          starts (--random-spawns) and the art ignored (--no-art), so the procedural and greybox
#          fallbacks keep working, and the round saved to the profile as yours (--record); then a 3 v 3
#          team round, an eight-player free-for-all, a 3 v 3 retrieve and a solo hold against four; then
#          on the Rail Yard a solo round, a 3 v 3 retrieve and an eight-player free-for-all, on the Cold Store a
#          solo round, a 3 v 3 hold and an eight-player free-for-all, and on the Hospital Wing a solo round, a 4 v 4
#          retrieve and a ten-player free-for-all, and on the Sports Ground a 5 v 5 on its Classic layout and a
#          ten-player free-for-all on Crossfire; and in parts of the areas (walled in and taped off): a
#          six-player free-for-all in Oxbarrow Works' warehouse, a solo round in the Rail Yard's engine shed,
#          a 3 v 3 hold inside the Cold Store and a 3 v 3 retrieve in the Hospital Wing's wings
#   modes  (Phase 5): 4 v 4 capture the flag and VIP escort rounds on Oxbarrow Works, capture the flag on the Rail Yard
#          and VIP escort in the Hospital Wing, bots in every slot; each must end with a winner or the clock. (Every bot
#          match also builds its briefing card, unseen: a mode whose card can't be built can't be started by a person.)
#   match-frontline (Phase 8): the front line mode at each place it's played: 4 v 4 in Oxbarrow Works' yard on fixed
#          starts, 3 v 3 with fifty balls each on the Rail Yard, and 5 v 5 with the art, in third person, on Thornwick Woods' farm;
#          then in the yard on a phone's screen. Each fails if anyone hit doesn't come back in, anyone's filled up with more
#          than the round's number of balls, or your camera isn't where the sim put you
#   woods  (Phase 5): Thornwick Woods, the big woodsball site: the level walk-through, a 4 v 4 round, a 4 v 4 capture
#          the flag on a fixed seed that must see bots take the wheel of the buggies (--min-drives), and --vehicle-demo
#          (you get in a buggy, drive the tracks and get out; fails if your body, the drawn buggy or the HUD go astray)
#   roles  (--role-demo): a Marksman on the Rail Yard spots you far down its view and opens up, and a Flanker on the
#          Hospital Wing goes round on a teammate's call and looks out from its spot
#   gait   (--gait-demo --gait-check): a modelled opponent stands, walks, runs, sprints, pulls up, strafes both ways,
#          backs off and walks crouched; fails if a planted foot slides, an ankle or a wrist misses its mark, or the head
#          or hands jerk, past the limits in game/core/GaitDemo.cs; at 120, 30 and 15 fps (below 30 fps the jerk limits
#          allow for what the body's own smooth motion changes a frame by: CharactersDef.FrameLimit)
#   art-match (--bot-match --max-pop --min-contact-marks --min-feedback): a 5 v 5 round with the art on (a fixed seed);
#          fails if any character's head or hands pop further than --max-pop cm in a frame (likewise allowed for below 30
#          fps), bot teammates' contacts don't reach your HUD, or no incoming-fire arc or hit marker shows; at 120 and at 15
#          fps. Every bot match also fails if your bot was put out by a ball and the hit moment didn't play.
#   splat  (--splat-demo): shots at a wall at a glance and square on; fails unless they break on it, the glancing ones
#          streak and a splat is placed for each (drawn, it also looks for them on the screen)
#   objective-flag, objective-escort (--objective-demo): their flag on the Rail Yard and your VIP in the Hospital Wing,
#          looked at from close by; fails if there's nowhere to stand with a clear view of them (a flag in a wagon's bed,
#          a VIP nose to a wall)
#   duel   (--duel-demo): you put an opponent out, then paint comes at you (past your head, breaking close by, on your
#          mask); fails unless each shows its incoming-fire arc (drawn, it also looks for each on the screen)
#   touch  (Phase 6, --touch-demo): a round on Thornwick Woods played by simulated fingers on a phone's screen (2400 x 1080
#          at 400 dpi, a notch either side), in the Minimal layout (Phase 7): tap Start, look by dragging, walk and sprint on
#          the stick, only FIRE, AIM and JUMP up, jump, crouch by a swipe down from JUMP, slide, aim, fire (a held FIRE
#          keeps firing, and with that turned off fires one ball), reload by a tap on
#          the ammo and by RELOAD once the loader's low, get in a buggy, drive it on the stick with the other thumb firing,
#          handbrake, stop, get out, buttons fading when left alone, MORE (the scores, crouch), pause by its button and the
#          back button, the app being left (a round of your own is paused; a briefing isn't), the fire mode's button (ramping: more balls than pulls), aim help (a drag turns you slower on an
#          opponent), tap to fire and auto-fire; then the same on a 16:9 phone with a notch on one side and on a small one;
#          and the Classic layout (Phase 6's buttons: CROUCH, RELOAD, GAS, BRAKE, SCORES). Fails unless the sim did each,
#          and every button sits inside the safe area, clear of the others
#   third  (Phase 7, --third-person-demo): the third-person view with a scripted hand at the controls, on Thornwick Woods
#          with the art off and in the Cold Store with it on: the camera out over the shoulder, walking by the camera's
#          heading, a crouch, AIM bringing it in, a ball from each shoulder breaking under the crosshair, a refill, your back
#          to a wall (the camera short of it, beside your head), cover the camera sees past (the shot's mark, and the ball
#          breaking where it says), and on Thornwick Woods a buggy under the chase camera; fails if the level is ever
#          between your head and the camera. Then the touch demo started in third person (VIEW and SWAP from there), and a
#          team round with the art played by a bot in third person (the camera and your own body through a whole round)
#   preset (Phase 7, --preset-then): a round begun on the mobile preset, which leaves unbuilt the ground detail and old
#          paint it doesn't show, with Medium picked two seconds in: fails unless they're built then
#   paint-check (Phase 7, --paint-check): a place whose dressing's pictures were painted on other cores while it was built
#          has each painted again in place, and fails if any differs by a byte; then another with one core painting
#          (--paint-cores=1), so the dressing comes to some before their turn and paints them itself
#   menu-play (Phase 7, --menu-play): the round the menu's level list offers, started by its Start button and played by a
#          bot: the way a person gets into a round, from the menu's choice and its loading card to the level's own card
#          and the place built a part at a time behind it (every run of a level builds it so; this one comes at it
#          through the menu). Fails if the menu's card and the level's say different rounds
#   menu-touch (--menu-touch-demo): the menus worked by taps and drags at three phone sizes; fails if a screen's wider
#          than the phone, its buttons can't be reached, a tap or a drag (to scroll) doesn't do its job, or a phone's
#          menus are set to be drawn every frame (the touch demo checks the same of a paused round)
#   circuit-tour (--circuit-tour): both runs from the yard to the farm on the three phones. The first stop of each
#          run is lost once (Again leaves the save) and its briefing Back returns to the list, then every stop is won
#          and Next opens the next; the farm says the circuit is complete. The opponents leave as the round goes live.
#          About a minute a phone with the art off
#   cards  (Phase 7, --round-tour --touch): the round's cards at the three phone shapes. The summary must fit a card
#          centred clear of a notch, Start is on screen, and no keyboard key name shows on the briefing, the pause
#          settings, the spectator bar, the summary or the chat's line, and the pause menu's card (settings open) is no
#          wider than that centred safe area. The elimination line and the objective's line must clear the notch too.
#          The scoreboard is held up (--show-scoreboard)
#          and must sit in that same centred safe area; the put-out's other line and the subtitles stay off it (the
#          card is translucent). The short phone runs a 5 v 5, the tallest board, and the wide one a front line's (Phase 8), the
#          widest: there the summary comes once the other side has left, since a hit doesn't end the round for you
#   speed  (Phase 8, --speed-test): the menu's speed test from its Start button to its result card, on a computer and on the
#          short phone. Fails if anyone's put out in its fight, too little was measured, the card lacks its verdict or its
#          buttons, or the frame cap isn't put back
#   art    (game/tools/ArtImport.cs): the art import's texture steps on a generated picture
#   tools/ci/smoke-test.sh path/to/godot [range-ticks] [level-ticks]
set -uo pipefail
godot="${1:?path to the Godot .NET binary}"
range_ticks="${2:-900}"
level_ticks="${3:-1800}"
root="$(cd "$(dirname "$0")/../.." && pwd)"
failed=0

run() {
  local name="$1"
  shift
  local log
  log="$(mktemp)"
  echo "=== $name smoke test ==="
  "$godot" --headless --path "$root/game" --fixed-fps "${fps:-120}" "$@" 2>&1 | tee "$log"
  local status=${PIPESTATUS[0]}

  if grep -qE "^(SCRIPT )?ERROR|Unhandled exception" "$log"; then
    echo "::error::Engine or script errors during the $name smoke test (see log above)"
    failed=1
  elif [ "$status" -ne 0 ] || ! grep -q "SMOKE PASS" "$log"; then
    echo "::error::The $name smoke test failed (exit code $status)"
    failed=1
  fi
}

run menu res://scenes/Main.tscn -- --smoke-test
run range res://scenes/Range.tscn -- "--smoke-test=$range_ticks"
run level res://scenes/Level.tscn -- "--smoke-test=$level_ticks"
run match res://scenes/Level.tscn -- --bot-match --time-limit=240 --no-art --random-spawns --record
run match-teams res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=3
run match-ffa res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=ffa --size=8
run match-retrieve res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=3 --objective=retrieve
run match-hold res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --objective=hold --size=4
run level-rail-yard res://scenes/Level.tscn -- "--smoke-test=$level_ticks" --level=rail_yard
run match-rail-yard res://scenes/Level.tscn -- --bot-match --time-limit=240 --no-art --random-spawns --level=rail_yard
run match-rail-yard-retrieve res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=3 --objective=retrieve --level=rail_yard
run match-rail-yard-ffa res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=ffa --size=8 --level=rail_yard
run level-cold-store res://scenes/Level.tscn -- "--smoke-test=$level_ticks" --level=cold_store
run match-cold-store res://scenes/Level.tscn -- --bot-match --time-limit=240 --no-art --random-spawns --level=cold_store
run match-cold-store-hold res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=3 --objective=hold --level=cold_store
run match-cold-store-ffa res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=ffa --size=8 --level=cold_store
run level-hospital-wing res://scenes/Level.tscn -- "--smoke-test=$level_ticks" --level=hospital_wing
run match-hospital-wing res://scenes/Level.tscn -- --bot-match --time-limit=240 --no-art --random-spawns --level=hospital_wing
run match-hospital-wing-retrieve res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=4 --objective=retrieve --level=hospital_wing
run match-hospital-wing-ffa res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=ffa --size=10 --level=hospital_wing
run level-sports-ground res://scenes/Level.tscn -- "--smoke-test=$level_ticks" --level=sports_ground
run match-sports-ground res://scenes/Level.tscn -- --bot-match --time-limit=180 --no-art --mode=teams --size=5 --level=sports_ground
run match-sports-ground-ffa res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=ffa --size=10 --level=sports_ground --place=crossfire
run role-marksman res://scenes/Level.tscn -- --role-demo=marksman --level=rail_yard --no-art
run role-flanker res://scenes/Level.tscn -- --role-demo=flanker --level=hospital_wing --no-art
run match-place res://scenes/Level.tscn -- --bot-match --time-limit=120 --no-art --mode=ffa --size=6 --place=warehouse
run match-place-rail-yard res://scenes/Level.tscn -- --bot-match --time-limit=120 --no-art --random-spawns --level=rail_yard --place=engine_shed
run match-place-cold-store res://scenes/Level.tscn -- --bot-match --time-limit=120 --no-art --mode=teams --size=3 --objective=hold --level=cold_store --place=store
run match-place-hospital-wing res://scenes/Level.tscn -- --bot-match --time-limit=120 --no-art --mode=teams --size=3 --objective=retrieve --level=hospital_wing --place=wings
run match-flag res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=4 --objective=flag
run match-escort res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=4 --objective=escort
run match-rail-yard-flag res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=4 --objective=flag --level=rail_yard
run match-hospital-wing-escort res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=teams --size=4 --objective=escort --level=hospital_wing
run match-frontline res://scenes/Level.tscn -- --bot-match --time-limit=240 --no-art --mode=frontline --size=4 --place=yard --seed=5 --record
run match-frontline-rail-yard res://scenes/Level.tscn -- --bot-match --time-limit=150 --no-art --mode=frontline --size=3 --balls=50 --level=rail_yard
run match-frontline-thornwick-woods res://scenes/Level.tscn -- --bot-match --time-limit=90 --mode=frontline --size=5 --level=thornwick_woods --seed=5 --max-pop=15 --third-person
run match-frontline-touch res://scenes/Level.tscn -- --bot-match --time-limit=60 --no-art --mode=frontline --size=2 --balls=200 --touch --dpi=400 --safe-area=110,0,110,50
run objective-flag res://scenes/Level.tscn -- --objective-demo --no-art --mode=teams --size=3 --objective=flag --level=rail_yard
run objective-escort res://scenes/Level.tscn -- --objective-demo --no-art --mode=teams --size=3 --objective=escort --level=hospital_wing
run level-thornwick-woods res://scenes/Level.tscn -- "--smoke-test=$level_ticks" --level=thornwick_woods
run match-thornwick-woods res://scenes/Level.tscn -- --bot-match --time-limit=180 --no-art --mode=teams --size=4 --level=thornwick_woods --min-drives=1
run match-thornwick-woods-flag res://scenes/Level.tscn -- --bot-match --time-limit=240 --no-art --mode=teams --size=4 --objective=flag --level=thornwick_woods --seed=7 --min-drives=1
run vehicle res://scenes/Level.tscn -- --vehicle-demo --level=thornwick_woods --no-art
run splat res://scenes/Level.tscn -- --splat-demo --no-art
run duel res://scenes/Level.tscn -- --duel-demo --no-art
run gait res://scenes/Level.tscn -- --gait-demo --gait-check
fps=30 run gait-30fps res://scenes/Level.tscn -- --gait-demo --gait-check
fps=15 run gait-15fps res://scenes/Level.tscn -- --gait-demo --gait-check
run art-match res://scenes/Level.tscn -- --bot-match --time-limit=60 --mode=teams --size=5 --seed=5 --max-pop=15 --min-contact-marks=1 --min-feedback=1
fps=15 run art-match-15fps res://scenes/Level.tscn -- --bot-match --time-limit=60 --mode=teams --size=5 --seed=5 --max-pop=15
run touch res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=400 --safe-area=110,0,110,50
run touch-16x9 res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=480 --screen=1920x1080 --safe-area=0,0,140,0
run touch-small res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=300 --screen=1600x720
run touch-classic res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=400 --safe-area=110,0,110,50 --touch-layout=classic
run third res://scenes/Level.tscn -- --third-person-demo --level=thornwick_woods --no-art
run third-cold-store res://scenes/Level.tscn -- --third-person-demo --level=cold_store
run touch-third res://scenes/Level.tscn -- --touch-demo --level=thornwick_woods --no-art --dpi=300 --screen=1600x720 --third-person
run match-third res://scenes/Level.tscn -- --bot-match --time-limit=60 --mode=teams --size=4 --seed=5 --max-pop=15 --third-person
run match-preset-change res://scenes/Level.tscn -- --bot-match --time-limit=20 --no-art --preset=mobile --preset-then=medium
run paint-check res://scenes/Level.tscn -- --bot-match --time-limit=10 --no-art --level=thornwick_woods --preset=high --paint-check
run paint-check-one-core res://scenes/Level.tscn -- --bot-match --time-limit=10 --no-art --preset=high --paint-check --paint-cores=1
run menu-play res://scenes/Main.tscn -- --menu-play --bot-match --time-limit=20 --no-art
run menu-touch res://scenes/Main.tscn -- --menu-touch-demo --dpi=400
run menu-touch-16x9 res://scenes/Main.tscn -- --menu-touch-demo --dpi=480 --screen=1920x1080
run menu-touch-small res://scenes/Main.tscn -- --menu-touch-demo --dpi=300 --screen=1600x720
fps=15 run speed res://scenes/Main.tscn -- --speed-test --no-art
fps=15 run speed-phone res://scenes/Main.tscn -- --speed-test --no-art --touch --dpi=300 --screen=1600x720
# The circuit's list: ten stops, and Start inside the safe area, on the three phones from the playthrough.
run circuit-notch res://scenes/Main.tscn -- --circuit-smoke --touch --dpi=480 --screen=1920x1080 --safe-area=0,0,140,0
run circuit-wide res://scenes/Main.tscn -- --circuit-smoke --touch --dpi=400 --screen=2400x1080 --safe-area=110,0,110,50
run circuit-short res://scenes/Main.tscn -- --circuit-smoke --touch --dpi=300 --screen=1600x720
# Both runs, from the yard to the farm. The short phone is the tightest; the other two clear a notch.
run circuit-tour-short res://scenes/Main.tscn -- --circuit-tour --touch --no-art --preset=low --dpi=300 --screen=1600x720
run circuit-tour-notch res://scenes/Main.tscn -- --circuit-tour --touch --no-art --preset=low --dpi=480 --screen=1920x1080 --safe-area=0,0,140,0
run circuit-tour-wide res://scenes/Main.tscn -- --circuit-tour --touch --no-art --preset=low --dpi=400 --screen=2400x1080 --safe-area=110,0,110,50
run cards-notch res://scenes/Level.tscn -- --round-tour --touch --dpi=480 --screen=1920x1080 --safe-area=0,0,140,0 --no-art --mode=teams --size=2 --show-scoreboard
run cards-wide res://scenes/Level.tscn -- --round-tour --touch --dpi=400 --screen=2400x1080 --safe-area=110,0,110,50 --no-art --mode=teams --size=2 --objective=flag --show-scoreboard
run cards-short res://scenes/Level.tscn -- --round-tour --touch --dpi=300 --screen=1600x720 --no-art --mode=teams --size=5 --objective=hold --show-scoreboard
# The two that used to quit at the duel's report, before the summary: a free-for-all in the cold store (the
# flyby and the mask shot hit a wall) and a 5 v 5 hold on the short phone in the hospital (nobody out in the open).
run cards-frontline res://scenes/Level.tscn -- --round-tour --touch --dpi=400 --screen=2400x1080 --safe-area=110,0,110,50 --no-art --mode=frontline --size=5 --show-scoreboard
run cards-ffa res://scenes/Level.tscn -- --round-tour --no-art --mode=ffa --size=4 --level=cold_store
run cards-hospital res://scenes/Level.tscn -- --round-tour --touch --no-art --dpi=300 --screen=1600x720 --mode=teams --size=5 --objective=hold --level=hospital_wing
run art res://tools/ArtImport.tscn -- --selftest
exit "$failed"
