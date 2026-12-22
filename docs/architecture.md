# Architecture plan

> **Status: approved (defaults accepted 2026-09-30); Phases 1–3 built (Phase 3 but for the owner's play-test).** On 2026-09-30 the owner changed direction to explorable compound levels; [§14](#14-direction-change-2026-09-30-the-compound) and [phase-2.md](phase-2.md) were approved on 2026-10-01, and [§15](#15-phase-3-open-areas) with [phase-3.md](phase-3.md) on 2026-10-05 (revised 2026-10-06: open areas, each with places). [§16](#16-phase-4-multiplayer) with [phase-4.md](phase-4.md) (multiplayer) on 2026-10-09 (defaults taken). Requirements are in [spec.md](spec.md); this file explains how they're met. Phase results: [reports/](reports/).

## 0. Open questions, decisions and assumptions

### Questions from planning (owner accepted all defaults)

| # | Question | Default |
|---|---|---|
| Q1 | Coding experience, and C# or GDScript? | **C#.** The simulation core is a plain .NET library tested with `dotnet test`, with no engine needed, and it has plenty of headroom for 1,000+ balls and server-side lag compensation. GDScript suits a newcomer who doesn't want the .NET setup: the layering stays the same, `src/Pb.Sim` becomes `game/sim/`, and tests run through gdUnit4 headless. |
| Q2 | Dev machine (OS/GPU) and first ship platforms? | Windows build first, plus a Linux dedicated server. You run the fps checks because the cloud container has no GPU. |
| Q3 | Online platform and server hosting? | Platform-neutral for Phase 3: ENet over UDP, direct connect plus LAN discovery, behind `IPlatformServices`. A Steam adapter comes later. You host on a small Linux VPS. |
| Q4 | Who makes art/audio after greybox? | I generate greybox and inflatables procedurally from data. Gear and character models come from you or an artist in Blender, with CC0 packs allowed as placeholders. Binaries go in Git LFS. |
| Q5 | Hours/week and budget? | About 5–10 h/week and $0 until Phase 3. This sets how finely each phase is split into reviewable milestones. |

### Decisions

| Topic | Decision |
|---|---|
| Engine | Godot **4.7.2** (latest stable), .NET build, Forward+ renderer, Jolt physics. Exact version pinned in the repo and CI. |
| Language | C# on .NET 8 (what Godot 4.7.2's C# layer targets). |
| Names | Code prefix `Pb`: `Pb.Sim` (engine-free core), `Pb.Game` namespaces in the Godot project (assembly `Pb`, `game/Pb.csproj`). The display title is a project setting, so the game can be renamed any time. |
| Tick rates | 120 Hz simulation (= Godot physics tick), 60 Hz network send, rendering interpolated between ticks. |
| Integrator | RK2 (midpoint). Numbers are in §4.2. |
| Data format | JSON with comments (`.jsonc`), with units in key names (§8). |
| Tests | xUnit for `Pb.Sim`, a Godot headless smoke test, and a headless ball benchmark, all in GitHub Actions. |

### Assumptions where the spec is silent

| Topic | Assumption | Where it's tunable |
|---|---|---|
| Speedball round timeout | The team with more players alive wins the round; a tie means no point | `timeoutRule` in `modes/speedball.jsonc` |
| Interrupted pod refill | Transfers nothing; leftover balls stay in the pod | `refill.partialOnInterrupt` |
| Ball vs ball | No collision (genre standard) | Could be added later |
| Bounced ball | Can still break later and leave paint, but never eliminates (per spec) | – |
| Field symmetry | Reflection across the halfway line, as in standard speedball where both teams share the snake side. 180° rotation is also supported. | `symmetry` per layout |
| Bunker names | Display names come from data. "Dorito" is standard paintball slang, but it echoes a snack trademark, so renaming it is a one-line change. | `bunkers.jsonc` |

## 1. Principles

1. **One simulation, many hosts.** The code that decides outcomes runs identically offline, on a listen server, on a dedicated server, and on clients for prediction. Offline play in Phases 1–2 already goes through the same authority path, so Phase 3 adds a transport instead of rewriting gameplay.
2. **Engine-free core.** Ballistics, ball collision, gear, hitboxes, match rules and the trajectory solver live in `Pb.Sim`, a plain C# library with no Godot references. Given a seed and an input stream it is deterministic, and it's unit-tested without the engine.
3. **Commands in, events out.** Every participant (human, bot, remote client) drives the sim with one `InputCommand` per tick. The sim emits struct events (`ShotFired`, `BallBroke`, `BallBounced`, `PlayerEliminated`, `RoundEnded`, …). Splats, audio, HUD, kill feed and replication subscribe to them. No system calls another directly.
4. **Every gameplay number in data.** Values live in `game/data/*.jsonc`, are validated at load and can be hot-reloaded in dev builds.
5. **Bots are players.** Bots produce `InputCommand`s and go through the same marker, ballistics and rules as humans.
6. **Presentation never decides.** Renderers, audio and UI read state and events. They never change outcomes.

## 2. Layers

```
            game/data/*.jsonc — every tunable, unit-suffixed keys
                        │ load · validate · convert to SI · hot-reload
┌───────────────────────▼─────────────────────────────────────────┐
│ Pb.Sim  (plain C#, no Godot refs, unit-tested)                  │
│ ballistics · ball collision · marker/loader/air · hitboxes +    │
│ 200 ms history · match rules/modes · trajectory solver · seeds  │
└───────▲───────────────────────────────────────────────┬─────────┘
        │ InputCommand per tick                         │ SimEvent queue
┌───────┴──────────────────────────┐     ┌──────────────▼──────────┐
│ Command sources                  │     │ Consumers               │
│ • local player (Godot input)     │     │ • ball renderer, splats │
│ • bots (P2)                      │     │ • audio, HUD, kill feed │
│ • remote clients via Pb.Net (P3) │     │ • replication (P3)      │
└──────────────────────────────────┘     └─────────────────────────┘
```

## 3. Modules

The spec asks for decoupled systems: ballistics, weapons, player controller, match rules, networking, AI, UI and audio. Each has its own module.

| Module | Location | Responsibility | Phase |
|---|---|---|---|
| Core | `Pb.Sim/Core` | `System.Numerics` helpers, unit conversion, PCG32 RNG, seed hashing, view angles | 1 |
| Data | `Pb.Sim/Data` | JSONC → typed definitions, validation (errors name file + field), SI conversion | 1 |
| Ballistics | `Pb.Sim/Ballistics` | Ball pool, RK2 integrator, sweep and resolve, break/bounce, dispersion | 1 |
| Collision | `Pb.Sim/Collision` | Sweep tests vs primitives, grid broadphase, `ICollisionWorld` | 1 |
| Weapons (gear) | `Pb.Sim/Gear` | Fire control, loader, pods, air tank. Gear definitions are cosmetic, with small data-driven stat deltas. | 1 |
| Players | `Pb.Sim/Players` | `InputCommand`, player state, movement model, stance/lean/shoulder, hitbox rig and history | 1–2 |
| Match rules | `Pb.Sim/Match` | Round state machine, `IGameModeRules` (Speedball, CTF, Arcade), scoring, objectives | 2, 4 |
| AI core | `Pb.Sim/AI` | Trajectory solver, cover-point generation from bunker data, difficulty parameters | 2 |
| Net core | `src/Pb.Net` | Protocol, bit-packed serialization, snapshots and deltas, prediction/interpolation buffers, `ITransport` with loopback and lag simulator | 3 |
| Engine glue | `game/core` | Bootstrap, `SimDriver`, data hot-reload, Sim↔Godot conversion, engine-physics collision adapter | 1 |
| Player controller | `game/player` | `CharacterBody3D`, camera, input sampling, viewmodel | 1–2 |
| Ballistics view | `game/ballistics` | Ball MultiMesh and shader, splat decals, impact FX, arc debug | 1 |
| World | `game/world` | `FieldBuilder`, procedural bunker meshes, range, targets, boundary net | 1–2 |
| Bots | `game/ai` | Brain → commands, perception, navmesh (runtime bake) | 2 |
| Networking | `game/net` | ENet transport, lobby flow, headless dedicated-server entry point | 3 |
| UI | `game/ui` | HUD, perf overlay, menus, settings, locker UI | 1–5 |
| Audio | `game/audio` | Event-driven `AudioDirector`, pooled 3D players, per-surface sound sets | 1 (hooks), 5 |
| Platform | `game/platform` | `IPlatformServices` (identity, friends, lobbies, store), offline implementation first | 3+ |

## 4. Simulation

### 4.1 Tick order (120 Hz, fixed dt = 1/120 s, integer tick counter)

1. Collect one `InputCommand` per participant: local input, bots, network.
2. Movement. `MovementModel` (pure) turns command + state into a desired velocity and stance change. The player's `CharacterBody3D` then collides and slides, and the result is written back to the sim's player state. Movement never reads `Input` directly, so the server and client prediction can replay it.
3. `Sim.Tick()` runs: fire control → spawn shots → integrate and sweep balls → resolve hits (break / bounce / eliminate) → match rules → record hitbox history → emit events.
4. Every render frame, presentation drains events and draws state interpolated between the last two ticks.

### 4.2 Ballistics

- `a = −k·|v|·v + g`, where `k = ½·ρ·Cd·A/m`. The defaults give k = 0.02115 m⁻¹ and a terminal velocity of 21.5 m/s.
- The spec's targets check out against its own defaults. This was verified with an RK4 reference (dt = 0.1 ms) before planning:

| Target (level shot, 1.5 m, 88 m/s) | Spec | Defaults give |
|---|---|---|
| Drop at 20 m | ≈ 0.35 m | 0.343 m |
| Speed at 20 m | ≈ 58 m/s | 57.7 m/s |
| Drop at 30 m | ≈ 0.92 m | 0.912 m |
| Max range | ≈ 93 m at ~30° | 93.1 m at 30.0° |

- **Integrator choice.** Semi-implicit Euler at 120 Hz overshoots the 30 m drop by 4.5%, which is half the ±10% test budget (+9.1% at 60 Hz). RK2 at 120 Hz is within 0.01% and costs one extra acceleration evaluation, so RK2 it is.
- A level shot from 1.5 m lands at about 36 m. The 40 m target needs holdover, which is the realistic behaviour the range should show.
- **Pool.** Struct-of-arrays with a fixed capacity from data (default 4,096) and a free list. The tick makes zero allocations, and a test enforces that.
- **Despawn.** A ball despawns when it breaks, leaves the field bounds or net, comes to rest, or exceeds `maxLifetime_s`.

### 4.3 Collision and continuous detection

- Every tick, each live ball sweeps from its previous to its new position. That's 0.73 m per tick at 88 m/s, so a ball skips right past a thin target without the sweep. Sphere sweeps are done as ray tests against primitives inflated by the ball radius (8.65 mm).
- **Primitives:** plane, oriented box, cylinder, capsule, sphere, wedge/prism. That covers every inflatable in the spec. A bunker type is a list of primitives in `bunkers.jsonc`. That one definition generates the visible mesh, the Godot collision shapes for walking and the sim colliders for balls, so the three can never drift apart.
- **Broadphase.** A uniform grid (2 m cells) holds static colliders. Players are checked against a bounding sphere first, then their hitbox primitives.
- **Arbitrary meshes** (scenario map, Phase 4) go through an engine adapter that implements the same `ICollisionWorld`. It is only queried when the grid says a segment is near such geometry.
- **Why not engine raycasts for everything?** 1,000 balls at 120 Hz is 120,000 queries/s, and each engine query from C# crosses the interop boundary and allocates a result dictionary. The analytic tests allocate nothing, run in unit tests and give the server a self-contained hit world.

### 4.4 Break vs bounce

- On impact, compute the normal speed `vₙ = |v·n|`. Then `P(break) = 1 / (1 + e^(−(vₙ − v50)/w))`, with `v50` and `w` set per surface (inflatable, turf, wood, player gear, target…) in `break_model.jsonc`.
- With inflatable defaults of v50 = 22 m/s and w = 5 m/s:
  - A head-on hit at 20 m (58 m/s) breaks about 100% of the time.
  - A 15° glancing hit at the same range (vₙ ≈ 15 m/s) breaks about 20% of the time.
  - A head-on hit at 22 m/s breaks 50% of the time.
- The roll uses the ball's own seeded RNG stream, so every host gets the same result.
- **Bounce.** The ball reflects using per-surface normal restitution and tangential retention, and is flagged `bounced`. After that it can never eliminate.

### 4.5 Shots

- **Origin.** The authoritative origin is a muzzle point computed from player state (eye + shoulder-side offset + lean), not from the viewmodel, so shoulder-swapping genuinely changes exposure. If the eye→muzzle segment is blocked because you're hugging a bunker, the ball breaks on that bunker: you paint your own cover, as in real life. This arrives in Phase 2 behind a data toggle.
- **Aim.** The direction runs from the muzzle to the point under the crosshair: the camera ray hit, or a convergence distance if the ray hits nothing.
- **Dispersion.** Directions are uniform over the solid angle of a 0.6° half-angle cone. Velocity varies uniformly by ±1.5 m/s. Moving adds extra cone per m/s of shooter speed. All of these are in data.
- **Seeds.** `seed = hash(matchSeed, playerId, shotSequence)`. A per-shot PCG32 stream drives dispersion, velocity and break rolls. It uses integer arithmetic only, so it's identical on every platform, and clients can reproduce server shots without waiting.
- **Timing.** Fire control schedules shots with sub-tick offsets, and each ball is advanced by its offset at spawn. That keeps 10.5 bps exact and evenly spaced even though 120 / 10.5 = 11.43 ticks.

### 4.6 Marker, loader, air

- **Fire control.**
  - Semi: one shot per pull.
  - Ramping: after N shots with pulls at X Hz or faster, fire at the cap (N and X in data).
  - The 10.5 bps cap is enforced with a time accumulator.
  - Sprinting, refilling, an empty loader or empty air all block firing.
- **Loader and pods.** The loader holds 200. Three pods each hold 140 and track their own count. A refill takes 2.5 s from the next non-empty pod. It blocks firing, and pressing fire or sprint cancels it.
- **Air.** Pressure bookkeeping: each shot draws a fixed gas amount (bar·L). Once tank pressure falls below the regulator threshold, muzzle velocity scales down along a data curve. Defaults are tuned so a 1.1 L / 310 bar fill gives about 1,000 full-velocity shots, and a test enforces this. The shot sound follows tank pressure (Phase 5).

### 4.7 Players, movement, hitboxes

- **`InputCommand`** holds: tick, move axes, yaw/pitch, and buttons (fire, sprint, crouch, slide, lean L/R, swap shoulder, refill, interact, fire mode). Mouse look is applied to the camera every render frame for responsiveness, and the command carries the angles at tick time.
- **Movement.** All of these are data: walk 3 / run 5.5 / sprint 7 / crouch 2 m/s, slide/dive momentum and friction (ends crouched), lean angle 20° with lean-in/out times tuned for snap-shooting, and head-bob amplitude. If replaying engine movement for prediction proves unreliable in Phase 3, the fallback is a kinematic sweep against the analytic world, since speedball fields are all primitives.
- **Hitboxes.** `HitboxRig` maps player state (stance, lean, shoulder side, yaw, pitch) to primitives tagged body, mask, marker, loader or tank. All parts are lethal by default (`lethalParts` in data). The last 200 ms of hitboxes are kept (24 ticks) for server rewind.
- **Eliminated** players raise their marker, lose input and switch to a spectator camera (Phase 2).

### 4.8 Match rules and modes

- **`MatchState`:** Setup → Countdown (horn) → Live → RoundEnd(reason) → Intermission → … → MatchEnd. It is pure C#, driven by sim events and a tick timer, and rules plug in through `IGameModeRules`. It's tested exhaustively from Phase 2.
- **Speedball:**
  - 5v5.
  - A round is won by eliminating all opponents or hanging the buzzer (hold interact at the opposing start station for `hangTime_s`).
  - 180 s round timer, with the timeout rule from §0.
  - The match is a race to 4.
- **CTF, Arcade (3 s respawn, timed, score by eliminations) and co-op vs AI** (bots fill empty slots) are added rule classes plus data files in Phase 4.

## 5. Presentation (Godot)

- **Ball readability.** At 1080p with a 90° FOV, a 17.3 mm ball is about 1.7 px wide at 10 m and under 1 px beyond about 17 m. Balls render through one MultiMesh whose shader enforces a minimum on-screen size (default 3 px) with an optional faint motion streak. This is cosmetic only: collision stays at true size, and the setting applies to everyone equally.
- **Visible vs true path.** The visible ball starts at the drawn barrel and blends into the true path over about 0.1 s.
- **Viewmodel and FOV.** The viewmodel (marker, loader, tank) is drawn with its own FOV so it never clips into the bunker you're hugging. The FOV setting means horizontal degrees at 16:9. Godot's camera FOV is vertical by default, so it's converted, and wider screens get more horizontal view. The support hand is a separate part turning about the top of the foregrip, and a second left hand holding a pod (posed for pouring, its arm running back towards the camera) turns about its grip; `PlayerController` hands the viewmodel the sim's refill progress, and the viewmodel keys the cant, both hands and five falling balls off it (the phase runs on to the end when a refill stops early).
- **Splats.**
  - Pooled `Decal`s, capped at 2,000, oldest fading first.
  - Player splats clear at round end.
  - A mask-spray overlay appears when a ball breaks within 0.5 m of a face (Phase 2).
  - If decals prove expensive, Phase 5 moves to splat shaders.
- **HUD.** The HUD reads a presentation model (loader/pods, air in bar, timer, alive icons…) that is updated from events, never from sim internals.
- **Audio.** `AudioDirector` maps events and surface IDs to pooled `AudioStreamPlayer3D`s. Buses are Master, SFX, UI and Ambience.

## 6. Networking (Phase 3; the earlier phases already respect these constraints)

> Networking is Phase 4 since the roadmap's revision ([§14.8](#148-revised-roadmap)); its detailed design is
> [§16](#16-phase-4-multiplayer), which builds on what follows.

- **Topology.** Server-authoritative. The dedicated server is a headless export of the same project. A listen server runs the server and a client in one process.
- **Client → server.** Input commands are sent redundantly (last N), batched at 60 Hz. The server derives shots from commands. Clients predict their own shots with the same seed.
- **Server → client.**
  - Snapshots at 60 Hz: quantized player state and match state, delta-compressed against the last acknowledged snapshot.
  - A reliable event stream: `ShotFired` (so others simulate the ball cosmetically), `BallResolved` (authoritative outcome and point), eliminations.
  - Balls are never replicated per tick.
- **Own player.** Prediction plus reconciliation: unacknowledged commands are replayed on correction.
- **Other players.** An interpolation buffer of about 2–3 snapshot intervals.
- **Lag compensation.** Each ball stores its shooter's rewind (latency + interpolation delay, capped at 200 ms). Hit tests against players use the hitbox history at `tick − rewind`.
- **Validation.** The server enforces the rate-of-fire cap, loader/pod counts, air, max speed per stance and command rate. It rejects and logs violations.
- **Transport.** `ITransport` provides unreliable and reliable-ordered channels. ENet comes first, and a loopback transport serves tests. A wrapper injects latency, jitter and loss for the "fair at 100 ms" acceptance check.
- **Lobby.** Create/join, team slots with auto-balance, loadout preview, ready-up, map vote and countdown, as a server-driven state machine.
- **Known trade-off.** Client-known seeds let a cheater predict spread. That's acceptable at this scale, and server-only seeds can come later if needed.

## 7. AI (Phase 2)

- **A bot is a brain that emits `InputCommand`s.** Its perception is fair:
  - Line-of-sight tests through the sim collision world.
  - Hearing shot events within range.
  - Decaying memory of last-seen positions.
- **Cover points** are generated automatically from bunker data: left/right/top peek positions per enemy direction, with exposure scores. Lanes are the known running gaps.
- **Behaviour.** A state machine runs Breakout (sprint to the assigned bunker, shooting lanes on the way) → Hold (peek, snap-shoot, shoot lanes) → Advance (on numbers advantage) → Flank → Hang flag.
- **Aim.** The shared trajectory solver leads the target, accounting for drag and drop. Difficulty (Easy/Normal/Hard in `bots.jsonc`) adds reaction delay, aim error, tracking lag and a slower decision interval.
- **Navigation.** A navmesh is baked at field load from the generated geometry.
- **Tooling.** Debug overlays show cover points, lanes and aim error. Headless bot-vs-bot matches serve as regression tests.

## 8. Data conventions

- JSON with comments (`.jsonc`), one concern per file, with `id` fields for cross-references.
- **Units in key names:** `mass_g`, `diameter_mm`, `muzzleVelocity_mps`, `fillPressure_bar`, `tankVolume_L`, `refillTime_s`, `leanAngle_deg`. The loader converts to SI (m, kg, s, Pa, rad) once, so code never sees mixed units. The UI shows metric units (m, m/s, bar).
- **Validation.** Range and required-field checks name the file and field. The game refuses to start with a clear message rather than run with a bad value.
- **Hot reload** (dev builds): a key re-reads all data and re-applies it in place.

```jsonc
// game/data/markers/standard.jsonc
{
  "id": "marker.standard",
  "muzzleVelocity_mps": 88.0,
  "velocityVariance_mps": 1.5,        // uniform ±
  "dispersionHalfAngle_deg": 0.6,
  "movingDispersion_degPerMps": 0.1,  // extra cone per m/s of shooter speed
  "rateCap_bps": 10.5,
  "fireModes": ["semi", "ramping"],
  "ramping": { "afterShots": 3, "minPullRate_hz": 5.0 }
}
```

## 9. Testing and CI

- **`tests/Pb.Sim.Tests` (xUnit):**
  - Ballistics validation: the spec targets at ±10%, plus ≤1% against a high-precision reference so real regressions can't hide inside the ±10% band.
  - Continuous collision detection (CCD), break/bounce statistics, dispersion bounds, determinism.
  - Fire control, loader/pods, air, zero-allocation tick, data validation.
  - Match rules from Phase 2 and net serialization/prediction from Phase 3.
- **Godot headless smoke test:** import, load each scene, run N ticks, fail on any error.
- **`tools/Pb.Bench`:** a headless benchmark of 1k/2k/5k live balls, reported in ms per tick. It's reported in CI but doesn't gate.
- **GitHub Actions** on every push and PR: build, tests, smoke test, with the engine version pinned.
- **What needs you:** GPU frame rate and game feel, because the cloud container has no GPU. Every phase ships a perf overlay and a stress scene so checking takes about a minute.

## 10. Performance budget (GTX 1070-class, 1080p, 16.6 ms frame)

| Item | Target |
|---|---|
| Sim tick, 1,000 live balls + 10 players | ≤ 0.5 ms per tick (2 ticks per frame at 60 fps) |
| Ball rendering | 1 draw call (MultiMesh), one buffer upload per frame |
| Splats | ≤ 2,000 decals (cap in data; lowered if the stress test says so) |
| Scene rendering (greybox field, 10 players) | ≤ 10 ms |
| UI, audio, AI, net combined | ≤ 3 ms |

The RTX 3080 target is 144 fps. Install size target is under 10 GB, which is easy with low-poly art.

## 11. Folder structure

```
Pb/
├─ Pb.sln
├─ README.md
├─ CLAUDE.md                     conventions for AI agents
├─ docs/
│  ├─ spec.md                    the build prompt (source of truth)
│  ├─ architecture.md            this file
│  ├─ phase-1.md                 current phase task list
│  └─ reports/                   end-of-phase reports
├─ game/                         Godot project: open game/project.godot
│  ├─ project.godot
│  ├─ Pb.csproj                  assembly "Pb", namespaces Pb.Game.*; references src/Pb.Sim (+ Pb.Net in P3)
│  ├─ data/                      every tunable (.jsonc)
│  │  ├─ projectiles/ markers/ air/ loaders/
│  │  ├─ break_model.jsonc movement.jsonc stress.jsonc debug.jsonc
│  │  ├─ bunkers.jsonc fields/ ranges/
│  │  └─ modes/ bots/ gear/ brands/ progression/    (later phases)
│  ├─ core/                      RangeMain (composition root), SimDriver, data/settings/input, autopilot, smoke test
│  ├─ player/                    controller, camera, input → InputCommand, viewmodel
│  ├─ ballistics/                ball renderer + shader, splats, impact FX, arc debug
│  ├─ world/                     FieldBuilder, procedural bunkers, range, targets
│  ├─ ui/                        HUD, perf overlay, menus, settings
│  ├─ audio/                     AudioDirector, bus layout
│  ├─ ai/                        (P2) bot controller, perception, navigation
│  ├─ net/                       (P3) ENet transport, lobby, dedicated entry
│  ├─ platform/                  (P3) IPlatformServices implementations
│  ├─ scenes/                    Main, Range, StressTest, Field, Locker, …
│  └─ assets/                    models, textures, audio (Git LFS)
├─ src/
│  ├─ Pb.Sim/                    engine-free simulation core
│  │  └─ Core/ Data/ Ballistics/ Collision/ Gear/ Players/ Range/ Events/  (+ Match/ AI/ later)
│  └─ Pb.Net/                    (P3) protocol, snapshots, prediction, transport API
├─ tests/
│  ├─ Pb.Sim.Tests/              xUnit
│  └─ Pb.Net.Tests/              (P3)
├─ tools/
│  ├─ Pb.Bench/                  ballistics report + headless ball-count benchmark
│  └─ ci/                        Godot install, import and smoke-test scripts
└─ .github/workflows/ci.yml
```

The Godot project sits in `game/` rather than at the repo root for two reasons: Godot's C# project would otherwise compile `src/` and `tests/` a second time, and the editor would scan `bin/` and `obj/` folders.

## 12. Risks

| Risk | Mitigation |
|---|---|
| 2,000 decals too heavy on 1070-class GPUs | Measure in the Phase 1 stress scene. Lower the default cap, or switch to a splat-texture shader in Phase 5. |
| C#↔engine interop cost in hot paths | Hot loops stay in `Pb.Sim`. Engine calls are batched (MultiMesh buffer upload, pooled decals). |
| Replaying `CharacterBody3D` moves for prediction | Movement is stepped only from commands. Fallback is an analytic kinematic sweep. |
| Balls unreadable at distance | Minimum-pixel-size shader and streaks, both tunable. |
| Bot quality in a tactical game | Data-driven difficulty, debug overlays, headless bot-vs-bot regression matches. |
| Client-predictable spread | Accepted for now; server-only seeds later if needed. |
| Scope: six phases | Each phase lands as small milestones, each with a playable build and a report. |

## 13. Roadmap: what each phase adds to this architecture

> Superseded by the roadmap in [§14.8](#148-revised-roadmap) (approved 2026-10-01).

| Phase | Adds |
|---|---|
| 1 Ballistics sandbox | `Pb.Sim` ballistics, collision, gear, data layer, tests. Range scene, ball rendering, splats, basic controller, perf tools. |
| 2 Offline vertical slice | Hitbox rig, lean/slide/shoulder-swap, bunker catalogue + field loader with mirroring, match rules, bots, HUD, spectator. |
| 3 Multiplayer | `Pb.Net`, dedicated and listen server, lobby, lag compensation, server validation, `IPlatformServices`. |
| 4 Modes and maps | CTF/Arcade/co-op rule classes, second layout, scenario map (engine-collision adapter, terrain, props). |
| 5 Customisation and art | Gear locker, fictional brands, gear models, splat shaders, audio pass, full settings and rebinding UI. |
| 6 Progression (optional) | XP/levels, seasonal track, soft and premium currency (premium name is yours to choose), mock store behind `IStoreService`. |

## 14. Direction change (2026-09-30): the compound

> **Status: approved 2026-10-01 with the [Phase 2 plan](phase-2.md) (all defaults accepted).** The owner's direction, verbatim: "…use Higgsfield to design the graphics and make it more realistic. I want the setting to be like old abandoned buildings in a compound. We can go around exploring and then you fight different people. You may have up to 10 people in one level, in one round, and then you have different levels depending on the difficulty."

### 14.1 What changes, what stays

- **Stays:**
  - the principles (§1);
  - everything built in Phase 1: ballistics, collision, gear, data layer, tests, CI;
  - the data conventions (§8);
  - the netcode design (§6), now Phase 4.
- **Changes:**
  - The main game becomes solo elimination in explorable compound levels, which grows out of the spec's scenario map (§2.2).
  - Speedball (§4.8) and its breakout/hang bot behaviours (§7) become an optional Phase 5 mode.
  - The roadmap (§13) is replaced by §14.8.

### 14.2 Levels from a kit

- **Files.** `levels/*.jsonc` places buildings, props, pickups, spawns, patrol routes and named areas. `kit/*.jsonc` defines building templates, prop types and the material library.
- **Buildings.** A building is:
  - floors (height, slab thickness);
  - wall runs (a polyline in plan, thickness, material, door and window openings);
  - floor holes, stairs, roof (flat or pitched, with holes) and columns.
- **`Pb.Sim/Level` turns a building into primitives the collision world already supports:**
  - a wall with openings becomes boxes (piers, lintels, sills);
  - a slab becomes boxes around its holes;
  - stairs become stepped boxes for paint plus one ramp for walking;
  - a pitched roof becomes rotated boxes.
  
  No mesh colliders are needed, so paint collision stays analytic, allocation-free and testable.
- **One primitive list feeds everything:**
  - render meshes (merged per material per building, with world-scale UVs);
  - `StaticBody3D` shapes for walking;
  - the sim `CollisionWorld` for paint;
  - `BoxOccluder3D` occluders;
  - navigation-mesh source geometry.
- **Props.** Each prop is a GLB model plus a list of proxy colliders in data (an oil drum is a cylinder of 0.58 × 0.88 m; a car wreck is three boxes). Proxies are fitted to the model's measured bounds at import.
  - **As built (2026-10-02):** a prop draws its generated `model` if it loads, else a `shape` the game builds in code from its colliders, else the colliders as greybox.
    - `PropShapes` has 21 recipes (pallets, crate, tyres, drum, sandbags, barrier, car wreck, water tower, racking, forklift and so on).
    - They're built with `ShapeMesh`: boxes, lathed solids, extruded outlines (ear-clipped, so a car's side can have wheel arches), rounded bags, rods and rings.
    - They follow the kit shader's mesh contract (UV in metres, UV2 for the weathering ramp) and are merged per 24 m chunk and material.
    - Shapes are presentation only: the colliders stay the gameplay shape, and the sim drops a prop's greybox flag when it has either a model or a shape.
- **Cover points** are generated from the same data at load: wall ends, opening edges and prop sides, tagged with peek side and cover height (standing or crouched).
- **Named areas** (boxes in the level file) carry a callout name, an indoor flag and a light level, which bots use for callouts, searching and sight, and optionally a tone (what the place sounds like inside: presentation only, for the ambience).
- **Broadphase.** The XZ grid stays as it is. Multi-storey columns simply hold more candidates. If the benchmark shows a cost, the grid gains Y bands.
- **The Phase 1 range** stays as the training level, with its own loader unchanged.

### 14.3 Rendering for realism

- **Material library.** Each entry gives albedo, normal and roughness textures, tile size in metres, a surface ID (for paint physics now and footsteps later), and a weathering amount.
- **`weathered.gdshader`** is one shader for all kit surfaces: base PBR plus grime by height above the floor, noise-driven stains and moss, and per-material strength.
  - **As built:** textures are laid on in metres (`tile_m` per repeat), the right way up on walls (the kit's UVs run up a wall while a picture's rows run down it, so the shader flips v and the normal map's green). A material without a regular pattern can set `breakUpRepeat`: the shader then takes two looks at each texture, moved by an offset that changes in patches a few metres across, and blends them where the patches meet (after Inigo Quilez's "texture repetition"), so a 3 m photo doesn't show as a grid over a yard. It costs three more texture reads on those materials (3–6 % of a frame on ground-heavy views under software rendering, less on a GPU).
- **Presets** (`presentation.jsonc` → `graphics`; as built, the presets live there rather than in a `graphics.jsonc`). After the owner's first play-test lagged on anything above Low, the presets were rebalanced by measuring each effect's cost over the level's viewpoints (`-- --shots --preset=NAME` prints per-view frame times). Ambient occlusion turned out to be the biggest single cost:
  - **Low:** no GI, no SSAO, no glow, a third of the weeds to 28 m, no sunbeams, nothing lying on the ground, no old paint.
  - **Medium** (about 1.2× Low): glow, half the weeds to 35 m, shadows to 75 m; no SSAO, sunbeams or fill lights.
  - **High** (about 2.3× Low, the old Medium): SSAO, per-room ambient probes, unshadowed fill lights at windows, sunbeams with dust, three quarters of the weeds to 45 m.
  - **Ultra** (the old High): adds SSIL, SDFGI, volumetric fog and SSR; all the weeds to 70 m; softer fake beams beside the fog's real ones; no fill lights, since SDFGI bounces light.
  - **Render scale** (a setting, any preset): the 3D view is drawn at 50–100 % of the screen's resolution and upscaled with FSR 1.0.
  
  Shadow sizes and every toggle are data. Antialiasing is screen-space (FXAA on Low and Medium, SMAA on High and Ultra): with MSAA on, the depth buffer isn't available to shaders, and the sunbeams need it.
- **Apertures** (as built in M2.6). The level kit records every window, door, gap and roof hole as a rectangle in world space (`LevelLayout.Apertures`). At load the game classifies each one by probing the paint geometry: open sky on one side and a roof on the other makes it an exterior opening, and clear lines to the sun across it make it sunlit.
- **Sunbeams** (`LightShafts`, `light_shaft.gdshader`). Each sunlit opening into a roofed space gets a box skewed along the light, long enough to reach whatever the light lands on. The shader intersects each pixel's view ray with the box, cuts it off at the depth buffer and at the building's bounds (so a beam never shows outside), and ray-marches soft edges, a fade with distance and drifting dust swirls. GPU particles drift inside each beam as dust motes. Exterior openings also get an unshadowed spotlight angled in and down (neighbours on a wall share one), and a warm bounce light sits where each beam lands.
- **Weeds** (`WeedField`, `weeds.gdshader`; the place's ground comes through `WeedField.IWeedGround`, a level's from its survey and primitives, the training ground's from its lane and dressing). Crossed cards cut from a procedurally painted four-variant atlas, about 26,000 of them in Oxbarrow Works, placed at load from a seed of the level id. They grow by ground material (thick on scrubland, in a crack network on asphalt and concrete), along the foot of walls and props, and only where a small sphere dropped from the sky lands on the ground, so nothing grows indoors except under a hole in the roof. One MultiMesh per 16 m square for culling; they sway in rolling gusts and shrink into the ground with distance.
- **Window and door frames** (`OpeningFrames`, as built). A building template names its frame material (`"frames"`); every window and door aperture that building owns gets a frame (windows divided into panes of about 55 × 65 cm, jagged glass shards left in about half of them), drawn in the opening's plane. The perimeter wall's breaks are owned by `wall#n`, not a building, so they stay bare.
- **Building details** (`BuildingDetails`, as built). A building template can name a material for `"gutters"`: half-round gutters along the roof's long eaves, with a downpipe from each end (a swan neck back to the wall, collars bracketed to it every 1.8 m, a shoe at the foot), moved along the wall past any door or window. A parapet roof gets rainwater heads on the parapet and downpipes instead. `"fittings"` (a material) puts a dead lamp on a bracket over each door and loading bay and, along the outside walls clear of the openings, junction boxes with conduits, louvred vents and pipes turning down into the ground. `"ceilingLights"` (a material) hangs fluorescent fittings under every storey's ceiling, a row down each strip between walls running the long way, where the slab above or the roof is whole; most fixed, some hanging from one end, some gone. `"trusses"` (material, spacing, depth, and pendant lamps per truss) puts steel Warren trusses across a big roof's short span with purlins along it; over a hole in the roof each truss is broken off, and what's left near the edge hangs down into it at a random angle. The level records where each building stands (`LevelLayout.Buildings`), so the game builds these from the templates. They're presentation only, merged into the props' meshes.
- **Things on the ground** (`GroundDetail`, as built). `StainPainter` paints a 4 × 4 atlas at load (oil, puddle, damp, rust, tyre tracks, leaves, litter, chips; two variants each) plus a roughness/wetness map. `presentation.jsonc` → `groundDetail` lists, per kind, how many, their size, the ground materials they lie on, open sky or covered, the props they gather round and the share along walls. They're drawn as flat cards in one MultiMesh with `ground_detail.gdshader`. `GroundSurvey` (material and surface height at a point, and the sphere drop for open sky) is shared with the weeds.
- **Wall dressing** (`WallDressing`, as built). A level's free-standing wall run can carry a `"dressing"`: piers at a spacing (at the corners and either side of each break too), a coping course, barbed wire on brackets leaning away from the middle of a closed run (loose ends hanging at the breaks), broken blocks either side of the breaks, and a gate leaf lying outside each gap listed in `fallenGates` (the sim checks each index names a gap). It reports where its piers stand (`LevelBuilder.Piers`) for things painted on the wall to keep clear of, and where the wire's strands run (`LevelBuilder.Strands`) for the bags caught on them. The level records its wall runs (`LevelLayout.Walls`), so the game builds these from their definitions; presentation only, merged into the props' meshes.
- **Scenery** (`Scenery`, as built). A level's `"scenery"` lists lines of power pylons and of telegraph poles out beyond its bounds, each along plan points with a spacing, height and materials; the game builds steel lattice pylons (with crossarms, insulators and an earth-wire peak) or wooden poles, and the wires sagging between them. The level passes the definition through (`LevelLayout.Scenery`); the sim only checks its materials.
- **Creepers** (`Creepers`, as built). Ivy cards (`CreeperPainter`, four variants) stand on the ground against the faces of ground-level wall boxes of the listed materials, under the open sky; sweeps at six points over each card check there's wall behind it all the way. Alpha-cut, one MultiMesh (`creepers.gdshader`), seeded by the level id.
- **Menu backdrop** (`MenuBackdrop`, as built). The main menu builds a level's looks (no sim) behind its panels, a piece a frame after the menu shows, at the saved preset, with a camera drifting between two points (`presentation.jsonc` → `menuBackdrop`), then fades it in under a shade.
- **Old paint** (`OldPaint`, as built). Faded splats from past games where people would have shot from cover: at load, shots are cast from the bots' cover points (`CoverSet`) at others facing them across their cover, at random heights round where the other would peek, and where one lands on a wall, a column, the ground or a prop listed in `presentation.jsonc` → `oldPaint.props` (each with how far its shape sits inside its colliders), a card is laid on the surface if all four of its corners land on the same plane. `SplatPainter` paints the 4 × 4 atlas (eight shapes with drips for walls, eight without for the ground); the cards are one MultiMesh with `old_paint.gdshader`, coloured per card. Seeded by the level id.
- **Material tint.** A material can multiply its photo by a colour (`"tint"`), so one photo serves several materials (the manhole covers' cast iron from the rusted-steel photo). `MaterialLibrary` makes each material the first time it's asked for, and can recolour one (`Recoloured`: the procedural base colour, or the photo's tint), which the training ground uses for each bunker's colour.
- **Markings** (`Markings`, `MarkingPainter`, as built). A building template's `"markings"` (in its plan) or a level's (in the world) list worn painted lines, hatched areas, stencilled digits on a floor or wall, and column stripes. The sim validates and passes them through; the game lays cards from a painted atlas (bands, stripes, the digits, A–Z and a dash in a stencil hand; luminance and alpha only), one MultiMesh with the old paint's shader, faded with distance (`presentation.jsonc` → `markings`).
- **Horizon** (`Horizon`, as built): the tree-line rings and a few far landmarks (`horizon.landmarks`: chimneys, sawtooth sheds, a gasholder's frame, flats, by compass bearing and distance), flat-lit silhouettes in one mesh round any place's middle.
- **Skirting** (`Skirting`, as built): a building template's `"skirting"` material puts a board along the foot of each face of its upright wall primitives that stands on a floor and looks into an indoor area, merged into the props' meshes.
- **Cobwebs** (`Cobwebs`, `cobwebs.gdshader`, as built): cards anchored in the corners of the level's door and window apertures (not the free-standing walls' breaks), from a four-web atlas painted at load; two-sided, faded with distance.
- **Wall hangings** (`WallHangings`, `HangingPainter`, `wall_hangings.gdshader`, as built): one card at most per side of each full-height wall piece of a building with a `skirting`, where that side faces an indoor area and stands on a floor; each card reads its own rectangle of the atlas from its custom data (painted in the item's proportions), alpha-cut, so the splat decals land on them.
- **Contact shadows** (`ContactShadows`, `contact_shadows.gdshader`, as built): a flat card round the footprint of each upright wall, column and prop primitive whose foot is on the ground or a floor's top (collinear wall pieces merged into runs), multiplying the floor by a rounded-rectangle falloff; shown only on presets without SSAO.
- **Run-off streaks** (`RunOff`, `run_off.gdshader`, as built): cards on outdoor faces under each window aperture's sill (the face found by a ray from outside) and under the `Drip` sources that `BuildingDetails` and `WallDressing` report while they build (a point with the face's normal, or a line along a gutter or coping); each is cut short at the ground and above any aperture below it in the same face, and coloured by the kit material it runs off.
- **Floor debris** (`FloorDebris`, `DebrisPainter`, `floor_debris.gdshader`, as built): flat cards scattered per indoor area (by its floor area, a share along the foot of its walls; a ground-floor area's floor is the ground), each kept only if rays down from head height meet one flat floor under its middle and corners; glass goes under the window apertures on both sides. Tinted per kind, glossy for glass; shown with the preset's ground detail.
- **Cloud deck** (`CloudDeck`, `clouds.gdshader`, as built): a sphere that follows the camera inside the far clip (a whole one, its lower half discarded: Godot closes a hemisphere with a flat disc through its centre, and whenever the camera dipped after the dome had followed it, that disc lay just above the eye and drew the clouds in front of everything), unshaded and unfogged, sorted behind every other transparent thing; its shader intersects the view ray with a cloud plane and scrolls two seamless noise tiles with `TIME`, so only the background moves and the sky's radiance (from the procedural sky's still cover) is computed once. That cover is painted in code (`Atmosphere.HighLayer`, once per run, about 0.1 s): noise thresholded by the cloud cover and faded out between `clouds.highLayerFade_deg`, since a panorama's top rows squeeze into the point overhead. It wraps round by blending in a strip generated past its right-hand end, scaled to keep the noise's contrast (Godot's seamless noise averages two fields across the middle, which read as a hazy band). `Atmosphere.ApplyLighting` adds it, so every scene that applies the lighting has it.
- **Woods** (`Woods`, `leaves.gdshader`, as built): copses placed round a plan rectangle (the level's bounds, or the training ground's lane and firing point) beyond a clearance, kept off the place's scenery lines; trunks and branches are tapered lathes merged into one mesh with generated LODs, leaf clumps are crossed cards in one MultiMesh whose custom data carries the crown's outward normal (used as the lighting normal) and atlas cell. `LevelBuilder.Build` and `RangeBuilder` add them beside the horizon.
- **Yard fittings** (`YardFittings`, as built): manholes and drains placed with the `GroundSurvey` (listed ground material, flat, open sky) and a sphere sweep that keeps them clear of anything standing; drains against a wall skip the sweep and check their footprint instead. Built in one mesh with the kit's `cast_iron` and a dark material for the holes, after the level (it needs the paint collision), using `LevelBuilder.Materials`.
- **Cracks** (`Cracks`, `CrackNetwork`, `cracks.gdshader`, as built): the weeds' crack network (the edges of a jittered grid's Voronoi diagram, `weeds.crackSpacing_m`, seeded by the level id) is shared by `WeedField`, which grows tufts within reach of it, and `Cracks`, which cuts each cell from a box by its neighbours' bisectors to list every edge once, keeps the stretches over the weeds' `crackMaterials` (a stretch ends where the ground or a slab's height changes, tapering), and draws them as wandering ribbons with spurs and a few patches of a finer network (alligator cracking). The ribbons are multiplied over the ground (and the paint on it, drawn after it), in squares of ground that cull with distance; the shader draws a jagged, antialiased line with round ends, so cracks meeting at a corner join.
- **Worn paths** (`WornPaths`, `worn_paths.gdshader`, as built): nodes either side of every ground-level door and gap aperture (gaps up to 1.2 m high too) and at the middle of each square of `hubSpacing_m` holding three or more of the bots' cover points on soft ground; a spanning tree (Prim's) over them with edges no longer than `longest_m` whose straight line misses every standing footprint, plus one extra edge per hub; each edge wanders (pinned at its ends) and is kept only over the listed ground materials. `Plan` runs before the weeds and rasterises the trodden middles into a grid that `WeedField` consults (`KeepClear`); `Draw` lays ribbons that taper at their ends.
- **Graffiti** (`Graffiti`, `GraffitiPainter`, `graffiti.gdshader`, as built): a 4 × 4 atlas painted at load (throw-ups from a distance field to the stencil letters' strokes, `MarkingPainter.LetterStrokes`: shadow, outline, fill, shine and runs; tags as thin sheared strokes), cards on the outside faces of ground-standing wall boxes (outer faces of free-standing walls skipped), each on one face, clear of the piers `WallDressing` reports (`LevelBuilder.Piers`) and of the other pieces; one MultiMesh, render priority below the run-off.
- **Paint runs** (`PaintDrips`, as built): an `ISimEventListener` beside `SplatSystem`: a `BallBroke` on the world (no receiver) whose normal leans back less than `steepest` may start runs. Each is a `Decal` (the splats' fades and culling) on a basis whose Y is the face's normal and Z runs down the face; `_Process` grows its length with an ease-out over its run time, keeping its top fixed, then leaves it. Decals come from a pool capped at `cap`, the oldest reused first; the range clears them with its splats.
- **Footprints** (`Footprints`, `footprints.gdshader`, `paint_prints.gdshader`, as built): an `ISimEventListener` on `Footstep` (steps and landings) on the listed surfaces. It also remembers the last 96 `BallBroke`s on the ground (no receiver, normal up); a foot coming down within `paintReach_m` of a fresh one loads that player's boots with its colour for `paintSteps` prints, laid in a second ring-buffer MultiMesh on any ground (a mix blend, glossy, the tread's bars carrying more paint). Each print is a flat card in a ring-buffer MultiMesh, turned along the walker's velocity (or facing, standing still), stamped with its time on the node's clock; the shader mirrors the painted left sole for right feet, darkens the ground under it with a multiply (so the soil's grain shows through), and fades the print over the last 40% of `fade_s`. A third ring holds wet prints: a foot coming down in water (`PuddleRipples.InWater`, so the drips' pools count) wets that player's boots for `wetSteps` steps, which dry a step at a time on any ground but print only on the `wetOn` surfaces; `wet_prints.gdshader` multiplies the ground darker, shrinking the wet area towards the sole's deepest parts and the tread's bars as it dries.
- **Roof tatters** (`RoofTatters`, as built): strips along the four edges of every `RoofHole` aperture, hung from a few centimetres outside the edge, with the bags' shader (`snagged_bags.gdshader`) and a strip mesh that narrows to a torn end.
- **Ripples** (`PuddleRipples`, `ripples.gdshader`, as built): `GroundDetail` reports each puddle card's water (its middle, turn and half-sizes: half the card, where `StainPainter.Puddle` paints water). An `ISimEventListener` tests `Footstep`, and `BallBroke`/`BallBounced` on upward faces, against those ellipses; inside one, it stamps rings onto flat cards in a ring-buffer MultiMesh, each with its start time on the node's clock, sized to the event but no wider than twice the distance to the water's edge. The shader draws the spreading crest and trough and collapses finished cards.
- **Roof drips** (`RoofDrips`, `roof_drips.gdshader`, `drip_pools.gdshader`, as built): places along the four edges of every `RoofHole` aperture (about every `every_m`, `share` of them), each kept if a small sphere swept down from just inside the edge meets a floor facing up. Each gets a pool card (one MultiMesh) whose water it hands to `PuddleRipples.AddWater`, so steps and paint ripple it like a puddle. Each place lets go a drop every `interval_s`: a fixed set of `max` camera-facing streaks in one MultiMesh (a zero-scale basis hides an idle one), falling under the sim's gravity (`SimConfig.Projectile.Gravity`); a landing calls `PuddleRipples.Splash` for one ring.
- **Weeds pushed aside** (`WeedField.Follow`, `weeds.gdshader`, as built): each frame the weed field reads the sim's players and keeps two points trailing each one, easing after them (time constant a third of `pushLinger_s`), so a body leaves a short wake. The players near enough the camera for their weeds to be drawn go to the shader as up to 32 pushers (feet position, strength 1, 0.6 and 0.3), and each tuft within `pushReach_m` of one, on the same level, leans its upper part away (up to `pushLean_m` at the tip) and lowers it a little.
- **Blowing litter** (`BlowingLitter`, `blowing_litter.gdshader`, as built): pieces rest, move or are pinned. A rolling gust field (`0.5 + 0.3 sin(0.45 t − 0.06 · along the wind) + 0.2 sin(1.3 t + phase)`) lifts a piece above its own threshold; moving pieces ease towards their share of the ground wind, weaving, and each frame sweep a small sphere along their step against the sim's collision (a hit pins them) and check the step is still open ground (`GroundSurvey.OpenGround`; under a roof pins them). Pinned pieces are moved back onto open ground after `recycle_s`, only when neither spot is within `hidden_m` in front of the camera. One MultiMesh of flat cards; tumbling pieces are lifted clear of the ground by half their size times the sine of their tilt.
- **Dust underfoot** (`FootDust`, `foot_dust.gdshader`, as built): an `ISimEventListener` on `Footstep` events, and on `BallBroke` and `BallBounced` on upward-facing dusty surfaces. A step's effort is its hearing radius over the surface's loudness, placed between the walk's and the sprint's radius (crouched steps fall below and raise nothing); slides are followed each frame from the sim's players until they end. Puffs are a ring buffer of camera-facing quads in one MultiMesh, stamped with their birth time on the node's own clock (the shader's `now`), so the shader animates them and dead ones collapse to a point; none are raised beyond `reach_m` from the camera. The weeds, the bags and the dust share `groundWind_mps`.
- **Bags on the wire** (`SnaggedBags`, `snagged_bags.gdshader`, as built): `WallDressing` reports every strand between two brackets (`WireStrand`: its ends, how far it sags and the height of the wall top under it); each bag takes a strand of its own and a point along it, its length capped so that, held out at the lull's angle, it stays above the wall top. One shared crumpled mesh (gathered at the top, a notch between the handles) in one MultiMesh; the shader swings each bag about the point it's caught on, across the wind, between the lull's and the gust's angles, twists it and runs ripples down it.
- **Fallen roof** (`BuildingDetails.FallenRoof`, as built): for each of a roof's `holes_m`, corrugated sheets (an extruded corrugated section) and purlin bars on the highest floor below the roof at that point, each kept only if every corner lies on that floor and clear of the bounds of anything standing on it (walls, columns, props, stairs) and of the other sheets; its own random, so the building's other details don't move.
- **Damp** (`Damp`, `DampPainter`, `damp.gdshader`, as built): cards on the faces of upright wall boxes. A face that looks out under the sky and stands on the ground gets a splash-back band; one that looks into an indoor area and stands on a floor gets rising damp (on the ground floor) and mould in its top corners (walls as tall as a room); ceilings found by sweeps up from head height take water stains where all of one fits clear of the walls. The bands repeat a painted strip along the card (custom data: repeats and start), the rest pick a cell of a 2 × 2 atlas; three MultiMeshes under the old paint.
- **Chimney smoke** (`Horizon`, `smoke.gdshader`, as built): a landmark marked `"smoke"` gets a `CpuParticles3D` plume at its top (CPU particles, as a few dozen puffs cost nothing and their pre-roll is reliable): puffs launched along the wind plus the rise, turning, growing and fading by curves, drawn as camera-facing billboards in a shader that neither lights nor fogs them (their colour is the haze's view of them).
- **Birds** (`Birds`, as built). Flocks from `presentation.jsonc` → `birds` circle round points from a place's middle; the C# moves each bird along its circle every frame (banked, bobbing, a flapping state), and `birds.gdshader` beats the wings about their roots. One MultiMesh, unshaded silhouettes. On a level, perched birds sit on uncovered wall tops (a small 3D crow, a second MultiMesh) until the camera comes within `flushDistance_m`, then climb onto a circle of their own. It's also an `ISimEventListener`: a `ShotFired` within `shotStartle_m`, a `BallBroke` within `breakStartle_m` or a `Footstep` within `stepStartle` times its hearing radius puts up the sitting birds there.
- **Training ground** (`RangeBuilder`, `RangeShapes`, as built). The Phase 1 range is dressed with the same kit, under the same `lighting` and `horizon`, from `presentation.jsonc` → `trainingGround`:
  - kit materials for the lane, the firing point, nets, backstop, boards and shelter;
  - each inflatable bunker built over its `PropSpec` collider and the dummy built round each target kind's hitbox parts;
  - old paint cast from the firing line (`OldPaint` takes any shot source; each dummy carries its own, cast in its frame);
  - scenery as a level's.

  The nets, backstop, boards and shelter get walking collision only; the sim's range is unchanged.
- **Culling:**
  - occluders generated from walls and slabs;
  - `visibility_range` on small props and weed squares;
  - automatic mesh LODs from GLB import, and for the meshes built in code (props, frames, building details: indexed, merged per 24 m square and material, LODs generated at load);
  - MultiMesh for weeds and rubble.
- **Budget** (GTX 1070, 1080p, Medium): scene ≤ 10 ms, 10 characters ≤ 1.5 ms, sim ≤ 1 ms, AI ≤ 1 ms.

### 14.4 Characters

- **Source.** GLB models from Higgsfield: Meshy image-to-3D with humanoid auto-rig and PBR, about 25k triangles.
- **As built (M2.6).** The first opponent has 26k triangles, the generator's 24-bone biped rig and an idle clip.
  - **The generator's rig, not Godot's humanoid profile.** `CharacterPoser` binds the generator's bone names directly; a model with any other rig is drawn as its hitbox boxes, with a warning.
  - **Movement clips, shared by every model** (`presentation.jsonc` → `characters.clips`: walk, run and crouched walk, each a GLB holding one in-place clip). `MoveClipBaker` fits a clip to each model's build once, at load: every bone, matched by name, turns in skeleton space as the clip turns it from the clip rig's rest pose, applied to the model's own rest pose, and the hips' sway is scaled by leg length. So clips generated on one character play on the others. The baked clip's feet then give its ground speed (the median speed at which a planted foot moves back past the hips) and its phase (where the left foot is mid-stance), and the cycle is cut to one exact loop.
  - **No `AnimationTree`.** The idle clip loops, and `Gait` decides the rest from the ground covered each frame: clips play at the pace that keeps their feet planted, walk blends into run between the two clips' own speeds and into the crouched walk as the body crouches, all on one phase so the feet stay in step; the legs turn towards the travel (up to `maxLegYaw_deg`, the chest staying on the aim), and backing off plays the cycle backwards. Sliding and jumping hold the legs. `CharacterPoser`, a `SkeletonModifier3D`, applies it every frame over the idle, then poses the model to match the sim:
    - the hips drop for a crouch, less what the clips already lower them;
    - the spine rolls with the lean, a third per bone, as the hitboxes do;
    - the chest and head share the aim pitch;
    - the feet go where the clips put them (two-bone IK, keeping the clip's knee direction), so they stay on the ground however low the hips go; without clips they stay planted or step in a procedural cycle along the travel;
    - both hands go to grips on the marker (two-bone IK).

    `-- --gait-demo` has one opponent stand, walk, run, sprint, strafe, back off and walk crouched along a clear lane, seen from the side, to check it by eye.
  - **Gear and look.** Opponents hold the generated marker (`MarkerModel`, `presentation.jsonc` → `markerModel`), the same model as the first-person one: one GLB with its barrel along −X, turned to point down −Z and hung in the marker hitbox's frame with its muzzle at the box's front (`muzzleAbove_m` over its centre). The data gives points on the model as imported: the muzzle, the tops of the pistol grip and foregrip (where the first-person hands go), and the trigger and support wrists (where an opponent's hand IK goes). Without its art they hold the marker built in code (`MarkerShape`, also the first-person fallback), split into three groups, each fitted into its hitbox (`GearShapes`): receiver and barrel, the loader with the team's paint in it, the bottle. In first person the hands are built in code either way (`HandShape`, mirrored with the marker on the left shoulder), and the generated marker is drawn `viewScale` times its size with its own maps through `viewmodel.gdshader`. A team-colour armband sits on each upper arm. Each copy of a model gets the next tint in a list, so copies differ.
  - **Data.** `presentation.jsonc` → `characters` holds the models, tints, armband size, movement clips, blend time and leg turn, stride and lift for the steps without clips, pitch shares and grip positions.
  - **The clips themselves** come from the generator (an in-place walk, run and crouched walk made on the first opponent's rig). Without the art, the procedural steps stand in.
- **Attachments.** Armbands and paint splats attach to bones (`BoneAttachment3D`), so splats move with the character. Each armband is fitted once per model and arm (`CharacterModel.Sleeve`): the mesh's vertices skinned mostly to the upper arm, in a slice halfway along it, are put into the bone's frame with the skin's bind poses; outliers past 1.5 times the median distance are dropped, the reach in 16 directions round the bone is taken (85th percentile each), and a circle is fitted to those reaches (its offset from their first harmonic), plus `armbandGap_m`.
  - A splat sticks to the nearest bone of the part it hit.
  - The hit point lies on the hitbox, which the model doesn't fill and in places bulges past. So the splat's projection box reaches as far as the bone in both directions, and normal fade keeps the paint off the far side.
- **Hitboxes** come from the sim's `HitboxRig`, never from the mesh, so animation can't change outcomes.
- **Your own body** (`PlayerController.Body`): the local player gets a `CharacterVisual` of their own state, captured each tick like an opponent's. In first person it's `ShadowOnly`: every mesh casts but isn't drawn, the gear is hidden and the hands leave the marker for the clips' carry, since the viewmodel is lit where it really is and an invisible marker's shadow would fall across it. On elimination it's drawn whole for the spectator camera, and splats and flinches on the player go to it. No model (no art), no body.

### 14.5 Match rules

- **`Pb.Sim/Match`** holds `MatchState` (Briefing → Live → Ended(outcome), with a settle window for balls still in the air) and `IMatchMode`. The summary screen is presentation.
- **Modes (as built, M2.10).** `rules.jsonc` → `modes` lists what the menu offers: solo (you against a squad), free-for-all (everyone a team of their own) and teams (you and bot teammates against a bot team), each with the sizes on offer and, for the open modes, the behaviours bots are dealt. One rule decides every round, `LastTeamStandingMode`:
  - the round goes on while your team and another are both in, or, once yours is out, while two others still are;
  - `Cleared` means your team is the last one standing, `Eliminated` that another is, `Traded` that nobody is.

  `MatchState` records the tick each player went out, so free-for-all placings fall out of it, and only opponents count as eliminations (friendly fire still puts you out). The difficulty tier never sets the number of players.
- **Pickups** (`PickupSet`) are part of the sim, so bots and remote players take them by the same rules.
- **Random starts (as built).** `SimWorld` takes a match seed per round: the host deals a new one each round, and tests and scripted runs keep the data's. `SpawnPlanner` uses the seed to deal the starts:
  - your entry point;
  - opponents at a mix of the level's opponent spawns and cover points inside its spawn area, a fair distance from you, out of your sight and spread out. A start dealt from a cover point stands `coverStandOff_m` further out from the cover's face than the point itself (the point is a body's width from the wall, for hiding behind it), on the bots' grid, with a clear walk back to the point; half of that, then a quarter, if that's all the room there is;
  - in free-for-all, everyone further apart and out of each other's sight where the level allows;
  - in teams, your teammates near you and the other team grouped on the far side, out of sight of your whole team;
  - a random role for each (`rules.jsonc` → `spawning`, or the mode's `roles`).

  The same seed always deals the same starts, so a round can be replayed with `--seed`.
- **Areas and difficulty live in `levels/areas.jsonc`:** the areas in menu order (every one open), each with its tiers (bot difficulty, time limit, starting gear, pickups) and the roster scripted solo runs fill. Where in an area to play is its level file's `places` (§15.8). Until 2026-10-06 this was a ladder (`levels/ladder.jsonc`) that opened one level after another.

### 14.6 AI

- **Brain.** The state machine, target selection, aim and difficulty are plain C# in `Pb.Sim/AI` (`BotBrain`). A brain emits `InputCommand`s, exactly like a human, and its body is the same `PawnBody` the player uses.
- **Squad.** `BotSquad` holds what the bots share: the navigation grid, the cover points (with claims, so two bots don't take one spot), the last step's events, and a budget of path searches per tick. The host feeds it each step's events after stepping.
- **Navigation (as built).** `NavGrid` is built in `Pb.Sim` at level load from the walkable primitives (plus stair steps): columns of 0.25 m, a "span" wherever a bot can stand with headroom and clear of walls by the agent radius, joined to neighbours within a step. A* (weighted) finds paths, which are then straightened. Since M3.5 the search's estimate of the distance left also uses landmarks (`navigation.jsonc` → `landmarks`): walking distances from a few spans spread over the grid, worked out on load, so a search for a place upstairs heads for the stairs instead of searching the floor below; a goal in another connected piece of the grid fails without a search. It replaced the planned Godot `NavigationRegion3D`: an engine-free grid is deterministic and lets CI check paths on the real level and run whole fights in sim tests. `IBotNavigation` is the interface the brain uses.
- **Cover.** `CoverSet` generates points behind cover-flagged primitives (wall ends, door and window frames, props), full height if they hide a standing head and half if they hide a crouched one, each with the edge to peek round.
- **Sight.** Rays run from the eyes to the head, chest and hips of each enemy. A detection meter fills according to distance, the area's light level, the target's stance and speed, where in the view they are, and difficulty.
- **Hearing.** Shots, breaks and footsteps are heard within data ranges, halved when a wall is in the way.
- **Data.** Behaviours (Sentry, Patroller, Rusher; later Marksman, Flanker) live in `bots/archetypes.jsonc`, tiers in `bots/difficulty.jsonc`, senses in `bots/senses.jsonc`, shared timings in `bots/brain.jsonc` and the grid in `bots/navigation.jsonc`.
- **`game/ai`.** `BotPilot` drives an `OpponentPawn` with a brain, and `BotDebugOverlay` draws what bots think (F3).
- **Determinism and tests.** Brains draw randomness from per-bot PCG32 streams seeded from the match seed. Headless tests move bodies over the grid (`NavGridMover`) instead of Godot's collide-and-slide, so a whole round with bots runs in a unit test.

### 14.7 Asset pipeline

- **Flow.** A finished Higgsfield job becomes a project asset in three steps:
  1. `tools/art` downloads the files by job ID.
  2. A headless Godot script uses the `Image` API to make textures tileable, derive normal maps from height, derive roughness, and resize to at most 2K.
  3. Outputs are written to `game/assets/…`, and `game/data/assets.jsonc` records each asset's file, source job ID, prompt and date.
- **As built (M2.6).** `tools/art/import.sh texture|model` downloads one file by its URL, then runs `game/tools/ArtImport.tscn` headless.
  - **Textures** are cropped, evened out and blended across their seams, then saved as JPEG at 1K with normal and roughness maps and their import settings, in `game/art/textures/`.
    - **Texture sheets.** A generation is a scarce thing (five a day), so one picture holds four materials in a 2 × 2 grid (or six in a 3 × 2 grid on a 3:2 picture), and each is cut out with `--region`.
    - **Prop sheets.** Likewise one product picture holds six props on white; each is cut out and uploaded, and lifted into 3D on its own (Tripo H3.1, detailed geometry with PBR maps).
    - **Regular patterns.** Blending a seam mixes in a copy of the picture shifted by half its size, which doubles the joints of bricks, planks or corrugations unless the shift is a whole number of repeats. So a patterned material is cut to whole repeats (measured by autocorrelation), and `--repeats=across,down` makes the shift the whole number of repeats nearest half, with a plain blend where the copies line up (the contrast-keeping blend would strengthen the joints there); `--stretch` squares a cut that isn't square. The importer's self-test checks a repeating pattern comes through unchanged.
  - **Models** are tidied (`GlbTidy`) and measured, in `game/art/models/`:
    - pictures shrunk to JPEG, and the generator's ids dropped from their names (Godot names the textures it extracts after them);
    - the baked-in glow and specular boost removed;
    - optionally scaled to a real height.
  - **Clips** (`clip`): a rigged character's GLB holding a movement clip is cut down to its rig and animation (`GlbTidy.ClipOnly`: no meshes, materials or pictures), so a clip costs tens of kilobytes, not megabytes.
  - **Provenance.** `assets.jsonc` records the job, generator, prompt, source URL, files and import settings. A sim test fails if any art the kit or `presentation.jsonc` names has no record.
  - **Fallbacks.** The game loads art through `ArtFiles`, and anything missing falls back: materials to the procedural look, props to their shapes built in code (then greybox), opponents to their hitbox boxes. `-- --no-art` ignores all the art, and CI's bot match runs that way.
- **Shipping (as built).** CI exports the Windows build on every run and publishes it as the rolling "test-build" release (`tools/package/windows-build.sh`):
  - **Art in packs of its own, one per asset.** The game's pack leaves `art/` out (`export_presets.cfg`), and `tools/package/art-packs.sh` exports each asset in `assets.jsonc` (a material's three maps, or a model with its pictures) into `art/Pb-art-<id>.pck`, which `ArtFiles` mounts the first time anything asks for art. A code or data change then costs under 1 MB, and new art costs just its own packs, not all 65 MB of it. (Until 2026-10-02 the art was one `Pb-art.pck`; the launcher removes it, and any pack the release no longer lists.)
    - **Mounting.** The pack is mounted without replacing files, so its own copies of the project settings and the UID list don't override the game's. `ArtFiles` then registers each art file's UID, read from its `.import` file, so models find their textures by UID.
    - **Reuse.** A fresh import doesn't produce byte-identical files (the textures come out the same, but the imported models don't), and CI imports from scratch on every run. So the manifest records a stamp for each pack (a hash of its files with their import settings, the project settings and the Godot version), and while a pack's stamp matches the published release, the build reuses the published pack byte for byte, after checking it against the published SHA-256. CI also deletes release assets that no build publishes any more.
  - **Per-file updates.** The release carries each game file under its own name, the whole game as `Pb-windows.zip`, and `manifest.txt`: version, date, an engine stamp, and each game file's SHA-256 and size. `Play.bat` runs `update.ps1`, which downloads the files whose hash differs from the local copy, checks each against its hash, then swaps them in; a new engine stamp means the whole game. CI uploads the manifest last, so a launcher never reads a manifest whose files aren't up yet. `Pb-update.zip` (all the game's own files) keeps launchers from before per-file updates working: it brings the new launcher with it.
  - **The runtime's JIT switches.** `game/Pb.csproj` turns off tiered PGO and quick JIT for loops, and the export writes both into `Pb.runtimeconfig.json`. With both on, the .NET 8 JIT on Windows x64 miscompiles big methods with loops whose local functions capture locals: a garbage collection in the middle of such a method loses track of the captured objects. That crashed the menu's backdrop (`Cracks.Build`) on the owner's laptop, and it never happens on Linux, so CI can't catch it. It was reproduced with a copy of the crack builder on the Windows runtime under Wine, collecting every 64 KB, and either switch stops it; the Windows build itself, run the same way (with `WINEDLLOVERRIDES=dinput8=d`, as Wine's DirectInput crashes Godot), failed 1 level load in 5 before the switches and none in 24 after. The switches cost the sim about 12% (0.34 ms a tick with ten players, against 0.31). `windows-build.sh` fails if an export loses the switches, and the game logs them at start (`.NET 8.0.31: TieredPGO=false, QuickJitForLoops=false`).
- **Storage.** Binaries go in Git LFS, using the patterns already in `.gitattributes`. CI checks out without LFS, to spare the bandwidth quota, and so it exercises the greybox fallback every run.
  - **As built:** the imported art (71 MB by 2026-10-05) is committed as plain files marked binary. The container has no Git LFS, and CI tests the fallback with `--no-art` instead.
- **Original IP.** Prompts never name real brands, products, fields or games. Generated images are checked for logos and legible text before use.

### 14.8 Revised roadmap

| Phase | Adds |
|---|---|
| 2 The compound | Level kit and loader, Level 1, realism pass (materials, lighting, props, characters), hitbox rig, lean/slide/shoulder-swap/jump, `EliminationRules`, bots (Sentry, Patroller, Rusher; three tiers), menus, match HUD |
| 3 Open areas | Three more areas (four in all), every one open, each with places to play in; local save and records; Marksman and Flanker; objectives; audio pass with voiced callouts; doors; full settings and rebinding; planted steps for the opponents |
| 4 Multiplayer | `Pb.Net`, dedicated and listen server, lobby, lag compensation, co-op vs bots and PvP for up to 10 players |
| 5 Locker and extras | Gear locker, fictional brands, gear models, splat shaders; speedball field, CTF and Arcade as optional modes |
| 6 Progression (optional) | As before |

## 15. Phase 3: open areas

> **Status: approved 2026-10-05 with the [Phase 3 plan](phase-3.md) (defaults taken) as the level ladder; revised
> 2026-10-06 at the owner's request: every area open, each with places to play in (§15.8), and the opponents' planted
> steps (§15.9).** This section is the technical design; each part gains "as built" notes as its milestone lands.

### 15.1 Profile and records

> **Revised 2026-10-06.** The unlocks are gone. `Pb.Sim/Match/RecordBook.cs` (was `Ladder.cs`) keeps your records per
> area, place, mode, objective and difficulty, and the last choices (the place among them); `ProfileData` version 2
> drops `opened`. A ladder save still loads: its records read as the whole area's (place `whole`), and `opened` is
> ignored. Settings → "Open every level", `--unlock-all` and the summary's "new level open" are gone. As first built:

- **The profile** (`game/core/Profile.cs`, `user://profile.json`) is presentation-side state, like the settings: the
  sim never reads it. It holds the levels opened, per level × mode × difficulty the rounds played and won with the best
  clear time, accuracy and eliminations, and the last menu choices.
- **The rule is data** (`levels/ladder.jsonc` → `unlock`) and engine-free (`Pb.Sim/Match/Ladder.cs`), so it's unit-tested:
  a level opens when a round on the level before it is won at the rule's lowest difficulty or above. The first level is
  always open; `-- --unlock-all` and the settings switch open them all without writing it into the profile.
- **As built (M3.1).** `LadderProgress` holds the rules and the records; `ProfileData` is the file (System.Text.Json,
  camelCase). A level is open if it's first, listed in `opened` (a win wrote it there), or the records show a win that
  counts on the level before it, so a profile from before a rule change keeps what it had. `LevelMain` adds each real
  round when it ends (not scripted runs or tours) and the summary names a level it opened. Level select is rebuilt each
  time it's shown, since what's open can change.
- **The circuit** (`game/data/journey.jsonc`, `Pb.Sim/Match/Journey.cs`) is a second list, not the records. Ten stops,
  and two runs kept apart (on your own, and with a side). The open stop is the first id missing from that run. A win of
  it appends the id; a loss, a win of one already cleared, and a win of one that is not open yet leave the list. The
  save is `user://journey.json` (`JourneySave`, written from `JourneyProgress` when a circuit round ends). The title
  offers it beside Play. The list scrolls inside the safe area and Start stays on screen. A win offers Next on the
  summary; a loss offers Again; Back returns to the list. Stop 9 is eliminate on your own and the flag with a
  side, on the whole rail yard. Stop 10 is the farm at Thornwick, eliminate on the hard tier; the win that leaves
  a run with nothing left to open says the circuit is complete, and offers Again rather than Next. The open stop's
  line sits with Start only while its row is scrolled off the list, and the list ends on a whole row. A circuit round's
  briefing Back, and its pause menu, return to the list. The briefing hides the HUD, so the objective line isn't
  read through the card. Clearing one run does not clear the other.
  <c>--circuit-tour</c> plays both runs from the yard to the farm. Free play is unchanged.

### 15.2 Doors

- **Data.** A door opening may carry a `leaf`: hinged (hinge at the opening's start or end, swinging left, right or
  both ways) or sliding, single or double, a material and a start state (shut, open, ajar, random by the match seed).
- **Sim.** `DoorSet` (`Pb.Sim/Level`) holds each leaf's pose and target, steps them every tick (`SimWorld.Step`, before
  the balls fly), and resolves `Interact` presses: the nearest leaf whose box the eye's reach ray meets, or whose
  doorway it crosses. A tap toggles; holding eases the leaf open. A leaf stops short of a player's capsule rather than
  pushing through. Opening and closing emit `DoorMoved` events (bots hear them like footsteps; the audio plays them).
- **Collision.** Each leaf is a `DoorShape` in the paint `CollisionWorld`: its grid bounds cover the whole swing, so
  the broadphase stays static and only nearby leaves are tested; its box follows the leaf's pose. Sight and aim use the
  same world, so shut doors block both. Splats on a leaf are parented to its node.
- **Navigation.** The grid is built with doorways open; a bot whose next path segment crosses a shut leaf's doorway
  stops, faces it and presses `Interact`, then goes on once it's open enough.
- **Game.** Each leaf is an `AnimatableBody3D` (walking) and a mesh built in code (`DoorShapes`), posed from the sim.
- **As built (M3.2).** `DoorSet` keeps each leaf's openness (0 shut to 1), target and rate; `Interact` starts a leaf
  moving at the ease rate on the press and, if the press is let go within the hold time, carries it on at full speed
  (a tap), else stops it where it's let go. A leaf steps only if it doesn't cut deeper into anyone's capsule. Swing
  doors open away from whoever pushes them; a pair opens together. The paint `CollisionWorld` gained dynamic colliders
  and `SkipDynamic`, which `LevelMain` sets while it builds what's made once from the level (cover, starts, weeds, old
  paint, light), so nothing sticks to a door that will move; light shafts and cobwebs leave hung doorways alone.
  `NavGridMover` (headless) stops at leaves as Godot's collision does in the game. Door meshes sit on render layer 5:
  world splats leave them out, door splats paint only them (`SplatAnchor.CullMask`), and `weathered.gdshader` draws
  their pattern in their own frame (`local_pattern`, `local_origin` instance uniforms), so it doesn't slide as they
  swing.

### 15.3 Marksman, Flanker and shared contacts

- **Shared contacts.** A bot's `Spotted` callout carries the target's position; teammates whose ears it reaches
  (`brain.jsonc` → `calloutRange_m`, muffled by walls) get it as a lead with a little error, through the same path as a
  heard shot.
- **Vantage points** (`Pb.Sim/AI/VantageSet.cs`): computed once per level from the cover points and spawns: rays at
  eye height round each candidate measure how far it sees and over what arc, plus a bonus for height.
- **Marksman**: idles at the best vantage within reach of its start (`idle: "overwatch"`), engages beyond its
  preferred range only with its aim settled, and relocates to another vantage after `relocateAfterShots` or when shot
  at. **Flanker**: on a teammate's contact or when it loses you, scores a few flank spots round your last known
  position by the share of the path to each that you could see, takes the least exposed, and approaches quietly.
- **As built (M3.3).** `BotSquad.Share` queues a `Contact` (who called, from where, about whom, where they are); it
  reaches teammates the next tick through `ContactsFor`, like sounds. `BotSenses` hears it within `calloutRange_m`
  (muffled through walls), and `Awareness.SinceContact` keeps `FromContact` true for `contactMemory_s`, so a sound or a
  glimpse that follows doesn't cancel the call. `VantageSet` scores cover points only (spawns aren't scored: a bot
  watches from cover), clips its rays at the level's bounds (open ground outside the play area isn't a view), and keeps
  each point's most open direction (the middle of the best three neighbouring rays), which overwatch sweeps round,
  never past the cover's own arc. The Flanker judges a route by the straight line to each candidate spot (six samples
  in the enemy's sight or not), a cheap stand-in for the path; the test checks the real path is still less exposed.
  The relocation distance and the flanking and "noticed" angles are `brain.jsonc` keys; the new archetype keys are
  optional, so older behaviours read as before.
- **Changed in M3.11.** At its spot a Flanker looks out from it (the cover's peek, for `flankLook_s`) before it
  searches, since the spot was picked for its view of where you were: a flank that worked now ends in a shot from the
  side rather than a walk towards you. The spot search is a public query, `BotBrain.FlankSpot(enemy, caller)`, which the
  role demo uses to find where to stand; asked from outside it leaves out the random tie-break, so it doesn't touch the
  brain's random numbers.

### 15.4 Objectives

- **Data.** A level's `objectives`: case spots (each with the area it's in), ways out (boxes, by default round the
  player spawns) and rooms to hold (named areas). `rules.jsonc` → `objectives` holds the timings.
- **Sim.** `ObjectiveState` (`Pb.Sim/Match`) is part of the round: where the case is or who carries it, the hold
  clock. Two `IMatchMode`s, `RetrieveMode` and `HoldMode`, decide the outcome, each also won by the last team standing.
  New events: `CaseTaken`, `CaseDropped`, `CaseExtracted`, `HoldChanged`.
- **Bots.** The squad knows the objective. Defenders start near it (`SpawnPlanner`), hold it while nothing's going on,
  and get an alarm (the carrier's position every few seconds, or the room being entered) that sends them after it.
  Attackers (your teammates) head for it, carry, escort and hold from cover.
- **As built (M3.4).** Case spots are points (the factory finds the biggest indoor area round each: its building or that
  storey, which the HUD marks); ways out are points with the rules' radius (default: the player spawns). The case spot
  or room is dealt from the match seed (`ObjectiveState.PickIndex`), and `ObjectiveFocus.For` works it out before
  anyone starts, so `SpawnPlanner` gathers the defenders round it (their guards play `objectives.guardRole`) and picks
  your entry clear of it (`spawning.objectiveClearance_m`). `ObjectiveState.Update` runs in `MatchState.Update` after the
  balls have flown, so a carrier hit this tick drops the case this tick; it sets `PlayerState.SprintBlocked`, which
  `MovementModel` honours. The time limit doesn't end a round whose objective was done on its last tick. Bots: the squad
  runs the alarms once a tick from its sync (`BotBrain.Alarm` gives a lead through `BotSenses.Alarm`, like a teammate's
  call; `BotBrain.Guard` gives an objective post that replaces post, patrol and hunt); attackers play the objective from
  `ActIdle` and go back to it after a fight, and a carrier or someone in the room (`OnTask`) drops everything short of
  an enemy in sight. Records gained an `objective` key (old records read as eliminate). `NavGrid.Blocked` lets path
  searches walk round moving things: the squad points it at `DoorSet.OpenLeafAt`, which says where a leaf standing
  at least `doors.botRouteRound` open is. Game: `ObjectiveViews` (world), `ObjectiveHud` (marker, status line, hold
  bar), `LevelMap.MarkObjective` (briefing), `ObjectiveDemo` (`-- --objective-demo` for screenshots).

### 15.5 New kit

- **Tracks**: a level's `tracks` (plan polylines) become rails (paint only; feet step over them) and sleepers drawn on
  the ground (presentation).
- **Props and buildings** follow the existing rules (§14.2): colliders are the gameplay shape, detail models built in
  code from them, generated models where they arrive.
- **As built (M3.5).** `LevelFactory` lays each track segment's two rails as `PrimitiveRole.Rail` boxes (paint only) at
  the track's gauge; `TrackViews` draws the rails and the sleepers under them. A prop collider can be `"paint": false`
  (it blocks walking, not paint): a wagon's underframe is a walking-only box with its wheelsets as paint-only
  cylinders, so you can't crawl under a wagon but you can shoot under it, between the wheels, at someone's legs. The
  wagons, shunter, buffer stops and stacks are recipes in `PropShapes.Railway.cs`. The Rail Yard
  (`levels/rail_yard.jsonc`) is built from six new buildings (engine shed with its gantry, goods shed with its platform
  and canopy, signal box, yard office, footbridge, lamp hut), five tracks (one outside the wall, for the scenery) and
  rakes of wagons. Its first search tests showed a gap in the navigation: a goal up on the gantry, reached by stairs at
  the far end of the shed, took up to 166,000 expanded spans (60 ms and more), and an unreachable one cost the whole
  search budget every time a bot asked. Landmarks and the connected-piece check (above) bring those to under a
  thousand, and the straightening now looks ahead in doubling strides from each corner instead of testing every span,
  which had made long straight paths cost milliseconds (the sim tests, with fourteen more of them, went from 54 s to
  40 s). `LadderLevelTests` holds every playable level to the same checks: the grid reaches every
  spawn, patrol, pickup, case spot, way out and room from every way in; every mode and objective deals starts at every
  size; and bot rounds in each mode and objective play out.
- **As built (M3.6).** Prop colliders can be tilted boxes that feet walk on (`rotation_deg` on a box): a trailer's
  loading ramp. The Cold Store's raised floor is a building slab 1.2 m thick (slabs take up to 2 m), its interior walls
  stand on it (`baseElevation_m` 1.2), and its outer wall is two runs: a concrete plinth to the floor and cladding
  above with the doors at floor level. Indoor areas' light (0.08 to 0.4 here) drives both the bots' sight and the
  interior ambient light (`LevelBuilder.BuildAmbientProbes`), so the chambers are dark to both. New props and their
  detail models (`PropShapes.ColdStore.cs`): `lorry_trailer`, `pallet_racking` and `pallet_racking_full`,
  `roll_cage`, `compressor`, `ammonia_tank`, `lorry_cab`; materials tinted from the existing photos until M3.10.
- **As built (M3.7).** The Hospital Wing's two three-storey wings come from a generator, `tools/levels/hospital_wings.py`,
  which writes their building files (stair flights side by side, one per storey, the slab holes over each and the
  railings round them, the doors and windows of every floor, the beds and curtains). A building with no walls is
  allowed (the ambulance canopy is columns and a roof); a wing whose end has fallen in is just shorter slabs and roof
  than walls, and open wall runs upstairs. A prop collider with `"walk": false` and paint on is a curtain: it stops
  balls and sight but nobody's feet. New props (`PropShapes.Hospital.cs`): `hospital_bed`, `curtain_screen`,
  `locker_bank`, `medical_trolley`, `wheelchair`, `bench`, `operating_table`, `ambulance_wreck`, `fountain`, `boiler`,
  `chimney`.

### 15.6 Audio

- **Buses**: Master → Effects, Voices, Ambience, Menus (volumes in settings). Effects and Voices pass through a reverb
  whose mix follows the listener's area (indoor, size).
- **Sound bank** (`game/audio/SoundBank.cs`): every effect synthesised at load from a recipe, several variations each,
  by surface and kind; the `AudioDirector` maps sim events to them with 3D players (air absorption by distance, a
  low-pass when the sim's collision says a wall is in the way).
- **Voices**: generated lines imported as art (`tools/art/import.sh voice`, provenance in `assets.jsonc`), cast per
  character model in `presentation.jsonc`; a callout plays the caller's voice from its position. Missing lines fall back
  to subtitles.

- **As built (M3.8).** `SoundBank` renders 87 recipes (225 variations) on worker threads when the first scene starts
  and keeps their samples for the whole run; each scene's `SoundSet` turns them into Godot streams as they're first played
  and frees them on exit. `AudioDirector` maps sim events to sounds (families of surfaces from `presentation.jsonc`
  "audio" → "surfaces"), keeps a per-frame budget, culls by each kind's range, and casts one ray through the sim's
  collision per 3D sound for occlusion. `Ambience` finds the smallest area round the listener each frame, crossfades its
  tone, eases the Outside bus's low-pass and the World reverb, follows the weeds' gust formula for the wind, and calls
  crows from `Birds.TryFlying` (and wings where `Birds.Flushed` says birds were put up). `RefereeCalls` queues the
  referee's lines so they don't talk over each other. Voice files are `art/voices/<voice>_<slug>.ogg` (named for their
  voice so `tools/package/art-packs.sh` packs them per voice); `tools/art/import.sh voice` cuts one take into its lines
  with `VoiceSplitter` (dynamic programming over the take's pauses against the lines' expected lengths; the silence
  kept either side of a line never reaches past the cuts) and encodes them with ffmpeg. A line the take says more in
  (twice, or with another line's words again) keeps its first or last part with `--keep-first`/`--keep-last`
  (`VoiceSplitter.KeepPart`, at the longest pause inside it), and `tools/art/voice-check.py` checks every cut line's
  words with a local speech recogniser. Under Godot's dummy driver (headless) nothing is started, so CI exercises
  everything but the mixer.

### 15.7 Settings and bindings

- **Bindings**: `input.jsonc` stays the defaults; the player's changes are overrides (per action: its keyboard/mouse
  and pad events) saved with the settings and applied over the defaults by `InputSetup`.
- **Settings menu** (`game/ui/SettingsMenu.cs`): tabs built from the shared `UiKit`, the same in the main and pause menus.
- **As built (M3.9).** Bindings are text (`key:W`, `mouse:Left`, `pad:A`, `axis:TriggerRight+`); `BindingSet` holds
  each action's two keyboard-and-mouse slots and pad slot, the defaults' shared bindings (allowed) and clashes, and
  saves only the differences. `GameSettings` is split: `GameSettings.cs` (the values, migration from older files and
  clamping, no engine) and `GameSettings.Godot.cs` (the file, the defaults from `presentation.jsonc`, the window). The
  test project compiles both engine-free files. Startup order in every scene: `InputSetup.Apply(inputDef)` (checks and
  applies the defaults, records the actions), `GameSettings.Load`, `InputSetup.Apply(settings.Bindings)`,
  `view.UseTeamColors(settings.TeamColors)`, then the rest. `GraphicsDef.Effective(preset, parts)` lays the settings'
  graphics parts over a preset for every `ApplyGraphics`.

### 15.8 Places to play (as built, M3.12)

- **Data.** Each level file lists its `places`: the whole level first, called `whole` (the records keep it by that
  name; validation insists), then parts, each a rectangle on the plan with optional ways in (`playerSpawns`), a walk-off
  spot (`deadZone_m`) and a `spawnScale`. `LevelFactory` checks each part's entries and walk-off spot are inside it.
- **`LevelLayout.ForPlace`** makes the level for a round in a part. It adds four `Boundary` boxes on the edge that block
  walking only (paint and sight pass over), and keeps what lies inside: opponent spawns, patrols (all their points),
  pickups, viewpoints, case spots, rooms to hold (every box of the room) and ways out (else the entries, "where you came
  in"). Doors and tracks stay. Random starts go to the level's spawn ground inside the place (a place that reaches past
  the perimeter for its way in doesn't start anyone out there), or the whole place if none of it is spawn ground.
  `CoverSet` keeps only cover inside; `SpawnRules.Scaled` shrinks the distances; the planner falls back to cover points
  when the spawns inside run short. A place offers the objectives its layout has room for (`LevelObjectives.Offers`).
- **`PlaceBoundary`** (presentation only) surveys the edge every 0.2 m against a walking-only collision world (the
  ground, walking primitives and stairs, not the boundary itself): a gap is a floor (ground, floor, stairs; never a roof
  or a container) clear to head height, so tape never crosses a window. Open stretches are strung with tape at 0.95 m on
  posts at corners, loose ends and every 2.6 m, tied off where a wall closes them; one mesh and one MultiMesh.
- **The menu** (`MainMenu`): the areas in a row; the chosen one's card has the places down the left and the round's
  choices on the right; your record is per place. **The briefing** frames its map on the place (`LevelMap`).

### 15.9 Planted steps and gear off the walls (as built, M3.13)

- **`StepGait`** (presentation only) drives the legs by default (`characters.legs` = `"steps"`): each foot is planted in
  the world until its next step. A gait table by speed (`characters.steps.gaits`: cadence, swing share, lift, landing
  point, bob) blends between rows; a swing moves on a minimum-jerk curve in the body's frame and lands on the ground under
  it (a drop onto the paint geometry: a stair tread, a kerb). Heel and toe roll about the ball of the foot and the heel;
  the hips drop at once (eased back up) as far as a leg needs to reach, and sit lower on bent knees running; a foot that
  can't reach behind is drawn along until it lifts. Standing, a shooter's stance (bladed, staggered); past
  `settleTwist_deg` the feet step round, one at a time. `CharacterPoser` takes the idle clip's hip turn back out and
  turns the spine to keep the chest on the aim.
- **The tuck** is in the sim: `SimWorld.UpdateTuck` sweeps the barrel line (`HitboxRig.MarkerLine`) and, when it's blocked,
  finds the least pitch up about the back of the marker that clears it (in steps, then refined), reached at
  `tuckRate_degps`, at once before the round goes live. `HitboxPose` records it, so lag compensation sees it too.
- **Stairs** get walking-only blocks under the ramp (`KitGeometry.Stairs`), so nobody walks into a flight.
- **Bots** stroll (`brain.jsonc` → `strollPace`) on patrol, back to a post and walking off; to an objective's duty post
  they walk.

### 15.10 More life in the opponents (as built, M3.14)

- **The head** is in the sim, so what you see is still what you can hit: `InputCommand.HeadYaw` → `PlayerState.HeadYaw`
  (clamped to `movement.jsonc` → `maxHeadTurn_deg`, 0 once out) → `HitboxPose.HeadYaw`, and `HitboxRig.Pose` turns the
  head box in place and swings the mask round it about the vertical; the marker, arms and body stay on the aim.
  `BotSenses` looks along `Yaw + HeadYaw`. `BotBrain.TurnHead` turns it at `headTurnSpeed_degps` towards
  `Wrap(wantYaw − yaw)` (the head leads every turn) plus a glance when calm (idle or going back, nothing on the go:
  `glance*`), from a second `Pcg32` per bot so the brain's own random numbers are unchanged. `BotBrain.Sweep` replaces the
  sine scan of a post, a held room and a patrol pause with held looks (`scanHold*`); the Marksman's vantage keeps its slow
  sine. People send 0 (their view is the aim).
- **`StepGait`** adds three things, all drawing: the stop (on the frame the smoothed speed drops below 0.3 m/s from
  above `stopFrom_mps`, the steps into the stance shorten to `stopStep_s` with a tighter tolerance for `stopWindow_s`, and
  `Settling()` dips the hips `stopDip_m` and tips the upper body `stopLean_deg`, scaled by how fast it was going); the
  weight shift (standing settled, a target of −1, 0 or +1 every `weightEvery*`, eased in over `weightShift_s`, moving the
  hips `weightSway_m` and rolling them `weightRoll_deg`; `Vary(seed)` gives each character its own timing); and
  `KneesOut`, which narrows the stagger, sets both feet back by up to `kneeBack_m` and turns the knee bend out to the side.
- **`CharacterVisual`** probes the paint geometry ahead of the body each frame at knee height (crouched only) and at
  elbow height (`Closeness`), easing `KneesOut` and `CharacterPoser.ElbowsOut` (elbows in and back along the body); it
  breathes (`Breathe`: rate and depth from how hard the body has been going, `breath*`) into `CharacterPoser.Breath`
  (chest up, neck back); passes the head's turn to `CharacterPoser.HeadYaw` (40% neck, 60% head); and when the player
  goes out, blends the gear and arms from their last pose in to the sim's out pose over `outRaise_s` (nothing counts on an
  out player's hitboxes) while `SupportRaise` takes the support hand off the marker to over the head, its elbow out.
- **Place stills**: `PlaceSpec.Still` is the viewpoint the level file's `"still"` names (inside the place), else the first
  inside it, checked at load. `PlaceStills` (`-- --place-stills=DIR --level=ID`) puts a camera at each, hides everyone,
  holds 30 frames and saves the frame's middle band at 720 × 320 as JPEG; the area card shows `res://ui/places/LEVEL_PLACE.jpg`
  under the places when it's there. The menu's smoke test picks every place of every area and checks the laid-out page
  fits the project's 1600 × 900 less the screen's margins (headless windows are taller, so the room is worked out).

### 15.11 Ladders (as built, M3.15)

- **Data.** A prop type lists its `ladders` (`kit/props.jsonc`) in its own frame: the foot (middle of the bottom, in the
  rungs' plane), the height to the floor at the top, the facing of a climber on it, width, handholds above the top
  (`rails_m`), how far past the rungs stepping off goes (`exit_m`) and how far back the brackets reach (`bracket_m`).
  `KitCatalog` turns them into `LadderTemplate`s, `LevelFactory` places them as `LadderSpec`s in world space
  (`LevelLayout.Ladders`, kept by `ForPlace`), and `PropShapes.Ladders` draws them from the template, so a drawn ladder
  is always a climbable one and the reverse.
- **Rules.** `SimWorld.Ladders` (a `LadderSet`) holds the level's ladders and `FindGrab`: in front of one within
  `climbing.reach_m`, facing it to within `grabAngle_deg`, from its foot to a metre under its top; or behind its top within
  reach and its exit, facing out over it. Climbing is a branch of `MovementModel.Step` (`Climb`), so the game's
  `PawnBody`, the headless `NavGridMover` and a future network client all climb by the same rules. `PlayerState.Ladder`
  and `LadderPhase` (climbing, stepping off at the top, getting on at the top) are the state. Interact gets on; forward
  and back are up and down at `speed_mps` (the dead climb down); the body is pulled onto the climbing line
  (`standoff_m` out from the rungs) at up to 3 m/s; at the top it steps on over the edge at `stepOffSpeed_mps` until past
  the rungs by the ladder's exit, rising 5 cm to clear it; at the bottom it's off once grounded; jump lets go, pushed back
  at `letGoSpeed_mps`. Getting on or off at the top gives up after 1.5 s (someone in the way). `MovementResult.Climbing`
  and `ClimbVelocity` tell the host there's no gravity this tick.
- **In the sim's tick** a climber's body faces the ladder (`PlayerState.Yaw` = its facing) and the head turns to the
  view up to `maxHeadTurn_deg`; fire and refill are blocked, doors ignore interact, the tuck is off, and a footstep on the
  rungs' surface comes every `footsteps.climbStride_m` climbed. `HitboxRig.Pose` with `HitboxPose.Climbing`: the arms
  pitched up `climbArmsPitch_deg` in front, the marker slung from `slungBelowEye_m`/`slungBehind_m` with its barrel
  pitched `slungPitch_deg` and rolled `slungRoll_deg`, the loader and tank where they sit on it.
- **Bots.** `NavGrid` joins each ladder's foot (the span in front of it) to its top (the span stepped off onto), both ways,
  at `ladderCostPerMetre` × the climb; components, searches and landmark distances cross them, but landmarks are placed
  by walking alone, so a ladder to a dead end leaves ground searches as they were. A path keeps both ends as waypoints;
  `LadderBetween` tells `BotBrain.AtLadder` it's a climb: stand in front of the foot (or at the top's exit), face it (or
  out), tap interact, and climb to the end the next waypoint is at; while on a ladder, `Think` keeps it climbing whatever
  the mode, and `WalkOff` lets the dead climb down first.
- **Drawing.** `CharacterVisual` hands `CharacterPoser.Ladder` the hands' and feet's places from `LadderLimbs` (rungs
  every 0.3 m; feet at or below the body's feet, hands from shoulder height up; left foot with right hand, then right foot
  with left hand, two rungs at a time over `ladderLimbMove_s`, swung `ladderLimbSwing_m` out). `LadderBody` sets the hips
  `ladderHipsIn_m` in and `ladderHipsDown_m` down, square to the ladder, the feet by `StepLeg` with the knees forward and
  the arms by two-bone IK. The first-person `ViewModel.Lowered` drops the marker out of view. The HUD prompt says what
  interact will do, and on a ladder how to climb and let go.
- **Checks.** `LevelSmokeTest` climbs every ladder up and down through the real scene; `-- --ladder-demo` films one.

## 16. Phase 4: multiplayer

> **Status: approved 2026-10-09 with the [Phase 4 plan](phase-4.md) (defaults taken).** This is the
> technical design. It fills in §6, which still holds, and each part gains "as built" notes as its milestone lands.

### 16.1 Processes and roles

- **One project, run three ways:**
  - the game, offline or **hosting** (a listen server);
  - the game joined to a host (a **client**);
  - the same export started with `-- --server` (**dedicated**, headless).

  Offline play is a host nobody joins: the same authority path, with no transport.
- **The authority** is the loop that exists now. `SimDriver` steps every `IPlayerDriver` (each moving its `PawnBody`),
  then `SimWorld.Step`. Each player's driver depends on who they are:
  - A remote player gets a `RemotePlayerDriver`, whose pawn takes its commands from that player's queue (§16.6).
  - Bots keep `BotPilot`.
  - The host's own player keeps `PlayerController`, with no prediction and no rewind.

  After each step, the server's `Replicator` (an `ISimEventListener`) files the tick's events for each player.
- **A client** builds the level as the game does now: presentation, walking collision, and a `SimWorld` for the level.
  It steps that world in client mode (§16.4): its own player predicted, the others as puppets posed from snapshots, the
  balls cosmetic.
- **The dedicated server** is `scenes/Server.tscn` (`ServerMain`): no window, audio, dressing or art (as `--no-art`).
  `LevelBuilder` builds only the walking collision, so the server has the same physics and the same movement code as
  the game.

### 16.2 Rules for several players (`Pb.Sim/Match`)

- **Setup.** `MatchSetup.HeroId` gives way to the round's sides: each side's team number and the people on it (player
  ids), and `Attackers`, the side that attacks an objective. Starting gear follows: `StartPods` for people, `BotPods`
  for bots.
- **Result.** The round's result becomes side-neutral: `MatchResult { WinnerTeam (−1 for none), Reason }`, where the
  reason is cleared, extracted, held, traded or time up. `RoundOutcome For(team)` maps it to the outcomes there are now,
  so the HUD, summary, referee and records keep their code.
- **When a round ends.** `LastTeamStandingMode` already reads "the round goes on while at least two teams are in", which
  holds for any number of people. Online, a round also ends once no person is still in it, since nobody is left to
  play it out for. Offline, free-for-all bots still play on behind your summary, as now.
- **Starts.** `SpawnPlanner` takes the sides and their people, and the same seed still deals the same starts:
  - co-op: the people at the area's player spawns, together within `teammatesWithin_m`;
  - teams: each side's people and bots round one spot, the two spots on opposite sides, out of each other's sight;
  - free-for-all: everyone apart.
- **Objectives.** The objective uses `Attackers`. With people on both sides, the session alternates the attackers.
- **Records** take only rounds with one person (§16.10).

### 16.3 Lag compensation in the sim

- Each command carries `ViewTick`: the server tick (with a fraction) that the client's puppets were drawn at. When the
  server fires a shot from that command, its rewind is `clamp(Tick − ViewTick, 0, HistoryTicks − 1)`, at most 23
  ticks (192 ms, inside the spec's 200 ms cap). Bots and the host's own player fire with rewind 0.
- The ball keeps its rewind for its whole flight. `BallisticsWorld` sweeps it against `PlayerHitboxes` at
  `tick − rewind`; the 24-tick history is already kept. `SolveShot`'s aim point uses the same tick, so the shot
  converges on what the shooter saw under the crosshair.
- The static world and the doors are tested where they are now (a door is where it is).
- Within that cap, everything RTT + interpolation delay + queue (§16.6) covers is compensated: a ping up to about 130 ms.
  Beyond it, the shooter leads by the remainder.

### 16.4 Client mode in the sim

`SimWorld.Role = Client` changes what a step does:

- **Markers.** Only the local player's marker runs, to predict its shots. The others' markers don't run, and their
  shots come from the server's `ShotFired`.
- **Balls.** A client's balls never eliminate anyone, and the match state isn't run (it's the server's, from the
  snapshot):
  - Others' balls are tested against the world and doors only; the server's events say where they end (§16.8).
  - The local player's own balls are also tested against the puppets, for a provisional splat.
- **Footsteps.** The puppets' footsteps are worked out locally from their interpolated movement (`UpdateFootsteps`), so
  they cost no traffic.
- **Server-driven state.** Door motion, pickups and objectives come from the server.

### 16.5 `Pb.Net`: messages, channels, budget

- **Projects.** `src/Pb.Net` references `Pb.Sim` and no Godot; its tests are `tests/Pb.Net.Tests`. Like the sim, its
  per-tick paths use pooled buffers and allocate nothing.
- **Packing.** `BitWriter` and `BitReader` work over pooled byte buffers, with quantisers for each kind of value:

  | Value | Bits | Precision |
  |---|---|---|
  | Position (per axis, over the level's bounds plus a margin) | 16 | ≤ 2.5 mm over 160 m |
  | Velocity (per axis, ±16 m/s) | 12 | 8 mm/s |
  | Yaw | 16 | 0.006° |
  | Pitch, head yaw | 12 each | |
  | Lean, shoulder, tuck | 8 each | |
- **Channels** (`ITransport`): unreliable sequenced (commands, snapshots), and reliable ordered (handshake, lobby, round
  setup, chat).
- **Client → server**, 60 packets a second:
  - the last 4 commands, each with its sequence (the client's tick), `Move`, `Yaw`, `Pitch`, `HeadYaw`, `Buttons` and
    `ViewTick`;
  - the newest snapshot tick received (the ack).
- **Server → client**, 60 packets a second (every other tick): a snapshot, delta-compressed against the client's last
  acked one, then the events that client hasn't acked yet. The snapshot holds:
  - the tick, and the client's last command processed;
  - the client's own player at full precision: its whole movement state, and its marker (loader, pods, air, fire mode,
    ramping, refill, shot sequence);
  - the other players, quantised: position, velocity, angles, stance, lean, shoulder, tuck, eye height, and flags
    (alive, present, grounded, sprinting, refilling, ladder and phase);
  - the doors that moved, and the match: phase, clock, objective, pickups.
- **Events** ride with the snapshots and are resent until a snapshot carrying them is acked, so a lost packet never
  holds the others up:
  - `ShotFired`: shooter, sequence, tick, origin, velocity;
  - `BallBounced` (each bounce, with the outgoing velocity), `BallBroke` and `BallDespawned`: shooter, sequence, tick,
    point and normal, and for a player the hit part and the point in that part's frame;
  - `PlayerEliminated`, `MaskSprayed`, `DoorMoved`, `PickupTaken`, `CaseTaken`, `CaseDropped`, `CaseExtracted`,
    `HoldChanged`, `MatchPhaseChanged`;
  - `RoundEnded`, with the final stats;
  - callouts: speaker, kind, line and contact position.
- **Budget** for one client in a full round of ten, everyone firing:

  | Traffic | Rate |
  |---|---|
  | Down: snapshots | ≈ 8–10 KB/s |
  | Down: events | ≈ 2 KB/s |
  | Down: UDP and ENet headers | ≈ 2.3 KB/s |
  | **Down in all** | **≈ 13 KB/s (0.1 Mbit/s)** |
  | Up: commands | ≈ 5 KB/s |
  | Host's upload, with nine others | ≈ 120 KB/s (1 Mbit/s) |

  CI fails a run over 25 KB/s down per client.

### 16.6 Time, commands and the server's queue

- **No shared clock.** A command's sequence is the client's tick. The server keeps a queue per player, aiming for 2
  ticks deep (`net.jsonc`), and runs one command a tick, in order:
  - If the queue is over its limit, it runs two in a tick.
  - It never runs more commands than ticks since the player joined, plus a small allowance, so a client can't bank
    time to move or fire faster.
  - If the queue is empty, it repeats the last command; the redundancy in the next packet usually brings the real one
    anyway.

  The queue absorbs drift between the two machines' clocks.
- **Round trip.** It's measured from the acks: each snapshot echoes the newest command sequence, and the client knows
  when it sent that command. The client uses it for its interpolation delay and for the ping on the HUD.
- **Interpolation.** The client draws the others at the newest snapshot tick minus a delay of 2 snapshot intervals
  (33 ms) plus the measured jitter, normally at most 3 intervals (50 ms). Across a gap it extrapolates for at most
  100 ms, then holds.

### 16.7 Your own player: prediction and reconciliation

- **Each tick** the client samples its command, moves its `PawnBody` (`MovementModel` and `MoveAndSlide`) and steps its
  marker, as the game does now, and keeps the command with the predicted state by sequence.
- **On each snapshot** it compares the server's state for the last command processed with its prediction:
  - Within tolerance (1 mm of position, discrete state exact), it drops the history up to there.
  - Otherwise it sets the body and player state to the server's and replays the stored commands after it through the
    same `PawnBody`. Godot's `MoveAndSlide` can run several times in one physics frame; the first replayed step takes the
    server's `Grounded` rather than the body's last floor contact. The camera eases out a small correction over about
    100 ms and snaps a large one (over 0.5 m).
- **The marker** is corrected likewise: loader, pods, air and the shot sequence come from the server. Balls are keyed by
  shooter and sequence, so a replayed shot doesn't spawn a second ball.
- **Not predicted:** doors (a door you open starts moving one ping later), pickups and objectives.
- **The check first (M4.3).** Replaying a scripted run's commands from a stored state must land within 1 mm of the first
  run on one machine. Between a Linux server and a Windows client, it must stay within tolerance on almost every tick.
  If either fails, `Pb.Sim` gets its own walking mover: a capsule sweep with slide and floor snap against the level's
  primitives (stairs are already ramps, doors and ladders already shapes). The server, the clients and the headless
  tests would all use it (it would replace `NavGridMover`), and Godot's `CharacterBody3D` would only be drawn. §4.7 and
  §12 named this fallback from the start.

### 16.8 Other players and balls on a client

- **Puppets.** Each remote player is a `RemotePawn`: an `OpponentPawn` without a pilot.
  - Every tick its `PlayerState` is written from the interpolation buffer: position, velocity, angles, stance, lean,
    shoulder, tuck, ladder.
  - So `CharacterVisual` and its poser animate it exactly as they animate the bots now: planted steps from the
    movement, leaning, climbing, the walk-off.
  - Its hitboxes are recorded each tick, for the client's own shots.
- **Others' balls.**
  - On `ShotFired` for tick S, the client spawns a cosmetic ball when its display reaches S, so the ball leaves the
    puppet's muzzle as the puppet fires.
  - It flies with the shot's own random stream (`SeedHash.Shot`), against the world and the doors.
  - Each event for that ball is applied when the display reaches its tick. It arrives about one interpolation delay
    before that, and a loss is covered by the resend.
  - A bounce takes the server's outgoing velocity.
  - A break ends the ball with its splat. A break on a player lands on the hit part at the part-frame point, so it sits
    on the puppet even though the server tested the rewound pose.
- **Your balls** are predicted entirely:
  - They fly at once.
  - They're tested against the world and against the puppets as you see them, which is what the server checks with
    your rewind.
  - A splat on a puppet stays provisional until the server's result for that ball. If the result differs, the splat is
    removed and the server's own is drawn.
- **When events play.** Events about others (eliminations, door motion, pickups, callouts) play when the display reaches
  their tick, so sound and sight agree with the puppets. Events about you (you're out, mask spray, your pickups) play
  at once; the ball that put you out ends on you there and then.
- **Presentation.** The existing presentation (`AudioDirector`, `SplatSystem`, the HUD, the kill feed, subtitles, voices)
  takes all of these as `SimEvent`s through `ISimEventListener`, unchanged.

### 16.9 Validation (server)

- **Commands:**
  - sequences only go forward;
  - at most one a tick on average, with a small burst allowance: a queue that stays too long runs two to a tick until
    it's back to its depth (as built). Two seconds of that, which is a clock running fast, not a hiccup's catch-up, is
    logged, and again every ten seconds while it goes on;
  - a command further ahead of its turn than the queue reaches (`commandAheadTicks`) means the copy's clock has run on:
    the host stalled, or the copy runs fast and the host can't keep up even two to a tick. The queue skips on to it
    and never runs the commands in between, so a stall costs a player a moment rather than the rest of the round, and
    running fast still gains nothing. Each skip is logged, at most every ten seconds for a player;
  - `Move` is clamped to the unit circle;
  - angles must be finite, and are clamped (pitch to `maxPitch`, head yaw to `maxHeadTurn`);
  - unknown buttons are masked off;
  - `ViewTick` must lie within the history window.
- **Fire rate, loader, pods and air** are the server's own marker, run from the commands. A trigger toggled every tick
  is still held to `rateCap_bps`, and an empty loader or tank dry-fires.
- **Speed** is the server's own movement, run from the commands. No client position is ever accepted.
- **Every violation** is counted per player and logged, rate-limited. Nothing kicks automatically; the host can remove
  a player.

### 16.10 Lobby and session

- **States.** A server-side state machine (`Pb.Net/Lobby`):
  1. `Lobby`: joining, sides, the host's choices, ready-up.
  2. `Countdown`: 5 s (`net.jsonc`).
  3. `Loading`: everyone loads the level, for at most 30 s.
  4. `Round`: briefing, live, ended.
  5. `Summary`.
  6. Back to `Lobby`, or to the vote first: 3 choices for 15 s.
- **Sides.**
  - A newcomer goes on the smaller side.
  - While balance is on, a switch that would leave the sides more than one person apart is refused.
  - Bots fill each side up to the size, at the host's difficulty.
  - Free-for-all has no sides.
- **The session's score:** rounds won per side (per player in free-for-all) and eliminations, kept across rounds until
  the host closes the lobby.
- **The round setup** (reliable) holds the level, place, mode, size, objective, tier and match seed, and the roster:
  each player's id, name, team, person or bot, look and start. Clients don't re-run the spawn planner. Door starts
  follow from the seed, as now.
- **Records.** A round with more than one person isn't recorded.
- **Chat** is reliable messages, to everyone or to a side, at most 200 characters and rate-limited.

### 16.11 Transport and discovery (`game/net`)

- **ENet.** `EnetTransport : ITransport` runs over Godot's `ENetConnection` and `ENetPacketPeer`: channel 0 unreliable
  sequenced, channel 1 reliable. Its UDP port comes from `net.jsonc` (47820), and it takes up to nine peers besides the
  host.
- **Handshake.** It checks the protocol version, the build stamp and a SHA-256 of the data files (`game/data/**`, hashed
  as they load), plus the password if there is one. A mismatch is refused, naming both versions. The hello also says
  who's joining: the platform identity's id (§16.13).
- **LAN discovery.** Hosts answer a broadcast query on port 47821 (`PacketPeerUdp`) with their name, area, mode, how
  many people they have and the most they take.
- **Timeouts and the lag simulator** live in `net.jsonc`: connect within 10 s, dropped after 5 s of silence. The lag
  simulator wraps any transport: `--net-lag=MS` (round trip), `--net-jitter=MS`, `--net-loss=PCT`.

### 16.12 Dedicated server builds

- **Linux.** `tools/package/server-build.sh` exports the Linux server (Godot's `linux_release.x86_64` template, fetched
  like the Windows ones by `fetch-templates.py`), stamped with the Windows build's version. It packages
  `Pb-server-linux.tar.gz`:
  - the binary, the pack, the .NET assemblies and `server.jsonc`;
  - `run-server.sh` (updates, then starts it headless; the game's .NET needs no ICU, as `Directory.Build.props` sets
    `InvariantGlobalization`);
  - `update-server.sh`;
  - `pb-server.service` (systemd).

  Before packaging, it starts the exported server once to check that it serves.
- **Windows.** `Pb-server-windows.zip` is made from the Windows build: `Pb.exe`, its pack and its runtime, without the
  art. It adds `Pb.console.exe` (Godot's console template, the program a console-wrapper export makes) and `Server.bat`,
  which updates, then runs `Pb.console.exe --headless -- --server`.
- **Updates.** `update-server.sh` and `update-server.ps1` compare `version.txt` with the release manifest's version. When
  they differ, they fetch the package and put its files in place, all except `server.jsonc`. The Linux script renames
  each file into place, so nothing is half written.
- **Release.** Both go on the test-build release, uploaded before the manifest.
- **`server.jsonc`** holds: name, port, password, the most people, a rotation of area, place, mode, size, objective and
  difficulty, bots on or off, the vote, and the time between rounds. Only `res://data` is hashed for the handshake, so
  editing the copy beside the program doesn't change which players can join.
- **Logs.** The server logs settings, joins, leaves, refusals, rounds and violations to stdout (flushed on each line)
  and to `user://logs/server.log`. Past 10 MB, the next start sets the log aside as `server.old.log`.
- **Guide.** `docs/hosting.md`.

### 16.13 Platform services (`Pb.Net/Platform`, `game/platform`)

- **The interface.** `IPlatformServices` (engine-free, in `Pb.Net/Platform`) gathers:
  - `IIdentity`: your name, a stable id, and whether the game asks for your name (offline) or takes the platform's;
  - `ISessionBrowser`: the games found to join, searched while a screen lists them (a typed address needs no finding);
  - `IFriends`: friends and invites;
  - `IStore`: null while there's none.

  It's polled once a frame (`PlatformPump`), and `Platforms.Current` picks the one in use. The game asks only these
  interfaces who you are and what games there are: Play with others, and `--join` from the command line.
- **Offline first.** `OfflinePlatform`:
  - takes its identity from the profile: the name you typed, and an id (`GameSettings.ProfileId`, 32 hexadecimal
    digits) made the first time the game reads its settings and saved at once;
  - finds sessions by LAN discovery (`LanSessions` over `LanBrowser`);
  - has no friends or store.
- **The id on the wire.** The hello carries the identity's id (protocol 3). A version-2 hello is still read, so its copy
  is told to update. The lobby keeps the session score of anyone who leaves and gives it back when the same id joins
  again. It doesn't if another copy with that id is still in: two copies on one computer share a profile.
- **Later.** A Steam implementation can be added without touching the game: identity, lobbies as found games,
  invites, and relay networking as another `ITransport`.

### 16.14 Testing

- **`tests/Pb.Net.Tests`:**
  - packing, quantisation, deltas, the event resend, the command queue and interpolation;
  - prediction against a scripted mover;
  - whole networked rounds without the engine: a server `SimWorld` and client `SimWorld`s joined by the loopback
    transport through the lag simulator, with bodies moved by `NavGridMover` (or the sim's own mover, if it comes) and
    bots included. The fairness test, the validation tests and the desync check run here.
- **CI's `net-round` job** (`tools/ci/net-round.sh`, as built):
  - a headless dedicated server (`--server-config=tools/ci/net-round.jsonc`: one round on every area, in all three modes)
    and five headless players (`--join=127.0.0.1 --bot-match --rounds=4 --net-lag=100 --net-jitter=10 --net-loss=1`),
    each with a bot at its controls sending commands through the network like a person, and bots filling to ten;
  - two of the five cheat: `--net-cheat=fire` flips the trigger every tick (and refills when dry), `--net-cheat=fast`
    runs the copy's ticks twice as fast;
  - every copy prints its `NET RESULT` line for each round (result, end tick, and every player's shots, hits,
    eliminations, pickups and out tick), and the server logs each player's traffic and shot rate;
  - the job fails on a line that differs from the server's, an error, more than 25 KB/s to a player while a round is
    live, a shot rate over the cap, a trigger flipper that never reaches half the cap, or no log of the fast clock.
- **Wine.** In the Windows build job, `tools/ci/wine-join.sh` has the exported Windows build play a round on the packaged
  Linux server under Wine, since the Windows .NET runtime has faulted where Linux didn't (§14.7).
- **Bench.** `tools/Pb.Bench` "Network":
  - the server's tick with ten players (nine joined over the in-memory network) and 1,000 balls: its step, then the
    packing for nine;
  - the traffic of a full round with everyone firing at the cap;
  - a 12-tick replay.

  Joining copies print their own replays' cost, with what differed first in each correction.

### 16.15 Risks

| Risk | Mitigation |
|---|---|
| Replays through Godot's movement diverge | Checked first (§16.7); the fallback is the sim's own mover. |
| Head-of-line blocking under loss | Events ride with snapshots and are resent until acked; only the lobby, round setup and chat use the reliable channel. |
| Bandwidth with 1,000 balls in the air | Balls are never sent per tick; a shot is one event, and where it ends is another. |
| The two machines' clocks drift | No shared clock: the server's queue absorbs it. |
| A cheat predicting the spread | Accepted (§6); server-only seeds can come later. |
| Faults only Windows shows | The Windows build joins the Linux server under Wine in CI. |
| Routers in the way | Port forwarding (in the hosting guide), a rented server, or later a platform relay. |

## 17. After the Phase 4 play-test (2026-10-31, as built)

The fixes are in [the report](reports/play-test-fixes.md), with before and after numbers. What they changed in the design:

### 17.1 Callouts and the referee

- **Shouting is decided in the sim, not the game.** `BotBrain.Shout` passes a callout through `BotSquad.TakeShout`, which
  keeps the gaps in `bots/brain.jsonc`:
  - one bot's cooldown and its repeat time;
  - a chance gate for everyday calls;
  - one shout per side every `sideCalloutGap_s`, and no teammate echoing a call within `sideCalloutRepeat_s`;
  - a squad-wide `squadCalloutGap_s`, so lines never overlap.
- **The chance gate keeps the bots' random stream untouched.** `ShoutRoll` is a hash of the tick, the bot and the call,
  not a draw from the bot's generator, so turning shouting up or down never changes what a bot does.
- **Telling teammates where you are is separate from saying it aloud.** `BotSquad.Share` passes on every contact
  whether or not a line is said. `ContactsShared` and `ContactsHeard` count the contacts, and `Shouts` counts the lines.
  The bot match prints all three, and a bot teammate's contact marks the enemy on your HUD (`LevelMain.MarkTeammatesContact`).
- **The referee keeps to `hud.refereePacing`.**
  - The round goes live on a soft cue (`startCue`: `soft`, `horn` or `none`; `Sfx.StartCue` is synthesised like
    everything else). `AudioDirector.Round` plays it at its own level, `mix.roundStart`.
  - Room calls wait `roomSettle_s` and don't repeat within `roomRepeat_s`.
  - Everyday lines are at least `gap_s` apart, and the thirty-second call is off.

### 17.2 Path searches within a budget

- **`NavSearch`** holds one search's working memory: open set, costs, visited marks and where it has got to. Each
  `BotSquad` owns one (`Squad.Paths`), so rounds sharing a level's `NavGrid` never share a search. The grid keeps its
  own for callers outside a squad (`BeginPath` and `ContinuePath`).
- **A search is incremental.** `Begin` starts it, and `Continue(ref budget, path)` runs until the budget of places is
  spent. It returns a `PathStatus` (`Running`, `Found` or `Failed`). The squad hands out
  `navigation.jsonc` → `searchNodesPerTick` a tick between its bots (`BotSquad.SearchPath`), and a bot whose search is
  still going keeps doing what it was doing. A bot that finds no path waits before asking again.
- **Doors only cost where they can be.** `LimitBlockedTo` builds a mask of the places a door leaf can swing over. Only
  those places ask the door callback, which made searches three to four times cheaper with the same paths. A search
  never counts a leaf against the places within a metre of its start, so a bot pressed against a door can walk off it.
- **`JitWarmup`** (`Pb.Sim/Core`) compiles the sim's, the network's and the game's methods while a level loads
  (`RuntimeHelpers.PrepareMethod`), and the GC runs in `SustainedLowLatency` while a level is up. The game's JIT
  settings are the ones §14.7 needs on Windows; `Pb.Bench` uses the same settings and prints each slowest tick's
  thread CPU time beside its wall-clock time, so a busy machine's spikes aren't taken for the sim's.

### 17.3 Starts that change every round

- **`SpawnMemory`** is where everyone started last round (and your entry). `SpawnPlanner.Plan` takes it as `last`:
  - candidates within `spawning.repeatRadius_m` of a last start (on the same floor) are used only once the fresh ones
    have been tried over the whole placement;
  - your entry is a different one whenever the level has more than one.
- **Memory is kept by the host.** `SpawnHistory` (game) keeps it per area and place for rounds alone, bot matches, hosted
  rounds and the dedicated server, saved between runs (§17.7). `RoundCasting` takes it, and `CastRound.Memory` hands
  back the new one.
- **Roles and sight.**
  - A named spawn plays its own role only `spawnOwnRoleChance` of the time.
  - Opponents start out of sight of your entry and of the spot `entryLookAhead_m` in from it.
  - The Hospital Wing's and the Cold Store's spawn areas now take in the buildings (on every floor).
- **Bots move about.**
  - Sentries, rushers and Marksmen move to another post or vantage within `shiftWithin_m` of their start every
    `shiftAfter_s` (`archetypes.jsonc`).
  - Patrols set off either way round their loop.
  - A bot with nothing to go on for its mode's `restlessAfter_s` (`rules.jsonc`; 90 s in solo) goes looking.

### 17.4 Objective rounds

- **Retrieve.** `RetrieveRules.MinExitDistance`: a case goes out only through a way out at least
  `objectives.minExitDistance_m` from where it lay. `ObjectiveState.CountingExits` lists those exits, and
  `NearestExit` is the nearest one. The HUD, the beams, the briefing map and its text show only the ways that count.
- **Hold.** `HoldRules.StalemateAfter`: when a room has been contested that long, the attackers in it are told where
  the defenders in it are (`BotSquad.BreakStalemate`).
- **Defenders stay near.** `ObjectiveRules.DefendWithin`: defenders who would otherwise hunt or wander roam round the
  objective (`BotBrain.ActRoamNear`) instead.
- **Doors.** Bots aim at a door's leaf, not over it. They give way to a door's swing and step off a leaf they're
  pressed against.
- **Room spots** are ones a bot can reach.
- **The HUD** shows the case once you're inside its building, and says which floor an objective is on.

### 17.5 Characters

- **Planted steps (`StepGait`).**
  - The reach drop and the stride's bob and sway are smooth: the drop eases over 20 ms, and the bob and sway are waves on the stride.
  - A planted foot the body drags out of reach steps instead of skating (`steps.stepWhenDragged_mps`). With the other
    foot down, it lifts at once; with the other in the air, the gait cycle hurries (`steps.draggedHurry`).
- **Hands (`CharacterPoser`).** They wait for their targets, and a shoulder swap eases the grips across.
- **The crouch (`CharacterVisual`).** The drawn crouch follows the sim's eye height on a critically damped spring.
- **Measurement.**
  - The poser measures the head's and hands' pops (`TrackPops`, `WorstPop`).
  - The gait demo measures planted-foot slide, jerk and how far the wrists and ankles miss their marks.
  - CI fails on any of these past its limit: `--gait-check`, and `--max-pop` on a bot match with the art.

### 17.6 Network buffers

`PacketBuffers` (`Pb.Net/Transport`) keeps each transport's packet arrays for reuse, in power-of-two buckets from
64 B. The loopback network and the lagged connection used `ArrayPool<byte>.Shared`, which frees its arrays on a full
collection under memory pressure. That made the allocation test fail at random on a busy machine.

### 17.7 Second round (Tim's check of the running game)

- **Round cues wait for the sounds.** `AudioDirector.Round` queues a cue asked for before the sound bank is ready and
  plays it once it is, up to `audio.lateRoundCue_s` late. It counts cues asked for, played and dropped
  (`RoundCues`, `RoundCuesPlayed`, `RoundCuesDropped`). The level starts rendering the bank (`SoundBank.Warm`) before
  building anything else.
- **Drawn motion at any frame rate.**
  - **The steps' fixed tick.** `StepGait.Update` runs its logic in ticks of `steps.tick_hz`, along a straight path
    through the frame. The bob and sway follow the steps' cycle on a spring.
  - **Capped followers.** `Follow.Toward` (game/player) moves a value towards its target as fast as it can, without its
    speed changing faster than a set acceleration. It works in 1/240 s steps, so a frame's change of pace is at most
    accel × dt². `CharacterVisual` uses it for the drawn eye height, lean and shoulder, and poses the drawn gear with
    `HitboxRig.Pose` at that drawn pose. `CharacterPoser` uses it for the hips' extra drop for the legs' reach. The
    crouch's own drop is applied exactly.
  - **Hands along the marker.** The grips are blended in the marker's own frame by the drawn shoulder, so in a swap the
    hands slide along the marker.
- **What's measured is what's drawn.** `CharacterPoser.Posed` holds the head, hands and hips from each frame's last
  pass, committed as the next frame begins. The pop tracker and the gait demo both use it, from the first frame drawn.
  Below 30 fps both checks add `CharactersDef.FrameLimit`'s allowance: the body's capped acceleration × (dt² − (1/30 s)²).
- **Contacts on the HUD.**
  - **The ring.** `BotSquad` keeps its latest `RecentContacts` contacts, numbered by `ContactsShared`.
  - **Marking.** The game marks your bot teammates' contacts (said aloud or not) where `BotSquad.CallCarries` says the
    call reaches you, using the same rule as the bots' hearing. `CalloutMarks` keeps one mark per enemy.
  - **Joined copies.** Hosting, `ContactRelay` (Pb.Net/Server) sends each bot contact as a `NetEventTypes.Contact`
    event, so joined copies mark them as well.
- **Spawn memory across runs and hosts.**
  - **Persisted.** `SpawnHistory` is saved to `user://spawn_history.json`.
  - **Hosted entries.** `CastRound.Memory` carries the entry used (`CastRound.Entry`).
  - **Bot matches.** A bot match takes a new seed and the memory like a round of yours, and `--seed=N` replays one
    exactly, ignoring the memory.

## 18. Phase 5: feel, characters, modes, a big site and a build to share

> **Status: in progress (started 2026-11-01).** The plan is [phase-5.md](phase-5.md); each item is its own pull request,
> and each part below gains its "as built" notes as it lands. Nothing here changes who's out unless it says so: hit
> feedback is presentation.

### 18.1 Hit feedback (as built, M5.1)

- **Sounds** (`SoundBank`, still all synthesised). The report is rebuilt in the order a marker's parts sound: the sear
  (a 0.5 ms click), the valve's crack 1.8 ms later (high-passed noise, decaying in 3-7 ms), the gas's thump (a sine
  falling from 170 to 62 Hz, scaled by the gas's energy, `body²`, so it fades faster than the pressure and the
  mechanics come through on a low tank), the barrel as a tube closed at the bolt (its quarter wave and the odd
  harmonics), the ball's "fwip" (band noise rising from 1.2 to 3.6 kHz), the bolt knocking home 16-22 ms on, and the
  hiss. New: `LoaderFeed` with two balls dropping into the breech, `LoaderRattle` (your own running steps, jumps and
  landings; loudest half full: `4·f·(1−f)`), `LoaderEmpty` (a dry fire with no paint), `Whizz` (band noise swept from
  2.9 kHz down to 0.95 kHz round its pass, a Doppler sketch, with a faint seam flutter), `BounceOffYou`, `HitConfirm`
  (a tick over a low punch and two bright notes a fifth apart), `HitBounce` (dull, falling: it didn't count),
  `HitTeammate` (two beating notes, falling), a heavier `HitTaken` and `EarRing` (two tones 13 Hz apart round 3.5 kHz,
  fading over two seconds). `Synth` no longer touches Godot (the stream is `SoundSet`'s), so the test project renders
  the bank and `SoundTests` checks the shapes: every sound non-silent, the report at its loudest in its first 12 ms with
  80 % of its energy in 60 ms and more below 200 Hz at full pressure than low, the whizz peaking mid-way and falling in
  pitch, the confirm bright and the bounce dull, the ring still ringing at 1.5 s.
- **Buses** (`AudioBuses`). A `Stinger` bus (dry, the effects' volume) carries the hit moment's own sounds and your
  confirms; World and Ambience end in a low-pass, the muffle, switched off while open. `AudioDirector` closes it to
  `hitMoment.muffleCutoff_hz` when you're hit and opens it again over `muffleRecover_s`, evenly in octaves.
- **Near misses** (`FlybyScan`, plain C#; `FlybyWatch`, a node on `SimDriver.Ticked`). After each step, each ball in the
  pool not yours, going at least `flybyMinSpeed_mps`, is tested for its nearest approach to your eye along its latest
  move (its previous position to its position): a ball still closing in at the end of the move is left for the next
  tick, so each is found on the tick it passes, once (balls are remembered by shooter and shot number in a ring of 64).
  Within `flybyRadius_m` it whizzes from where it passed (louder the closer, higher the faster, at most one in 40 ms)
  and adds an arc. It reads the pool and allocates nothing.
- **Incoming fire** (`IncomingFire`, plain C#; `IncomingFireRing` draws it). Each arc holds a bearing fixed in the world,
  the yaw facing back along the ball's own travel (a bounce reports its way out, so `BeforeBounce` mirrors it back
  through the surface), so it turns with you and never says where anyone is. Kinds, least to most urgent: a whizz, a
  break or bounce within `nearBreak_m` of your body (the line from your feet to your eyes), a bounce off you, the hit that
  put you out. Paint from within `merge_deg` of an arc refreshes it (taking the more urgent kind and the stronger
  strength); a full ring drops its oldest. Each kind has its own life, width, thickness and colour.
- **Hit markers** (`HitMarkers`): an X round the crosshair that pops in at `pop` times its size and settles in about
  80 ms: a put-out (thick, a white core for its first 90 ms, and a line `lineBelow_px` under the crosshair: who, where,
  how far, how many left). The line gives way if it would cross the subtitles, and while the scoreboard is up, since
  the kill feed already has the words and the card is translucent. A ball that bounced off someone still in (thin,
  grey), a teammate (amber, ringed), a target. They replace
  the crosshair's flash (`hud.hitMarkerTime_s` and `hitMarkerColor` moved to `feedback.hitMarkers`).
- **Splats.** `SplatSystem.Stretch` is `1 / cos` of the angle the ball came in at, capped at `splat.stretchMax` (1.6 on a
  body, whose surface is curved): the decal is that much longer along the ball's travel across the surface (`^0.75`)
  and a little narrower across it (`^−0.25`), its x along that travel. From `splat.streakFrom` it's one of four streak
  shapes (`SplatTextures.CreateStreaks`: a head, a tail narrowing along the travel, a fan of spatter on ahead).
- **Paint on your marker** (`ViewModelPaint`, `viewmodel.gdshader`). Up to eight splats in the view model's own frame
  (`vm_from_world`, pushed every frame, since the marker kicks, cants and mirrors): a ball that puts you out by your
  marker, loader or tank leaves one on that part; one breaking within `reach_m` in front of you leaves drops. They're
  placed at `viewModelPaint.spots` (data, on each part), ragged by a noise, glossy, and run down over `run_s`.
- **The moment you're hit** (`HitMoment`, `hit_moment.gdshader`, `SpectatorView`, `LevelMain.StartSpectating`). The
  screen effect reads the screen: colour drained by `desaturate`, the paint's colour flooding in from the edge it came
  from (further on that side) with a ragged rim, the vignette, a short flash; **HIT!** pops in at twice its size with a
  little shake, over who got you, where and from how far. It holds for `hold_s`, then eases to `residual` while the
  spectator camera, started at your eyes (its transform and field of view), slerps out over `ease_s` to its place above
  and behind you; your body is drawn and the marker in your hands hidden once it's 0.6 m out of your head. You stand for
  the hit (the out pose blends in, hand and marker up), and once the camera is out you walk off to the dead zone like
  every bot (`WalkOffPilot`, offline as well as hosting now; joined, the host walks you off), the camera following you
  and keeping whoever got you in view. The settings' hit effect scales the screen's part. While your HIT! is up
  (`HitMoment.Words`), the "HIT!" others call over their heads (`OpponentPawn.CallHit`) is hidden, so it's never drawn
  twice at once (`OpponentPawn.HushCall`); the duel demo counts them on every frame.
- **Settings.** Gameplay: "Incoming fire arcs" (`GameSettings.IncomingFire`) and "Hit effect" (`HitEffect`, 0-1).
- **Checks.** `FeedbackTests` (the arcs' directions, turning, merging, expiry and the full ring; the near-miss scan on
  hand-made moves and a real shot), `SoundTests`, `SettingsTests`. The bot match prints a feedback line (markers by kind,
  arcs by kind, whizzes, confirms, streaked splats, paint on your marker, the hit moment) and fails if you were put out
  by a ball and the hit moment didn't play; `--min-feedback=N` fails it with fewer than N arcs and markers.

### 18.2 The characters' animation (as built, M5.2)

- **The clips** (`tools/anim/build_clips.py`, run in Blender 4.2 without a window). There are 24 clips on the generator's
  24-bone biped:
  - idle and crouched idle (4 s: the weight shifting from foot to foot, breathing);
  - walk, jog, run and the crouched walk, each forward, right, back and left;
  - sprint (forward);
  - lean left and right (the legs' brace);
  - refill, the flinch (`hit`) and hands up.

  Poses are written in the body's terms (the hips' height, sway and turn; the spine's bend and twist; where each ankle
  is and how the foot is pitched) and solved to thigh and shin by two-bone IK. A step works like this:
  - The ball of the foot is planted and moves back under the body at exactly the pace's ground speed.
  - The heel peels up over the ball.
  - The foot swings forward on a Hermite curve: it leaves at half the ground speed and arrives at the full speed, so it
    is still in the world as it touches down. It lifts early and comes down late.

  Every step cycle starts with the left foot landing, so the clips of a family blend in step. The paces' speeds are the
  game's own data (`characters.animPaces`, which the script reads):

  | Sim movement | Speed | Clip |
  |---|---|---|
  | Walking | 3 m/s | jog |
  | Running | 5.5 m/s | run |
  | Sprinting | 7 m/s | sprint |
  | Crouched | 2 m/s | crouched walk |
  | Bots' stroll (0.55 × 3) | 1.65 m/s | walk |

  A cycle is a whole number of frames at 30 a second, and its last key repeats its first. The hips sink where a foot
  lands far ahead. That sink is worked out per frame, then widened and smoothed over a quarter of the cycle, so the hips
  never dip in a frame or two. When running, a foot comes down nearer under the body than it leaves (`ahead`).
  Two faults in the first export, both now fixed:
  - Blender keyed the clips from frame 1, and Godot holds a clip at its first key until that key's time. That added a
    frame's stall to every cycle.
  - The feet were placed from under the swaying hips, so a planted foot swayed with them.
- **Baking** (`MoveClipBaker.BakeSet`). Each model gets the set at load, the same way as the old movement clips.
  - Each bone turns in skeleton space as the clip turns it from the clip rig's rest, applied to the model's own rest.
    The hips' sway is scaled by the ratio of the two rigs' leg lengths.
  - The source's ankle and ball paths are kept too, measured from the point under the body and scaled the same way.
    Copied onto other proportions, the rotations alone let the feet drift.
  - A step clip covers its pace's speed × its length × the leg scale in one cycle.
  - A foot counts as down where it is low *and* moving back at that speed. A foot just leaving the ground, or about to
    land, can be as low but isn't moving with the ground. A frame's flag covers the step to the next frame.
- **Blending** (`ClipBlender`, a `SkeletonModifier3D` that runs before `CharacterPoser`).
  - The body's velocity, in its own frame, picks the clips.
  - Pace is chosen by speed against the speeds the clips were made for. At the sim's own speeds one clip plays alone:
    two paces have their feet down at different times, so a blend of them slides.
  - Direction is chosen by angle: the two directions it falls between, eased so each pure direction holds a little
    either side.
  - Everything shares one phase. The phase moves on by the ground covered divided by the blended clips' stride, so
    planted feet keep pace at any speed in between.
  - Each weight (moving, each direction, crouch, sprint, refill, out, lean), and the speed the paces are picked by,
    follows its target at a capped acceleration (`Follow`). A stop eases down through the gaits in about a third of a
    second rather than snapping through all of them in the sim's 0.15 s, and letting go of sprint mid-stride doesn't
    snap either. Both hold at any frame rate.
  - Layers on top of the step cycle:
    - the lean's brace (legs and hips);
    - the refill (upper body, in step with the sim's refill);
    - hands up when out (upper body, whatever the legs do);
    - the flinch, added last.
  - Why not an `AnimationTree`: the blend needs one phase across every direction and pace, a stride matched to the
    ground speed, weights eased by acceleration, and the feet's paths for the IK. A tree's blend spaces sync by time,
    not stride, and control their weights' timing themselves.
- **Fitting** (`CharacterPoser.AnimatedBody`). This works as before:
  - The hips come down by however much deeper the sim's crouch is than the clips carry them.
  - The upper body is fitted to the sim (aim, lean roll, head, shoulders), and the hands go on the marker.
  - Each foot goes onto its clip's path (scaled to the build) and onto the ground under it, by two-bone IK.

  New are **held feet**. A foot that is down in the clips is held where it came down: the ball of the foot as drawn
  stays put on the ground, and the clip still rolls the heel up over it. Without this, a body turning while moving would
  swing its planted feet round with it, and two clips' strides blended would slide them.
  - Once the foot lifts, the hold eases out (`footLock.release_mps2`) during the swing, so the foot lands where its clip
    lands it.
  - If the leg can't reach a held foot, the foot gives way just as far as it must (it pivots).
  - A foot held further than `maxOffset_m` from its path lets go at once (a teleport).
  - Standing still, a held foot that the body has turned or moved `stepFrom_m` away from steps back under it: lifted,
    one foot at a time. That covers turning on the spot, settling into the stance after a stop, and the first step off.
- **Fallback.** Without the set (missing, or not on the generator's rig) the characters plant steps as before
  (`legs: "steps"`, which is still selectable); the old movement clips stay available as `"clips"`. Ladders keep their
  own limbs. With `--no-art` there are no models at all.
- **Checks.**
  - `AnimationDataTests`: each sim speed has a clip made for it; the set holds every clip, and each starts at 0 s; each
    step cycle is as long as its cadence makes it.
  - The gait demo (`--gait-check`; CI runs it at 120, 30 and 15 fps) has two new moves, turning on the spot each way.
    It prints how far the feet were held off their paths and how many steps they took standing.
  - The art-on bot match's pop check.

### 18.3 Capture the flag and VIP escort (as built, M5.3)

Two more objectives (`ObjectiveKind.Flag`, `ObjectiveKind.Escort`) in the same frame as retrieve and hold:
`ObjectiveState` holds how each stands, a mode (`FlagMode`, `EscortMode`) says when the round is won, and both modes
fall back to the last team standing. Both are played by two teams only: `ObjectiveChoice.TeamsOnly` (rules.jsonc), and
`PlayableIn(mode)` filters the menu, the lobby and `--objective`.

- **Capture the flag.**
  - *Bases.* Each side's flag stands at its base, dealt from the start nearest the middle of that side's starts (so
    somewhere they can all reach). It doesn't stand on that start, where someone is standing, often against a wagon or
    a wall: `baseStandOff_m` out from it, beside whoever starts there (on the side the rest of that side is), then
    behind them, and in front of them last, on floor with `baseClearance_m` of room all round and a clear walk from the
    start. Nearer, then with only a body's room, if that's all there is; on the start itself if nowhere has even that.
    It's worked out in `ObjectiveState.SetUp` once everyone is at their start, so every copy of a networked round works
    out the same bases from the roster and the level, without being sent them.
  - *Taking it.* Anyone of the other side walking within `pickupRadius_m` takes it, one flag at a time. It moves with
    the carrier, who can't sprint.
  - *Dropping and returning.* Hit, the carrier drops it where they fell. Its own side touching it there sends it home
    (`returnOnTouch`); left lying, it goes home by itself after `returnAfter_s`; the other side can pick it up again.
  - *Capturing.* Carried within `captureRadius_m` of the carrier's own base, it's captured
    (`RoundEnd.Captured`, winner the carrier's side), with their own flag at home if `needOwnFlagHome`.
  - *Time up.* Nobody wins.
  - *Events.* `FlagTaken`, `FlagDropped`, `FlagReturned` and `FlagCaptured`, carried on the network like the case's.
    The snapshot holds each flag's position, carrier and whether it's home, plus the side that captured (12 more
    round fields; protocol 4).
- **VIP escort.**
  - *The VIP.* One of the attacking side, dealt from the seed: a bot whenever that side has one, so offline you escort
    them; on a side of people only, one of the people. The VIP is `PlayerState.Unarmed` (the marker never fires or
    refills), moves at `SpeedScale` × the usual speeds (the rules' `speedShare`) and can't sprint. All of this is set on
    every copy at the start from the roster and the seed, so none of it is sent.
  - *Ways out.* Those that count are at least `minExitDistance_m` from where the VIP starts and at least `farShare` of
    the farthest one's distance, because a side's starts are often by a gate.
  - *Winning and losing.* The VIP within `exitRadius_m` of a way out that counts wins for the attackers
    (`RoundEnd.Escorted`, event `VipEscaped`). The VIP put out wins for the defenders (`RoundEnd.VipOut`), and so does
    the clock running out.
  - *Reusing the case's code.* The VIP is held as the case's "carrier", with the case's position following them, so
    whatever escorts or chases a carried case does the same for the VIP.
- **Bots.**
  - *Capture the flag.* At the start, `BotSquad` deals each side its parts. The share nearest the base (`defendShare`,
    at least one) are posted beside it, across the way the other side will come and not on it. The rest
    (`BotBrain.SetFlagDuty`) go for the other side's flag: they carry it home, or escort a teammate who has it. A side's
    fallen flag is sent home by the nearest of that side still in. While a side's flag is carried off, its chasers are
    told where the carrier is every `alarmInterval_s`. A side whose attackers are all out sends guards instead (a lone
    survivor goes itself), or nobody would go for the flag again.
  - *VIP escort.* From the start, `exitGuardShare` of the defenders guard the ways out that count, spread across them.
    From `alarmAfter_s` they learn where the VIP is, as they do with the case: chasers go after the VIP and the rest
    wait at the way out nearest them. Escorts keep `lead_m` ahead of the VIP on the way out. The VIP bot never stops
    to fight; it waits, crouched, for an escort within `waitFor_m`, and with an enemy in sight it takes the nearest
    cover that hides it from them.
  - *Shooting first.* Every bot counts a VIP or a carrier (of a flag or the case) as the most pressing enemy in sight
    (`ObjectiveState.IsKeyPlayer`).
  - *A fix for every mode.* The grid knows nothing of people, so a bot that has stopped getting closer to its waypoint
    with someone standing in its way now steps round them (`navigation.stepRound_m`, after `stepRoundAfter_s`). Without
    this, an attacker walking into a guard at its post stood there until it gave up. Only stopped bots swerve:
    swerving all the time pressed bots into door leaves.
- **Presentation.**
  - *In the world.* Flags on poles in their side's colour, with a ring at each base; carried on the carrier's back,
    lying where they fell. A marker over the VIP's head, and beams over the ways out that count.
  - *HUD.* A status line for both flags (or the VIP), a marker on their flag or your base, a second, red one on your
    own flag whenever it's away, and the VIP or their way out.
  - *Elsewhere.* Toasts for every flag event, the objective's sounds, the outcomes on the round screens and from the
    referee, the bases and the VIP on the briefing map, and `--objective-demo` for both.
- **Checks.**
  - `FlagEscortTests`: bases, taking, carrying, capturing, dropping, both kinds of return, the draw on time; the VIP's
    pick, its being unarmed and slower, the ways out that count, and every way the round ends.
  - `FlagEscortBotTests`: bots take and capture a flag, chase a carrier, guard the VIP's ways out from the start, and
    bring the VIP out.
  - A networked flag round stands the same on every copy (`NetRoundTests`).
  - Smoke runs of both modes on Oxbarrow Works, capture the flag on the Rail Yard and VIP escort in the Hospital Wing.

### 18.4 Thornwick Woods and the buggies (as built, M5.4)

A woodsball site seven times the size of Oxbarrow Works, and vehicles to cross it in, decided by the sim like
everything else, so the server rules them and bots drive by the same rules and commands as people.

- **The level** (`levels/thornwick_woods.jsonc`, generated by `tools/levels/thornwick_woods.py`).
  - *Layout.* A timber fence round 344 × 244 m with a gate in each side. Four woods and a copse, hedged fields
    (hedges are walls of the `hedge` material, with gaps), a timber fort round a lookout (the kit's signal box), a farm,
    a camp and a scrapyard from kit buildings and props, and 175 pieces of cover. The script places the hand-made parts
    and scatters the rest from a fixed seed, clear of the tracks, the hedges, the buildings and each other; it refuses
    to place anything on a track.
  - *Woods* (`LevelDef.Woods`, `WoodsGrower`). A wood is a rectangle, a grid spacing and a seed: one tree to each cell,
    jittered, a share of cells left empty, none in the clearings, and sizes dealt between the least and the most. The
    generator adds the tracks, hedges, buildings, cover and starts as clearings. Each trunk is a cylinder primitive that
    paint, sight and walking meet, up to `TrunkShare` of the tree's height; the crown is looks only. Every copy grows
    the same woods from the file (548 trees).
  - *Tracks* (`LevelDef.Roads`). Polylines with a width and a ground material, drawn as strips and discs at their
    bends. They're also the graph bots drive on.
  - *Size.* The bots' grid is the level's own `navCellSize_m` (0.35 m here against the usual 0.25; the kit's narrowest
    doors still fit), and `NavGrid.Build` now samples its columns in bands on a few threads, joined in order, so the
    grid is the same however many built it. The grid is 806,000 places, built at load in about 3 s (6.6 s before both
    changes). Long searches take 1–12 ms (`ThornwickWoodsTests`), carried over ticks within the usual budget.
- **Vehicles** (`Pb.Sim/Vehicles`, `vehicles.jsonc`).
  - *State.* `VehicleSet` holds each vehicle: position, yaw, speed, the front wheels' turn, and who's in each seat
    (`PlayerState.Vehicle` and `Seat`).
  - *Getting in and out.* Interact (on its press, before doors) gets a player into the nearest free seat within
    `enterRadius_m` of its door, or out when the vehicle is below `exitBelow_mps`. They get out beside their seat, or
    on the other side, or behind, whichever is clear. A press while it's too fast is used up.
  - *Driving.* The driver's move input works the pedal (forward and back) and the wheel (left and right). M5.4's
    vehicle was a bicycle; since M5.7 it's a sprung rigid body (§18.6).
  - *What stops it.* Three spheres along the body are swept against the level's paint colliders; the level's edge and
    other vehicles stop it too. It never hits anyone: it brakes for anyone in the way ahead (or behind, backing) to stop
    `stopShort_m` short of them, and never comes closer than `brush_m` to anyone, whatever the driver does.
  - *Seats.* Everyone in it sits in their seat, moving with it, at `seatedEyeHeight_m`: their own hitboxes, above the
    body's sides. The movement rules return `Seated` for them, so no host walks a seated body.
  - *The field's rules.* The driver fires one-handed: the marker's spread, already wider at the buggy's speed, times
    the seat's `spreadScale` (2). A passenger fires as usual (M5.6). Paint breaks on the body (a `VehicleShape`, a
    dynamic oriented box under the level's bounds) and never counts. Someone hit in it gets out, and without a driver it
    rolls to a stop. A new round puts every vehicle back empty.
  - *Cost.* Filed under the whole level, a `VehicleShape` is asked about every ball, so it turns away a sweep that
    passes outside a sphere round the box before testing the box. A tick with 1,000 balls costs 0.25 ms on the site,
    0.4 ms without that check.
  - *Network.* Each vehicle's position, turn, speed, wheels, engine and seats travel in the snapshot (`WorldFields`;
    protocol 6 since M5.7), and `VehicleEntered` and `VehicleLeft` travel as events. A joining copy draws the vehicles a
    little behind the server, like everyone else, except the one its own player drives, which it predicts (§18.6). Its
    own player's seat comes from the newest snapshot; getting out is put right like any correction.
- **Bots** (`BotBrain.Driving.cs`, `RoadGraph`).
  - *When.* A bot setting off for somewhere farther than `driveBeyond_m` considers a buggy standing empty within
    `driveVehicleWithin_m`, with no enemy in sight, if it isn't the VIP or carrying. It boards if walking to the buggy,
    driving the tracks and walking the rest beats walking at its pace; a squad-wide claim keeps two bots off one buggy.
  - *How.* It walks to the driver's door and gets in. It drives the route the road graph gives, from the point on the
    tracks nearest it to the point nearest its goal: points shared by two tracks are junctions, and a track ending on
    another's side joins it there. It steers for a point `driveLookAhead_m` along the route from where it is on the
    current leg (`RoadGraph.Ahead`, so it keeps to the track round corners), and slows for bends and for the end.
  - *Fighting from the wheel* (M5.6). With an enemy in sight or just seen, it looks at it to make it out, and once it
    has engaged the mode aims and fires as on foot. A seated bot fires on the move, since it isn't walking. It drives on
    at no more than `driveFightSpeed_mps`, and goals the fight sets (cover, a spot to stand) mean nothing at the wheel.
  - *Stopping.* It stops and gets out near the end, or when an enemy in sight comes within `driveFightOutWithin_m`: it's
    measured to where the enemy is, since the last-known spot can be unset the moment it comes into view. Stuck (a person
    in the way, cover on the track), it backs up and tries again, and after twice gets out. After a failed ride it
    stays on foot for a while.
  - *Mode goals.* A goal that changes while riding is driven to, or got out for if it's near.
- **Presentation.**
  - *The woods* (`Woods.BuildStands`). Each tree is grown with the same trunks, branches and leaf cards as the copses
    beyond the walls, where the sim has it: upright and as thick as its trunk cylinder. They're drawn in squares
    `standChunk_m` across, the wood out to `standWoodRange_m` and the leaves out to `standLeafRange_m`, fading.
  - *The buggies* (`VehicleViews`). Built in code: a tub of panels, a roll cage, seats, a steering wheel, and wheels
    that roll with the ground covered and steer as the sim's do. Each is drawn smoothly between ticks, with an
    `AnimatableBody3D` box to walk into. Each draws on a render layer of its own, so paint that hits it stays on it as
    it drives off (`SplatAnchor`).
  - *You.* The view turns with the buggy. The HUD shows the buggy's speed and gear, how to drive, and when you can get
    out, or how to get in beside one. (The seat's view, the seated characters and the sounds are M5.7's, §18.6.)
- **Checks.**
  - `VehicleTests`: getting in, driving and out; steering; walls and people stopping it; the driver's one-handed
    shots spreading twice the passenger's; someone hit getting out; paint on the body; a new round.
  - `ThornwickWoodsTests`: the size, the woods and tracks, the grid's build time and long paths, the tracks joining
    up, a bot driving a buggy up the lane and walking the rest, and a bot firing from the wheel at an enemy it passes
    and driving on.
  - `NetRoundTests`: a buggy drives the same on every copy, with its driver riding where it's drawn.
  - Smoke runs: the level walk-through, a 4 v 4, a 4 v 4 capture the flag on a fixed seed that must see bots drive
    (`--min-drives`), and `--vehicle-demo`, which drives your own buggy and checks your body, the drawn buggy and the
    HUD.

### 18.5 A build to share (as built, M5.5)

The Windows build (`tools/package/windows-build.sh`, §16) already exports `Pb-windows.zip`: Godot's Windows export
with the .NET runtime bundled, the art in packs of its own, `Play.bat` to keep it up to date, and a manifest of every
game file's SHA-256. CI builds it on every run and publishes it as the rolling "test-build" release. Phase 5 adds:

- **Numbered releases.** The workflow also runs on version tags (`v*`). For a tag, the build is stamped with the tag's
  name instead of the commit, and a last step makes a GitHub Release named for the tag, with `Pb-windows.zip`, the
  dedicated servers and `HOW-TO-PLAY.txt`. Re-running it uploads the files again over the same release.
- **`HOW-TO-PLAY.txt`** lives in `tools/package/windows/` beside `Play.bat`. The build copies it in with Windows line
  endings; it's one of the game's own files, so `Play.bat` updates it like the rest.

### 18.6 The buggy's handling (as built, M5.7)

Tim's call on C2: much more realistic buggies, a driver who can shoot (M5.6), and online driving that doesn't lag.

- **The body** (`VehicleDynamics`, `VehicleState`). A rigid body: its place, its turn (a quaternion), its velocity and
  spin, and a box's inertia for its size and mass. It steps in two substeps a tick, semi-implicit, without allocating.
  - *Springs.* Each wheel's ray goes down the body's up axis from its mount (`world.SweepSphere` with no radius, the
    static level only). Its spring and damper come from `suspensionHz` and `suspensionDamping` with a quarter of the
    mass on each, and the rest length puts the body's own point on level ground at rest. The damping rate is the change
    in compression since the last substep, or the mount's speed into the ground when a wheel touches down. A bump stop
    (eight times the spring) takes over past `bumpTravel_m`. Anti-roll bars move `antiRoll_Npm` per metre of difference
    across each axle. The springs push along the body's up axis; the load on each tyre is what they push.
  - *Tyres.* Each grips by its load and the surface's `grip` (`tyres` in `vehicles.jsonc`, keyed by the break model's
    surfaces; mud is new). Along the ground: the engine's push, less rolling resistance, engine braking and the brakes,
    which only ever stop the wheel, never turn it back. Sideways: against the slip angle (taken against `slipSpeed_mps`
    at a crawl), `corneringStiffness` per radian of load, levelling off at the grip (a tanh). Together they never pass
    load × grip (the friction circle); past that the tyre slides, and a driven wheel asked for more spins. The handbrake
    locks the rear wheels: they push back only against the way they slide, with `handbrakeGrip` of their grip, so the
    tail comes round. Tyre forces act at the contact points, below the centre of mass, so the weight moves: it squats
    pulling away, dives braking, leans out in corners.
  - *Engine.* An automatic: each gear runs up to its speed, pushing its `driveForce_N` (rear-wheel drive) until
    `powerBand` of the red line, then less, to none at it. It changes up at `shiftUp`, down below `shiftDown`, with no
    drive for `shift_s`. Reverse is from a standstill. The revs follow the wheels in gear (the clutch slipping at a crawl)
    and flare as the driven wheels spin. With nobody at the wheel the engine stops.
  - *The pedal.* Forward pulls away, or brakes while rolling back; back brakes, or reverses from a standstill. Off the
    pedals and slower than `holdBelow_mps`, the brakes hold it, on a slope too. An empty buggy has its brakes on.
  - *Knocks.* Six spheres fill the body above the wheels' reach. Each is swept from last tick's pose to this one against
    the level; a hit puts the body back out and takes away its speed into the surface at that point, bouncing back
    `bodyBounce` and scraping with `bodyFriction`, as an impulse on the whole rigid body. The level's edge and other
    vehicles (sphere against sphere, impulses on both) work the same way. `Impact` is the hardest knock a tick, for the
    sound.
  - *People.* Unchanged rules on top: it brakes for anyone in the way it's going (the body's reach along its velocity,
    braking as hard as the ground under it allows, `StopDecel`), and a tick that would bring it closer than brushing past
    anyone is undone and it stops.
  - *Over and at rest.* Over (its top more than sideways) and nearly still for `rightAfter_s`, it's set back on its
    wheels where it lies. An empty buggy still for half a second sleeps and isn't stepped until someone gets in or
    another vehicle knocks it.
- **The marker at the wheel** (`HitboxRig`, `PlayerState.Sling`). Driving, the marker hangs on its sling across the chest,
  with both hands on the wheel. Its hitboxes hang there too, since gear hits count. Pulling the trigger (or refilling)
  brings it up to the one-handed aim over `wheelSling_s`, and it fires once it's up: the trigger counts from then. It
  goes back on the sling `wheelUpFor_s` after the last pull. The sling travels with the player (puppet fields, and
  `PredictedState` for your own).
- **Network** (protocol 6).
  - *Everyone's.* `WorldFields` sends each vehicle's position, its heading, pitch and lean (`VehiclePose`), speed, steer,
    revs, gear, throttle, brakes and how fast its front and back tyres scrub. A joining copy slerps the turn between
    snapshots.
  - *The driver's own.* `OwnFields` carries the whole motion of the vehicle you drive (`VehicleMotion`: place, turn,
    velocity, spin, steer, revs, gear, timers, springs) to the bit. The joining copy steps that vehicle itself each tick
    by your controls (`SimWorld.PredictedVehicle`, `VehicleSet.Predict`; the others stay where the server has them and
    don't give way). It keeps its motion each tick and checks the server's against it. If they differ, it puts the
    server's back and replays the driving since (`SimWorld.ReplayVehicle`), and the drawn buggy and your view ease out
    of the jump (`CorrectionOffset`). Who's in it still comes from the server.
- **Bots.** They brake for the end at half what the ground under them allows (`StopDecel`), and drive slower on ground
  that grips less than `driveGripFull`. Off the pedals they wait for a crawl before getting out. A bot at the wheel
  pulls the trigger to bring its marker up and fires once it's up.
- **Presentation.**
  - *The buggies* (`VehicleViews`). Posed with their whole turn. Each wheel rides the ground under it on its spring
    (a ray from the drawn pose, so wheels never float or sink) with a damper to its arch. Wheels turn as the sim has
    them; one drawn from the server's rolls with the ground and spins with its scrub. The steering wheel turns
    `steeringRatio` times as far as the front wheels.
  - *Spray.* Each back tyre throws dust off dry loose ground as it rolls, and dust, grass, mud or rubber smoke as it
    scrubs (`vehicleView.spray`), from two GPU particle emitters whose amount follows the speed and the scrub.
  - *Sound* (`AudioDirector.Engines`). Per buggy: the engine loop at its revs, louder up them, with a harder loop of it
    pulling mixed in as the throttle opens. Under it, the tyres' loop for the ground under them (gravel, grass, mud or
    hard) by speed, a squeal (hard ground) or a scrub of stones (loose) as they slide, and a knock when the body hits
    something. All are synthesised in `SoundBank`.
  - *The seat* (`PlayerController.Seat`). The view is at the seat as the body's drawn and takes `seatTilt` of its lean
    and pitch. The head sways against the pulls of driving on a spring, the engine and rough ground shake it, and the
    view widens `fovAtSpeed_deg` at the top speed. With the marker on its sling the first-person marker is out of view.
  - *Sitting* (`CharacterPoser.Seat`, `ClipBlender.Seated`, `sit_drive` and `sit_ride` in `tools/anim/build_clips.py`).
    The sitting clips set the body; the poser puts the hips on the seat and the feet flat on the floor ahead. The chest
    turns toward the look, the body sways out of the turns, and the hands go on the steering wheel at ten to two,
    turning with it. As the marker comes up, the trigger hand goes to it and the upper body blends to the riding clip's;
    the other hand stays on the wheel.
- **Checks.**
  - `VehicleTests` (new): it sits still on its springs and sleeps; the weight moves (it squats, dives and leans);
    each surface grips as much as it does; the handbrake swings the tail; parked on a 12° slope it stays put; turned
    over, it's righted; it drives the same every time and never allocates; the marker's sling.
  - `ProtocolTests`: the driven vehicle's motion to the bit, and the pose's angles.
  - `NetRoundTests`: over a 100 ms round trip the driver's buggy answers the pedal in 25 ms and ends where the server's
    does.
  - `--vehicle-demo`: the body leans, the tyres throw spray, and the marker goes onto its sling and up again.

### 18.7 Rolling ground, bots driving in team rounds, a quicker load (as built, M5.8)

Tim's third call on Thornwick Woods: ground that rolls, bots that take the buggies in plain team rounds, and a load
time near the other areas'.

- **The ground's shape** (`TerrainDef` in the level file, `Terrain`). A height field over the level's bounds, a point
  every `cell_m` (1 m), built at load the same on every copy (rows in parallel, each on its own). Each grid square is two
  triangles, split from its (+x, −z) corner to its (−x, +z) corner (the engine's height maps split the same way), and the
  ground between points is flat on each. The height at a point is, in order:
  - *Free shape:* layers of smooth value noise (`noise`: the long swells of a field, the bumps a wheel feels), raised-
    cosine `hills` (a dip below zero) and `ridges` (banks along a line).
  - *Flats:* held level (at `height_m`, 0 by default, or with `natural` at the free shape's height at the rect's middle)
    inside each rect, blending back over `flatMargin_m`. Where the margins of flats at different heights meet, their
    heights blend, each weighted by how near it is (a rect's inside is all its own), so no step opens. Thornwick Woods
    holds the ground level under every building (the fort's lookout on a 3.2 m knoll), in the yards, round the parked
    buggies, along the hedges and along the fence, so walls and buildings stand true; and at its own height where tracks
    meet, so a crossroads on a hillside is level.
  - *Edge:* back to level over `edge_m` inside the bounds, so the scrubland round it meets it.
  - *Tracks:* level across each track (at the height its middle line has where it's nearest), blending back to the
    ground beside it over `roadMargin_m`; along it, they follow the ground. Where tracks meet or a track bends, the
    levels of every stretch near the point blend, each by how near it is (taking the nearest stretch's level left a step
    where another took over: half a metre at the crossroads on a hillside's flank).
  - *Stream beds* (`streams`), cut last: `depth_m` deep, `width_m` wide at the bottom, the banks sloping up over
    `banks_m`. A track crossing one dips through it: a ford, where the track gives way to the bed's mud.
  - *Cover:* each point is the level's ground, one of its ground patches (the last one over it: a wood's leaf litter, a
    yard) or a stream's bed (its own material: Thornwick's brook is `mud`). With rolling ground the ground patches are
    this cover, not slabs over the ground.
- **Paint, sight and wheels meet it** (`HeightFieldShape`, in the collision world in place of the ground plane, tested
  for every sweep). A sweep walks the grid squares its path crosses, nearest first (a 2D DDA), testing each square's
  two triangles moved out by the sphere's radius along their faces. It skips squares whose 8 × 8 block lies wholly
  below the path. A sphere starting within its radius of the ground reports t = 0 with the ground's normal. The surface
  at the hit is the nearest point's cover (`Shape.SurfaceAt`), so paint breaks on mud as mud and tyres grip as the
  ground under them is.
- **Everything outdoors stands on it** (`LevelFactory`): a data height is above the ground there. Buildings stand at the
  ground under their placement (on their flats). Props stand at the lowest ground under their footprint (a little into
  a slope, never floating), and trees 15 cm into it. Walls run from the lowest ground along them, as tall above the
  highest. Tracks are laid in pieces of at most 1 m, each sloping as the ground does and raised by however far the ground
  bulges above it, so none shows through on a crest; none in a stream bed, so wheels and paint meet a ford's mud; and
  none across a ground patch marked `paved` (Thornwick's farmyard concrete), whose hard ground the tyres squeal on.
  Spawns, patrols, pickups, case spots, ways out, the hold rooms' middles, viewpoints, the dead zones and the buggies'
  spots are all lifted onto it, and the areas' heights reach over it.
- **Bots** (`NavGrid`): a column's ground floor is the ground's height there, and the places under it are left out, so
  the grid follows the hills, the banks and the brook's bed (walkable everywhere: its banks are at most 17°).
- **Presentation.**
  - *The ground's meshes* (`TerrainMesh`). Chunks of 32 × 32 squares, each with a surface per kind of cover, every
    triangle exactly the sim's. A triangle takes the cover most of its corners have (a bed's when they all differ).
    Normals are smoothed from the heights round each point, and tangents run along +x as the engine's generator gives
    them for UV = (x, z). The scrubland round the level is a ring round its bounds, not a plane under it that would
    show in the dips.
  - *Walking* (`LevelBuilder.AddGroundBody`, on the game and on the dedicated server): the heights as a
    `HeightMapShape3D`, with a plane two metres under its lowest point in case anything slips through.
  - *Dressing* (`GroundSurvey`): the ground's height and cover come from the terrain, "at ground level" means within
    6 cm of it there, and the slabs lying on it (now hundreds of short track pieces) are filed in 8 m squares, so the
    weeds and the rest ask only the ones near them. `PlaceBoundary`'s walking world has the terrain too.
- **Bots drive in team rounds** (`BotSquad.SideStart`, `BotBrain.PickHuntSpot`). The squad notes where each side of a
  team round started (the middle of its players' places on the round's first tick). A hunting bot (a hunter, or any
  bot gone restless) farther than `huntTowardEnemyBeyond_m` (200 m) from the other side's start picks its next spot
  among those nearest that end of the site, not its own nearest. That's only on a big site: Thornwick Woods' gates are
  215–356 m apart, and no compound is 205 m corner to corner, so the compounds' rounds play as before. On Thornwick Woods
  it's farther than `driveBeyond_m`, so with a buggy within `driveVehicleWithin_m` (now 70 m: each gate has one that
  near) it drives the tracks there, as long as walking to it and driving takes at most `driveFavour` (1.15) times as long
  as going on foot: the tracks rarely run straight there, and a long run is what a player would drive instead. A 4 v 4 had two drives in
  each of four seeded rounds; the same round before the change had none and ran out of time.
- **Boarding round the buggy** (`BotBrain.WayToDoor`). The bots' grid doesn't know where the buggies are, and in the game
  a body can't walk through one. So a bot on the far side from the driver's door first walks along that side to beyond
  the nearer end, then across in front of it to the door's side, then to the door. Each way-point lies further out than
  the line that hands on to the next, so it never stops at one. A bot that gives up boarding (30 s, or someone else
  took it) stays on foot for 30 s, so it doesn't claim the same buggy straight back.
- **Loading** (`LoadClock` prints each part's time as one `Load:` line once the round is ready). Before, Thornwick Woods
  took 20.3 s here (Oxbarrow Works 14.7 s); now 12.5 s (11.0 s):
  - *The bots' landmarks* (eight walks over the whole grid: 3.7 s of Thornwick's 4.4 s grid) are worked out on another
    thread while the level loads. Every search waits for them before it starts, so each sees the whole table, the same
    on every run and every copy. The grid's linking pass runs in blocks on the cores.
  - *The JIT warm-up* (1.2 s) runs on a worker thread from the start of the load; the round waits for it at the end.
  - *The marking atlas* (1.7 s) paints its cells side by side on the cores; each cell has its own seed, so it's the same.
  - *The ground survey's index* above (the weeds took 20 s with the track pieces before it, 0.6 s with it).
  - *The terrain's meshes* are built from arrays with their own tangents, not the engine's generator, and the woods'
    bark (no normal map) skips tangents altogether.
- **Checks.**
  - `TerrainTests` (new): Thornwick rolls (hills, the hollow, the sunken lane, the brook lower than its banks and of
    mud, the lane dipping through the ford). It's level under the buildings and the fort's knoll. Everything placed
    stands on it, props a little into slopes at most. Sweeps of radius 0, a ball's and a wheel probe's meet it where a
    marching reference does (within 1 cm, 1.6 cm for the probe), from 400 random rays. Paint and sight find mud in the
    brook, turf in the fields, leaf litter in the woods and gravel on the lane, and the north field's rise hides a
    crouching player. The level builds the same twice. A bot walks down through the brook and over a rise. A buggy dips
    through the ford (down 1.1 m, 21° at most, at up to 12 m/s) and climbs over Blackthorn hill on the ring, and one parked
    across a slope stays put.
  - `ThornwickWoodsTests`: two hunters a side at the north and south gates take a buggy toward the other end; a bot
    boarding from a buggy's far side walks round it to the door; the grid builds in under 2.5 s (its landmarks after).
  - The smoke suite's 4 v 4 on Thornwick Woods needs at least one drive (`--min-drives=1`).

## 19. Phase 6: Pb on Android

> **Status: built (2026-11-10); what only a phone can show is listed in the [report](reports/phase-6.md).** The plan is
> [phase-6.md](phase-6.md). The game is the same on a phone: the sim, the data and every rule; what's new is how it's
> built, how it's played by touch and how it's drawn on a phone's GPU. Nothing here changes who's out.

### 19.1 The Android build (as built, M6.1)

- **The preset** (`game/export_presets.cfg`, "Android"): 64-bit ARM only (arm64-v8a), no Gradle build (Godot's
  prebuilt template), Android 7.0 (API 24) and up, target API 36. Landscape (`display/window/handheld/orientation`:
  either way round, as the phone's held), immersive full screen, and the network permission for playing with others.
  The package is `org.pbgame.pb`; its icon is `game/icon.png` (`tools/package/android/make-icon.py`: the title mark's
  splat, "Pb" stencilled on it). It keeps `art/` (the desktop presets leave it out for their packs), so the APK carries
  the art, and `ArtFiles` looks for no packs on Android. It isn't "runnable" (the editor's one-click deploy to a phone
  on USB; tick it in the editor to use that): with a runnable Android preset, every headless editor run (the import,
  each export) ends with an error as Godot's Android plugin reads an editor setting after the settings are gone, and
  CI's scripts fail on errors.
- **.NET 9 on Android.** Godot's Android export template only takes net9.0, so `game/Pb.csproj` targets net9.0 when
  `GodotTargetPlatform` is `android` and net8.0 otherwise; the desktop builds, the sim and the tests are unchanged. The
  export publishes the assemblies for android-arm64 with the Mono runtime from NuGet's runtime pack.
- **Textures** import in the phone formats too (`rendering/textures/vram_compression/import_etc2_astc`): each `.import`
  lists an ETC2/ASTC file beside its S3TC/BPTC one, and each export takes the ones its platform reads.
- **The build** (`tools/package/android-build.sh`): stamps the build (`res://build.txt`, as on Windows), puts the
  version name (the stamp) and code (CI's run number) into the preset for the export, and exports with Godot's
  release template, signed with `tools/package/android/debug.keystore`. Then it drops the runtime pack's static
  libraries (`lib/*/*.a`, 60 MB no phone loads), aligns the APK again (`zipalign -P 16`, for 16 KB memory pages),
  signs it again with the same key and checks it: the signature, arm64 alone, the network permission, the version, the
  engine, the Mono runtime, the game's three assemblies, its data, its stamp, and the textures in their phone formats.
  The APK is about 230 MB.
- **CI** ("Android build", after the smoke test, like the Windows build): .NET 8 and 9, a JDK 17, the runner's Android
  SDK, Godot's `android_release.apk` template (cached), the import, the build, and the folder (`Pb.apk`,
  `HOW-TO-INSTALL.txt`) as the **Pb-android** artifact.

### 19.2 Touch controls and menus by touch (as built, M6.2)

- **Where they live.** `game/ui/TouchControls.cs`, a canvas layer (9) over the HUD and the cards over the round, under the
  pause menu (10), built by the level (and the training ground) beside the pause menu. It follows each finger from where it
  goes down (`_Input`, ahead of the GUI) and draws itself; the player (`PlayerController`) reads the stick and the
  buttons from it each tick, as the same `InputCommand` the keys make, and the look turns the view as the fingers move
  (`PlayerController.Turn`). Nothing the sim decides changes: a touch screen is another way of making commands.
- **When they're up.** On a phone or tablet (`OS.HasFeature("mobile")`, or `--touch` on a computer) from the start; on a
  computer from its screen's first touch, and away again at a real mouse click, a key or a pad (`InputEvent`'s device
  tells a real click from one Godot made from a touch). While something else has the screen (the pause menu, a card over
  the round, the chat being typed, a bot in your slot) they hide and let go of every finger; they run while the tree is
  paused, to notice. Once you're out only the top row stays.
- **Taps as clicks, or not.** Godot turns the first finger into mouse clicks (`Input.EmulateMouseFromTouch`), which is how
  the menus and cards work by touch. While you play by touch that's turned off: made into clicks, the first finger would
  fire (the left button fires) and the level would capture the mouse. Playing by touch the mouse is never captured.
- **The layout** (presentation.jsonc `touch`, in millimetres from the screen's density, inside its safe area,
  `DisplayServer.GetDisplaySafeArea`): the stick appears where the left thumb lands in the left 45 % (a faint ring
  marks its place until then; pushed past 1.3 times its radius you sprint); dragging anywhere else on the right turns
  you (degrees a centimetre, Settings), as does dragging on FIRE while you hold it. On foot: FIRE, AIM (a tap on, a tap
  off: the view narrows to 80 % and the look slows, easing in; presentation only), JUMP, CROUCH (a tap down, a tap up),
  RELOAD (the refill) and USE, which shows only when something's in reach and says what it'll do (GET IN, GET OUT, OPEN,
  SHUT, CLIMB, CLIMB DOWN), from the same reach the HUD's prompts use. At the wheel: the stick steers (left and right only),
  GAS and BRAKE make the throttle (BRAKE held once stopped reverses, as the back key does), HANDBRAKE is the jump button
  as on the keys, FIRE fires from the wheel and GET OUT shows once you're slow enough; a passenger keeps the foot's
  buttons less JUMP and CROUCH. Along the top: pause, the scoreboard while it's held, and the chat when playing with
  others. A press shorter than a tick still reaches the sim (pressed buttons are held until the next tick takes them).
- **Settings, Controls** (`GameSettings`): touch look speed (8–90 °/cm), button size (70–140 %, their places spreading
  with them), opacity (20–100 %) and left-handed (the sides swapped). On a phone the mouse's sensitivity, the key bindings
  and the window mode aren't offered (there's none of them), and the window mode isn't applied (a phone stays full screen).
- **The interface on a phone** (`TouchUi.ScaleInterface`): drawn bigger by the screen's density, an interface pixel 0.13
  mm on the screen, but at least 480 of them in its height and never smaller than on a computer (a 6.5-inch 2400 × 1080
  phone gets about 1170 × 530). The menus fit that: narrow margins, panels no wider than the screen, the level card's two
  columns one above the other, Play with others' hosting and joining likewise, choices that wrap, the title's buttons
  beside its mark, the briefing's Start and Back first, and every card over the round in a page that scrolls. Panels let
  touches through on a phone, so a drag on one scrolls its page (Godot only scrolls a page by drag on a touch screen).
  The phone's back button (`NotificationWMGoBackRequest`, with `application/config/quit_on_go_back` off) is a screen's
  Back in the menus and leaves the game from the title; in a round it leaves the chat, steps back in the pause menu or
  opens it. HUD prompts name the touch buttons, and the gear panel moves up under the top row, out of the buttons' way.
- **Checks.** `-- --touch-demo` (on Thornwick Woods) plays a round by simulated fingers through `Input.ParseInputEvent`,
  as a phone sends them, and checks each step in the sim; `-- --menu-touch-demo` works the menus by taps and drags. Headless
  there's no screen, so acting as a phone (`--touch` and the demos) the window gets a phone's, 2400 × 1080 unless
  `--screen=WxH` says otherwise, at `--dpi`; `--safe-area=L,T,R,B` (screen pixels) makes a notch. CI runs both at three
  phone shapes.

### 19.3 The mobile preset and its benchmark (as built, M6.3)

- **The renderer.** On a phone Godot runs its Compatibility renderer (OpenGL ES 3): since M6.4 project.godot's
  `rendering_method.mobile` names it (§19.4). As built in M6.3 it was Godot's default there, the Mobile renderer on
  Vulkan, falling back to Compatibility where a phone had no Vulkan. The desktop stays on Forward+. The render scale's
  FSR upscale is never used on a phone or under Compatibility: a smaller view is scaled up plainly (bilinear).
- **The "mobile" preset** (presentation.jsonc `graphics.presets`, the cheapest, first): one shadow split
  (`shadowSplits`, new: the others keep four) at 1024 px out to 40 m; no ambient occlusion, bounced light, reflections,
  fog volumes, glow, sunbeams, dust or window lights; a quarter of the weeds out to 18 m; nothing lying on the ground and
  no old paint; the level's woods drawn to 60 % of their ranges (`viewScale`, new: `Woods.ViewScale` scales the stands'
  visibility ranges) and every mesh's detail dropped sooner (`lodThreshold_px`, new: Godot's mesh LOD threshold, 4 px
  rather than 1); and no 3D scene behind the main menu (`menuBackdrop`, new), which would keep the GPU busy in the menus.
- **A phone's starting settings** (`GameSettings.DefaultsFrom` on `OS.HasFeature("mobile")`): the mobile preset
  (`defaultPresetMobile`), the 3D view at the screen's own resolution (`renderScaleMobile`: 75 % as built in M6.3, 100 %
  since M6.4), and a 30 fps cap (`frameCapMobile`): steady rather than swinging between 60 and 30, and cooler. Settings,
  Video changes any of them; saved choices are kept.
- **`--mobile-bench`** (`game/core/MobileBench.cs`) rides on a run on Thornwick Woods (the vehicle demo's drive, or a 4 v 4
  team round with bots fighting and driving) with the mobile preset and its render scale, and as the run quits prints what
  it measured and fails it past `graphics.mobileBudget`. Drawn (since M6.4 the Compatibility renderer, as on a phone, on
  Mesa's software OpenGL ES in CI, with occlusion culling off as a phone has it; the Mobile renderer on lavapipe before)
  it counts each frame's draw calls and triangles, shadows included: what a phone's GPU is asked to draw, the same on any
  GPU. Headless it times
  the game's own work for a frame at 30 fps, between two `BenchClock` nodes that process first and last of the whole scene
  in each pass (scripts, the sim's ticks, animation); drawn in software, Godot's own process time takes in the wait for
  the frame, so it's timed where nothing's drawn. `CleanExit.BeforeQuit` lets it report and fail the run as it quits.
  `--bench-hide=NAME,...` hides nodes by name, to see what they cost.
- **The budget** (95th percentile of the frames; the game's work on average): 850 draw calls, 750,000 triangles, 6 ms
  (700 draw calls in M6.3, on the Mobile renderer). As set in M6.3, on the Mobile renderer: the drive drew about 550 draw
  calls and 625,000 triangles at the 95th percentile (400 and 425,000 typically), the round 545 and 620,000 (300 and
  495,000), and the game's work was 3.1 and 3.4 ms a frame; the desktop's Medium preset on Forward+ drew 1,040 and
  1,240,000 on the same drive. Without the woods the drive drew about 130,000 fewer triangles and much the same draw
  calls: the rest is the ground, the weeds, the characters, the buggies and the dressing. On the Compatibility renderer
  (M6.4) the same frames take about 40 % more draw calls: the drive 751 at the 95th percentile (506 typically) and the
  round 741 (417), with much the same triangles (634,000 and 615,000). The ground is the biggest single part of that
  (without it the drive drew about 120 fewer).
- **CI** ("Mobile benchmark"): xvfb and Mesa's software OpenGL ES (llvmpipe; lavapipe's Vulkan in M6.3), then
  `tools/ci/mobile-bench.sh`: each scenario drawn at 5 fps (`--fast`: the sim's ticks run on regardless) and timed
  headless at 30 fps.

### 19.4 The grey screen on a phone (as built, M6.4)

Tim's first install (M6.3's APK) stayed grey after Start, the desktop's CONTROLS help up and never fading.

- **The cause.** Android's .NET runtime is Mono, not .NET's CoreCLR, and Mono's collector has one latency mode: setting
  `GCSettings.LatencyMode` to any other throws `PlatformNotSupportedException` (Android's `System.Private.CoreLib`,
  decompiled, says so). The level set it (sustained low latency, Phase 5's hitch fix) early in `_Ready`, before it built
  the world, the camera or the HUD, so the throw left a grey view with the HUD's first frame over it. The help fades in
  the HUD's `_Process`, which waits for the HUD's `Initialize`, so it never faded. The tree wasn't paused.
- **The fix.** `game/core/GcModes.cs` is the one place that sets the collector's modes, and leaves them alone where the
  runtime can't change them (Mono). A sim test (`AndroidRuntimeTests`) fails if any other file in `game/`, `src/` or
  `tools/` sets the latency or large-object compaction mode, or starts a no-GC region or full-GC notifications.
  `JitWarmup` skips a type or a method the runtime won't load or compile ahead of a call, instead of throwing.
- **No more silent grey.** `LevelMain._Ready` runs the level's setup in a try. If anything throws, the HUD says what
  (`Hud.ShowFatal`: the exception's type and message), the log has the whole report (`GD.PushError`), the touch controls
  go, the tree is unpaused, and a tap, a click, a key or the back button goes back to the menu; headless (CI) the run
  fails. A data file's error takes the same path. `BeginRound` unpauses the tree as the round goes live.
- **The renderer** (§19.3): project.godot's `.mobile` overrides draw a phone with the Compatibility renderer (OpenGL ES
  3), without MSAA or occlusion culling, and with a 1024 px sun shadow atlas; the desktop keeps Forward+, MSAA, occlusion
  culling and its 4096 px atlas. Under Compatibility:
  - **Instance uniforms** live in a small buffer (4,096 items under Mesa; a phone may have fewer), and Thornwick Woods'
    weathered walls and props overflowed it (231 errors as the level loaded). There
    `weathered.gdshaderinc` reads `local_pattern` and `local_origin` from the material instead (the shader tests
    `CURRENT_RENDERER == RENDERER_COMPATIBILITY`), and `DoorViews` gives each door leaf's surfaces their own copy of the
    material.
  - **Blending** is in the sRGB output, where Forward+ blends in linear light, so the overlays that multiply what's under
    them (contact shadows, cracks, footprints, wet prints) came out darker: they're lifted there (`pow(ALBEDO, 0.56)`),
    and a contact shadow leaves the floor as light as on Forward+.
  - **Glow** is off: it turned the ground's overlays black.
  - **The render scale** scales up plainly (bilinear), never with FSR (on a phone, under any renderer), and a phone
    starts at 100 %.
- **The log line.** `RenderInfo.Line`: `RENDER: <method> renderer (<driver>) on <GPU> by <vendor> (<API version>); 3D at
  <scale> % (FSR 1.0 | FSR 2 | bilinear), MSAA <off | 2x | 4x>; window W × H, interface × F; <OS> <version>, <model>`, as
  the menu starts (after the .NET runtime's line, which now names the runtime too), as each level starts (with the
  preset) and on the training ground; headless (CI, a dedicated server) it says `RENDER: none, headless`, as nothing's
  drawn. On a phone, `adb logcat -s godot` shows it.
- **The help** (`Hud.HelpText`, the keyboard's and mouse's controls) isn't shown on a phone (`TouchUi.Phone`).
- **Checked without a phone** on Mesa's OpenGL ES 3.2 (llvmpipe) under xvfb, `--rendering-method gl_compatibility
  --rendering-driver opengl3_es`: the cold store, Thornwick Woods and Oxbarrow Works drawn with the mobile preset and the
  touch controls, the duel and splat demos, and the benchmark (§19.3).

## 20. Phase 7: a cleaner phone screen, a third-person camera, and steady improvements

> **Status: in progress (started 2026-11-30).** The plan is [phase-7.md](phase-7.md); each part is its own pull request,
> stacked on Phase 6's, and gains its "as built" notes here as it lands. Nothing here changes who's out: the touch
> layouts are another way of making the same commands, and the HUD is presentation.

### 20.1 The phone screen (as built, M7.1)

Tim's complaint from his phone: too many controls, and they take over the screen.

- **Layouts** (`presentation.jsonc` → `touch.layouts`, `TouchLayoutDef`; `GameSettings.TouchLayout`, Settings,
  Controls). `TouchControls` builds its buttons from the layout in use and rebuilds them when the setting changes (in the
  pause menu, mid-round). A layout is its buttons on foot, at the wheel, along the top and behind MORE, and how they
  behave:
  - `stickRing`: whether a ring shows where the stick waits. Without it the stick is drawn only under a thumb.
  - `stickDrives`: at the wheel `TouchControls.Move` is the stick as it is (x the wheel, y the pedal), where Classic
    makes y from GAS less BRAKE. The command is the same `Move` the keys make, so the sim's driving is untouched.
  - `opacityScale` and `fade`: every button's alpha is the settings' opacity × the layout's scale × `Fade(spot)`. Each
    button remembers when it was last touched or came up (`Spot.Woke`, on the controls' own clock, which runs while the
    tree is paused); past `after_s` it eases over `over_s` to `to`. Held, or on (AIM, STAND, an open MORE), it's solid.
    Coming back from a menu or a card wakes them all.
  - `reloadWhenLow`: RELOAD is up only while `Loader < hud.lowPaint × Capacity` with paint in a pod and no refill under
    way. The HUD tells the controls where it draws the ammo readout (`TouchControls.AmmoRect` ← `Hud.AmmoRect`); a finger
    landing there (a little beyond it: fingers are blunt) asks for a refill, whatever the count.
  - `crouchSwipe_mm`: with a swipe, JUMP isn't held into the command. A finger on it drawn down that far sets the
    crouch toggle; drawn up, or lifted without a swipe, it stands you if you're down and otherwise sends one tick of
    `Jump`. The sim already makes a crouch pressed while sprinting a slide, and a slide ends crouched, so the toggle is
    cleared only as a sprint *begins* (the stick crossing its ring), not all the while it's past it: a slide leaves you
    down until you stand. (Phase 6 cleared it continuously, so CROUCH tapped at a sprint did nothing; Classic slides
    now too, as the keys do.)
  - `more`: the top row's MORE toggles a group placed like the top row; it shuts at a second tap or `moreClose_s` after
    its last touch (not while one of its buttons is held: the scores).
  - `compactHud`: below.
- **Tap to fire and auto-fire** (`touch.tapFire`, `touch.autoFire`; `GameSettings.TouchTapFire`, `TouchAutoFire`, both
  off). A looking finger lifted within `within_s`, having moved less than `slop_mm`, adds one tick of `Fire`.
  Auto-fire asks, each tick, whether the view ray (the camera's yaw and pitch from the sim's eye) meets an opponent
  still in before it meets the level, within `range_m` (`HitReceivers.SweepSphere` against `CollisionWorld.SweepSphere`,
  the same two sweeps `SolveShot` aims by), and while it does, holds `Fire` for the first half of each `1 / pulls_hz`: pulls
  with edges, as the marker's semi-automatic needs. Both only make commands, so the marker's rate cap, loader and air,
  and a server's checks, stand as they are.
- **The compact HUD** (`Hud.TouchLayout(TouchControls.HudPlace?)`). The controls say where the gear readout goes and
  whether the HUD is compact; the HUD lays itself out again when that, or its own scale, changes.
  - `GearPanel.Compact`: one strip (190 × 34 interface pixels): the loader's bowl and count (amber below the low mark,
    red when empty, a thin bar under it while you refill), a tube for each pod, the air as a bar with its regulator and
    low marks. Its middle is level with the top row's buttons, just right of the last of them.
  - `TopBar.Compact`: the clock and the icons at 68 %, 4 px from the top edge (`TopBar.Bottom` says where it ends).
  - The kill feed, the objective's line and the connection warning sit under that; the subtitles are 560 px wide and
    lower, the toast and the warning lower still, all between the thumbs.
  - Prompts: in the compact HUD the button that comes up says what it'll do, so the lines for a door, a ladder and a
    buggy's door are left out, and in a buggy only the speed and gear are shown. "sprinting (can't fire)" is left out too.
  - The developer's read-out (`Hud.ShowPerf`) starts off on a phone (`TouchUi.Phone`): a real round drew it over the
    top corner there, with no F4 to put it away. `GameSettings.ShowFps` (Settings, Video) draws the frame rate alone,
    small, in the top right corner.
- **The hint.** `LevelMain.TouchHint`: as a real round goes live by touch, the layout's `hint` is shown under the top
  bar for `touch.hint_s`, for the first `touch.hintRounds` rounds (`GameSettings.TouchHintsSeen`).
- **Settings saved before the layouts** load with `TouchLayout` empty, which `Clamp` makes the first of
  `SettingsDefaults.TouchLayouts` (the data's `touch.layout`): a phone that saved Phase 6's settings starts on Minimal.
- **Checks.** `-- --touch-demo` plays the layout in use (`--touch-layout=ID` for another): for Minimal, that only FIRE,
  AIM, JUMP, pause and MORE are up and no stick is drawn; JUMP's tap, swipe, STAND and the slide; the ammo readout's tap
  and RELOAD coming up low, solid; driving on the stick while the other finger fires; the fade's amount and its waking;
  MORE's buttons, its shutting by tap and by itself; tap to fire and auto-fire, each off until it's turned on. For
  Classic, Phase 6's steps. `--touch-shots=DIR` saves the screen at each step, at the window's own size (Movie Maker
  films at the project's 1600 × 900, whatever the window). CI runs Minimal at three phone shapes and Classic at one;
  `SettingsTests` covers the new settings and a Phase 6 file.

### 20.2 The third-person camera (as built, M7.2)

A second view, behind you and over the marker's shoulder, with your own body drawn. It's presentation and a choice of
aim: nothing under `src/` changes, an `InputCommand` is what it was, and the sim still knows nothing of cameras.

- **The view** (`presentation.jsonc` → `thirdPerson`, `ThirdPersonDef`; `GameSettings.ThirdPerson`, off at first).
  `PlayerController.ThirdPerson` follows the setting; `_third` eases 0…1 over `blend_s`, and the camera rides out of the
  head (and back) along the line it will sit on. Changed by the `camera_view` action (H; `input.jsonc`), touch's VIEW
  (`TouchControls.View`), Settings, Gameplay, View, or `--third-person` / `--first-person` for one run. The key and the
  button save the setting, except in scripted runs.
- **Where the camera sits** (`PlayerController.PlaceCamera`, each drawn frame).
  - A **pivot** follows your eyes' interpolated place with the time constant `follow_s` (rigidly past 3 m, a
    teleport), so steps, the crouch and stairs don't jolt it. The camera's turn is the look's at once: no lag in aiming.
  - Its **place** is the pivot plus an offset in the look's frame (yaw and pitch, no roll): `back_m` behind, `side_m`
    to the marker's side (× `PlayerState.Shoulder`, interpolated between ticks, so it crosses with a shoulder swap),
    `up_m` above; eased to the `aim…` three while you aim (`_aim`, the ease AIM already had).
  - **In a vehicle** the pivot is over the drawn vehicle's middle at its seats' eye height, and the offset is
    `vehicleBack_m` behind and `vehicleUp_m` above (`vehicleAimBack_m` aiming), with no side. The seat's sway and shake
    stay with the head and so drop out as the view goes over. As you get in, the look's pitch is brought down to
    `vehicleLook_deg` if it's higher. The look turns with the vehicle as it does from the seat, and the view widens with
    speed the same way. The HUD's line under the crosshair (the speed and gear) would be drawn over the buggy, so from
    behind it goes up under the top bar's lines (`Hud.ChaseView`).
  - **Never through the level.** A ball of `radius_m` is swept (`CollisionWorld.SweepSphere`, the world the paint and
    the bots meet) along the camera's way out, in two stretches: from your head (riding, from over the vehicle) out to
    the side and up, then straight back from there to the place. The camera stops where the ball stops, pulled in at
    once and let back out at `release_mps` (each stretch its own share, `_beside` and `_back`). With your back to a
    wall it's therefore *beside* your head, the view ahead clear; one straight line from the head to the place would
    bring it in behind your head, which then fills the middle of the view (it did, in the first build of this). A third
    sweep, straight from the head to where that leaves it (`_direct`), keeps the level from ever being between your
    head and the camera: round the end of a thin wall the two stretches can reach where no line from your head does.
    On foot the sweeps count doors and vehicles too; riding, they leave the dynamic colliders out (your own buggy's).
    The way starts at your head, not at the pivot, which trails you and could be in the wall you've just passed.
    `PlayerController.ViewFrom` and `CameraDistance` say where it starts and how far out the camera is.
- **Your body.** The `CharacterVisual` every player already has for their shadow (`PlayerController.Body`; the
  character from the roster, or alone `GameSettings.PlayerLook`, Settings, Gameplay, Character, or `--look=N`), in your
  side's colour, with the marker's model in its hands. First person keeps it `ShadowOnly`; third person draws it whole
  once the view is over half out and the camera is further than `hideWithin_m` from your eyes (`ShowBody`, which writes
  only when what it wants changes, so a demo that films you from outside keeps you drawn, and never once you're out,
  when the level draws you for the spectator's camera). Without the art the body is its hitbox boxes
  (`CharacterVisual.Hidden` keeps them out of first person, where there was no body before). The first-person marker
  isn't drawn (`ViewModel.ThirdPerson`), and a ball's drawn start is the body's muzzle, where the sim has it
  (`VisualMuzzlePosition`). Walking, running, crouching, leaning, sliding, the refill from a pod, a ladder and a
  buggy's seat are the body's own animation, as for everyone else's.
- **Characters aren't metal** (`CharacterModel.Dress`). `opponent_a.glb` has no `metallicFactor` and no
  metallic-roughness map, which glTF reads as fully metallic: no diffuse colour, only reflections. Outdoors the sky's
  reflection passed for cloth; inside an area's interior probe (`LevelBuilder.BuildAmbientProbes`) there's little to reflect and the character was
  drawn (0, 0, 0). It had been so for every bot with that model since the art went in; your own body in third person
  made it plain. A surface with metal and no metallic map is given `Metallic = 0`, on the model's own material, which
  every copy of the model shares. The third-person demo, with the art on, fails if your body has such a surface.
- **A gaiter on the neck** (`CharacterModel.AddGaiter`). The generated neck is a pale strip between the mask and the
  collar, and it is widest just under the mask. The three models don't share a size (about 8 to 11 cm from the bone
  at that height), and two of them don't skin that strip to the neck bone, so a ring fitted by bone weight sits inside
  the wider necks. The gaiter is measured from the mesh around the top of the neck, centred on the bone, and drawn a
  little outside it (`gaiterGap_m`; `gaiterRadius_m` where the mesh can't be measured). One mesh a character, and it
  casts no shadow of its own. The third-person demo, with the art on, fails if your body has no gaiter.
- **Where the shot goes** (`PlayerController.Aim`, each tick; the geometry is `ThirdPersonAim`, engine-free and tested).
  The sim fires from the muzzle toward what the *eyes'* line meets (`SolveShot`). So in third person:
  1. The **point under the crosshair** is found along the camera's line, from level with your eyes on
     (`ThirdPersonAim.LineStart`: nothing between the camera and you counts), against the level
     (`CollisionWorld.SweepSphere`) and the other players (`HitReceivers.SweepSphere`), out to `shot.maxAimDistance`;
     with nothing there, the point at the marker's convergence distance.
  2. The **command's yaw and pitch** are the direction from your eyes to that point (`ThirdPersonAim.Toward`), held
     within `aimMost_deg` of the camera's line (a point almost beside you would turn you side on). The eyes' line then
     meets the same point, the sim aims the muzzle at it, and the ball goes there (less its drop, as ever).
  3. **Moving stays by the camera**: the stick's push is turned by the camera's heading less the aim's
     (`ThirdPersonAim.MoveByCamera`), so forward is away from the camera whatever the aim does. Not in a vehicle or on
     a ladder.
  `PlayerController.AimYaw` / `AimPitch` are that aim; the touch controls' door and auto-fire rays use them.
- **Cover in the marker's way** (`PlayerController.MarkShot`, `Hud.ShotMark`, `CrosshairControl.MarkShot`). The
  camera, above and beside you, sees over and round cover the marker is still behind. The rule stays paintball's: the
  ball breaks on what's in its way. Each frame the game asks the sim's own `SolveShot` where the muzzle is and what it
  aims at, and sweeps that line; where it stops more than `blockedBeyond_m` from the crosshair's point, within
  `blockedWithin_m` of the muzzle, a crossed ring (`blockedColor`) is drawn there. Further off, the ball's drop decides,
  as in first person.
- **Aiming** (`PlayerController.Aiming`). AIM was touch's alone. A computer has it now: the `aim` action (the right
  mouse button, a pad's left trigger), held, not at a sprint. Either way it narrows the view and slows the look as
  `touch.aim` says; in third person the camera comes in.
- **Touch.** VIEW and SWAP are buttons a layout places (`TouchDef.TopIds`, `MoreIds`): behind MORE in Minimal, VIEW in
  the top row in Classic. SWAP taps `InputButtons.SwapShoulder`, which the keys and a pad had and touch didn't.
- **With others.** A joined copy sends the same commands; prediction replays them as before; the server decides hits.
  What others see of you is what they saw.
- **Checks.**
  - `-- --third-person-demo` (`ThirdPersonDemo`): a scripted hand at the controls (`PlayerController.Script`, whose
    commands are made as yours are, through the crosshair; an `AutoPilot`'s are taken as they come). The camera out by
    the data's distances; walking away from the camera to within 8° of its heading; a sprint; a crouch bringing the
    camera down; AIM bringing it in and narrowing the view; a ball from each shoulder breaking within the marker's
    spread of the crosshair's point less its drop; a shoulder swap crossing the camera; a refill, with the body drawn;
    your back to a wall (the camera short of it and beside your head, your head well off the middle of the view, your
    body not drawn if the camera's inside it); stepping away (it eases back out); cover the camera sees past (the mark
    up and on the screen, the ball breaking within 0.6 m of it and well short of the crosshair's point); on a level with
    vehicles, in at a buggy's door, the chase camera behind and above it with the speed's line up out of its way, a
    drive, a shot from the wheel, out again; and back to first person. Every frame it sweeps from `ViewFrom` to the
    camera: a frame with the level in between fails the run.
    `--demo-shots=DIR` saves the screen at each step (`StepShots`, which `--touch-shots` uses too).
  - `-- --touch-demo` taps SWAP and VIEW in both layouts, from either view (`--third-person` starts it in third).
  - `ThirdPersonTests` (the aim's geometry: the eyes' line meets the crosshair's point from either shoulder; the clamp;
    moving by the camera) and `SettingsTests` (the view starts first person and is kept).
  - CI: the demo on Thornwick Woods without the art and in the Cold Store with it, the touch demo started in third
    person, and a bot match with the art in third person (a round's worth of the camera and your body, with a bot's
    hands on the controls).

### 20.3 Capture the flag's and VIP escort's briefings (as built, M7.3)

`RoundScreens.Goal(mode, objective, you, nameOf)` writes the goal for all four objectives; it had only retrieve's and
hold's, and capture the flag and VIP escort fell into hold's (`objective.Room!`, null for them), which threw as the
briefing was built: a person's flag or escort round never started (Phase 5 to M7.1). Capture the flag's lines come from
`FlagRules` (what sends a flag home, whether yours must be home to capture); VIP escort's depend on `you`: on the
attackers' side (the VIP's name through `nameOf`, the ways out from `ObjectiveState.CountingExits`), the VIP yourself, or
defending. `LevelMain` builds the card in a bot match too and frees it unseen, so every mode and objective CI plays
proves its card.

### 20.4 A held FIRE keeps firing by touch (as built, M7.4)

`TouchControls.TakeButtons`: while a finger is on FIRE and `GameSettings.TouchHoldFire` is on (it is at first, and for
settings saved before the choice), the command's `Fire` is held for the first half of each `1 / touch.holdFire.pulls_hz`
and let go for the second, timed from the finger's landing in the sim's own time (`Finger.Held`, a tick's length a
call), so the first pull is the touch itself and a quick tap is still one ball. The sim sees a trigger pulled seven
times a second: in semi-automatic that's seven balls a second, under the marker's cap of 10.5; in ramping mode it's
above the 5 a second that ramping needs. Nothing else changes: the loader, the air, the cap, a refill or a sprint
blocking the shot, and a server's checks all see ordinary pulls. Off, a held FIRE is one pull, as it was (and as a held
mouse button is). The touch demo holds FIRE for a second and counts the balls (most of the pulls, no more than them),
then turns the setting off and counts one.

### 20.5 Aim help by touch (as built, M7.5)

`TouchControls.Look` scales a drag by `AimHelp()`: `touch.aimHelp.lookScale` while a ball of `radius_m` swept along
your aim (`PlayerController.AimYaw` / `AimPitch`, from your eyes, out to `range_m`) first meets an opponent still in
(`HitReceivers.SweepSphere`, the sweep paint is tested by, with a wider ball) and nothing of the level lies between your
eyes and where it met them; otherwise 1. It multiplies with AIM's own slowing. That's all it does: the look is slower
to leave a target, and nothing turns it toward one; the command's aim and the ball are as you left them, so a server
sees nothing but a steadier hand. `GameSettings.TouchAimHelp`, on at first and for settings saved before it; a mouse
and a pad's stick are untouched. The touch demo makes the same half-millimetre drag with the crosshair on an opponent
(it must turn the data's share of the full amount, within 12 %), off them (all of it) and on them with the setting off
(all of it).

### 20.6 The automatic render scale (as built, M7.6)

- **`RenderScaleGovernor`** (`game/core`, plain C#, tested by `dotnet test`): fed each drawn frame's real length and
  the length a frame should have, it holds the scale to draw the 3D view at. The frame's length is smoothed over
  `smooth_s`; a stall counts as four frames at most. Over `slow` × the target for `dropAfter_s`: a `step` down, to
  `least` at the lowest. At `fine` × the target or under for `raiseAfter_s`: a step up, to the player's own render
  scale at most. Between the two, nothing. Each change starts the measuring afresh.
- **Going down has to pay.** At `least`, still slow, and with frames less than `gain` shorter than they were when it
  first gave ground from the player's scale, the size of the picture isn't what's slow (a phone held back by its
  processor): the scale goes back to the player's and is left there for `raiseAfterMost_s`. It's judged only at the
  bottom, because with v-sync frames come in whole refreshes: one step may shorten nothing where three bring a frame
  back under a refresh.
- **Going up is a try.** Held at a frame cap, frames are the cap's length with or without room to spare, so there's
  no measuring the room (the Compatibility renderer has no dependable GPU timer on a phone either). A step up that turns
  slow before it has stood as long as the wait it took multiplies the next wait by `raiseBackoff`, to
  `raiseAfterMost_s`: a phone that holds 30 at 90 % and not at 100 % spends two seconds trying 100 % after 20 s, 40 s,
  80 s, 160 s and then every five minutes. A try that holds puts the wait back.
- **`AutoRenderScale`** (a node `LevelMain.ApplyGraphics` keeps while the setting is on) times frames with
  `Time.GetTicksUsec` (a fixed frame rate or a film makes `delta` up), takes the target from `Engine.MaxFps` or else
  the screen's refresh rate, and sets `Viewport.Scaling3DScale` through `Atmosphere.ApplyRenderScale` (bilinear on a
  phone, as a chosen scale is). It rests while the tree is paused and for `settle_s` after a place loads, and prints a
  `RENDER:` line at each change. The 2D (the HUD, the touch controls, the menus) isn't scaled.
- **`GameSettings.AutoRenderScale`** is null until chosen and then takes the device's default
  (`graphics.autoScaleMobile` on a phone, off on a computer), so a phone that saved its settings before gets it. Scripted
  runs (the demos, CI, the pictures, the mobile bench) draw at the scale they're given unless `--auto-scale` asks.

### 20.7 One build at a time on the test-build release (as built, M7.7)

CI's Windows job ends by publishing its build as the rolling test-build release, replacing each file (GitHub does that
by taking the old one down and adding the new). Two runs doing it at once fail each other: one's add meets the
other's and is refused ("HTTP 422: Validation Failed"), which failed the Windows job of two pull requests opened a
minute apart in this phase; and had neither been refused, the release could have ended with one build's files under
the other's manifest, which `Play.bat` and the servers' updaters would then fetch and reject by their SHA-256s.
`tools/ci/publish-test-build.sh` (the workflow's lines, moved into a script) takes a lock first: a file,
`publishing.lock`, uploaded without replacing, which succeeds only if it isn't there. A run that finds it waits ten
seconds and looks again; a lock a quarter of an hour old was left by a run that died and is taken down; after twenty
minutes of looking the run fails rather than hang. The lock comes down as the script ends, however it ends.
`tools/ci/publish-test-build-test.sh` runs the script against a stand-in for `gh` (a folder for the release, refusing
an upload whose file is there): three builds at once, twenty times, all succeed and leave one build's files, whole;
a dead run's lock is taken down; a lock held throughout fails the run and leaves the release alone. `--old` runs the
lines as they were: two builds at once failed or left a mixed release twenty times in twenty. CI's first job runs it.

### 20.8 What a preset doesn't show isn't built (as built, M7.8)

A place's dressing was all built as it loaded and then shown or hidden by the graphics preset
(`LevelMain.ApplyGraphics`). The mobile preset and Low show neither the things lying on the ground and the floors
(`GroundDetail`, `FloorDebris`, with the puddles' ripples and `RoofDrips` that go with them) nor the old paint
(`OldPaint`): 0.7 to 1.1 s of a place's 7 to 10 s on the machine these were measured on, built to be hidden. Now each
is built as the place loads only if the preset shows it. `LevelMain.DressWhatsShown`, called by `ApplyGraphics`, builds
what's missing when a preset that shows it is picked later (Settings, or F12): the same builders, with the place's
doors left out of the collision queries as they are during loading; the puddles join `PuddleRipples` by `AddWater`. It
gives the same dressing as loading with that preset does (the builders are seeded by the place). Under a preset that
doesn't draw the puddles, they're no longer there for the ripples, the footprints and the splash sounds either, which
is as it should be: before, an unseen puddle splashed. `--preset-then=NAME` picks a preset two seconds into a run and
fails it if what that preset shows wasn't built; CI's smoke suite runs a round from mobile to Medium.

### 20.9 A phone's buzz (as built, M7.9)

`Haptics` (`game/core`): `Hit` as the hit's moment starts (`LevelMain.StartSpectating`: a ball has put you out) and
`Landed` as the HUD records your ball putting an opponent out (`Hud.Landed`, raised with or without hit markers
shown). Each is a length and a strength from `presentation.jsonc` → `touch.haptics`, passed to
`Input.VibrateHandheld` on a phone or tablet (`OS.HasFeature("mobile")`) while `GameSettings.Vibration` is on (it is at
first; Settings, Controls). Requests are counted whatever the device, and the duel demo, which puts an opponent out
and is then put out itself, fails unless there was exactly one of each. Nothing buzzes for a shot fired: at seven a
second it would be a drone. The Android export asks for the VIBRATE permission (`export_presets.cfg`; an ordinary
permission, no prompt), and `tools/package/android-build.sh` fails the build if the APK lacks it.

### 20.10 The fire mode by touch (as built, M7.10)

A button id `mode` (`TouchDef.ButtonIds`, `TopIds`, `MoreIds`; a layout must place it once: behind MORE in Minimal, a
small button among Classic's). A tap adds one tick of `InputButtons.ToggleFireMode`, which the sim takes as B's
press; the button's label is the marker's own mode (`SEMI` or `RAMP`, `TouchControls.ModeLabel`), lit while ramping.
The compact gear strip, which had no room for the panel's mode line, draws a small `RAMP` under the air while the mode
is ramping (`RAMP ››` while the marker is at its full rate). With M7.4's held FIRE the mode now matters by touch: the
pulls come at 7 a second, over the 5 that ramping needs, so after `ramping.afterShots` of them the marker fires at its
cap. The touch demo taps MODE, holds FIRE for 1.6 s and counts more balls than pulls (16 for 11), then taps it back.

### 20.11 The loading bar: a place built a part at a time (as built, M7.11)

A place was built in one go inside `LevelMain._Ready`: seven to ten seconds on a computer, more on a phone, with the
screen standing still on whatever was drawn last (the menu's card saying what was loading, or the round just ended).
Now `LevelMain.Setup` is an `async` method that builds it in eight parts (`LoadPart`: the data, the bots' grid, the
world in three (`LevelBuilder.BuildInParts`, an iterator over what `Build` does), the dressing in two (four before
§20.12 took its painting off this thread), and everyone and everything else), and before each part awaits the tree's
next frame (`NextPart`), so a frame is drawn with the
loading card's bar moved on and the part's name under it. The bar shows what's done: each part has a rough share of the
whole (`LoadParts`, measured on every place), and the card goes when the last part is built, without a frame at 100 %.

What keeps a round the same as when it was built in one go:

- **The tree is paused and the 3D pass is off** (`Viewport.Disable3D`) from the first line of `Setup` to the start of
  the last part. Nothing in the level processes, takes input or steps physics part-built (pausing leaves every body in
  the physics space, in the order it was added: a seeded round plays out tick for tick as before, which
  `--seed` runs were compared for), and nothing of the place is drawn behind the card (drawing it there cost four times
  the frames' time on software OpenGL). The HUD is hidden until it's set up.
- **The last part runs in one frame** after `EndBuilding` has unpaused the tree, turned the 3D pass on and taken the
  card down: the light, the characters, the HUD, the sounds, the driver's wiring, the network's, whatever plays the
  round (you, a bot, a demo), `_ready` and the round's start to the lobby, in the order they always had, before
  anything is drawn or ticked. The characters belong to it: made a frame sooner, while the tree was paused, each was
  posed once before its hands knew where the marker was. Nobody saw that frame, but the hands then jumped 30 cm to
  the marker as far as the pose checks could tell (`--max-pop`, the gait check), which failed on it.
- **And it begins at a physics step** (`SceneTree.physics_frame`), the second after the card's last frame, where the
  other parts begin as a frame's processing starts (`process_frame`). What follows it is then what followed `_Ready`
  when a level was the first thing the game did: the sim's first ticks, then everything's first `_Process`, in the same
  frame. Begun as a frame's processing starts, the level had one `_Process` ahead of the sim's first tick, and every
  pose was a frame out against the sim for the rest of the round; begun at a frame's end, the characters were posed
  once in a frame of their own. The second step, because the engine's clock is still settling in a game's first
  frames and gave such a level one tick fewer than a frame's worth before its first frame (three at 30 fps, seven at
  15): that set which ticks each frame shows for the whole round, and the pose checks' limits were measured on rounds
  begun so. One of them (the gait check at 30 fps, going into the crouched walk: 3.99 cm against 4.0) has no room for
  another phase: CI failed on it by 0.02 cm with the round begun a tick later. Begun at the second step, a frame's
  ticks fall as they did, at 120, 30 and 15 fps.
- **The network isn't polled meanwhile:** `NetSession.InRound` is set as `Setup` starts (it was set when the round was
  wired, which the blocked frame reached before the session's next `_Process`).
- **Leaving part-built** (the window shut, an error): `Fail` and `_ExitTree` call `EndBuilding`, so the tree isn't
  left paused nor the next scene undrawn; a part's `await` that comes back to a freed level stops there.

`LoadingCard` (a `CanvasLayer` over everything, `Always` processed) is the card: the place's picture (the menu's
`PlaceStills`), its name, the round in a line, the bar and the part's name. The menu's `Load` puts one up and leaves
what it says in `LoadingCard.Next`; the level takes that for its own card's first frame, so the one is taken for the
other, and once it has read the round says it itself (`--menu-play` fails a run where the two differ). A round started
again (`Restart`: the pause menu, the summary's retry, F5) passes its own on. Started from the command line or with
others the card has no words until the data is read.

`LoadClock` leaves the frames out of each part's time (`Wait`, `Resume`) and counts them: the `Load:` line ends
"N ms in all and M ms for the 8 frames drawn between its parts". `--load-shots=DIR` saves the screen as each part
begins. `--menu-play` on the main scene presses the level list's Start as a click would, so a scripted run (CI's
`menu-play`, with `--bot-match`) goes the way a person does: the menu's choice, its card, the level's.

The menu's 3D backdrop (`MenuBackdrop`) stops building when a round starts loading, and frees the sky, sun and
builder it had made and not yet added: started within the backdrop's first frames, a round used to leave them behind
(Godot reported them at exit).

### 20.12 The dressing's pictures painted ahead, on other cores (as built, M7.12)

A place's worn markings, creepers, damp, graffiti, old paint, stains, debris and the things on its walls are cards cut
from pictures painted in code (`MarkingPainter`, `CreeperPainter`, `DampPainter` and the rest), seeded so they're the
same every time and kept once painted. Painting them was 2.5 to 3.5 s of the first place's 8 to 10 s, on the main
thread in the middle of the dressing. A painter only does arithmetic on its own arrays and its seed: nothing of the
engine's until the texture is made. So each painter now returns `Pixels` (size, format, bytes), and
`Pixels.ToTexture` makes the image, its mipmaps and the texture on the main thread.

`PaintAhead` runs them early. As soon as a level knows which place and preset it is (the end of its data part), it
begins each picture its dressing will want (`Creepers.PaintEarly(level)` and the like, in the dressing's order; nothing
for one already kept), and each builder takes its picture when it comes to it (`PaintAhead.Take(key, paint)`), giving
the same painter and seed to paint it in place if nobody began it (the menu's backdrop, the training ground, a preset
picked later). By then the main thread has read the level, mapped it for the bots and built the world, and the
pictures are done.

- **Only so many at once.** They run on `PaintAhead`'s own queue (a `TaskScheduler`): `Cores` at a time, all the
  machine's but two (the main thread's, and one for the methods compiled and the sounds made meanwhile), at least one
  and at most four, first begun first. The markings paint their 64 cells side by side; ahead, their loop takes its
  turns in the same queue (`PaintAhead.Parts`). Painted all at once on four cores, the pictures crowded the main thread
  and half of what the dressing saved was lost on the bots' grid, which took three times as long.
- **Whoever asks for a picture that isn't done paints too.** Waiting for one that hasn't started runs it on the asking
  thread (the scheduler lets a waiter take a task out of the queue), and while another core is on the one asked for,
  the asker paints whatever is waiting behind it. With one painting core (a two-core phone, or `--paint-cores=1`) the
  main thread ends up painting about half of them itself, which is still a second better than all of them.
- **The same pictures.** `--paint-check` paints every picture taken from another core again in place, once the dressing
  is done, and compares the two byte for byte; an error if any differs. CI's smoke suite runs it on Thornwick Woods at
  High (all ten pictures) and again with one painting core. What keeps them the same is that a painter has no state but
  its own.
- What's begun and never asked for (a place with no creepers) is dropped when the dressing ends: if its turn hasn't
  come, it never does.

The dressing's log line says what was painted where: how many pictures, each one's time on its core, how long the
dressing waited for them, how many it painted itself and what it painted in place. On this four-core machine the first
load of a place is 1.5 to 3.0 s shorter (16 to 34 %), and the dressing never waited. With little left of the dressing
but placing cards, the loading bar's four dressing parts became two.

### 20.13 A phone's round paused when the app is left (as built, M7.13)

A phone's game is interrupted all the time: a call, the home button, the notifications pulled down. Only the touch
controls took notice (they let go of every finger). The round carried on unseen behind whatever had come up, or, sent
to the background, froze and picked up mid-fight the moment the game was back on the screen. Now
`LevelMain._Notification` opens the pause menu (`OpenPause`, which pauses the tree) when the app is left
(`LeftTheApp`): on `NOTIFICATION_APPLICATION_PAUSED`, which only a phone or tablet sends, and, on one, on
`NOTIFICATION_APPLICATION_FOCUS_OUT` (something over the game). Only a round of your own: one with others can't wait
for one player, and is left as it was. A briefing, a summary and a scripted run are left alone (`OpenPause` does
nothing over a card or an autopilot). A computer's window losing focus pauses nothing, as before. The touch demo sends
the notification on the briefing (nothing opens) and mid-round (the menu is up and the tree paused; Resume puts you
back in control).

### 20.14 A phone's still screens aren't drawn again (as built, M7.14)

The engine draws every frame whether or not anything on the screen has changed. A menu nobody was touching was drawn
60 times a second here (30 at a phone's cap), the whole screen each time, and so was a paused round with the place
behind the pause menu. On a phone that's battery and heat for nothing, in just the places a phone is left.

- **Menus.** `IdleDrawing.Idle` is the engine's low-processor mode (`OS.LowProcessorUsageMode`), taken up only on a
  phone (`TouchUi.Phone`): a frame is drawn only when the renderer has been told of a change. The main menu and the
  lobby turn it on; a level and the training ground turn it off as they start (a round changes every frame, and the
  mode sleeps a few milliseconds between frames). Measured drawn on Mesa: a title screen left alone for 5 s was drawn
  304 times before, 0 after. A menu with the place behind it (a preset that has the backdrop) still draws every frame:
  its camera moves.
- **A paused round.** The mode isn't enough there: with the tree paused and every node of the level hidden, the screen
  was still drawn every frame, because a 3D pass asks for the next frame itself (anything in it whose shader reads the
  time: the sky, the wind in the weeds). With the viewport's 3D off it was drawn 0 times in 20. So `PauseMenu.Freeze`
  (when the menu pauses the game, on a phone) reads the screen back as it was last drawn, puts that picture under the
  menu in its own layer and turns the 3D pass off; `Thaw` (on Resume, a restart, leaving, `_ExitTree`) takes the
  picture down and turns it on. The menu then redraws over a picture when it's tapped, not over the place. If the
  screen can't be read back (headless), the round is left drawn as before. A round with others isn't paused, so
  neither is its drawing. The picture is taken a frame after the pause is asked for: the touch controls are put away
  at once (`PauseMenu.BeforeStill`, `TouchControls.PutAway`), one frame is drawn without them, and the menu comes up
  over that (`PauseMenu._Process`; `Open` is true from the asking). Taken at once it had the buttons in it.

A computer never has either: its menus have the place drifting behind them, and its paused round stays live behind
the menu, as before (the menu's own check fails a computer whose menus are idle). The menu touch demo leaves the title
alone for 60 frames and, drawn, fails if more than 6 were drawn; the touch demo does the same for a second of a paused
round and fails if the round isn't frozen. Headless, nothing is drawn at all, and they check the switches.

### 20.15 Where a phone's draw calls go, and the buggies' share cut (as built, M7.15)

The mobile bench's team round on Thornwick Woods (4 v 4, seed 7, the mobile preset on the Compatibility renderer) asked
for 514 draw calls a frame at the median and 828 at the 95th percentile, against a budget of 850. Hiding one group of
nodes at a time (`--bench-hide`) says where they go:

| Hidden | Draw calls, median | 95th | So that group is about |
|---|---|---|---|
| nothing | 514 | 828 | |
| the world (buildings, props, ground, woods, horizon) | 263 | 366 | 251 / 462 |
| the buggies and their tracks | 409 | 694 | 105 / 134 |
| doors, pickups, the objective | 485 | 772 | 29 / 56 |
| the dressing (17 kinds) | 500 | 802 | 14 / 26 |
| the woods alone | 489 | 806 | 25 / 22 (and 180,000 of the 476,000 triangles) |
| the characters | 503 | 817 | 11 / 11 (and 62,000 triangles) |
| the weeds | 509 | 824 | 5 / 4 |
| the sun (so no shadow pass) | 391 | 697 | the shadow pass: 67 / 51 after the change below |

The buggies stood out: five of them were a fifth of the frame. A buggy was a body (four materials), a steering wheel
(two), four wheels (two each) and four dampers (two each), every one a `MeshInstance3D`: 22 draws, and nearly as many
again in the shadow pass. `VehicleViews` now draws a buggy's four wheels as one `MultiMesh` and its four dampers as
another, both children of the body with their instances placed in its frame each frame (a fixed box round the wheels'
travel, so it isn't worked out again as they turn). The dampers and the steering wheel cast no shadow (thin, under the
arches and inside the cage: theirs were never seen). And a tyre's two sprays (`GPUParticles3D`) aren't drawn once the
tyre has thrown nothing up for as long as a puff lasts: a parked buggy's four were each a draw of nothing. A buggy is
then 10 draws and 6 of shadow, where it was 22 and 22.

The same round after: 458 draw calls at the median and 748 at the 95th percentile, the triangles unchanged (476,000
and 633,000). Of what's left, the world is the bulk, a mesh for each material in each 24 m square
(`LevelBuilder.ChunkSize`): hidden a part at a time, the props and building details built in code (`Props_*`) are
98 / 184, the walls' and floors' meshes (`Mesh_*`) 53 / 110, and the ground, its surroundings and the horizon 61 / 115. One `MultiMesh` for every buggy's wheels was tried first and drew a little less (448 / 734), but it
drew every wheel in the place whenever any was in view (12,000 more triangles) at one level of detail; a batch a
buggy keeps each buggy culled and detailed by itself.

### 20.16 The round's cards on a phone (as built, M7.16)

The summary was the desktop's card: a 56-point headline, two columns of numbers and three buttons, about 600 of the
interface's pixels tall. A phone draws that interface so a button is big enough to tap, which leaves about 480 pixels
of height, so Retry, Level select and Main menu sat below the fold. The briefing's card was centred on the whole
screen, so on a phone with the notch on one side it ran under the notch on the other. And two places still named
keyboard keys while you play by touch: the buttons once you're out (Next player (Space), Skip to summary (Enter)) and
the chat line's placeholder.

A card that is centred can only be as wide as the screen minus the deeper inset twice (`TouchUi.CardWidth`), and only
as tall as the screen minus the deeper vertical inset twice (`CardHeight`). The summary uses that width and puts the
numbers four across, two pairs a row, with the three buttons sharing the row; measured, it is 660 × 286 on the notch
phone (room 713 × 472) and 660 × 311 with a flag or a hold, and its rectangle sits inside the safe area at all three
shapes. The briefing keeps Start and Back at the top and scrolls the rest; its width is the same centred limit, and
the check requires Start on screen. There is no scrollbar: a drag scrolls, and a bar would sit in the notch.

The scoreboard and the pause menu's settings card are centred too, so they use the same width. The scoreboard's
columns share it and a long name is cut; a 5 v 5 on the short phone (the tall one) measured 1051 × 433 against a room
of 1051 × 472. Settings' sliders were a fixed 642 wide, which plus the card's padding was wider than the notch
phone's room; on a phone the slider takes the width left in the card. The pause card with settings open measured
713 × 426 on that phone, inside the safe area.

The round tour (`--round-tour --touch`) checks all of this at the three phone shapes and fails if a visible label,
button or the chat's placeholder names a key. `--show-scoreboard` holds the board up for its check. The desktop's
cards, scoreboard and settings rows are unchanged. The tour drives the duel demo's scene, then the cards. The duel's
own report quits only for `--duel-demo`. On a tour, a shot that hits a wall (or a hold where everyone is indoors)
does not end the run: one more ball is fired close in, and the summary still comes up. CI runs that on the cold
store's free-for-all and on the hospital's hold, the two that used to stop at the briefing.

The elimination line (`KillFeed`) was anchored 12 px from the screen's right edge, so a notch there covered the end of
the line. On a phone it is inset to the safe area (`Hud.LayOutLines`). The objective's status line was 900 px wide and
centred on the whole screen; on a phone its half-width is whatever is left between the centre and the nearer safe edge
(`ObjectiveHud.Under`). A marker held to the edge of the view, and the words under it, stop at that same safe rectangle
instead of 8 px from the glass. On the notch phone the elimination line's right end measured x 783, with the safe area
ending at 791. A computer's line stays 24 px from the corner, and its markers stay 48 px in from the edge.


---

## 21. Phase 8: a brighter, more detailed Pb, men only, and the front line

Built as one pull request (#54). The sim's part is the front line mode and the new field; everything else here is drawn, and
decides nothing: every new shape fills the colliders that were there, so paint breaks, bots see and players walk where they
did.

### 21.1 Front line (`Pb.Sim/Match/FrontLine.cs`; as built)

A round format beside the elimination ones (`rules.jsonc` `gameModes` `frontline`, `"format": "frontLine"`, and the block
`frontLine` with every number). `FrontLine` runs inside `MatchState` and goes through three phases: a countdown (everyone
looks, nobody moves or fires), play, and the shorter countdown after a point.

- **Where.** A level file's `frontLine` lists sites (`FrontLineSite`): a place, two barriers that face each other (or the
  level's own, `startWall`), and cover that stands there only for this mode. The menu, the lobby and the server offer the
  mode only where there's a site. `ToFrontLine` keeps the place's own layout (lost once: Crossfire played as Classic).
- **Being sent back.** A hit puts a player out for `sendBack_s`, then back behind their barrier with a full load and a shield
  that ends at `shield_s`, at their first shot or as they cross the barrier. While an opponent stands in the start area
  they wait (`takenKeepsOut`); otherwise a hold would hardly ever last.
- **It grows.** `sendBackGrow_s` more for every `sendBackGrowEvery_s` of play since the last point, up to `sendBackMost_s`.
  Without it two sides of five bots on the 36 × 45 m field cancelled out: everyone was back before the gap they left could
  be used.
- **A point** is `hold_s` in the other start area with none of its defenders in there; then everyone starts again.
- **Paint** is all in the loader, no pods; `refill_s` behind your barrier without firing fills it.
- **Bots** (`BotBrain.FrontLine`, `BotSquad.FrontLine`): lanes dealt after every point, bounds from cover to cover, some of
  them bold, a share kept back for the first `guardFor_s`, a rush at an empty barrier, and chasers told where someone behind
  their own barrier is.
- **On the network** (protocol version 8): the round's setup and the lobby carry the balls; the snapshot carries the
  countdown, points, hits, holds, and each player's trips back, balls and shield. A copy that's sent back follows the server
  until it's in again and is predicted from there.
- **Drawn** by `FrontLineHud`. `CharacterVisual.StartAfresh` puts a body straight where it comes back: that isn't a pop.
- **Tests:** a test for each rule, each site, whole bot matches (the same seed, the same match), nothing allocated in a tick.

`areas.jsonc` `firstPlace` and `firstMode` say what the menu picks for someone who hasn't chosen yet.

### 21.2 The light (`presentation.jsonc` `lighting`, `lightingByPlace`)

One bright base and what each place changes of it, worked out once by `LightingAt`. The tone curve, white, exposure,
saturation, haze, the shade's colour and the rooms' own light (`rooms`, with `extra` by name for rooms with dark walls) used
to be numbers in the code. `sky.gdshader` draws the sky; how many steps its clouds take is the graphics preset's
(`cloudSteps`; flat on Low and a phone). The Compatibility renderer adds the sun to the shade in the picture's own colours, so
sunlit ground came out white there: `lighting.onPhone` says how much of each a phone draws with.

### 21.3 Ground, grass and trees

`Turf` lays one square of blades out over and over round the camera, so a field costs only what's in view; `TurfMap` says
where it grows and in what colour (the ground's own). `GroundEdges` runs tracks and patches into each other raggedly.
`ground_tone.gdshaderinc` hides the photos' repeat further off by laying the same photo bigger and turned. All plants stay
below the knee, for bots see through them. Trees' leaves, plants and tree lines are cut from pictures
`tools/art/foliage.py` makes from CC0 photographs.

### 21.4 Buildings, props and vehicles

- **Materials** (`kit/materials.jsonc`): `tint` with `tintPaintOnly` colours a photo's paint and leaves its rust alone, so one
  photo makes every painted steel; `wornAlbedo` and `worn` lay a rustier photo over it in patches; `grain` is the fine detail
  close to.
- **Buildings** (`BuildingDetails.Roofs`, `.Trim`): a building file's `pitch`, `trim`, `roofPlant` and `open` (no flat deck
  under the slopes).
- **Vehicles** are modelled by scripts (`tools/art/vehicles`: Blender shapes them, Python paints them), one surface each.
  `modelPaints` deals each one placed the next colour. The buggy's body, wheels, arms and dampers move with the sim's
  (`VehicleModel`); `vehicleView.splatReach_m` lets a splat reach the body from the plain box the ball breaks on.
- **On a phone** materials that differ only by tint are one surface, each corner carrying its colour, and what's solid in a
  chunk casts its shadow as one mesh (`ChunkShadows`).
- **Graphics memory.** Models' pictures are compressed as the walls' are (`tools/art/texture-memory.py` adds them up; a test
  fails one that's kept whole). A drawn run prints what the graphics card holds as it quits (`RENDER: graphics memory`).

### 21.5 Players and first person

Three men, painted again from their models by `tools/art/players.sh`; a mask in each model's pictures says what takes the
side's colour (`character.gdshader`). `Grasp` closes a hand round a bar: the marker's two grips, a steering wheel. Slide, jump,
fall and land are clips of `tools/anim/build_clips.py`, blended in by how the sim says the player moves. In first person
`ViewArms` draws modelled gloves and sleeves, and `MarkerMotion` (plain C#, tested) gives the marker its weight: it trails a turn,
moves with your steps and kicks at a shot, and never moves the aim.

Getting on a ladder from above, the sim turns a player round and slings the marker in one tick. Drawn like that, a hand
jumped 79 cm in a frame, behind the back. The drawn body now takes `characters.ladderTurn_s` over it, the hands going to the
rails meanwhile; and a refill broken off and begun again eases from where the hand had got to (`refillEase_s`).

**A phone's players cast plain shadows** (`ShadowShape`, a preset's `playerShadowCell_m`). A front line on the farm puts eight
players in one yard, and the simplest version Godot can make of a man of 30,000 triangles still has 8,000 to 10,000: a
seventh of all the triangles a frame drew were players' shadows, more than the players themselves, into a map whose dots
are 8 cm apart. On the mobile preset each man's shadow is now cast by a shape of its own: his mesh with the points in each
5 cm cube drawn together to their middle, some 2,800 triangles, on the same bones, and his marker's likewise (300).
CI's phone benchmark plays that front line too, and says where its heaviest frames were seen from.

### 21.6 The Sports Ground

`levels/sports_ground.jsonc`: a 36 × 45 m field with two layouts as places. The bunkers are kit props drawn by
`PropShapes.Inflatables`, with a cloth wobble in their own shader; `PitchGround`, `PitchPainter` and `pitch.gdshader` draw the mown
turf, its lines and its wear. Words on banners are block letters (`Lettering`).

### 21.7 Around the round

- **The speed test** (`SpeedTest`, `SpeedPilot`, `SpeedReport`; `speedtest.jsonc`): a scripted fight and a fixed flight on
  Thornwick Woods with the frame cap and v-sync lifted, both put back however it ends, then a card with the figures and one
  suggestion. The figures name no one, and nothing's sent.
- **Releases.** Only `main` and version tags publish the test build. A pull request gets `preview-<number>`; its copies update
  from it, and go back to the finished game when it closes (`preview-cleanup.yml`). One job publishes everything of a commit
  after every check has passed.
- **Retry** and Again skip the briefing; a key, click or tap skips the walk off; the summary names the records a round beat.
