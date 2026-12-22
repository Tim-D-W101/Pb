using System.Numerics;
using Pb.Sim.AI;
using Pb.Sim.Collision;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Xunit.Abstractions;

namespace Pb.Sim.Tests;

/// <summary>Where the front line mode is played (each level file's "frontLine"): every place it's offered is fit for it.</summary>
public class FrontLineLevelTests
{
    private readonly ITestOutputHelper _out;

    public FrontLineLevelTests(ITestOutputHelper output)
    {
        _out = output;
    }

    private static GameData Data => TestData.Data;

    private static SimConfig Config => TestData.Config;

    private static GameMode Mode => Config.Rules.FindMode("frontline")!;

    public static IEnumerable<object[]> Sites() =>
        TestData.Data.Levels.Values.SelectMany(l => l.FrontLines.Select(f => new object[] { l.Id, f.Place.Id })).ToArray();

    [Fact]
    public void The_mode_is_offered_where_a_level_has_a_front_line_and_nowhere_else()
    {
        Assert.True(Data.Levels.Values.Count(l => l.OffersFrontLine) >= 2);
        Assert.Equal((MatchModeKind.Teams, true), (Mode.Kind, Mode.IsFrontLine));
        Assert.Equal((2, 5), (Mode.Sizes.Min(), Mode.Sizes.Max()));
        Assert.True(Mode.Allows(2, 10) && Mode.Allows(5, 10));
        Assert.False(Mode.Allows(1, 10) || Mode.Allows(6, 20) || Mode.Allows(5, 8));

        LevelLayout without = Data.Levels.Values.First(l => !l.OffersFrontLine);
        Assert.Throws<InvalidOperationException>(() => without.ForRound(Mode, null));
        Assert.Same(without, without.ForRound(Config.Rules.FindMode("teams"), null));

        // Asked for a place that has none (or the whole area), it's played at the area's first, on every copy alike.
        LevelLayout with = Data.Levels.Values.First(l => l.OffersFrontLine);
        Assert.Null(with.FrontLineIn("whole"));
        Assert.Same(with.FrontLines[0], with.ForRound(Mode, null).FrontLine);
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void Both_ends_can_be_reached_and_neither_sees_the_other_from_its_starts(string areaId, string placeId)
    {
        LevelLayout area = Data.Levels[areaId];
        FrontLineSite site = area.FrontLineIn(placeId)!;
        LevelLayout level = area.ForFrontLine(site);
        Assert.InRange(site.Length, 30f, 70f);
        Assert.Empty(level.VehicleSpots);
        Assert.Empty(level.Pickups);
        var sim = new SimWorld(Config);
        sim.LoadLevel(level);
        NavGrid grid = NavGrid.Build(level, Data.Bots.Navigation);
        CoverSet cover = CoverSet.Build(level, grid, Config.Movement.StandEyeHeight, Config.Movement.CrouchEyeHeight);
        var path = new List<Vector3>();
        Assert.True(grid.FindPath(site.Ends[0].AreaMiddle, site.Ends[1].AreaMiddle, path), "no way from one end to the other");
        float walked = path.Zip(path.Skip(1), Vector3.Distance).Sum();
        _out.WriteLine($"{areaId}/{placeId}: {site.Length:0.0} m, {walked:0.0} m to walk, {cover.Points.Count(p => site.Place.Contains(p.Position))} places to take cover");
        Assert.True(walked < site.Length * 1.5f, $"{walked:0} m to walk for {site.Length:0} m");
        Assert.True(cover.Points.Count(p => site.Place.Contains(p.Position)) >= 20, "hardly any cover to move up by");

        FrontLineRules rules = Config.Rules.FrontLine;
        foreach (int size in new[] { Mode.Sizes.Min(), Mode.Sizes.Max() })
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                SpawnPlan plan = SpawnPlanner.Plan(level, cover, sim.Collision, Config.Rules.Spawning, Data.Bots, RoundShape.Of(Mode, size),
                    Config.Movement.StandEyeHeight, seed);
                (Vector3 At, float Yaw)[] ours = plan.Teammates.Select(t => (t.Position, t.Yaw)).Append((plan.You.Position, plan.You.Yaw)).ToArray();
                (Vector3 At, float Yaw)[] theirs = plan.Opponents.Select(t => (t.Position, t.Yaw)).ToArray();
                Assert.Equal((size, size), (ours.Length, theirs.Length));
                foreach (((Vector3 At, float Yaw)[] starts, int team) in new[] { (ours, 0), (theirs, 1) })
                {
                    FrontLineEnd end = site.Ends[site.EndOf(team, seed)];
                    foreach ((Vector3 at, float yaw) in starts)
                    {
                        Assert.True(end.Contains(at), $"{at} isn't behind the barrier");
                        Assert.Equal(end.Yaw, yaw);
                        Assert.True(grid.TrySnap(at, out Vector3 floor), $"{at} is nowhere to stand");
                        Assert.True(Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(floor.X, floor.Z)) < 0.4f && MathF.Abs(at.Y - floor.Y) < 0.3f,
                            $"{at} isn't on open floor (nearest {floor})");
                        Assert.False(InAStream(level, at), $"{at} is in the water");
                    }

                    Assert.Equal(starts.Length, starts.Select(s => s.At).Distinct().Count());
                }

                foreach ((Vector3 a, float _) in ours)
                {
                    foreach ((Vector3 b, float _) in theirs)
                    {
                        Vector3 eye = new(0f, Config.Movement.StandEyeHeight, 0f);
                        Assert.True(sim.Collision.SweepSphere(a + eye, b + eye, 0.02f, out _), $"{a} and {b} see each other");
                    }
                }
            }
        }

        Assert.True(rules.StartBehind < site.Ends.Min(e => e.Depth));
    }

    private static bool InAStream(LevelLayout level, Vector3 at)
    {
        var p = new Vector2(at.X, at.Z);
        return level.Terrain is { } ground && ground.Streams.Any(s => s.Line.Zip(s.Line.Skip(1)).Any(leg =>
        {
            Vector2 along = leg.Second - leg.First;
            float t = Math.Clamp(Vector2.Dot(p - leg.First, along) / along.LengthSquared(), 0f, 1f);
            return Vector2.Distance(p, leg.First + along * t) < s.Width * 0.5f;
        }));
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void The_barriers_stand_there_only_while_a_front_line_is_played(string areaId, string placeId)
    {
        LevelLayout area = Data.Levels[areaId];
        FrontLineSite site = area.FrontLineIn(placeId)!;
        LevelLayout level = area.ForFrontLine(site), round = area.ForPlace(site.Place);
        Assert.Equal(area.Props.Count + site.Props.Count, level.Props.Count);
        Assert.Equal(area.Props.Count, round.Props.Count);
        Assert.Null(round.FrontLine);

        // Everything a round there has stands there in a front line too: on a field, that place's own layout of bunkers.
        Assert.Equal(round.FieldLayout?.Id, level.FieldLayout?.Id);
        Assert.Equal(round.Props.Select(p => (p.Type.Id, p.Position, p.Yaw)), level.Props.Take(round.Props.Count).Select(p => (p.Type.Id, p.Position, p.Yaw)));
        foreach (FrontLineEnd end in site.Ends)
        {
            // Something to stand behind all along each line: at crouching height, from behind it, most of it stops a ball.
            var world = new CollisionWorld();
            level.BuildCollision(world);
            int stopped = 0;
            const int probes = 40;
            for (int i = 0; i < probes; i++)
            {
                Vector3 at = end.Middle + end.Across * (((i + 0.5f) / probes * 2f - 1f) * end.HalfWidth);
                at.Y = (level.Terrain?.HeightAt(at.X, at.Z) ?? at.Y) + 0.7f;
                stopped += world.SweepSphere(at - end.Forward * 1.6f, at + end.Forward * 1.6f, 0.02f, out _) ? 1 : 0;
            }

            Assert.True(stopped >= probes * 0.7f, $"only {stopped} of {probes} balls stopped by the barrier at {end.Middle}");
        }
    }

    [Theory]
    [InlineData("\"place\": \"yard\",\n      \"rect_m\"", "\"place\": \"nowhere\",\n      \"rect_m\"", "nowhere")]
    [InlineData("\"rect_m\": [-19.5, -10, 25.5, 39.5]", "\"rect_m\": [-190.5, -10, 25.5, 39.5]", "rect_m")]
    [InlineData("\"barrier_m\": [[7.9, 33], [20.1, 33]]", "\"barrier_m\": [[7.9, 0], [20.1, 0]]", "face each other")]
    [InlineData("{ \"barrier_m\": [[-0.5, -4], [8.1, -4]], \"depth_m\": 5.5 },", "", "two ends")]
    public void A_front_line_that_cant_be_played_is_refused_with_the_reason(string from, string to, string says)
    {
        string text = TestData.Source.ReadAllText("levels/oxbarrow_works.jsonc");
        Assert.Contains(from, text);
        DataException error = Assert.Throws<DataException>(() =>
            GameData.Load(new EditedDataSource(TestData.Source).Edit("levels/oxbarrow_works.jsonc", t => t.Replace(from, to))));
        Assert.Contains(says, error.Message);
    }

    [Theory]
    [InlineData("\"defaultBalls\": 100", "\"defaultBalls\": 75", "defaultBalls")]
    [InlineData("\"pointsToWin\": 3", "\"pointsToWin\": 0", "pointsToWin")]
    [InlineData("\"sendBackMost_s\": 10", "\"sendBackMost_s\": 2", "sendBackMost_s")]
    [InlineData("\"balls\": [50, 100, 200]", "\"balls\": [50, 100, 2000]", "balls")]
    public void Rules_that_make_no_sense_are_refused(string from, string to, string says)
    {
        DataException error = Assert.Throws<DataException>(() =>
            GameData.Load(new EditedDataSource(TestData.Source).Edit("rules.jsonc", t => t.Replace(from, to))));
        Assert.Contains(says, error.Message);
    }
}
