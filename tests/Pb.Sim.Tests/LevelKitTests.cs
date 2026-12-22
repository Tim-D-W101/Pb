using System.Numerics;
using Pb.Sim.Collision;
using Pb.Sim.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Xunit;

namespace Pb.Sim.Tests;

public class LevelKitTests
{
    private static readonly MaterialRef Concrete = new(0, TestData.Config.Surfaces.Get("concrete"));

    private static float BallRadius => TestData.Config.Projectile.Radius;

    private static LevelLayout Level => TestData.Data.Levels["oxbarrow_works"];

    private static CollisionWorld WorldOf(IEnumerable<LevelPrimitive> primitives)
    {
        var world = new CollisionWorld();
        foreach (LevelPrimitive p in primitives.Where(p => p.Has(PrimitiveFlags.Paint)))
        {
            world.Add(p.CreateShape(), p.Surface, "test");
        }

        world.Build();
        return world;
    }

    private static List<LevelPrimitive> SingleWall(params OpeningSpec[] openings)
    {
        var sink = new PrimitiveSink();
        KitGeometry.Wall(sink, PlanFrame.Identity, new[] { new Vector2(0, 0), new Vector2(6, 0) }, false, 0.3f, 0f, 3f, Concrete, openings, 0);
        return sink.Items;
    }

    /// <summary>
    /// A pitched roof is where it's drawn: a ball dropped on it breaks on the slope over that point, one through a hole in it
    /// doesn't, one at the gable breaks on the triangle and not on the air beside it, and nobody walks on any of it.
    /// </summary>
    [Fact]
    public void APitchedRoofStopsPaintWhereItIs()
    {
        var sink = new PrimitiveSink();
        // 10 m along x by 6 m, eaves at 3 m, rising 1.5 m to a ridge at z = 0; a 1 m hole on the south slope.
        KitGeometry.PitchedRoof(sink, PlanFrame.Identity, new Vector4(-5, -3, 5, 3), new[] { new Vector4(1, 1, 2, 2) }, 3f, 1.5f, Concrete, Concrete, 0);
        CollisionWorld world = WorldOf(sink.Items);

        Assert.True(world.SweepSphere(new Vector3(-2, 10, 1.5f), new Vector3(-2, 0, 1.5f), BallRadius, out SweepHit slope));
        Assert.InRange(slope.Point.Y, 3.7f, 3.8f); // half way down the slope
        Assert.True(slope.Normal.Z > 0.2f && slope.Normal.Y > 0.8f);
        Assert.False(world.SweepSphere(new Vector3(1.5f, 10, 1.5f), new Vector3(1.5f, 0, 1.5f), BallRadius, out _));

        Assert.True(world.SweepSphere(new Vector3(-10, 3.3f, 0), new Vector3(0, 3.3f, 0), BallRadius, out SweepHit gable));
        Assert.InRange(gable.Point.X, -5.01f, -4.9f);
        Assert.False(world.SweepSphere(new Vector3(-10, 4.2f, 2.4f), new Vector3(10, 4.2f, 2.4f), BallRadius, out _));
        Assert.DoesNotContain(sink.Items, p => p.Has(PrimitiveFlags.Walk));
    }

    /// <summary>
    /// The openings an open pitched roof lets the sky in by lie in its slopes, over the hole they're for: one across the ridge
    /// is two, one each side, both facing up and out.
    /// </summary>
    [Fact]
    public void AnOpenRoofsHolesLieInItsSlopes()
    {
        var sink = new PrimitiveSink();
        KitGeometry.SlopeHoles(sink, PlanFrame.Identity, new Vector4(-5, -3, 5, 3), new[] { new Vector4(1, -1, 2, 1) }, 3f, 1.5f, 0);

        Assert.Equal(2, sink.Apertures.Count);
        foreach (Aperture a in sink.Apertures)
        {
            Assert.Equal(ApertureKind.RoofHole, a.Kind);
            Assert.Equal(1.5f, a.Center.X, 3);
            Assert.Equal(4.25f, a.Center.Y, 3); // a metre short of the ridge the slope is at 4, at the ridge 4.5
            Assert.Equal(1f, MathF.Abs(a.Center.Z) * 2f, 3);
            Assert.True(a.Normal.Y > 0.8f && a.Normal.Z * a.Center.Z > 0f, $"{a.Normal} at {a.Center}");
            // Its corners are the hole's, one edge on the ridge.
            Assert.Equal(new[] { 4f, 4.5f }, new[] { a.At(0f, -1f).Y, a.At(0f, 1f).Y }.Order().Select(y => MathF.Round(y, 3)));
        }
    }

