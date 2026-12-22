#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Level;
using SQuaternion = System.Numerics.Quaternion;
using SVector3 = System.Numerics.Vector3;

namespace Pb.Game.World;

/// <summary>
/// Draws the ground's patches and tracks (the sim's thin slabs on the ground: scrub along the walls, dirt, gravel, a yard's
/// tarmac, the lanes through the woods) so that they run into the ground round them raggedly, as the rolling ground's own cover
/// does (<see cref="MaterialLibrary.EdgeVariant"/>), instead of stopping at a ruled line. A patch fades in over a band round
/// its edge; a track lies on the ground it crosses, worn into two ruts, the ground showing through between them and along its
/// verges. Looks only: the sim's slabs stay as they are, and the ragged band is about as far inside their edge as outside.
/// Made of anything not named in presentation.jsonc "groundEdges" (a steel plate, a concrete slab) a patch keeps its straight edge.
/// </summary>
public static class GroundEdges
{
    /// <summary>The squares patches and tracks are gathered in, so that far ones are culled (m).</summary>
    private const float ChunkSize = 40f;

    /// <summary>Covers of the rolling ground take the first steps in front of it; patches and tracks lie on top of them.</summary>
    private const int FirstOrder = 9;

    /// <summary>What a patch's owner starts with when it's a piece of a track (LevelFactory).</summary>
    private const string RoadOwner = "road:";

