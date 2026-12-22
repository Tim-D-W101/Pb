using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace Pb.Game.World;

/// <summary>
/// Paints a sports pitch's mask, seen from above: how worn the grass is (red), how near the nearest painted line is
/// (green, so the shader can draw it crisp at any distance), and where each start box is painted in its side's colour (blue
/// and alpha). Plain arithmetic on its own arrays, so it's painted on another core while the level builds
/// (<see cref="PaintAhead"/>); <see cref="PitchGround"/> says what's on it.
/// </summary>
public sealed class PitchPainter
{
    /// <summary>Something the grass wears round: a box on the ground turned by its yaw, whose side it's on (+1 south, −1 north, 0 neither).</summary>
    public readonly record struct Bunker(Vector2 At, Vector2 Half, float Yaw, float Side);

    /// <summary>A run from one place to another.</summary>
    public readonly record struct Run(Vector2 From, Vector2 To);

    /// <summary>Everything on the pitch, in metres on the plan (x, z).</summary>
    public sealed class Plan
    {
        public required Vector2 Min { get; init; }

        public required Vector2 Max { get; init; }

        /// <summary>Texels to a metre.</summary>
        public required float Sharp { get; init; }

        public required IReadOnlyList<Vector4> Lines { get; init; }

        public required IReadOnlyList<Bunker> Bunkers { get; init; }

        public required IReadOnlyList<Run> Runs { get; init; }

        /// <summary>The start boxes: (min x, min z, max x, max z), the south one's and the north one's.</summary>
        public required IReadOnlyList<Vector4> Boxes { get; init; }

        public required float WearStart { get; init; }

        public required float WearBunkers { get; init; }

        public required float WearRuns { get; init; }

        public required float WearReach { get; init; }
    }

    /// <summary>The green channel is the distance to the nearest line over this (m), 1 being that far or more.</summary>
    public const float LineReach = 0.4f;

    /// <summary>How wide a run is worn (m from its middle).</summary>
    private const float RunHalf = 0.75f;

    private readonly Plan _plan;

    public PitchPainter(Plan plan) => _plan = plan;

    public Pixels Paint(bool ahead = false)
    {
        Vector2 size = _plan.Max - _plan.Min;
        int w = Math.Max(8, (int)MathF.Round(size.X * _plan.Sharp)), h = Math.Max(8, (int)MathF.Round(size.Y * _plan.Sharp));
        var bytes = new byte[w * h * 4];
        Parallel.For(0, h, ahead ? PaintAhead.Parts : new ParallelOptions(), y =>
        {
            // Only what comes near this row: most of a pitch is plain grass.
            float z = _plan.Min.Y + (y + 0.5f) / h * size.Y;
            var lines = new List<Vector4>();
            foreach (Vector4 l in _plan.Lines)
            {
                if (z > MathF.Min(l.Y, l.W) - LineReach && z < MathF.Max(l.Y, l.W) + LineReach)
                {
                    lines.Add(l);
                }
            }

            var bunkers = new List<Bunker>();
            foreach (Bunker b in _plan.Bunkers)
            {
                if (MathF.Abs(z - b.At.Y) < b.Half.Length() + _plan.WearReach * 1.3f)
                {
                    bunkers.Add(b);
                }
            }

            var runs = new List<Run>();
            foreach (Run r in _plan.Runs)
            {
                if (z > MathF.Min(r.From.Y, r.To.Y) - 2f * RunHalf && z < MathF.Max(r.From.Y, r.To.Y) + 2f * RunHalf)
                {
                    runs.Add(r);
                }
            }

            for (int x = 0; x < w; x++)
            {
                var at = new Vector2(_plan.Min.X + (x + 0.5f) / w * size.X, z);
                int i = (y * w + x) * 4;
                bytes[i] = Byte(Wear(at, bunkers, runs));
                bytes[i + 1] = Byte(Line(at, lines) / LineReach);
                bytes[i + 2] = Byte(Inside(_plan.Boxes[0], at));
                bytes[i + 3] = Byte(Inside(_plan.Boxes[1], at));
            }
        });
        return new Pixels(w, h, Image.Format.Rgba8, bytes);
    }

    private static byte Byte(float v) => (byte)MathF.Round(Math.Clamp(v, 0f, 1f) * 255f);

    private static float Line(Vector2 at, List<Vector4> lines)
    {
        float nearest = LineReach;
        foreach (Vector4 l in lines)
        {
            nearest = MathF.Min(nearest, ToSegment(at, new Vector2(l.X, l.Y), new Vector2(l.Z, l.W)));
        }

        return nearest;
    }

