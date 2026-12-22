using System.Numerics;
using Pb.Sim.AI;
using Pb.Sim.Collision;
using Pb.Sim.Data;
using Pb.Sim.Events;
using Pb.Sim.Level;
using Pb.Sim.Players;
using Xunit.Abstractions;

namespace Pb.Sim.Tests;

/// <summary>The Sports Ground's field: its layouts of inflatable bunkers, the barriers its sides start behind, its nets, and that it's fair.</summary>
public class FieldTests
{
    private readonly ITestOutputHelper _out;

    public FieldTests(ITestOutputHelper output)
    {
        _out = output;
    }

    private static LevelLayout Ground => TestData.Data.Levels["sports_ground"];

    public static IEnumerable<object[]> Layouts() => Ground.Field!.Layouts.Select(l => new object[] { l.Id });

    /// <summary>The field as a round in <paramref name="layout"/> plays it (the place that names it).</summary>
    private static LevelLayout In(string layout) => Ground.ForPlace(Ground.Places.First(p => Ground.Field!.Layout(p.Layout).Id == layout));

    [Fact]
    public void Each_place_plays_its_layout_and_only_its_bunkers()
    {
        FieldSpec field = Ground.Field!;
        Assert.Equal(field.Layouts.Count, Ground.Places.Count);
        foreach (PlaceSpec place in Ground.Places)
        {
            LevelLayout level = Ground.ForPlace(place);
            Assert.Equal(place.Layout ?? field.Layouts[0].Id, level.FieldLayout!.Id);
            Assert.Equal(field.BasePrimitives + level.FieldLayout.Primitives.Count, level.Primitives.Count);
            Assert.Equal(field.BaseProps + level.FieldLayout.Props.Count, level.Props.Count);
            // Every bunker's prop names its own pieces, after the level's own.
            foreach (FieldBunker bunker in level.FieldLayout.Bunkers)
            {
                PropInstance prop = level.Props[bunker.PropIndex];
                Assert.Same(bunker.Prop, prop.Type);
                Assert.True(prop.FirstPrimitive >= field.BasePrimitives);
                Assert.True(prop.FirstPrimitive + prop.PrimitiveCount <= level.Primitives.Count);
                Assert.True(Vector3.Distance(bunker.Position, prop.Position) < 1e-4f);
            }
        }

        // Two fields, not one twice.
        IEnumerable<(string, Vector3)> Stood(string layout) => In(layout).FieldLayout!.Bunkers.Select(b => (b.Prop.Id, b.Position));
        Assert.NotEqual(Stood("classic"), Stood("crossfire"));
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public void Each_layout_is_made_whole_and_every_bunker_has_its_twin(string layoutId)
    {
        FieldLayoutSpec layout = Ground.Field!.Layout(layoutId);
        bool mirror = layout.Symmetry == FieldSymmetry.Mirror;
        Vector3 Twin(Vector3 p) => mirror ? new Vector3(p.X, p.Y, -p.Z) : new Vector3(-p.X, p.Y, -p.Z);
        List<LevelPrimitive> pieces = layout.Primitives.Where(p => p.Has(PrimitiveFlags.Paint)).ToList();
        Assert.NotEmpty(pieces);
        foreach (LevelPrimitive p in pieces)
        {
            // Its twin: the same piece on the twin's spot, its box the mirror (or the half turn) of this one's.
            Aabb b = p.Bounds;
            Vector3 min = mirror ? new Vector3(b.Min.X, b.Min.Y, -b.Max.Z) : new Vector3(-b.Max.X, b.Min.Y, -b.Max.Z);
            Vector3 max = mirror ? new Vector3(b.Max.X, b.Max.Y, -b.Min.Z) : new Vector3(-b.Min.X, b.Max.Y, -b.Min.Z);
            Assert.Contains(pieces, q => q.Kind == p.Kind && Vector3.Distance(q.HalfExtents, p.HalfExtents) < 1e-4f &&
                                         Vector3.Distance(q.Center, Twin(p.Center)) < 1e-3f &&
                                         Vector3.Distance(q.Bounds.Min, min) < 2e-3f && Vector3.Distance(q.Bounds.Max, max) < 2e-3f);
        }

        // Side 0's bunkers on its half, their twins on the other, and the rest (their own twins) on the halfway line.
        foreach (FieldBunker bunker in layout.Bunkers)
        {
            Assert.True(bunker.Side switch
            {
                0 => bunker.Position.Z >= 0f,
                1 => bunker.Position.Z <= 0f,
                _ => MathF.Abs(bunker.Position.Z) < 0.01f,
            }, $"{bunker.Prop.Id} at {bunker.Position} on side {bunker.Side}");
            Assert.Contains(bunker.Tags, t => t is "back" or "mid" or "front");
        }

        Assert.Equal(layout.Bunkers.Count(b => b.Side == 0), layout.Bunkers.Count(b => b.Side == 1));
        Assert.Equal(layout.Lanes.Count(l => l.Side == 0), layout.Lanes.Count(l => l.Side == 1));
        _out.WriteLine($"{layoutId}: {layout.Bunkers.Count} bunkers, {pieces.Count} pieces, {layout.Lanes.Count} lanes");
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public void Every_bunker_stops_paint_and_feet_and_gives_cover(string layoutId)
    {
        LevelLayout level = In(layoutId);
        NavGrid grid = NavGrid.Build(level, TestData.Data.Bots.Navigation);
        CoverSet cover = CoverSet.Build(level, grid, TestData.Config.Movement.StandEyeHeight, TestData.Config.Movement.CrouchEyeHeight);
        var world = new CollisionWorld();
        level.BuildCollision(world);
        foreach (FieldBunker bunker in level.FieldLayout!.Bunkers)
        {
            PropInstance prop = level.Props[bunker.PropIndex];
            float top = 0f;
            for (int i = prop.FirstPrimitive; i < prop.FirstPrimitive + prop.PrimitiveCount; i++)
            {
                LevelPrimitive p = level.Primitives[i];
                Assert.True(p.Has(PrimitiveFlags.Paint) && p.Has(PrimitiveFlags.Walk) && p.Has(PrimitiveFlags.Cover), $"{bunker.Prop.Id}: {p.Flags}");
                top = MathF.Max(top, p.Bounds.Max.Y);
                // Paint meets it where it stands: a ball dropped on its middle lands on it, not the ground.
                Vector3 middle = p.Center;
                Assert.True(world.SweepSphere(new Vector3(middle.X, 6f, middle.Z), new Vector3(middle.X, -0.5f, middle.Z), 0.0086f, out SweepHit hit) &&
                            hit.Point.Y > 0.5f, $"{bunker.Prop.Id} at {bunker.Position}: a ball from above lands at {hit.Point}");
                // Feet can't: the grid has nowhere to stand on the ground at its middle.
                Assert.True(grid.SpanAt(new Vector3(middle.X, 0f, middle.Z)) < 0, $"{bunker.Prop.Id} at {bunker.Position}: walkable inside it");
            }

            // Somewhere to hide behind it: a cover point by it (within a metre of its footprint), as tall as it hides you.
            bool By(Vector3 at)
            {
                for (int i = prop.FirstPrimitive; i < prop.FirstPrimitive + prop.PrimitiveCount; i++)
                {
                    Aabb b = level.Primitives[i].Bounds;
                    if (at.X > b.Min.X - 1f && at.X < b.Max.X + 1f && at.Z > b.Min.Z - 1f && at.Z < b.Max.Z + 1f)
                    {
                        return true;
                    }
                }

                return false;
            }

            List<CoverPoint> by = cover.Points.Where(c => By(c.Position)).ToList();
            Assert.True(by.Count > 0, $"no cover by the {bunker.Prop.Id} at {bunker.Position}");
            CoverHeight expected = top >= TestData.Config.Movement.StandEyeHeight + 0.1f ? CoverHeight.Full : CoverHeight.Half;
            Assert.Contains(by, c => c.Height == expected);
        }
    }

    [Fact]
    public void A_ball_leaving_the_nets_is_gone()
    {
        var sim = new SimWorld(TestData.Config, 7);
        sim.LoadLevel(Ground);
        Aabb nets = Ground.Bounds;
        // From the middle of the field, over the south net and the east one; and up, over the top.
        var shots = new[] { new Vector3(0f, 6f, 85f), new Vector3(85f, 4f, 3f), new Vector3(2f, 90f, 1f) };
        var gone = new List<SimEvent>();
        for (int i = 0; i < shots.Length; i++)
        {
            Assert.True(sim.SpawnRemoteShot(-1, (uint)(i + 1), 0, new Vector3(0f, 1.5f, 3f), shots[i], 0f, 0));
        }

        for (int t = 0; t < 600 && gone.Count < shots.Length; t++)
        {
            sim.Step(ReadOnlySpan<InputCommand>.Empty);
            gone.AddRange(sim.Events.Items.ToArray().Where(e => e.Type == SimEventType.BallDespawned));
            Assert.DoesNotContain(sim.Events.Items.ToArray(), e => e.Type is SimEventType.BallBroke or SimEventType.BallBounced);
            sim.Events.Clear();
        }

        Assert.Equal(shots.Length, gone.Count);
        Assert.All(gone, e =>
        {
            Assert.Equal((int)DespawnReason.OutOfBounds, e.Extra);
            Assert.False(nets.Contains(e.Position) && e.Position.Y < nets.Max.Y - 0.5f, $"gone at {e.Position}, inside the nets");
        });
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public void The_bots_grid_reaches_every_bunker_from_both_starts(string layoutId)
    {
        LevelLayout level = In(layoutId);
        NavGrid grid = NavGrid.Build(level, TestData.Data.Bots.Navigation);
        FieldSpec field = level.Field!;
        var path = new List<Vector3>();
        for (int side = 0; side < 2; side++)
        {
            Aabb box = field.StartBoxOf(side, 0f, 2f);
            Vector3 start = new((box.Min.X + box.Max.X) * 0.5f, 0f, (box.Min.Z + box.Max.Z) * 0.5f);
            Assert.True(grid.SpanAt(start) >= 0, $"side {side}'s start box has nowhere to stand at {start}");
            foreach (FieldBunker bunker in level.FieldLayout!.Bunkers)
            {
                // Just off it, on the side towards this side's start.
                float off = bunker.Prop.Colliders.Max(c => MathF.Max(c.HalfExtents.X, c.HalfExtents.Z)) + 0.7f;
                Vector3 toward = Vector3.Normalize(new Vector3(start.X - bunker.Position.X, 0f, start.Z - bunker.Position.Z));
                Vector3? goal = null;
                for (int k = 0; k < 8 && goal is null; k++)
                {
                    Vector3 way = Vector3.Transform(toward, Quaternion.CreateFromAxisAngle(Vector3.UnitY, k * MathF.PI / 4f));
                    Vector3 at = bunker.Position + way * off;
                    if (grid.SpanAt(at) >= 0)
                    {
                        goal = at;
                    }
                }

                Assert.True(goal is not null, $"nowhere to stand round the {bunker.Prop.Id} at {bunker.Position}");
                Assert.True(grid.FindPath(start, goal!.Value, path), $"no path from side {side}'s start to the {bunker.Prop.Id} at {bunker.Position}");
                Assert.True(Vector3.Distance(path[^1], goal.Value) < 1.5f, $"the path to the {bunker.Prop.Id} at {bunker.Position} stops short at {path[^1]}");
            }
        }
    }

    /// <summary>Places to stand in a side's start box, half a metre apart across it and in from its edges.</summary>
    private static List<Vector3> StartPlaces(int side)
    {
        Aabb box = Ground.Field!.StartBoxOf(side, 0f, 2f);
        var places = new List<Vector3>();
        for (float x = box.Min.X; x <= box.Max.X + 0.01f; x += 0.5f)
        {
            foreach (float back in new[] { 0.4f, 1.5f, 2.6f, 3.7f })
            {
                places.Add(new Vector3(x, 0f, side == 0 ? box.Min.Z + back : box.Max.Z - back));
            }
        }

        return places;
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public void Nobody_standing_in_one_start_box_sees_anyone_standing_in_the_other(string layoutId)
    {
        var world = new CollisionWorld();
        In(layoutId).BuildCollision(world);
        Vector3 eye = Vector3.UnitY * TestData.Config.Movement.StandEyeHeight;
        List<Vector3> south = StartPlaces(0), north = StartPlaces(1);
        var clear = new List<string>();
        foreach (Vector3 a in south)
        {
            foreach (Vector3 b in north)
            {
                if (!world.SweepSphere(a + eye, b + eye, 0.0086f, out _))
                {
                    clear.Add($"({a.X:0.0}, {a.Z:0.0}) to ({b.X:0.0}, {b.Z:0.0})");
                }
            }
        }

        _out.WriteLine($"{layoutId}: {south.Count * north.Count} lines between the start boxes, {clear.Count} clear");
        Assert.True(clear.Count == 0, $"{clear.Count} lines of sight the length of the field: {string.Join("; ", clear.Take(12))}");
    }

    [Fact]
    public void Each_side_starts_behind_a_barrier_as_good_as_the_others()
    {
        FieldSpec field = Ground.Field!;
        List<FieldBunker> south = field.StartWalls.Where(w => w.Side == 0).ToList(), north = field.StartWalls.Where(w => w.Side == 1).ToList();
        Assert.True(south.Count >= 3 && south.Count == north.Count, $"{south.Count} pieces at the south end, {north.Count} at the north");
        foreach (FieldBunker wall in south)
        {
            // The same piece at the other end, and on the other side of the middle: fair for a mirrored layout and a turned one.
            Assert.Contains(north, w => Vector3.Distance(w.Position, new Vector3(wall.Position.X, 0f, -wall.Position.Z)) < 1e-3f);
            Assert.Contains(south, w => Vector3.Distance(w.Position, new Vector3(-wall.Position.X, 0f, wall.Position.Z)) < 1e-3f);
        }

        // Every layout has them, as solid cover: standing you see over it, crouched you're hidden.
        foreach (PlaceSpec place in Ground.Places)
        {
            LevelLayout level = Ground.ForPlace(place);
            Aabb Of(FieldBunker wall) => level.Primitives[level.Props[wall.PropIndex].FirstPrimitive].Bounds;
            foreach (FieldBunker wall in field.StartWalls)
            {
                PropInstance prop = level.Props[wall.PropIndex];
                Assert.Same(wall.Prop, prop.Type);
                LevelPrimitive piece = level.Primitives[prop.FirstPrimitive];
                Assert.True(piece.Has(PrimitiveFlags.Paint) && piece.Has(PrimitiveFlags.Walk) && piece.Has(PrimitiveFlags.Cover));
                Assert.InRange(piece.Bounds.Max.Y, 1.2f, 1.4f);
                Assert.True(piece.Bounds.Max.Y > TestData.Config.Movement.CrouchEyeHeight + 0.15f && piece.Bounds.Max.Y < TestData.Config.Movement.StandEyeHeight - 0.15f);
                // In front of its start box, clear of it.
                Aabb box = field.StartBoxOf(wall.Side, 0f, 2f);
                Assert.True(wall.Side == 0 ? piece.Bounds.Max.Z <= box.Min.Z + 0.01f : piece.Bounds.Min.Z >= box.Max.Z - 0.01f);
            }

            // Wider than the box by more than a piece, with gaps a person fits through and no more.
            List<Aabb> row = south.Select(Of).OrderBy(b => b.Min.X).ToList();
            Assert.True(row[^1].Max.X - row[0].Min.X >= field.StartBox.X + 2f, $"the barrier spans {row[0].Min.X}…{row[^1].Max.X}, the box {field.StartBox.X} m");
            for (int i = 1; i < row.Count; i++)
            {
                Assert.InRange(row[i].Min.X - row[i - 1].Max.X, 0.85f, 1.4f);
            }
        }
    }

    /// <summary>The longest dash between one piece of cover and the next on the way up the field (m).</summary>
    private const float LongestDash = 7f;

    [Theory]
    [MemberData(nameof(Layouts))]
    public void A_side_can_move_up_from_cover_to_cover(string layoutId)
    {
        LevelLayout level = In(layoutId);
        FieldSpec field = level.Field!;
        Aabb Box(FieldBunker b)
        {
            PropInstance prop = level.Props[b.PropIndex];
            Aabb all = level.Primitives[prop.FirstPrimitive].Bounds;
            for (int i = prop.FirstPrimitive + 1; i < prop.FirstPrimitive + prop.PrimitiveCount; i++)
            {
                Aabb p = level.Primitives[i].Bounds;
                all = new Aabb(Vector3.Min(all.Min, p.Min), Vector3.Max(all.Max, p.Max));
            }

            return all;
        }

        static float Gap(Aabb a, Aabb b)
        {
            float dx = MathF.Max(0f, MathF.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X)), dz = MathF.Max(0f, MathF.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z));
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        for (int side = 0; side < 2; side++)
        {
            // From the barrier, dash by dash, to every bunker on this side's half and the ones on the halfway line.
            var reached = field.StartWalls.Where(w => w.Side == side).Select(Box).ToList();
            var left = level.FieldLayout!.Bunkers.Where(b => b.Side == side || b.Side < 0).ToList();
            int dashes = 0;
            float longest = 0f;
            while (left.Count > 0)
            {
                var next = left.Select(b => (Bunker: b, Gap: reached.Min(r => Gap(r, Box(b))))).Where(n => n.Gap <= LongestDash).ToList();
                Assert.True(next.Count > 0, $"side {side} can't get to {string.Join(", ", left.Select(b => $"{b.Prop.Id} at {b.Position}"))} without a dash over {LongestDash} m");
                reached.AddRange(next.Select(n => Box(n.Bunker)));
                longest = MathF.Max(longest, next.Max(n => n.Gap));
                left.RemoveAll(b => next.Any(n => n.Bunker == b));
                dashes++;
            }

            _out.WriteLine($"{layoutId}, side {side}: the halfway line in {dashes} dashes, the longest {longest:0.0} m");
            Assert.True(dashes >= 3, $"side {side} is on the halfway line in {dashes} dashes: too few steps to move up in");
        }

        // Up both flanks and the middle, from back to front.
        foreach (string[] route in new[] { new[] { "snake", "back" }, new[] { "snake", "front" }, new[] { "wedge", "back" }, new[] { "wedge", "mid" }, new[] { "wedge", "front" }, new[] { "centre", "back" }, new[] { "centre", "mid" }, new[] { "centre", "front" } })
        {
            Assert.Contains(level.FieldLayout!.Bunkers, b => b.Side == 0 && route.All(b.Has));
        }
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public void The_bunkers_stand_clear_of_each_other_and_of_every_start(string layoutId)
    {
        LevelLayout level = In(layoutId);
        List<(string Name, Aabb Box)> standing = level.FieldLayout!.Bunkers.Concat(level.Field!.StartWalls).SelectMany(b =>
        {
            PropInstance prop = level.Props[b.PropIndex];
            return Enumerable.Range(prop.FirstPrimitive, prop.PrimitiveCount).Select(i => ($"{b.Prop.Id}#{b.PropIndex}", level.Primitives[i].Bounds));
        }).ToList();
        foreach ((string name, Aabb a) in standing)
        {
            foreach ((string other, Aabb b) in standing)
            {
                float dx = MathF.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X), dz = MathF.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z);
                Assert.True(name == other || MathF.Max(dx, dz) >= 0.85f, $"{name} and {other} are {MathF.Max(dx, dz):0.00} m apart");
            }
        }

        foreach (Vector3 at in level.PlayerSpawns.Select(s => s.Position).Concat(level.OpponentSpawns.Select(s => s.Position)))
        {
            Assert.All(standing, s => Assert.True(at.X < s.Box.Min.X - 0.4f || at.X > s.Box.Max.X + 0.4f || at.Z < s.Box.Min.Z - 0.4f || at.Z > s.Box.Max.Z + 0.4f,
                $"the start at {at} is against {s.Name}"));
        }
    }
}