    /// <summary>
    /// Takes the ragged patches and tracks out of <paramref name="render"/> and draws them under <paramref name="parent"/>;
    /// the number of triangles.
    /// </summary>
    public static int Build(Node3D parent, LevelLayout level, List<LevelPrimitive> render, MaterialLibrary materials, GroundEdgesDef def)
    {
        var ragged = new HashSet<string>(def.Ragged, StringComparer.Ordinal);
        var mine = render.Where(p => p.Role == PrimitiveRole.GroundPatch && ragged.Contains(level.Materials[p.Material].Id)).ToList();
        if (mine.Count == 0)
        {
            return 0;
        }

        render.RemoveAll(p => p.Role == PrimitiveRole.GroundPatch && ragged.Contains(level.Materials[p.Material].Id));
        var tools = new Dictionary<(int X, int Z, int Material), SurfaceTool>();
        int triangles = 0;
        SurfaceTool Tool(SVector3 at, int material)
        {
            var key = ((int)MathF.Floor(at.X / ChunkSize), (int)MathF.Floor(at.Z / ChunkSize), material);
            if (!tools.TryGetValue(key, out SurfaceTool? tool))
            {
                tool = new SurfaceTool();
                tool.Begin(Mesh.PrimitiveType.Triangles);
                tools[key] = tool;
            }

            return tool;
        }

        // A patch or a piece of track, on the rolling ground or level.
        float On(float x, float z, float lift) => level.GroundAt(x, z) + lift;
        for (int i = 0; i < mine.Count; i++)
        {
            LevelPrimitive p = mine[i];
            SurfaceTool tool = Tool(p.Center, p.Material);
            bool road = level.Owners[p.Owner].StartsWith(RoadOwner, StringComparison.Ordinal);
            if (p.Kind == PrimitiveKind.Cylinder)
            {
                // The round of a track at a bend, a little lower than its straights so that their ruts show.
                triangles += Round(tool, p, (x, z) => On(x, z, def.Lift_m * 0.6f), def);
            }
            else if (road)
            {
                LevelPrimitive? before = i > 0 && Follows(mine[i - 1], p) ? mine[i - 1] : null;
                LevelPrimitive? after = i + 1 < mine.Count && Follows(p, mine[i + 1]) ? mine[i + 1] : null;
                float middle = def.RoadMiddle.TryGetValue(level.Materials[p.Material].Id, out float m) ? m : 1f;
                triangles += Track(tool, p, before is null, after is null, middle, (x, z) => On(x, z, def.Lift_m), def);
            }
            else
            {
                triangles += Patch(tool, p, def);
            }
        }

        // Each kind of ground a step in front of the last, so two that overlap never fight over the same place.
        var order = new Dictionary<int, int>();
        foreach (((int cx, int cz, int material), SurfaceTool tool) in tools)
        {
            if (!order.TryGetValue(material, out int step))
            {
                step = order[material] = FirstOrder + order.Count;
            }

            tool.Index();
            tool.GenerateTangents();
            parent.AddChild(new MeshInstance3D
            {
                Name = $"Patch_{cx}_{cz}_{material}", Mesh = tool.Commit(), MaterialOverride = materials.EdgeVariant(material, step),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        return triangles;
    }

    /// <summary>A rectangle of ground by itself with the same ragged edge (the training ground's), its material an edge variant.</summary>
    public static MeshInstance3D Rect(string name, Rect2 area, float top, Material edge, GroundEdgesDef def)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Rectangle(tool, area.GetCenter(), Vector2.Right, Vector2.Down, area.Size * 0.5f, top, def);
        tool.Index();
        tool.GenerateTangents();
        return new MeshInstance3D { Name = name, Mesh = tool.Commit(), MaterialOverride = edge };
    }

    /// <summary>Whether one piece of a track carries on where another ends.</summary>
    private static bool Follows(LevelPrimitive a, LevelPrimitive b)
    {
        if (a.Owner != b.Owner || a.Kind != PrimitiveKind.Box || b.Kind != PrimitiveKind.Box)
        {
            return false;
        }

        (Vector2 _, Vector2 end, Vector2 _) = Ends(a);
        (Vector2 start, Vector2 _, Vector2 _) = Ends(b);
        return end.DistanceTo(start) < 0.3f;
    }

    /// <summary>A track piece's two ends and the way it runs, in plan.</summary>
    private static (Vector2 From, Vector2 To, Vector2 Along) Ends(LevelPrimitive p)
    {
        SVector3 z = SVector3.Transform(SVector3.UnitZ, p.Rotation);
        var along = new Vector2(z.X, z.Z);
        var middle = new Vector2(p.Center.X, p.Center.Z);
        // Less the bit each piece is longer than its share.
        Vector2 half = along * MathF.Max(0.05f, p.HalfExtents.Z - 0.05f);
        return (middle - half, middle + half, along.Normalized());
    }

    /// <summary>
    /// A piece of track lying across the ground it runs over: solid in its ruts, thinner between them (<paramref name="middle"/>)
    /// and gone a little way out over its verges, and past an end that nothing carries on from.
    /// </summary>
    private static int Track(SurfaceTool tool, LevelPrimitive p, bool starts, bool ends, float middle, Func<float, float, float> height, GroundEdgesDef def)
    {
        (Vector2 from, Vector2 to, Vector2 along) = Ends(p);
        var across = new Vector2(-along.Y, along.X);
        float half = p.HalfExtents.X, rut = MathF.Min(def.Rut_m, half * 0.6f), wide = def.RutWidth_m * 0.5f;
        Color Solid(float shade) => new(shade, shade, shade, 1f);
        // Out from the middle: how far, and what the ground is like there (its shade, and its share against what's under it).
        (float At, Color Tone)[] side =
        {
            (0f, new Color(1f, 1f, 1f, middle)),
            (MathF.Max(0.1f, rut - wide), new Color(1f, 1f, 1f, Mathf.Lerp(middle, 1f, 0.6f))),
            (rut, Solid(def.RutShade)),
            (rut + wide, Solid(0.98f)),
            (half - def.RoadInset_m, Solid(1f)),
            (half + def.RoadOutset_m, new Color(1f, 1f, 1f, 0f)),
        };
        var rows = new List<(Vector2 At, float Share)>();
        if (starts)
        {
            rows.Add((from - along * def.RoadOutset_m, 0f));
        }

        rows.Add((from, 1f));
        rows.Add((to, 1f));
        if (ends)
        {
            rows.Add((to + along * def.RoadOutset_m, 0f));
        }

        int triangles = 0;
        for (int r = 1; r < rows.Count; r++)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 1; k < side.Length; k++)
                {
                    (Vector2, Color) Corner(int row, int column)
                    {
                        (Vector2 at, float share) = rows[row];
                        (float off, Color tone) = side[column];
                        return (at + across * (off * s), tone with { A = tone.A * share });
                    }

                    Quad(tool, Corner(r - 1, k - 1), Corner(r, k - 1), Corner(r, k), Corner(r - 1, k), height);
                    triangles += 2;
                }
            }
        }