    /// <summary>1 inside the box, falling to 0 over a texel or so round its edge.</summary>
    private float Inside(Vector4 box, Vector2 at)
    {
        float inside = MathF.Min(MathF.Min(at.X - box.X, box.Z - at.X), MathF.Min(at.Y - box.Y, box.W - at.Y));
        return Math.Clamp(0.5f + inside * _plan.Sharp, 0f, 1f);
    }

    /// <summary>
    /// How worn the grass is there: round the bunkers (most behind them, where people stand and turn), along the runs, and
    /// in the start boxes behind the barrier; patchy, as real wear is.
    /// </summary>
    private float Wear(Vector2 at, List<Bunker> bunkers, List<Run> runs)
    {
        float patch = 0.62f * Noise(at * 1.7f) + 0.38f * Noise(at * 5.3f + new Vector2(31f, 7f));
        float wear = 0f;
        foreach (Bunker b in bunkers)
        {
            Vector2 d = at - b.At;
            float far = b.Half.Length() + _plan.WearReach * 1.3f;
            if (d.LengthSquared() > far * far)
            {
                continue;
            }

            // The distance from its footprint, reaching further behind it than in front.
            float c = MathF.Cos(b.Yaw), s = MathF.Sin(b.Yaw);
            var local = new Vector2(d.X * c - d.Y * s, d.X * s + d.Y * c);
            Vector2 out2 = Vector2.Max(Vector2.Abs(local) - b.Half, Vector2.Zero);
            float gap = out2.Length();
            float behind = b.Side == 0f ? 0.6f : Math.Clamp(0.5f + 0.5f * d.Y * b.Side / MathF.Max(b.Half.Y + 0.6f, 0.1f), 0f, 1f);
            float reach = _plan.WearReach * (0.35f + 0.65f * behind) * (0.7f + 0.6f * patch);
            wear = MathF.Max(wear, _plan.WearBunkers * (0.55f + 0.45f * behind) * (1f - Smooth(0f, reach, gap)));
        }

        foreach (Run r in runs)
        {
            float from = ToSegment(at, r.From, r.To);
            if (from > 2f * RunHalf)
            {
                continue;
            }

            float wander = (Noise(at * 0.45f + new Vector2(11f, 3f)) - 0.5f) * 1.1f;
            float d = MathF.Abs(from + wander * 0.5f);
            wear = MathF.Max(wear, _plan.WearRuns * (0.45f + 0.75f * patch) * (1f - Smooth(RunHalf * 0.25f, RunHalf * 1.35f, d)));
        }

        foreach (Vector4 box in _plan.Boxes)
        {
            float inside = MathF.Min(MathF.Min(at.X - box.X, box.Z - at.X), MathF.Min(at.Y - box.Y, box.W - at.Y));
            if (inside > -0.6f)
            {
                // Most at the front, up against the barrier.
                float front = box.Y > 0f ? at.Y - box.Y : box.W - at.Y;
                float depth = MathF.Max(box.W - box.Y, 0.1f);
                wear = MathF.Max(wear, _plan.WearStart * (0.3f + 0.9f * patch) * Smooth(-0.6f, 0.5f, inside) * (1f - 0.55f * Math.Clamp(front / depth, 0f, 1f)));
            }
        }

        return wear * (0.72f + 0.56f * patch);
    }

    private static float ToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float t = d.LengthSquared() > 1e-9f ? Math.Clamp(Vector2.Dot(p - a, d) / d.LengthSquared(), 0f, 1f) : 0f;
        return Vector2.Distance(p, a + d * t);
    }

    private static float Smooth(float from, float to, float v)
    {
        float t = Math.Clamp((v - from) / MathF.Max(to - from, 1e-5f), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Noise(Vector2 p)
    {
        float ix = MathF.Floor(p.X), iy = MathF.Floor(p.Y);
        float fx = p.X - ix, fy = p.Y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int x = (int)ix, y = (int)iy;
        float a = Hash(x, y), b = Hash(x + 1, y), c = Hash(x, y + 1), d = Hash(x + 1, y + 1);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }

    private static float Hash(int x, int y)
    {
        uint n = unchecked((uint)x * 374761393u + (uint)y * 668265263u);
        n = unchecked((n ^ (n >> 13)) * 1274126177u);
        return ((n ^ (n >> 16)) & 0xffffff) / 16777215f;
    }
}