    /// <summary>
    /// An upper floor with a ceiling is one slab to a ball and to feet, in two materials: its own on top, the ceiling's from the
    /// room below, and no gap or step between them. A floor too thin to be two is refused, by file and key.
    /// </summary>
    [Fact]
    public void AFloorsCeilingIsItsUnderside()
    {
        PlacedBuilding office = Level.Buildings.Single(b => b.Template.Id == "office_block");
        LevelPrimitive[] floor = Level.Primitives.Where(p => p.Owner == office.Owner && p.Role == PrimitiveRole.Floor && p.Has(PrimitiveFlags.Walk)).ToArray();
        string Looks(LevelPrimitive p) => Level.Materials[p.Material].Id;
        LevelPrimitive[] tops = floor.Where(p => Looks(p) == office.Template.Def.FloorMaterial).ToArray();
        LevelPrimitive[] ceilings = floor.Where(p => Looks(p) == "plaster_peeling").ToArray();
        Assert.NotEmpty(tops);
        Assert.Equal(tops.Length, ceilings.Length);
        Assert.All(tops, p => Assert.Equal(3.2f, p.Bounds.Max.Y, 3));
        Assert.All(ceilings, p => Assert.Equal(tops[0].Bounds.Min.Y, p.Bounds.Max.Y, 4));
        Assert.All(ceilings, p => Assert.Equal(3.2f - office.Template.Def.SlabThickness_m, p.Bounds.Min.Y, 3));

        var thin = new EditedDataSource(TestData.Source).Edit("kit/buildings/office_block.jsonc",
            s => s.Replace("\"elevation_m\": 3.2, \"rect_m\"", "\"elevation_m\": 3.2, \"thickness_m\": 0.04, \"rect_m\""));
        DataException ex = Assert.Throws<DataException>(() => GameData.Load(thin));
        Assert.Contains("office_block.jsonc", ex.Message);
        Assert.Contains("ceilingMaterial", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DoorLeavesTwoPiersAndALintel()
    {
        List<LevelPrimitive> pieces = SingleWall(new OpeningSpec(0, 3f, 1f, 0f, 2.1f, OpeningKind.Door));

        Assert.Equal(3, pieces.Count);
        Aabb[] boxes = pieces.Select(p => p.Bounds).OrderBy(b => b.Min.X).ThenBy(b => b.Min.Y).ToArray();
        // Left pier 0–2.5 m, lintel 2.5–3.5 m above 2.1 m, right pier 3.5–6 m.
        Assert.Equal(0f, boxes[0].Min.X, 3);
        Assert.Equal(2.5f, boxes[0].Max.X, 3);
        Assert.Equal(2.5f, boxes[1].Min.X, 3);
        Assert.Equal(3.5f, boxes[1].Max.X, 3);
        Assert.Equal(2.1f, boxes[1].Min.Y, 3);
        Assert.Equal(3f, boxes[1].Max.Y, 3);
        Assert.Equal(3.5f, boxes[2].Min.X, 3);
        Assert.Equal(6f, boxes[2].Max.X, 3);
        Assert.All(boxes, b => Assert.Equal(0.3f, b.Max.Z - b.Min.Z, 3));
    }

    [Fact]
    public void BallThroughAWindowPassesAndOneBesideItHits()
    {
        CollisionWorld world = WorldOf(SingleWall(new OpeningSpec(0, 3f, 1.4f, 0.9f, 1.2f, OpeningKind.Window)));

        // Through the middle of the window (x = 3, y = 1.5): clear.
        Assert.False(world.SweepSphere(new Vector3(3f, 1.5f, -2f), new Vector3(3f, 1.5f, 2f), BallRadius, out _));
        // Half a metre beside it, and just below the sill: both hit the wall's face.
        Assert.True(world.SweepSphere(new Vector3(1.8f, 1.5f, -2f), new Vector3(1.8f, 1.5f, 2f), BallRadius, out SweepHit beside));
        Assert.Equal(-0.15f - BallRadius, beside.Point.Z, 3);
        Assert.True(world.SweepSphere(new Vector3(3f, 0.8f, -2f), new Vector3(3f, 0.8f, 2f), BallRadius, out _));
        // Just inside the window's edge passes; just outside hits.
        Assert.False(world.SweepSphere(new Vector3(2.3f + BallRadius + 0.005f, 1.5f, -2f), new Vector3(2.3f + BallRadius + 0.005f, 1.5f, 2f), BallRadius, out _));
        Assert.True(world.SweepSphere(new Vector3(2.3f + BallRadius - 0.005f, 1.5f, -2f), new Vector3(2.3f + BallRadius - 0.005f, 1.5f, 2f), BallRadius, out _));
    }

    [Fact]
    public void RailingStopsBallsAtItsMembersAndLetsThemThroughBetween()
    {
        var sink = new PrimitiveSink();
        KitGeometry.Railing(sink, PlanFrame.Identity, new[] { new Vector2(0, 0), new Vector2(4, 0) }, false, 0.05f, 1.5f,
            0f, 1.1f, Concrete, new[] { new OpeningSpec(0, 3.3f, 0.6f, 0f, float.NaN, OpeningKind.Gap) }, 0);
        CollisionWorld world = WorldOf(sink.Items);
        bool Hits(float x, float y) => world.SweepSphere(new Vector3(x, y, -2f), new Vector3(x, y, 2f), BallRadius, out _);

        // Posts at 0, 1.5 and 2.975 (beside the gap from 3.0 to 3.6), then 3.625 and 4.0.
        Assert.True(Hits(1.5f, 0.8f));
        Assert.True(Hits(2.975f, 0.8f));
        Assert.True(Hits(3.625f, 0.8f));
        // Between posts: the top rail, mid rail and toe board stop paint; the bays between them don't.
        Assert.True(Hits(0.8f, 1.08f));
        Assert.True(Hits(0.8f, 0.55f));
        Assert.True(Hits(0.8f, 0.05f));
        Assert.False(Hits(0.8f, 0.8f));
        Assert.False(Hits(0.8f, 0.3f));
        // Nothing at all in the gap.
        Assert.False(Hits(3.3f, 0.55f));
        Assert.False(Hits(3.3f, 1.08f));
        // A railing blocks walking but is neither cover nor an occluder.
        Assert.All(sink.Items, p =>
        {
            Assert.True(p.Has(PrimitiveFlags.Walk));
            Assert.False(p.Has(PrimitiveFlags.Cover));
            Assert.False(p.Has(PrimitiveFlags.Occluder));
        });
    }

    [Fact]
    public void ClosedRectangleCornersAreSolid()
    {
        var sink = new PrimitiveSink();
        KitGeometry.Wall(sink, PlanFrame.Identity, new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 3), new Vector2(0, 3) },
            true, 0.3f, 0f, 2.5f, Concrete, Array.Empty<OpeningSpec>(), 0);
        CollisionWorld world = WorldOf(sink.Items);

        // Diagonal shots at every outer corner hit the wall rather than slipping between segments.
        foreach (Vector2 corner in new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 3), new Vector2(0, 3) })
        {
            var centre = new Vector3(2f, 1f, 1.5f);
            var c = new Vector3(corner.X, 1f, corner.Y);
            Vector3 outside = c + Vector3.Normalize(c - centre) * 2f;
            Assert.True(world.SweepSphere(outside, centre, BallRadius, out SweepHit hit));
            Assert.True(Vector3.Distance(hit.Point, c) < 0.3f, $"corner {corner}: hit at {hit.Point}");
        }
    }

    [Fact]
    public void BuildingYawRotatesItsGeometry()
    {
        var plain = new PrimitiveSink();
        var turned = new PrimitiveSink();
        Vector2[] points = { new(0, 0), new(5, 0) };
        KitGeometry.Wall(plain, new PlanFrame(new Vector3(10, 0, 0), 0f), points, false, 0.2f, 0f, 3f, Concrete, Array.Empty<OpeningSpec>(), 0);
        KitGeometry.Wall(turned, new PlanFrame(new Vector3(10, 0, 0), MathF.PI / 2f), points, false, 0.2f, 0f, 3f, Concrete, Array.Empty<OpeningSpec>(), 0);

        // A wall along local +X ends up along world −Z after a 90° (left) turn about the origin.
        Assert.Equal(new Vector3(12.5f, 1.5f, 0f), plain.Items[0].Center);
        Vector3 c = turned.Items[0].Center;
        Assert.Equal(10f, c.X, 4);
        Assert.Equal(-2.5f, c.Z, 4);
        Aabb b = turned.Items[0].Bounds;
        Assert.Equal(5f, b.Max.Z - b.Min.Z, 3);
        Assert.Equal(0.2f, b.Max.X - b.Min.X, 3);
    }

    [Fact]
    public void SlabHolesAreSubtractedExactly()
    {
        var rng = new Pcg32(SeedHash.Shot(7, 0, 0));
        for (int trial = 0; trial < 200; trial++)
        {
            var rect = new Vector4(0f, 0f, 10f, 8f);
            var holes = new List<Vector4>();
            int count = (int)(rng.NextUInt() % 4);
            for (int i = 0; i < count; i++)
            {
                float x0 = rng.NextFloat() * 9f, z0 = rng.NextFloat() * 7f;
                holes.Add(new Vector4(x0, z0, x0 + 0.3f + rng.NextFloat() * 4f, z0 + 0.3f + rng.NextFloat() * 4f));
            }

            List<Vector4> pieces = KitGeometry.SubtractHoles(rect, holes);

            // Sample a grid: every point is covered by exactly one piece iff it's outside every hole.
            for (float x = 0.05f; x < 10f; x += 0.1f)
            {
                for (float z = 0.05f; z < 8f; z += 0.1f)
                {
                    bool inHole = holes.Any(h => x > h.X && x < h.Z && z > h.Y && z < h.W);
                    int covering = pieces.Count(p => x > p.X && x < p.Z && z > p.Y && z < p.W);
                    Assert.Equal(inHole ? 0 : 1, covering);
                }
            }
        }
    }

    [Fact]
    public void StairRampRunsAlongTheStepNosings()
    {
        var sink = new PrimitiveSink();
        KitGeometry.Stairs(sink, PlanFrame.Identity, new Vector2(0f, 0f), 0f, 1.2f, 4.8f, 3.2f, 16, 0f, Concrete, 0);

        LevelPrimitive[] walkable = sink.Items.Where(p => p.Role == PrimitiveRole.Ramp).ToArray();
        Assert.All(walkable, p => Assert.Equal(PrimitiveFlags.Walk, p.Flags));
        LevelPrimitive ramp = walkable.OrderByDescending(p => p.HalfExtents.Z).First();
        Assert.Equal(16, sink.Items.Count(p => p.Role == PrimitiveRole.Stair && p.Has(PrimitiveFlags.Paint)));

        // The ramp's top surface passes through the middle of every tread (stairs climb toward −Z) and
        // meets the ground half a tread in front of the first step.
        Vector3 up = Vector3.Transform(Vector3.UnitY, ramp.Rotation);
        float Above(Vector3 point) => Vector3.Dot(point - ramp.Center, up) - ramp.HalfExtents.Y;
        for (int k = 1; k <= 16; k++)
        {
            float height = Above(new Vector3(0f, k * 0.2f, -(k - 0.5f) * 0.3f));
            Assert.True(MathF.Abs(height) < 0.01f, $"step {k}: {height:0.000} m off the ramp");
        }

        Assert.True(MathF.Abs(Above(new Vector3(0f, 0f, 0.15f))) < 0.01f);

        // The flat top piece is flush with the top step and reaches its far edge.
        LevelPrimitive top = walkable.OrderBy(p => p.HalfExtents.Z).First();
        Assert.Equal(3.2f, top.Bounds.Max.Y, 3);
        Assert.Equal(-4.8f, top.Bounds.Min.Z, 3);
    }

    [Fact]
    public void NobodyWalksUnderOrIntoAFlightButItsRampStaysClear()
    {
        var sink = new PrimitiveSink();
        KitGeometry.Stairs(sink, PlanFrame.Identity, new Vector2(0f, 0f), 0f, 1.2f, 4.8f, 3.2f, 16, 0f, Concrete, 0);
        var walk = new CollisionWorld();
        foreach (LevelPrimitive p in sink.Items.Where(p => p.Has(PrimitiveFlags.Walk)))
        {
            walk.Add(p.CreateShape(), default, "walk");
        }

        walk.Build();

        // Under the top half of the flight there's headroom below the ramp, but the drawn steps are
        // solid there: anywhere a body would stand on the floor under the flight is solid for walking.
        foreach (float z in new[] { -2.5f, -3.5f, -4.4f })
        {
            foreach (float y in new[] { 0.3f, 0.9f, 1.5f })
            {
                Assert.True(walk.SweepSphere(new Vector3(0.4f, y, z), new Vector3(0.4f, y, z), 0f, out _), $"open under the flight at y = {y}, z = {z}");
            }
        }

        // The ramp's surface stays clear: the solid under it stays just below, so it never catches a foot.
        LevelPrimitive ramp = sink.Items.Where(p => p.Role == PrimitiveRole.Ramp).OrderByDescending(p => p.HalfExtents.Z).First();
        Vector3 up = Vector3.Transform(Vector3.UnitY, ramp.Rotation);
        Vector3 along = Vector3.Transform(-Vector3.UnitZ, ramp.Rotation);
        Vector3 surface = ramp.Center + up * ramp.HalfExtents.Y;
        var under = new CollisionWorld();
        foreach (LevelPrimitive p in sink.Items.Where(p => p.Has(PrimitiveFlags.Walk) && p.Role == PrimitiveRole.Ramp && p.HalfExtents.Z < ramp.HalfExtents.Z))
        {
            under.Add(p.CreateShape(), default, "under");
        }

        under.Build();
        for (float s = -ramp.HalfExtents.Z; s <= ramp.HalfExtents.Z; s += 0.05f)
        {
            foreach (float x in new[] { -0.55f, 0f, 0.55f })
            {
                Vector3 foot = surface + along * s + new Vector3(x, 0f, 0f) + up * 0.005f;
                Assert.False(under.SweepSphere(foot, foot, 0f, out _), $"the solid under the flight pokes through the ramp {s:0.00} m along it");
            }
        }
    }

    [Fact]
    public void LevelOneBuildsWithEverySystemFed()
    {
        LevelLayout level = Level;
        Assert.Equal("Oxbarrow Works", level.DisplayName);
        Assert.True(level.Primitives.Count > 400, $"only {level.Primitives.Count} primitives");
        Assert.Contains(level.Primitives, p => p.Role == PrimitiveRole.Ramp);
        Assert.Contains(level.Primitives, p => p.Has(PrimitiveFlags.Occluder));
        Assert.Contains(level.Primitives, p => p.Has(PrimitiveFlags.Cover));
        Assert.Equal(4, level.Primitives.Count(p => p.Role == PrimitiveRole.Boundary));
        Assert.True(level.OpponentSpawns.Count >= 9, "need at least nine opponent spawns for Hard");
        Assert.All(level.Props, prop => Assert.True(prop.PrimitiveCount > 0));
        Assert.Equal("office, upstairs", level.AreaAt(new Vector3(-40f, 4f, 16f))?.Name);
        Assert.Equal("the yard", level.AreaAt(new Vector3(0f, 1f, 10f))?.Name);
    }

    [Fact]
    public void ApertureIsRecordedWhereTheWallOpeningIs()
    {
        var sink = new PrimitiveSink();
        var frame = new PlanFrame(new Vector3(10f, 0f, 5f), MathF.PI / 2f);
        KitGeometry.Wall(sink, frame, new[] { new Vector2(0, 0), new Vector2(6, 0) }, false, 0.3f, 1f, 3f, Concrete,
            new[] { new OpeningSpec(0, 2f, 1.4f, 0.9f, 1.2f, OpeningKind.Window) }, 7);

        Aperture window = Assert.Single(sink.Apertures);
        Assert.Equal(ApertureKind.Window, window.Kind);
        Assert.Equal(7, window.Owner);
        // 2 m along local +x, which a quarter turn left points at world −z; from 1.9 m to 3.1 m up.
        Assert.Equal(10f, window.Center.X, 3);
        Assert.Equal(3f, window.Center.Z, 3);
        Assert.Equal(2.5f, window.Center.Y, 3);
        Assert.Equal(0.7f, window.HalfWidth, 3);
        Assert.Equal(0.6f, window.HalfHeight, 3);
        Assert.Equal(1f, MathF.Abs(window.Normal.X), 3);

        CollisionWorld world = WorldOf(sink.Items);
        Vector3 n = window.Normal;
        Assert.False(world.SweepSphere(window.Center - n, window.Center + n, BallRadius, out _), "through the middle");
        foreach (Vector3 beside in new[] { window.At(1.15f, 0f), window.At(-1.15f, 0f), window.At(0f, 1.2f), window.At(0f, -1.2f) })
        {
            Assert.True(world.SweepSphere(beside - n, beside + n, BallRadius, out _), $"beside the window at {beside}");
        }
    }

    /// <summary>
    /// Every window, door, gap and roof hole in Oxbarrow Works is clear of walls and roofs, and a few
    /// are checked against their files.
    /// </summary>
    [Fact]
    public void LevelOneAperturesMatchTheFilesAndAreOpen()
    {
        LevelLayout level = Level;
        var shell = new CollisionWorld();
        foreach (LevelPrimitive p in level.Primitives.Where(p => p.Has(PrimitiveFlags.Paint) && p.Role is PrimitiveRole.Wall or PrimitiveRole.Roof))
        {
            shell.Add(p.CreateShape(), p.Surface, level.Owners[p.Owner]);
        }

        shell.Build();
        foreach (Aperture a in level.Apertures)
        {
            Vector3 n = a.Normal * 0.4f;
            Assert.False(shell.SweepSphere(a.Center - n, a.Center + n, BallRadius, out SweepHit hit),
                $"{a.Kind} of {level.Owners[a.Owner]} at {a.Center} is blocked by {(hit.ColliderId >= 0 ? shell.Colliders[hit.ColliderId].Name : "?")}");
        }

        // Perimeter wall, north: a 5 m stretch knocked down to 1.3 m (of 3 m) at x = −20.
        Aperture knocked = Assert.Single(level.Apertures, a => a.Kind == ApertureKind.Window && MathF.Abs(a.Center.Z + 40f) < 0.01f);
        Assert.Equal(-20f, knocked.Center.X, 3);
        Assert.Equal(2.15f, knocked.Center.Y, 3);
        Assert.Equal(2.5f, knocked.HalfWidth, 3);
        Assert.Equal(0.85f, knocked.HalfHeight, 3);

        // The warehouse (placed at x −34, z −36): twelve clerestory windows and two holes in the roof, which is open to its
        // slopes, so each hole is an opening in them: the big one, across the ridge, is two.
        Aperture[] warehouse = level.Apertures.Where(a => level.Owners[a.Owner] == "warehouse#0").ToArray();
        Assert.Equal(12, warehouse.Count(a => a.Kind == ApertureKind.Window));
        Aperture[] holes = warehouse.Where(a => a.Kind == ApertureKind.RoofHole).OrderBy(a => a.Center.Z).ToArray();
        Assert.Equal(3, holes.Length);
        // The slopes climb 2.6 m over 12.3 m from the flat roof's top at 8.15 m to the ridge at z = −24.
        const float rise = 2.6f, span = 12.3f;
        foreach ((Aperture hole, float x, float z) in new[] { (holes[0], -14f, -27f), (holes[1], -14f, -22f), (holes[2], -1f, -19f) })
        {
            var at = new Vector3(x, 8.15f + rise * (1f - MathF.Abs(z + 24f) / span), z);
            Assert.True(Vector3.Distance(at, hole.Center) < 0.001f, $"a hole at {hole.Center}, not {at}");
            Assert.Equal(MathF.Cos(MathF.Atan2(rise, span)), hole.Normal.Y, 3);
        }

        Assert.Equal(6f, holes[0].HalfWidth, 3);
        Assert.Equal(3f * MathF.Sqrt(1f + rise * rise / (span * span)), holes[0].HalfHeight, 3);
        Vector3 roofBeside = holes[0].At(1.2f, 0f);
        Assert.True(shell.SweepSphere(roofBeside + Vector3.UnitY, roofBeside - Vector3.UnitY, BallRadius, out _), "roof beside the hole");
    }

    /// <summary>Spawns, patrol points and pickups must be in open space and standing on something.</summary>
    [Fact]
    public void LevelOnePointsAreInOpenSpaceOnAFloor()
    {
        LevelLayout level = Level;
        var world = new CollisionWorld();
        level.BuildCollision(world);

        var points = new List<(string Name, Vector3 Position, float Clearance)>
        {
            ("player spawn", level.PlayerSpawn, 0.3f),
            ("dead zone", level.DeadZone, 0.3f),
        };
        points.AddRange(level.OpponentSpawns.Select(s => ($"spawn {s.Id}", s.Position, 0.3f)));
        points.AddRange(level.Patrols.SelectMany(p => p.Points.Select((pt, i) => ($"patrol {p.Id}[{i}]", pt, 0.3f))));
        points.AddRange(level.Pickups.Select(p => ($"pickup {p.Id}", p.Position, 0.25f)));

        foreach ((string name, Vector3 position, float clearance) in points)
        {
            foreach (float height in new[] { 0.4f, 1.0f, 1.5f })
            {
                Vector3 probe = position + new Vector3(0f, height, 0f);
                Assert.False(world.SweepSphere(probe, probe, clearance, out SweepHit hit),
                    $"{name} at {position} overlaps {world.Colliders[hit.ColliderId].Name} at {height} m");
            }

            Assert.True(world.SweepSphere(position + new Vector3(0f, 0.3f, 0f), position - new Vector3(0f, 0.3f, 0f), 0.01f, out SweepHit floor),
                $"{name} at {position} is not standing on anything");
            Assert.True(floor.Point.Y >= position.Y - 0.25f && floor.Point.Y <= position.Y + 0.25f, $"{name}: floor at {floor.Point.Y}");
        }
    }

    [Fact]
    public void LongSweepsMatchTheBruteForceReference()
    {
        var world = new CollisionWorld();
        Level.BuildCollision(world);
        var rng = new Pcg32(SeedHash.Shot(11, 1, 2));
        Aabb b = Level.Bounds;
        for (int i = 0; i < 5000; i++)
        {
            Vector3 Random() => new(
                b.Min.X + rng.NextFloat() * (b.Max.X - b.Min.X),
                rng.NextFloat() * 12f,
                b.Min.Z + rng.NextFloat() * (b.Max.Z - b.Min.Z));
            Vector3 from = Random(), to = Random();
            float radius = i % 3 == 0 ? 0f : BallRadius;

            bool fast = world.SweepSphere(from, to, radius, out SweepHit a);
            bool slow = world.SweepSphereBruteForce(from, to, radius, out SweepHit r);
            Assert.Equal(slow, fast);
            if (slow)
            {
                Assert.Equal(r.T, a.T, 5);
            }
        }
    }

    [Fact]
    public void CornersSharperThanNinetyDegreesAreRejected()
    {
        var source = new EditedDataSource(TestData.Source).Edit("kit/buildings/guardhouse.jsonc",
            s => s.Replace("[[0, 0], [6, 0], [6, 5], [0, 5]]", "[[0, 0], [6, 0], [1, 2], [0, 5]]"));

        DataException ex = Assert.Throws<DataException>(() => GameData.Load(source));
        Assert.Contains("kit/buildings/guardhouse.jsonc", ex.Message);
        Assert.Contains("walls[0].points_m", ex.Message);
        Assert.Contains("more than 90°", ex.Message);
    }

    [Fact]
    public void OpeningsThatRunPastTheirSegmentAreRejected()
    {
        var source = new EditedDataSource(TestData.Source).Edit("kit/buildings/guardhouse.jsonc",
            s => s.Replace("{ \"segment\": 1, \"at_m\": 2.5, \"width_m\": 0.9", "{ \"segment\": 1, \"at_m\": 4.8, \"width_m\": 0.9"));

        DataException ex = Assert.Throws<DataException>(() => GameData.Load(source));
        Assert.Contains("walls[0].openings[0].at_m", ex.Message);
    }

    [Fact]
    public void UnknownReferencesNameTheFileAndKey()
    {
        var badMaterial = new EditedDataSource(TestData.Source).Edit("kit/buildings/pump_house.jsonc",
            s => s.Replace("\"material\": \"corrugated_grey\"", "\"material\": \"corrugated_gray\""));
        DataException ex = Assert.Throws<DataException>(() => GameData.Load(badMaterial));
        Assert.Contains("kit/buildings/pump_house.jsonc: roof.material: unknown material 'corrugated_gray'", ex.Message);

        var badProp = new EditedDataSource(TestData.Source).Edit("levels/oxbarrow_works.jsonc",
            s => s.Replace("\"prop\": \"car_wreck\", \"position_m\": [21", "\"prop\": \"car_wreek\", \"position_m\": [21"));
        ex = Assert.Throws<DataException>(() => GameData.Load(badProp));
        Assert.Contains("levels/oxbarrow_works.jsonc", ex.Message);
        Assert.Contains("unknown prop 'car_wreek'", ex.Message);

        var badSurface = new EditedDataSource(TestData.Source).Edit("kit/materials.jsonc",
            s => s.Replace("\"surface\": \"rubber\"", "\"surface\": \"rubbr\""));
        ex = Assert.Throws<DataException>(() => GameData.Load(badSurface));
        Assert.Contains("kit/materials.jsonc", ex.Message);
        Assert.Contains("unknown surface 'rubbr'", ex.Message);
    }

    [Fact]
    public void PropsDrawnByAShapeKeepTheirCollidersButAreNotDrawnAsGreybox()
    {
        static IEnumerable<LevelPrimitive> PrimitivesOf(LevelLayout level, string prop) =>
            level.Props.Where(p => p.Type.Id == prop).SelectMany(p => level.Primitives.Skip(p.FirstPrimitive).Take(p.PrimitiveCount));

        // Pallets and crates are drawn by shapes built in code: paint and walking still hit their colliders.
        foreach (string prop in new[] { "pallet_stack", "crate_large", "car_wreck" })
        {
            LevelPrimitive[] parts = PrimitivesOf(Level, prop).ToArray();
            Assert.NotEmpty(parts);
            Assert.All(parts, p => Assert.True(p.Has(PrimitiveFlags.Paint) && p.Has(PrimitiveFlags.Walk) && !p.Has(PrimitiveFlags.Render), prop));
        }

        // Without a shape (and no model), the colliders are drawn again.
        var noShape = new EditedDataSource(TestData.Source).Edit("kit/props.jsonc",
            s => s.Replace("\"id\": \"crate_large\", \"displayName\": \"Large crate\", \"shape\": \"crate\"", "\"id\": \"crate_large\", \"displayName\": \"Large crate\""));
        LevelLayout edited = GameData.Load(noShape).Levels["oxbarrow_works"];
        Assert.All(PrimitivesOf(edited, "crate_large"), p => Assert.True(p.Has(PrimitiveFlags.Render)));
        Assert.All(PrimitivesOf(edited, "pallet_stack"), p => Assert.False(p.Has(PrimitiveFlags.Render)));
    }

    [Fact]
    public void TheLevelRecordsWhereEachBuildingStands()
    {
        // Presentation dresses buildings from their templates (gutters, trusses), so it needs each one's frame.
        Assert.Equal(new[] { "warehouse", "pump_house", "office_block", "guardhouse" }, Level.Buildings.Select(b => b.Template.Id));
        PlacedBuilding warehouse = Level.Buildings[0];
        Assert.Equal("warehouse#0", Level.Owners[warehouse.Owner]);
        Assert.Equal(new Vector3(-34f, 0f, -36f), warehouse.Frame.Origin);
        Assert.Contains(Level.Primitives, p => p.Owner == warehouse.Owner && p.Role == PrimitiveRole.Roof);
        Assert.NotNull(warehouse.Template.Def.Trusses);
    }

    [Fact]
    public void TheLevelRecordsItsWallRunsWithTheirDressing()
    {
        PlacedWall perimeter = Assert.Single(Level.Walls);
        Assert.Equal("wall#0", Level.Owners[perimeter.Owner]);
        Assert.True(perimeter.Def.Closed);
        Assert.NotNull(perimeter.Def.Dressing);
        Assert.Contains(Level.Primitives, p => p.Owner == perimeter.Owner && p.Role == PrimitiveRole.Wall);

        var badWire = new EditedDataSource(TestData.Source).Edit("levels/oxbarrow_works.jsonc",
            s => s.Replace("\"wire\": \"steel_rust\"", "\"wire\": \"razor_ribbon\""));
        DataException ex = Assert.Throws<DataException>(() => GameData.Load(badWire));
        Assert.Contains("oxbarrow_works.jsonc", ex.Message);
        Assert.Contains("wire", ex.Message);

        // A fallen gate lies by one of the wall's gap openings: an index past them is named by file and key.
        Assert.Equal(new[] { 0 }, perimeter.Def.Dressing!.FallenGates);
        var badGate = new EditedDataSource(TestData.Source).Edit("levels/oxbarrow_works.jsonc",
            s => s.Replace("\"fallenGates\": [0]", "\"fallenGates\": [40]"));
        DataException gate = Assert.Throws<DataException>(() => GameData.Load(badGate));
        Assert.Contains("oxbarrow_works.jsonc", gate.Message);
        Assert.Contains("dressing.fallenGates", gate.Message);
    }

    [Fact]
    public void SceneryPassesThroughAndItsMaterialsAreChecked()
    {
        Assert.NotNull(Level.Scenery);
        Assert.NotEmpty(Level.Scenery!.PowerLines!);
        Assert.NotEmpty(Level.Scenery.PoleLines!);

        var badPylon = new EditedDataSource(TestData.Source).Edit("levels/oxbarrow_works.jsonc",
            s => s.Replace("\"material\": \"steel_galvanised\"", "\"material\": \"unobtainium\""));
        DataException ex = Assert.Throws<DataException>(() => GameData.Load(badPylon));
        Assert.Contains("oxbarrow_works.jsonc", ex.Message);
        Assert.Contains("scenery", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BadGutterTrussLightOrSkirtingMaterialNamesTheFileAndKey()
    {
        var gutters = new EditedDataSource(TestData.Source).Edit("kit/buildings/pump_house.jsonc",
            s => s.Replace("\"gutters\": \"steel_rust\"", "\"gutters\": \"tin_foil\""));
        DataException ex = Assert.Throws<DataException>(() => GameData.Load(gutters));
        Assert.Contains("pump_house.jsonc", ex.Message);
        Assert.Contains("gutters", ex.Message);

        var trusses = new EditedDataSource(TestData.Source).Edit("kit/buildings/warehouse.jsonc",
            s => s.Replace("\"spacing_m\": 5.0", "\"spacing_m\": 0.2"));
        ex = Assert.Throws<DataException>(() => GameData.Load(trusses));
        Assert.Contains("warehouse.jsonc", ex.Message);
        Assert.Contains("spacing_m", ex.Message);

        var lights = new EditedDataSource(TestData.Source).Edit("kit/buildings/office_block.jsonc",
            s => s.Replace("\"ceilingLights\": \"enamel_white\"", "\"ceilingLights\": \"neon\""));
        ex = Assert.Throws<DataException>(() => GameData.Load(lights));
        Assert.Contains("office_block.jsonc", ex.Message);
        Assert.Contains("ceilingLights", ex.Message);

        var skirting = new EditedDataSource(TestData.Source).Edit("kit/buildings/office_block.jsonc",
            s => s.Replace("\"skirting\": \"enamel_white\"", "\"skirting\": \"marble\""));
        ex = Assert.Throws<DataException>(() => GameData.Load(skirting));
        Assert.Contains("office_block.jsonc", ex.Message);
        Assert.Contains("skirting", ex.Message);
    }

    [Fact]
    public void MarkingsPassThroughAndBadOnesNameTheFileAndKey()
    {
        GameData data = GameData.Load(TestData.Source);
        MarkingsDef markings = data.Kit.Buildings["warehouse"].Def.Markings!;
        Assert.NotEmpty(markings.Lines_m!);
        Assert.NotEmpty(markings.Hatches_m!);
        Assert.Contains(markings.Stencils!, s => s.Wall && s.Text == "BAY 1");
        Assert.NotEmpty(data.Levels["oxbarrow_works"].Markings!.Stencils!);

        var colour = new EditedDataSource(TestData.Source).Edit("kit/buildings/warehouse.jsonc",
            s => s.Replace("\"color\": \"#d4aa2c\"", "\"color\": \"yellow\""));
        DataException ex = Assert.Throws<DataException>(() => GameData.Load(colour));
        Assert.Contains("warehouse.jsonc", ex.Message);
        Assert.Contains("markings.color", ex.Message);

        var text = new EditedDataSource(TestData.Source).Edit("kit/buildings/warehouse.jsonc",
            s => s.Replace("\"text\": \"BAY 2\"", "\"text\": \"bay 2\""));
        ex = Assert.Throws<DataException>(() => GameData.Load(text));
        Assert.Contains("stencils[1].text", ex.Message);

        var hatch = new EditedDataSource(TestData.Source).Edit("kit/buildings/warehouse.jsonc",
            s => s.Replace("[6, 21.6, 10, 23.8]", "[10, 21.6, 6, 23.8]"));
        ex = Assert.Throws<DataException>(() => GameData.Load(hatch));
        Assert.Contains("hatches_m", ex.Message);
    }

    [Fact]
    public void BadTextureTintNamesTheFileAndKey()
    {
        // A material of its own, so changes to the shipped materials can't break the test.
        var source = new EditedDataSource(TestData.Source).Edit("kit/materials.jsonc", s => s.Replace("\"materials\": [",
            "\"materials\": [ { \"id\": \"tint_test\", \"surface\": \"concrete\", \"color\": \"#808080\", \"pattern\": \"plain\", " +
            "\"tile_m\": 1.0, \"roughness\": 0.9, \"weathering\": 0.5, \"tint\": \"rusty\" },"));
        DataException ex = Assert.Throws<DataException>(() => GameData.Load(source));
        Assert.Contains("kit/materials.jsonc", ex.Message);
        Assert.Contains("tint", ex.Message);
    }
}