        return triangles;
    }

    /// <summary>The round of a track where it bends.</summary>
    private static int Round(SurfaceTool tool, LevelPrimitive p, Func<float, float, float> height, GroundEdgesDef def)
    {
        const int Segments = 16;
        var middle = new Vector2(p.Center.X, p.Center.Z);
        float inner = MathF.Max(0.1f, p.HalfExtents.X - def.RoadInset_m), outer = p.HalfExtents.X + def.RoadOutset_m;
        for (int i = 0; i < Segments; i++)
        {
            Vector2 a = Vector2.FromAngle(Mathf.Tau * i / Segments), b = Vector2.FromAngle(Mathf.Tau * (i + 1) / Segments);
            Color solid = Colors.White, gone = new(1f, 1f, 1f, 0f);
            Triangle(tool, (middle, solid), (middle + a * inner, solid), (middle + b * inner, solid), height);
            Quad(tool, (middle + a * inner, solid), (middle + a * outer, gone), (middle + b * outer, gone), (middle + b * inner, solid), height);
        }

        return Segments * 3;
    }

    /// <summary>A rectangle of ground: solid in the middle, fading over a band round its edge.</summary>
    private static int Patch(SurfaceTool tool, LevelPrimitive p, GroundEdgesDef def)
    {
        SVector3 x = SVector3.Transform(SVector3.UnitX, p.Rotation), z = SVector3.Transform(SVector3.UnitZ, p.Rotation);
        return Rectangle(tool, new Vector2(p.Center.X, p.Center.Z), new Vector2(x.X, x.Z).Normalized(), new Vector2(z.X, z.Z).Normalized(),
            new Vector2(p.HalfExtents.X, p.HalfExtents.Z), p.Center.Y + p.HalfExtents.Y, def);
    }

    private static int Rectangle(SurfaceTool tool, Vector2 middle, Vector2 across, Vector2 along, Vector2 sides, float top, GroundEdgesDef def)
    {
        float inset = MathF.Min(def.Inset_m, MathF.Min(sides.X, sides.Y) * 0.6f);
        float[] Stops(float half) => new[] { -half - def.Outset_m, -half + inset, half - inset, half + def.Outset_m };
        float[] us = Stops(sides.X), vs = Stops(sides.Y);
        (Vector2, Color) Corner(int i, int j) =>
            (middle + across * us[i] + along * vs[j], new Color(1f, 1f, 1f, i is 1 or 2 && j is 1 or 2 ? 1f : 0f));
        for (int i = 1; i < 4; i++)
        {
            for (int j = 1; j < 4; j++)
            {
                // Split so that each corner of the band fades the same way.
                if ((i == 1) == (j == 1) && (i == 3) == (j == 3))
                {
                    Quad(tool, Corner(i - 1, j - 1), Corner(i, j - 1), Corner(i, j), Corner(i - 1, j), (_, _) => top);
                }
                else
                {
                    Quad(tool, Corner(i, j - 1), Corner(i, j), Corner(i - 1, j), Corner(i - 1, j - 1), (_, _) => top);
                }
            }
        }

        return 18;
    }

    private static void Quad(SurfaceTool tool, (Vector2 At, Color Tone) a, (Vector2 At, Color Tone) b, (Vector2 At, Color Tone) c, (Vector2 At, Color Tone) d,
        Func<float, float, float> height)
    {
        Triangle(tool, a, b, c, height);
        Triangle(tool, a, c, d, height);
    }

    /// <summary>A triangle of ground, whichever way its corners were given turned to face up.</summary>
    private static void Triangle(SurfaceTool tool, (Vector2 At, Color Tone) a, (Vector2 At, Color Tone) b, (Vector2 At, Color Tone) c, Func<float, float, float> height)
    {
        // Clockwise seen from above (x right, z down) is Godot's front.
        if ((b.At - a.At).Cross(c.At - a.At) < 0f)
        {
            (b, c) = (c, b);
        }

        foreach ((Vector2 at, Color tone) in new[] { a, b, c })
        {
            // The slope under it, from the heights a stride either side.
            const float Step = 0.5f;
            float sx = height(at.X + Step, at.Y) - height(at.X - Step, at.Y), sz = height(at.X, at.Y + Step) - height(at.X, at.Y - Step);
            tool.SetNormal(new Vector3(-sx, 2f * Step, -sz).Normalized());
            tool.SetColor(tone);
            tool.SetUV(at);
            tool.SetUV2(Vector2.Zero);
            tool.AddVertex(new Vector3(at.X, height(at.X, at.Y), at.Y));
        }
    }
}
