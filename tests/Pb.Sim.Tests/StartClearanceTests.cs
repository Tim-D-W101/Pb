using System.Numerics;
using Pb.Sim.AI;
using Pb.Sim.Collision;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Pb.Sim.Players;
using Xunit;
using Xunit.Abstractions;

namespace Pb.Sim.Tests;

/// <summary>
/// Nobody starts pressed into the cover they were dealt, and a flag doesn't stand on the start its base is dealt
/// from. A cover point is a body's width from its wall, for hiding behind it: a teammate started on one, facing the
/// way you face, stood nose to the hospital's perimeter brick; and their flag stood on a player, against a wagon.
/// </summary>
public class StartClearanceTests
{
    private readonly ITestOutputHelper _out;

    public StartClearanceTests(ITestOutputHelper output)
    {
        _out = output;
    }

    private static SpawnRules Rules => TestData.Config.Rules.Spawning;

    private static FlagRules FlagRules => TestData.Config.Rules.Objectives.Flag;

    private static float Eye => TestData.Config.Movement.StandEyeHeight;

    /// <summary>How far round a body standing at <paramref name="feet"/> is clear, looked for up to <paramref name="most"/> (m).</summary>
    private static float RoomAt(CollisionWorld world, Vector3 feet, float most)
    {
        NavParams nav = TestData.Data.Bots.Navigation;
        float room = 0f;
        for (float r = 0.1f; r <= most + 1e-3f; r += 0.05f)
        {
            Vector3 low = feet + new Vector3(0f, nav.StepHeight + r, 0f);
            Vector3 high = feet + new Vector3(0f, MathF.Max(nav.AgentHeight - r, nav.StepHeight + r + 0.01f), 0f);
            if (world.SweepSphere(low, high, r, out _, includeDynamic: false))
            {
                break;
            }

            room = r;
        }

        return room;
    }

    [Theory]
    [InlineData("oxbarrow_works")]
    [InlineData("rail_yard")]
    [InlineData("cold_store")]
    [InlineData("hospital_wing")]
    public void A_start_dealt_from_cover_stands_off_its_face(string levelId)
    {
        (LevelLayout level, _, CoverSet cover) = BotArena.SharedFor(levelId);
        var sim = new SimWorld(TestData.Config);
        sim.LoadLevel(level);
        float body = TestData.Data.Bots.Navigation.AgentRadius;
        float want = body + Rules.CoverStandOff * 0.5f;
        float cell = TestData.Data.Bots.Navigation.CellSize;
        int starts = 0, roomy = 0, moved = 0;
        float least = float.MaxValue;
        foreach (string modeId in new[] { "solo", "teams" })
        {
            GameMode mode = TestData.Config.Rules.FindMode(modeId)!;
            for (ulong seed = 1; seed <= 25; seed++)
            {
                SpawnPlan plan = SpawnPlanner.Plan(level, cover, sim.Collision, Rules, TestData.Data.Bots, RoundShape.Of(mode, 5), Eye, seed);
                foreach (OpponentSpawn start in plan.Opponents.Concat(plan.Teammates).Where(s => s.Id.StartsWith("cover", StringComparison.Ordinal)))
                {
                    CoverPoint point = cover.Points[int.Parse(start.Id.AsSpan(5))];
                    float out_ = Vector3.Dot(start.Position - point.Position, point.Normal);
                    float room = RoomAt(sim.Collision, start.Position, want + 0.3f);
                    // Never nearer the face than the point was, no further sideways than the grid's cell (the start snaps
                    // onto it), and a body always fits.
                    Assert.True(out_ >= -0.01f && out_ <= Rules.CoverStandOff + cell * 0.71f, $"{levelId} {modeId} seed {seed}: {start.Id} is {out_:0.00} m out from its point");
                    Assert.True(Flat(start.Position - point.Position - point.Normal * out_) <= cell * 0.71f, $"{levelId} {modeId} seed {seed}: {start.Id} is off to one side of its point");
                    Assert.True(room >= body - 0.051f, $"{levelId} {modeId} seed {seed}: {start.Id} at {start.Position} has {room:0.00} m of room");
                    starts++;
                    moved += out_ > 0.05f ? 1 : 0;
                    roomy += room >= want - 0.051f ? 1 : 0;
                    least = MathF.Min(least, room);
                }
            }
        }

        _out.WriteLine($"{levelId}: {starts} starts from cover, {moved} stood off, {roomy} with {want:0.00} m of room, the least {least:0.00} m");
        // Most cover has open ground in front of it. The few that can't move stand in a gap as wide as a body.
        Assert.True(moved >= starts * 0.9f, $"{levelId}: only {moved} of {starts} starts from cover stood off it");
        Assert.True(roomy >= starts * 0.8f, $"{levelId}: only {roomy} of {starts} starts from cover have {want:0.00} m of room");
    }

