using System.Numerics;
using Pb.Sim.AI;
using Pb.Sim.Collision;
using Pb.Sim.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;

namespace Pb.Sim.Match;

/// <summary>
/// Where the last round on an area and place started (everyone but you, and where you came in), so the next round's
/// starts can be somewhere else: a start near one of these is taken only when nothing else fits, and you come in at
/// another entry when there is one.
/// </summary>
public sealed class SpawnMemory
{
    public static readonly SpawnMemory None = new();

    public IReadOnlyList<Vector3> Starts { get; init; } = Array.Empty<Vector3>();

    public Vector3? YourEntry { get; init; }

    /// <summary>What <paramref name="plan"/> dealt, to keep for the next round.</summary>
    public static SpawnMemory Of(SpawnPlan plan) => new()
    {
        Starts = plan.Opponents.Select(o => o.Position).Concat(plan.Teammates.Select(t => t.Position)).ToArray(),
        YourEntry = plan.You.Position,
    };

    /// <summary>What a networked round's roster dealt (bots and people alike), to keep for the next round.</summary>
    public static SpawnMemory Of(IEnumerable<Vector3> starts, Vector3? yourEntry = null) => new() { Starts = starts.ToArray(), YourEntry = yourEntry };

    internal bool Near(Vector3 p, float radius)
    {
        float r2 = radius * radius;
        foreach (Vector3 s in Starts)
        {
            float dx = s.X - p.X, dy = s.Y - p.Y, dz = s.Z - p.Z;
            if (dx * dx + dz * dz <= r2 && MathF.Abs(dy) < 2.5f)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Where everyone starts in a round.</summary>
public sealed class SpawnPlan
{
    public required SpawnPoint You { get; init; }

    /// <summary>Your bot teammates' starts (teams), near yours, each with the one role it plays.</summary>
    public IReadOnlyList<OpponentSpawn> Teammates { get; init; } = Array.Empty<OpponentSpawn>();

    /// <summary>The opponents' starts, each with the one role it plays (and a route, for a patroller).</summary>
    public required IReadOnlyList<OpponentSpawn> Opponents { get; init; }
}

/// <summary>
/// Who a round's starts are for: the mode, how many on each side, the roles bots are dealt, and the objective the
/// opponents defend, if there is one.
/// </summary>
public sealed record RoundShape(MatchModeKind Kind, int Teammates, int Opponents, IReadOnlyList<(string Role, float Weight)> Roles,
    ObjectiveFocus? Objective = null)
{
    /// <summary>A front line: each side starts behind its own barrier (the level's <see cref="LevelLayout.FrontLine"/>).</summary>
    public bool FrontLine { get; init; }

    /// <summary>The side you (and <see cref="Teammates"/>) are on: which end is yours in a front line.</summary>
    public byte Team { get; init; }

    /// <summary>You against <paramref name="opponents"/>, each playing a role from its spawn.</summary>
    public static RoundShape Solo(int opponents, ObjectiveFocus? objective = null) =>
        new(MatchModeKind.Solo, 0, opponents, Array.Empty<(string, float)>(), objective);

    public static RoundShape Of(GameMode mode, int size, ObjectiveFocus? objective = null) =>
        new(mode.Kind, mode.TeammatesFor(size), mode.OpponentsFor(size), mode.Roles, mode.Kind == MatchModeKind.FreeForAll || mode.IsFrontLine ? null : objective)
        {
            FrontLine = mode.IsFrontLine,
        };

    /// <summary>
    /// A round with <paramref name="people"/> people on the side that comes in at the entries. In co-op (a solo round
    /// played together) the others start near the first as their teammates; teams and free-for-all count people among
    /// their places already.
    /// </summary>
    public static RoundShape Of(GameMode mode, int size, int people, ObjectiveFocus? objective = null) =>
        mode.Kind == MatchModeKind.Solo && people > 1
            ? new(mode.Kind, people - 1, size, mode.Roles, objective)
            : Of(mode, size, objective);
}

/// <summary>
/// Deals a round's random starts from its seed, so you can't learn where everyone is (and the same seed
/// always deals the same starts). You come in at one of the level's player spawns. Opponents start at a
/// mix of the level's opponent spawns and cover points inside its spawn area, at least
/// <see cref="SpawnRules.MinDistanceFromYou"/> from you and out of your sight, spread out where the level
/// allows (the spacing is relaxed if it doesn't). By mode:
/// <list type="bullet">
/// <item>solo: opponents <see cref="SpawnRules.MinSpacing"/> apart, each playing one of its spawn's roles,
/// or by chance at a cover point;</item>
/// <item>free-for-all: everyone <see cref="SpawnRules.FreeForAllSpacing"/> apart and, where the level
/// allows, out of each other's sight;</item>
/// <item>teams: your teammates near you, and the other team grouped round a spot on the far side, out of
/// sight of your whole team.</item>
/// </list>
/// In free-for-all and teams every bot plays a role dealt from the mode's chances. With an objective, its defenders'
/// guards start as near it as fair starts allow (in the room, for hold) and play the guard role, a share of the rest
/// start near it, and in teams the other team gathers round it rather than a far spot.
/// </summary>
public static class SpawnPlanner
{
    /// <summary>Lines of sight are checked to a start's eye and to its chest, this share of the eye height.</summary>
    private const float ChestShare = 0.6f;

    private const float SightRadius = 0.02f;

    /// <summary>The other team's spot is picked from this share of fair starts farthest from you.</summary>
    private const float FarShare = 1f / 3f;

    /// <summary>A start at a spawn or a cover point.</summary>
    private readonly record struct Candidate(Vector3 Position, OpponentSpawn? Spawn, int CoverIndex)
    {
        public string Key => Spawn?.Id ?? $"cover{CoverIndex}";
    }

    /// <summary>Solo starts: you against <paramref name="count"/> opponents.</summary>
    public static SpawnPlan Plan(LevelLayout level, CoverSet cover, CollisionWorld world, SpawnRules rules, BotConfig bots,
        int count, float eyeHeight, ulong seed) =>
        Plan(level, cover, world, rules, bots, RoundShape.Solo(count), eyeHeight, seed);

    public static SpawnPlan Plan(LevelLayout level, CoverSet cover, CollisionWorld world, SpawnRules rules, BotConfig bots,
        RoundShape shape, float eyeHeight, ulong seed, SpawnMemory? last = null)
    {
        var rng = new Pcg32(SeedHash.Combine(seed, 0x5DA75));
        if (shape.FrontLine)
        {
            return BehindBarriers(level, world, rules, shape, seed, ref rng);
        }

        // A part of the level (a place) starts everyone closer together, as its data says.
        SpawnRules scaled = rules.Scaled(level.Place?.SpawnScale ?? 1f);
        SpawnMemory memory = last ?? SpawnMemory.None;
        SpawnPoint you = YourStart(level, scaled, shape.Objective, memory, ref rng);
        var planner = new Planner(level, cover, world, scaled, bots, shape, eyeHeight, you, rng, memory);
        return planner.Run();
    }

    /// <summary>
    /// One of the level's player spawns at random (not the one you came in at last round, when there's another); with an
    /// objective, one well clear of it (the farthest if none is).
    /// </summary>
    private static SpawnPoint YourStart(LevelLayout level, SpawnRules rules, ObjectiveFocus? objective, SpawnMemory last, ref Pcg32 rng)
    {
        IReadOnlyList<SpawnPoint> spawns = level.PlayerSpawns;
        List<SpawnPoint> choices = spawns.ToList();
        if (objective is not null)
        {
            float clear = rules.MinDistanceFromYou + rules.ObjectiveClearance;
            choices = spawns.Where(s => Vector3.Distance(s.Position, objective.At) >= clear).ToList();
            if (choices.Count == 0)
            {
                choices.Add(spawns.MaxBy(s => Vector3.Distance(s.Position, objective.At)));
            }
        }

        if (last.YourEntry is { } before && choices.Count > 1)
        {
            choices.RemoveAll(s => Vector3.Distance(s.Position, before) < 1f);
        }

        return choices[(int)(rng.NextUInt() % (uint)choices.Count)];
    }

    /// <summary>
    /// A front line's starts: each side in a row behind its own barrier, facing the other's, you in the middle of yours.
    /// Both sides' bots are dealt the same roles, so neither has the better of the deal.
    /// </summary>
    private static SpawnPlan BehindBarriers(LevelLayout level, CollisionWorld world, SpawnRules rules, RoundShape shape, ulong seed, ref Pcg32 rng)
    {
        FrontLineSite site = level.FrontLine ??
            throw new InvalidOperationException($"{level.Id} isn't laid out for a front line (LevelLayout.ForFrontLine)");
        int you = shape.Teammates / 2;
        FrontLineEnd yours = site.Ends[site.EndOf(shape.Team, seed)], theirs = site.Ends[site.EndOf(1 - shape.Team, seed)];
        var roles = new string[Math.Max(shape.Teammates + 1, shape.Opponents)];
        for (int i = 0; i < roles.Length; i++)
        {
            roles[i] = PickRole(shape.Roles, ref rng);
        }

        var mates = new List<OpponentSpawn>(shape.Teammates);
        for (int i = 0; i <= shape.Teammates; i++)
        {
            if (i != you)
            {
                mates.Add(Behind(yours, i, shape.Teammates + 1, $"front{shape.Team}_{i}", roles[i]));
            }
        }

        var others = new List<OpponentSpawn>(shape.Opponents);
        for (int i = 0; i < shape.Opponents; i++)
        {
            others.Add(Behind(theirs, i, shape.Opponents, $"front{1 - shape.Team}_{i}", roles[i]));
        }

        return new SpawnPlan
        {
            You = new SpawnPoint(OnGround(yours.Start(you, shape.Teammates + 1, rules.BarrierBehind, rules.BarrierSpacing)), yours.Yaw),
            Teammates = mates,
            Opponents = others,
        };

        OpponentSpawn Behind(FrontLineEnd end, int index, int count, string id, string role) => new()
        {
            Id = id, Position = OnGround(end.Start(index, count, rules.BarrierBehind, rules.BarrierSpacing)), Yaw = end.Yaw, Roles = new[] { role },
        };

        // The ends' heights are their barriers' middles': the ground a couple of metres off can be a little up or down.
        Vector3 OnGround(Vector3 at) =>
            world.SweepSphere(at + Vector3.UnitY, at - Vector3.UnitY, GroundProbe, out SweepHit hit, includeDynamic: false)
                ? at with { Y = hit.Point.Y - GroundProbe }
                : at;
    }

    private const float GroundProbe = 0.04f;

    private static string PickRole(IReadOnlyList<(string Role, float Weight)> roles, ref Pcg32 rng)
    {
        float total = 0f;
        foreach ((string _, float weight) in roles)
        {
            total += weight;
        }

        float pick = rng.NextFloat() * total;
        foreach ((string role, float weight) in roles)
        {
            pick -= weight;
            if (pick < 0f)
            {
                return role;
            }
        }

        return roles[^1].Role;
    }

    private sealed class Planner
    {
        private readonly LevelLayout _level;
        private readonly CoverSet _cover;
        private readonly CollisionWorld _world;
        private readonly SpawnRules _rules;
        private readonly BotConfig _bots;
        private readonly RoundShape _shape;
        private readonly float _eyeHeight;
        private readonly SpawnPoint _you;
        private readonly SpawnMemory _last;
        private readonly HashSet<string> _used = new(StringComparer.Ordinal);
        private readonly List<OpponentSpawn> _teammates = new();
        private readonly List<OpponentSpawn> _opponents = new();
        private Pcg32 _rng;
        private int _fromCover;
        private int _guardsLeft;

        // Whether a start near one of the last round's may be taken: not until a placement has tried every other at every
        // spacing it relaxes to (_allowStale, within a fill), nor until the whole of the mode's placement has tried without
        // them (_staleThisPass).
        private bool _allowStale = true;
        private bool _staleThisPass = true;

        public Planner(LevelLayout level, CoverSet cover, CollisionWorld world, SpawnRules rules, BotConfig bots, RoundShape shape,
            float eyeHeight, SpawnPoint you, Pcg32 rng, SpawnMemory last)
        {
            _last = last;
            _level = level;
            _cover = cover;
            _world = world;
            _rules = rules;
            _bots = bots;
            _shape = shape;
            _eyeHeight = eyeHeight;
            _you = you;
            _rng = rng;
        }

        public SpawnPlan Run()
        {
            if (_shape.Teammates > 0)
            {
                PlaceTeammates();
            }

            // Every opponent starts fairly: inside the spawn area, away from you, and out of sight of
            // you and your teammates.
            var fair = new List<Candidate>();
            foreach (Candidate c in Candidates())
            {
                if (Inside(_level.SpawnArea, c.Position) && Vector3.Distance(c.Position, _you.Position) >= _rules.MinDistanceFromYou &&
                    !SeenByYourSide(c.Position))
                {
                    fair.Add(c);
                }
            }

            if (_shape.Objective is { } objective)
            {
                PlaceDefenders(fair, objective);
            }

            // The whole placement without the last round's starts first; only if that leaves someone out, again with them.
            foreach (bool stale in _last.Starts.Count > 0 && _rules.RepeatRadius > 0f ? new[] { false, true } : new[] { true })
            {
                _staleThisPass = stale;
                switch (_shape.Kind)
                {
                    case MatchModeKind.Teams:
                        PlaceOtherTeam(fair);
                        break;
                    case MatchModeKind.FreeForAll:
                        // Out of each other's sight while they can still be kept apart, then just apart.
                        List<Candidate> pool = Shuffled(fair);
                        Fill(_opponents, _shape.Opponents, pool, _rules.FreeForAllSpacing, apartFromSight: true, spacingFloor: _rules.MinSpacing);
                        Fill(_opponents, _shape.Opponents, pool, _rules.FreeForAllSpacing, apartFromSight: false);
                        break;
                    default:
                        PlaceSquad(fair);
                        break;
                }

                if (_opponents.Count >= _shape.Opponents)
                {
                    break;
                }
            }

            _staleThisPass = true;

            // A level (or a place in one) too small to start everyone fairly still starts everyone: at the
            // spawns, then at cover inside the spawn area, as far from you as can be.
            if (_opponents.Count < _shape.Opponents)
            {
                var all = new List<Candidate>();
                foreach (OpponentSpawn s in _level.OpponentSpawns)
                {
                    all.Add(new Candidate(s.Position, s, -1));
                }

                Fill(_opponents, _shape.Opponents, Shuffled(all), 0f, apartFromSight: false);
                var cover = new List<Candidate>();
                for (int i = 0; i < _cover.Points.Count; i++)
                {
                    Vector3 at = StartAt(i);
                    if (!_cover.Points[i].Stranded && Inside(_level.SpawnArea, at) && Vector3.Distance(at, _you.Position) >= _rules.TeammateSpacing)
                    {
                        cover.Add(new Candidate(at, null, i));
                    }
                }

                cover.Sort((a, b) => Vector3.Distance(b.Position, _you.Position).CompareTo(Vector3.Distance(a.Position, _you.Position)));
                Fill(_opponents, _shape.Opponents, cover, _rules.MinSpacing, apartFromSight: false);
            }

            if (_opponents.Count < _shape.Opponents || _teammates.Count < _shape.Teammates)
            {
                throw new InvalidOperationException(
                    $"{_level.Id} has room for {_opponents.Count} opponents and {_teammates.Count} teammates, not {_shape.Opponents} and {_shape.Teammates}");
            }

            return new SpawnPlan { You = _you, Teammates = _teammates, Opponents = _opponents };
        }

        /// <summary>Solo: cover points up to their share, then opponent spawns, then cover points again if the spawns ran short.</summary>
        private void PlaceSquad(List<Candidate> fair)
        {
            List<Candidate> spawns = Shuffled(fair.Where(c => c.Spawn is not null));
            List<Candidate> covers = Shuffled(fair.Where(c => c.Spawn is null));
            int wantCover = (int)MathF.Round(_shape.Opponents * _rules.CoverShare);
            int count = _shape.Opponents;
            foreach (bool stale in StalePasses())
            {
                _allowStale = stale;
                for (float spacing = _rules.MinSpacing; ; spacing = Relax(spacing))
                {
                    Take(_opponents, Math.Min(count, _opponents.Count + wantCover - _fromCover), covers, spacing, apartFromSight: false);
                    Take(_opponents, count, spawns, spacing, apartFromSight: false);
                    Take(_opponents, count, covers, spacing, apartFromSight: false);
                    if (_opponents.Count >= count || spacing <= 0f)
                    {
                        break;
                    }
                }

                if (_opponents.Count >= count)
                {
                    break;
                }
            }

            _allowStale = true;
        }

        /// <summary>A placement's passes: without the last round's starts first, then (only if it came up short) with them.</summary>
        private bool[] StalePasses() =>
            _last.Starts.Count == 0 || _rules.RepeatRadius <= 0f ? new[] { true } : _staleThisPass ? new[] { false, true } : new[] { false };

        /// <summary>
        /// The objective's defenders: its guards as near it as fair starts allow (inside the room, for hold, if any fair
        /// start is), a little apart; then the near share of the rest within reach of it, spread out.
        /// </summary>
        private void PlaceDefenders(List<Candidate> fair, ObjectiveFocus objective)
        {
            int guards = Math.Min(objective.Guards, _shape.Opponents);
            List<Candidate> inside = objective.Room is { } room ? fair.Where(c => room.Contains(c.Position + new Vector3(0f, 0.1f, 0f))).ToList() : fair;
            List<Candidate> nearest = FreshFirst((inside.Count > 0 ? inside : fair).OrderBy(c => Vector3.Distance(c.Position, objective.At)).ToList());
            _guardsLeft = guards;
            Fill(_opponents, guards, nearest, _rules.TeammateSpacing, apartFromSight: false, spacingFloor: 1f);
            _guardsLeft = 0;

            int near = Math.Min(_shape.Opponents, _opponents.Count + (int)MathF.Round((_shape.Opponents - guards) * objective.NearShare));
            List<Candidate> round = Shuffled(fair.Where(c => Vector3.Distance(c.Position, objective.At) <= objective.Near));
            Fill(_opponents, near, round, _rules.MinSpacing, apartFromSight: false, spacingFloor: _rules.TeammateSpacing);
        }

        /// <summary>Teams: the other team round a spot picked from the fair starts farthest from you (or round the objective).</summary>
        private void PlaceOtherTeam(List<Candidate> fair)
        {
            if (fair.Count == 0)
            {
                return;
            }

            List<Candidate> byDistance = fair.OrderByDescending(c => Vector3.Distance(c.Position, _you.Position)).ToList();
            int far = Math.Max(1, (int)MathF.Ceiling(byDistance.Count * FarShare));
            Vector3 spot = _shape.Objective?.At ?? byDistance[(int)(_rng.NextUInt() % (uint)far)].Position;
            List<Candidate> pool = Shuffled(fair);
            for (float spread = _rules.TeamSpread; _opponents.Count < _shape.Opponents && spread < 1000f; spread *= 1.5f)
            {
                float reach = spread;
                Fill(_opponents, _shape.Opponents, pool.Where(c => Vector3.Distance(c.Position, spot) <= reach).ToList(), _rules.MinSpacing,
                    apartFromSight: false, spacingFloor: _rules.TeammateSpacing);
            }
        }

        /// <summary>Teams: your teammates within reach of you (widened if the level has no room), a little apart.</summary>
        private void PlaceTeammates()
        {
            List<Candidate> pool = Shuffled(Candidates().Where(c => Vector3.Distance(c.Position, _you.Position) >= _rules.TeammateSpacing));
            // Out as far as need be without the last round's starts, before any of them.
            foreach (bool stale in _last.Starts.Count > 0 && _rules.RepeatRadius > 0f ? new[] { false, true } : new[] { true })
            {
                _staleThisPass = stale;
                for (float reach = _rules.TeammatesWithin; _teammates.Count < _shape.Teammates && reach < 1000f; reach *= 1.5f)
                {
                    float within = reach;
                    Fill(_teammates, _shape.Teammates, pool.Where(c => Vector3.Distance(c.Position, _you.Position) <= within).ToList(),
                        _rules.TeammateSpacing, apartFromSight: false, spacingFloor: _rules.TeammateSpacing);
                }
            }

            _staleThisPass = true;
        }

        /// <summary>
        /// Takes starts from <paramref name="pool"/> until <paramref name="into"/> has <paramref name="count"/>,
        /// halving the spacing down to <paramref name="spacingFloor"/> until it does or the pool runs out.
        /// </summary>
        private void Fill(List<OpponentSpawn> into, int count, List<Candidate> pool, float spacing, bool apartFromSight, float spacingFloor = 0f)
        {
            foreach (bool stale in StalePasses())
            {
                _allowStale = stale;
                for (float s = spacing; into.Count < count; s = Relax(s))
                {
                    Take(into, count, pool, MathF.Max(s, spacingFloor), apartFromSight);
                    if (s <= spacingFloor || s <= 0f)
                    {
                        break;
                    }
                }

                if (into.Count >= count)
                {
                    break;
                }
            }

            _allowStale = true;
        }

        private void Take(List<OpponentSpawn> into, int count, List<Candidate> pool, float spacing, bool apartFromSight)
        {
            for (int k = 0; k < pool.Count && into.Count < count; k++)
            {
                Candidate c = pool[k];
                if (!_allowStale && _last.Near(c.Position, _rules.RepeatRadius))
                {
                    continue;
                }

                if (!_used.Contains(c.Key) && Spaced(into, c.Position, spacing) && (!apartFromSight || !SeenByAny(into, c.Position)))
                {
                    _used.Add(c.Key);
                    into.Add(Start(c, into == _teammates));
                    _fromCover += c.Spawn is null && into == _opponents ? 1 : 0;
                }
            }
        }

        /// <summary>A bot's start at <paramref name="c"/>, with the role it plays (and a route, for a patroller).</summary>
        private OpponentSpawn Start(Candidate c, bool teammate)
        {
            // A named spawn plays one of its own roles only some of the time (its place suits them: a marksman's high
            // window), else one dealt like anyone's, so the same spot doesn't always hold the same behaviour.
            string role = !teammate && _guardsLeft-- > 0 ? _shape.Objective!.GuardRole
                : _shape.Roles.Count > 0 ? PickRole(_shape.Roles)
                : c.Spawn is { } spawn && _rng.NextFloat() < _rules.SpawnOwnRoleChance ? spawn.Roles[(int)(_rng.NextUInt() % (uint)spawn.Roles.Count)]
                : PickRole(_rules.CoverRoles);
            bool patrols = Patrols(role);
            if (c.Spawn is { } at)
            {
                return new OpponentSpawn
                {
                    Id = at.Id,
                    Position = at.Position,
                    Yaw = teammate ? _you.Yaw : at.Yaw,
                    Roles = new[] { role },
                    Patrol = patrols ? at.Patrol ?? NearestRoute(at.Position) : null,
                };
            }

            CoverPoint point = _cover.Points[c.CoverIndex];
            return new OpponentSpawn
            {
                Id = c.Key,
                Position = c.Position,
                // Teammates face the way you do; others face the cover's face, the way it's meant to protect from.
                Yaw = teammate ? _you.Yaw : MathF.Atan2(point.Normal.X, point.Normal.Z),
                Roles = new[] { role },
                Patrol = patrols ? NearestRoute(point.Position) : null,
            };
        }

        private IEnumerable<Candidate> Candidates()
        {
            foreach (OpponentSpawn s in _level.OpponentSpawns)
            {
                yield return new Candidate(s.Position, s, -1);
            }

            for (int i = 0; i < _cover.Points.Count; i++)
            {
                if (!_cover.Points[i].Stranded)
                {
                    yield return new Candidate(StartAt(i), null, i);
                }
            }
        }

        /// <summary>A stand-off shorter than this isn't worth moving for (m): under half a cell of the bots' grid.</summary>
        private const float MinStandOff = 0.1f;

        private Vector3[]? _startAt;
        private bool[]? _startReady;

        /// <summary>
        /// Where someone dealt cover point <paramref name="index"/> starts: out from its face by the rules' stand-off
        /// (half of it, a quarter, if that's all the room there is), on the nearest place of the bots' grid there: one
        /// that's part of the ground the point is on, inside the place being played, with a clear walk back to the
        /// point. The point itself is a body's width from the wall, for hiding behind it.
        /// </summary>
        private Vector3 StartAt(int index)
        {
            _startAt ??= new Vector3[_cover.Points.Count];
            _startReady ??= new bool[_cover.Points.Count];
            if (_startReady[index])
            {
                return _startAt[index];
            }

            CoverPoint point = _cover.Points[index];
            Vector3 start = point.Position;
            NavGrid grid = _cover.Grid;
            NavParams nav = grid.Params;
            int ground = grid.PieceAt(point.Position);
            for (float off = _rules.CoverStandOff; off >= MinStandOff; off *= 0.5f)
            {
                int span = grid.SpanAt(point.Position + point.Normal * off);
                if (span < 0)
                {
                    continue;
                }

                Vector3 to = grid.PositionOf(span);
                if (grid.PieceAt(to) == ground && Vector3.Dot(to - point.Position, point.Normal) > 0f &&
                    (_level.Place is not { Whole: false } place || place.Contains(to)) &&
                    StandingRoom.At(_world, to, nav.AgentRadius, nav.AgentHeight, nav.StepHeight, out _) &&
                    StandingRoom.Between(_world, point.Position, to, nav.AgentRadius, nav.AgentHeight, nav.StepHeight))
                {
                    start = to;
                    break;
                }
            }

            _startReady[index] = true;
            return _startAt[index] = start;
        }

        /// <summary>
        /// <paramref name="items"/> in random order, those near a start of the last round after all the others: they're
        /// taken only when nothing else fits, so the same places don't come up round after round.
        /// </summary>
        private List<Candidate> Shuffled(IEnumerable<Candidate> items)
        {
            var list = items.ToList();
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = (int)(_rng.NextUInt() % (uint)(i + 1));
                (list[i], list[j]) = (list[j], list[i]);
            }

            return FreshFirst(list);
        }

        /// <summary><paramref name="list"/> with the starts near last round's moved to the end, in their order.</summary>
        private List<Candidate> FreshFirst(List<Candidate> list)
        {
            if (_last.Starts.Count == 0 || _rules.RepeatRadius <= 0f)
            {
                return list;
            }

            var fresh = new List<Candidate>(list.Count);
            var stale = new List<Candidate>();
            foreach (Candidate c in list)
            {
                (_last.Near(c.Position, _rules.RepeatRadius) ? stale : fresh).Add(c);
            }

            fresh.AddRange(stale);
            return fresh;
        }

        private bool SeenByYourSide(Vector3 feet)
        {
            // From your entry, and from a few steps in from it: nobody has a shot at you the moment you come through.
            if (Seen(_you.Position, feet) ||
                (_rules.EntryLookAhead > 0f && Seen(_you.Position + ViewAngles.FlatForward(_you.Yaw) * _rules.EntryLookAhead, feet)))
            {
                return true;
            }

            foreach (OpponentSpawn mate in _teammates)
            {
                if (Seen(mate.Position, feet))
                {
                    return true;
                }
            }

            return false;
        }

        private bool SeenByAny(List<OpponentSpawn> placed, Vector3 feet)
        {
            foreach (OpponentSpawn other in placed)
            {
                if (Seen(other.Position, feet))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether anything of someone standing at <paramref name="feet"/> is in a clear line from the eye of someone standing at <paramref name="from"/>.</summary>
        private bool Seen(Vector3 from, Vector3 feet)
        {
            Vector3 eye = from + new Vector3(0f, _eyeHeight, 0f);
            return !_world.SweepSphere(eye, feet + new Vector3(0f, _eyeHeight, 0f), SightRadius, out _) ||
                   !_world.SweepSphere(eye, feet + new Vector3(0f, _eyeHeight * ChestShare, 0f), SightRadius, out _);
        }

        private bool Patrols(string role) =>
            _bots.Archetypes.TryGetValue(role, out ArchetypeParams? archetype) && archetype.Idle == BotIdle.Patrol;

        private string PickRole(IReadOnlyList<(string Role, float Weight)> roles) => SpawnPlanner.PickRole(roles, ref _rng);

        /// <summary>The patrol route passing nearest <paramref name="position"/>, if one comes within reach.</summary>
        private PatrolRoute? NearestRoute(Vector3 position)
        {
            PatrolRoute? best = null;
            float bestDistance = _rules.PatrolReach;
            foreach (PatrolRoute route in _level.Patrols)
            {
                foreach (Vector3 point in route.Points)
                {
                    float d = Vector3.Distance(point, position);
                    if (d <= bestDistance)
                    {
                        bestDistance = d;
                        best = route;
                    }
                }
            }

            return best;
        }

        private static bool Spaced(List<OpponentSpawn> placed, Vector3 p, float spacing)
        {
            foreach (OpponentSpawn s in placed)
            {
                if (Vector3.Distance(s.Position, p) < spacing)
                {
                    return false;
                }
            }

            return true;
        }

        private static float Relax(float spacing) => spacing > 1f ? spacing * 0.5f : 0f;

        private static bool Inside(Aabb box, Vector3 p) =>
            p.X >= box.Min.X && p.X <= box.Max.X && p.Z >= box.Min.Z && p.Z <= box.Max.Z;
    }
}
