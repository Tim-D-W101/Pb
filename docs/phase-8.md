# Phase 8 — A better-looking, livelier Pb: plan

> **Status: built** (2026-12-22, pull request #54; [the report](reports/phase-8.md)): steps 1, 2 and 6, the free part of
> step 3, and the front line in place of step 4's "Quick play". Steps 5, 7 and 8 are left for you to pick from. Everything in
> [spec.md](spec.md) still applies: the sim decides every outcome, metric units, original IP, values in data files, tests.

## Your direction

> i want to improve the game, the graphics, characters, design, gameplay,etc. plan first and then lets decide how to move
> forward (2026-12-22)

> Yes, so maybe more bright and more clear. And then the graphics, I want more detailed, higher quality graphics, like the
> whole gameplay, like the grass, the walls, the buildings, or the vehicles. I want all of that just to be improved
> everywhere you can find. I want a mode where you have like teams, and then you have a certain amount of bullets. So both
> teams start from behind a certain barrier, then they can move closer, and if you get hit, you have to go back to the
> beginning of the place. So something like that. You're at the moment just free, whatever you can with what you have. I'm
> not going to pay at the moment, so yeah, just improve what you can. And the characters, I want men only characters, no
> women in the game. So yeah, that's the plan. Then you can just start building. (2026-12-22)

## What you decided

- **The look**: brighter and clearer.
- **First**: steps 1 and 2, with more detail everywhere: ground, grass, trees, walls, buildings, props and vehicles.
- **A new mode, "Front line"**: two teams, each behind its own barrier; a set number of paintballs each; a hit sends you
  back to your barrier, full again; reach the other side's barrier and hold it for a point, first to three. One life a round
  stays in the other modes. It takes the place of step 4's "Quick play". (Added while building it: the longer nobody scores,
  the longer a hit keeps you out, from 3 seconds up to 10, so that a match always gets decided.)
- **The field from step 6 comes now**, as that mode's home, along with a couple of the places the game already has.
- **Art**: nothing paid for. Free public-domain photos and models (Poly Haven and ambientCG), and whatever can be made in
  code or Blender.
- **Players**: men only. The third character and her two voices go, and a third man takes their place.
- From step 3, so far as it can be done for free: clothes in side colours, slide and jump animations, a livelier first person.

## The short version

The paintball itself is good: how paint flies, how a hit feels, how footsteps and cover work. What lets it down is
around it:

- **Every place has the same grey light**, and Thornwick Woods has bare, smooth ground.
- **You often can't tell friend from foe** except by an armband, and players freeze mid-stride when they slide or jump.
- **One mistake ends your round.** Then you wait, reload and read a briefing before you play again.
- **The menus look like a tool, not a game**, and a new player is taught almost nothing.

The plan is eight steps, each a build you can play on the PC and the phone. I'd do them in the order below, which is also
the order you listed things: graphics, characters, then gameplay, with the design of the menus after the look is settled.

## What a change of light does

Left is today's game, right is a trial. It changes only light, colour and ground settings, and reuses photos the game
already has: no new art. It isn't in the game, and it isn't finished: the leaf floor came out too red, the grass too
yellow and the shade a little blue.