    /// <summary>The picture from the playthrough: in at the hospital's east breach, with a side, the escort's VIP among them.</summary>
    [Fact]
    public void Teammates_at_the_hospitals_east_breach_stand_clear_of_the_perimeter_wall()
    {
        (LevelLayout level, _, CoverSet cover) = BotArena.SharedFor("hospital_wing");
        var sim = new SimWorld(TestData.Config);
        sim.LoadLevel(level);
        GameMode teams = TestData.Config.Rules.FindMode("teams")!;
        int byTheWall = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            SpawnPlan plan = SpawnPlanner.Plan(level, cover, sim.Collision, Rules, TestData.Data.Bots, RoundShape.Of(teams, 3), Eye, seed);
            if (plan.You.Position.X < 60f)
            {
                continue; // (in at the gate or the west hole)
            }

            foreach (OpponentSpawn mate in plan.Teammates)
            {
                // The east side of the wall runs along x = 55, a quarter of a metre thick, with piers half as much again.
                float off = MathF.Abs(mate.Position.X - 55f) - 0.125f;
                if (off < 2f && MathF.Abs(mate.Position.Z) < 40f)
                {
                    byTheWall++;
                    Assert.True(off >= 0.7f, $"seed {seed}: {mate.Id} at {mate.Position} is {off:0.00} m from the wall's face");
                }
            }
        }

        Assert.True(byTheWall > 0, "no teammate started by the east wall in 60 rounds");
        _out.WriteLine($"{byTheWall} teammates started by the east wall, all clear of it");
    }

    [Theory]
    [InlineData("oxbarrow_works")]
    [InlineData("rail_yard")]
    [InlineData("cold_store")]
    [InlineData("hospital_wing")]
    public void A_flag_stands_on_clear_floor_beside_its_sides_start(string levelId)
    {
        (LevelLayout level, _, CoverSet cover) = BotArena.SharedFor(levelId);
        GameMode teams = TestData.Config.Rules.FindMode("teams")!;
        int flags = 0, onAStart = 0, tight = 0;
        foreach (int size in new[] { 2, 3, 5 })
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var sim = new SimWorld(TestData.Config, seed);
                sim.LoadLevel(level);
                SpawnPlan plan = SpawnPlanner.Plan(level, cover, sim.Collision, Rules, TestData.Data.Bots, RoundShape.Of(teams, size), Eye, seed);
                int id = 0;
                sim.AddPlayer(id++, 0, plan.You.Position, plan.You.Yaw);
                foreach (OpponentSpawn mate in plan.Teammates)
                {
                    sim.AddPlayer(id++, 0, mate.Position, mate.Yaw);
                }

                foreach (OpponentSpawn other in plan.Opponents)
                {
                    sim.AddPlayer(id++, 1, other.Position, other.Yaw);
                }

                sim.StartMatch(new MatchSetup
                {
                    People = new[] { 0 }, Mode = MatchModeKind.Teams, TimeLimit = 600f, StartPods = 2, BotPods = 2, Pickups = false,
                    Objective = ObjectiveKind.Flag,
                });
                foreach (FlagState flag in sim.Match!.Objective!.Flags)
                {
                    flags++;
                    PlayerState nearest = sim.Players.MinBy(p => Vector3.Distance(p.Position, flag.Home))!;
                    float toNearest = Flat(nearest.Position - flag.Home);
                    PlayerState own = sim.Players.Where(p => p.Team == flag.Team).MinBy(p => Vector3.Distance(p.Position, flag.Home))!;
                    // Still its side's base: one of them starts a stand-off from it, inside where it's captured.
                    Assert.True(Flat(own.Position - flag.Home) <= FlagRules.BaseStandOff + 0.01f,
                        $"{levelId} {size} a side, seed {seed}: team {flag.Team}'s flag is {Flat(own.Position - flag.Home):0.0} m from its nearest start");
                    if (toNearest < 0.05f)
                    {
                        onAStart++; // (no side of that start had room)
                        _out.WriteLine($"  {size} a side, seed {seed}: team {flag.Team}'s flag stays on the start at {flag.Home}, {RoomAt(sim.Collision, flag.Home, 1.5f):0.00} m of room");
                        continue;
                    }

                    float room = RoomAt(sim.Collision, flag.Home, FlagRules.BaseClearance);
                    Assert.True(toNearest >= 0.5f - 0.01f, $"{levelId} {size} a side, seed {seed}: someone starts {toNearest:0.00} m from team {flag.Team}'s flag");
                    Assert.True(room >= 0.25f - 0.051f, $"{levelId} {size} a side, seed {seed}: team {flag.Team}'s flag at {flag.Home} has {room:0.00} m of room");
                    tight += room < FlagRules.BaseClearance - 0.051f ? 1 : 0;
                }
            }
        }

        _out.WriteLine($"{levelId}: {flags} flags, {tight} with only a body's room, {onAStart} left on a start for want of any");
        Assert.True(onAStart <= flags / 50, $"{levelId}: {onAStart} of {flags} flags stayed on a start");
        Assert.True(tight <= flags / 10, $"{levelId}: {tight} of {flags} flags have only a body's room");
    }

    private static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);
}