![Today's game on the left, the trial on the right](reports/phase-8/plan-look.jpg)

## What's already made and waiting

Pull request 9 has been open since October and was never merged. The game has moved on too far to merge it whole (49 files
clash), but its best parts can be moved over one at a time instead of being made again:

![Six things from pull request 9](reports/phase-8/plan-waiting-in-pr-9.jpg)

Not worth moving as they are: its masks (they hang round the chin on two of the three characters), its blocky markers, and
its own capture the flag (the game already has a better one).

## The steps

Sizes compare the steps with each other: small, medium, large.

### 1. One build you can trust, and quick wins (medium)

- **Only finished work reaches `Play.bat`.** Today any pull request replaces the build you download, even an old one.
- The phone app on the same download page as the PC build, with the build number on the title screen, so you can see the
  two match (they must, to play together).
- **A one-minute speed test in the menu**, with a button that copies the result to send. No real graphics card or phone has
  ever been measured, so every "this is too slow for Medium" in the game is a guess.
- The developer figures gone from the corner of every PC round.
- After you're hit: a tap skips the walk-off, and Retry goes straight back in without the briefing.
- "New best" when you beat a record, and the win chime (it's in the game, but never plays).
- Rounds start on a smaller part of the big sites unless you choose the whole one.
- Phone memory: players' textures stored compressed, as the walls' already are.

*Done when* both devices show the same build number and you've sent a speed test from each.

### 2. The look (medium to large)

- **Each place gets its own light and sky**: for example golden evening at Oxbarrow, mist in the rail yard, hard cold light
  at the cold store, clearing storm at the hospital, green and gold in the woods.
- **Thornwick's ground**: real grass, leaf, mud and bark photos, grass that grows in the fields, ferns and fallen leaves in
  the woods. Plants stay below knee height, because bots see through them and that would be unfair.
- The five darkest rooms brought up (boiler house, engine shed, plant room, goods shed, trailers), with a few working lamps.
- The Medium setting rebuilt from your speed test: sunbeams and window light back on if your PC can take it.
- Better horizons, no broken-up wires, softer edges where tarmac meets dirt. Then new menu pictures.

*Done when* you've picked the look from side-by-side pictures, and the phone stays inside its drawing limit.

### 3. The players (large)

- **Clothes in side colours**, from pull request 9, with a setting: whole suit, jersey only, or armbands as now.
- **Real slide, jump and landing animations**, and the marker carried low in a sprint.
- **First person comes alive**: the marker sways as you walk, lags as you turn, dips as you land and kicks properly.
- Hands that close round the marker, a neck cover that doesn't look like a hat brim, and players who don't turn into black
  shapes indoors.
- Paint that wraps round bodies and looks wet when fresh, if the speed test allows it.

*Done when* you can tell the sides apart at 30 m on the phone, and the animation checks pass for the new moves.

### 4. One more round (large)

- **The next round starts without reloading**, and a match can be first to 3.
- **Quick play**: back in after 3 seconds with a 2-second shield, five-minute matches, on every place. It comes from pull
  request 9. One life per round stays the default.
- An end screen worth reaching: your best moment, both teams, who played best.
- Messages kept out of the middle of the screen.

*Done when* you can play five rounds in a row without seeing a loading card.

### 5. Smarter bots, and a phone that can lean (large)

- **Peeking on the phone first**: hold AIM at the edge of cover and you lean out. PC players and bots can already lean; phone
  players can't.
- Bots that keep your head down while another moves, sprint to cover, slide in, and push when they outnumber you.
- **Orders for your team**: "follow me" and "hold here".
- All three difficulties tuned again, and a gentler climb to the last stop of the circuit (it jumps from Normal to Hard).
- Gamepad: callouts and camera view on the D-pad, which today holds developer tools.

*Done when* bot matches show the new moves and Easy is no harder than now.

### 6. The speedball field (large)

- The inflatable field and first-to-4 matches from pull request 9, with better turf, its own bright sky and working touch
  controls. Small, colourful, quick points: the best fit for the phone.

*Done when* a 5-a-side match plays through on both devices and online.

### 7. The front door (large)

- A name, lettering and a look of its own, taken from the game's world: stencils, painted boards, marshal's tape, real
  pictures from the game.
- Choosing a round by picture, with Start always on screen, and a "Quick round" button on the title.
- **A short first session** that teaches moving, shooting, holding over for the drop, leaning and refilling, with a skip.
- The circuit as a board of ten pictures you stamp as you win.

*Done when* someone who has never played can finish a round without help.

### 8. Your own kit (large)

- The gear locker on the title screen, laid out for the phone too, with clothes, colours and names for the characters.
- If you want rewards: wins and circuit stops earn colours and patches. Looks only. Every area and everything that affects
  play stays open, as you decided.

## What I asked you to decide

What you chose is in "What you decided", above.

| Question | My suggestion | The other way |
|---|---|---|
| **1. The look** | Brighter and more colourful, as in the trial, and still run-down | Keep it grey and gritty, and only fix the bare ground and dark rooms |
| **2. What comes first** | Steps 1 and 2, then the players | Step 1, then step 4 (rounds without the wait) before any graphics |
| **3. Respawns** | Add them as "Quick play", with one life still the default | One life only, but with no reload between rounds |
| **4. Art** | Free, openly licensed photos only. Steps 1 to 7 need nothing bought | A small budget for new player and marker models; that's the only way to get characters that look good right up close |

Not needed yet: a name for the game (step 7), and whether play should earn looks (step 8).

## Left out on purpose

Diving, vaulting, paint grenades, markers that play differently, music and pitched roofs. Each is a fair idea, but each is
either a new rule or a lot of work for less than the steps above give. Say if you want one moved up.

## How sure I am

- Six parts were each gone through (graphics, players, gameplay, places, menus, and pull request 9), then every finding was
  checked a second time against the code and pictures. What didn't hold up was corrected or dropped.
- **Not known**: real frame rates on your PC and phone, how long the phone takes to load, and how anything sounds. Nobody
  has played it by hand for this plan either. Step 1's speed test answers the first two.
- The grass in the trial takes Thornwick from about 86,000 tufts to 213,000. What that costs hasn't been measured. The phone
  has room for about 100 more drawn objects in the woods (748 of 850), so plants are added a bit at a time and counted.

## For whoever builds it

Where the evidence is, step by step:

| Step | Start here |
|---|---|
| 1 | `.github/workflows/ci.yml` (`pull_request` runs `publish-test-build.sh`; the APK is an artifact kept 30 days) · `game/ui/Hud.cs` `ShowPerf` · `game/core/SpectatorView.cs` · `LevelMain.cs` `RecordRound`, `ShowSummary` · `UiSounds.Reward` · `game/art/models/*.jpg.import` (`compress/mode=0`) |
| 2 | `presentation.jsonc` `lighting` (one block for every level, applied in `LevelMain`, `RangeMain`, `MenuBackdrop`) · `Atmosphere.cs` (tone values in code, to move to data) · `kit/materials.jsonc` (`tree_bark`, `grass_field`, `leaf_litter`, `mud` have no maps) · `weeds.density_perM2` · `LevelBuilder.cs` room light · presets `medium`, `mobile` |
| 3 | `CharacterModel.Dress` · `CharacterVisual.cs` (stepping off in a slide or in the air) · `ClipBlender.cs` · `tools/anim/build_clips.py` · `ViewModel._Process` · `hitboxes.jsonc` (a sprint carry changes what can be hit, so it belongs in the sim, with tests) · PR 9: `character.gdshader`, `ClothesZones.cs`, `paint.gdshaderinc` |
| 4 | `MatchState` (Briefing, Live, Ended only) · PR 9 commits `d6dccc7` (respawns), `97aa0c2` (`MatchSeries.cs`) · to settle: being put out in a buggy, with a flag or case, or as the VIP |
| 5 | `BotBrain.cs` (sprint, jump and slide are only ever cleared) · `BotSquad.cs` · `InputCommand` has three spare button bits · `TouchControls.cs` · `input.jsonc` · read PR 9's `BotSquad.cs` first |
| 6 | PR 9 commits `99791b4` (field), `97aa0c2` (speedball) · the wobble goes into `weathered.gdshaderinc` · keep main's flag mode |
| 7 | `UiKit.BuildTheme` (no font file, sliders and tabs unstyled) · `MainMenu.cs` · `RoundScreens.cs` · `RangeMain.cs` · `game/data/ranges` |
| 8 | PR 9 commits `cb471c7`, `f6a6f5c`, `5e2091d`, `abbf004`, `99ed286` · leave its masks and markers out |

Rules that cut across the steps:

- Never merge PR 9 whole. Its network versions 4 to 7 mean different things from main's 4 to 6, so take the next free number,
  once, for steps 3 to 6 together where possible. Don't push to its branch until step 1 is in: its build would become the
  one `Play.bat` installs.
- One character shader for step 3 (side colours, brightness indoors, paint), not one each.
- Order inside the look: overall grade, each place's light, side colours, menu colours, then the 25 menu pictures, last.
- Grass, plants and new props all draw on the same spare phone budget. Run `tools/ci/mobile-bench.sh` for each.
- Keep the colour-blind sets, subtitles and rebinding working through every restyle.
