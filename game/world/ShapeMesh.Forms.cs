using System;
using Godot;

namespace Pb.Game.World;

/// <summary>Shapes with more to them than a box: broken lumps, and sheet metal pressed into ribs.</summary>
public sealed partial class ShapeMesh
{
    /// <summary>
    /// Whether to spend triangles on small things: bevelled edges, straps, labels, bolts. Off for a phone, whose budget they'd
    /// eat (a bevelled box is 44 triangles, a plain one 12) and whose screen hardly shows them.
    /// </summary>
    public bool Fine { get; init; } = true;

    /// <summary>
    /// A broken lump: a box whose corners are each knocked in by up to <paramref name="ragged"/> of its size, so no two of its
    /// faces are quite flat or square. Rubble, chips, crushed metal.
    /// </summary>
    public void Lump(int material, Vector3 center, Vector3 size, Basis rotation, float ragged, Random random)
    {
        Span<Vector3> corners = stackalloc Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            float In() => 0.5f - ragged * (float)random.NextDouble();
            corners[i] = center + rotation * new Vector3(size.X * ((i & 1) == 0 ? -In() : In()), size.Y * ((i & 2) == 0 ? -In() : In()), size.Z * ((i & 4) == 0 ? -In() : In()));
        }

        Quarry(material, corners[1], corners[5], corners[7], corners[3], center);
        Quarry(material, corners[0], corners[2], corners[6], corners[4], center);
        Quarry(material, corners[4], corners[6], corners[7], corners[5], center);
        Quarry(material, corners[0], corners[1], corners[3], corners[2], center);
        Quarry(material, corners[2], corners[3], corners[7], corners[6], center);
        Quarry(material, corners[0], corners[4], corners[5], corners[1], center);
    }

    /// <summary>
    /// Something flat stuck or painted on: a label, a strip of tape, a slot punched in a post. Two triangles where a box is twelve.
    /// <paramref name="face"/> is right, up and out of what it's on; <paramref name="center"/> should stand a hair off it.
    /// </summary>
    public void Sticker(int material, Vector3 center, float width, float height, Basis face)
    {
        Vector3 right = face.X * (width * 0.5f), up = face.Y * (height * 0.5f);
        Quad(material, center - right - up, center - right + up, center + right + up, center + right - up, face.Z,
            Vector2.Zero, new Vector2(0f, height), new Vector2(width, height), new Vector2(width, 0f));
    }

    /// <summary>The frame of a thing on an upright side facing <paramref name="outward"/>: right, up, out.</summary>
    public static Basis Facing(Vector3 outward) => new(Vector3.Up.Cross(outward), Vector3.Up, outward);

    /// <summary>
    /// A sheet pressed into ribs, as on a shipping container: <paramref name="corner"/> is its lower left corner seen from the
    /// front, <paramref name="along"/>, <paramref name="up"/> and <paramref name="front"/> unit vectors. The ribs run up it, one every
    /// <paramref name="pitch"/> metres, their crests on the sheet's plane and the troughs <paramref name="depth"/> behind it, a little darker.
    /// </summary>
    public void Ribbed(int material, Vector3 corner, Vector3 along, Vector3 up, Vector3 front, float width, float height, float pitch, float depth)
    {
        int ribs = Math.Max(1, (int)MathF.Round(width / pitch));
        float step = width / ribs;
        // One rib across: crest, slope in, trough, slope out, as shares of its width.
        Span<(float From, float To, float In0, float In1)> parts = stackalloc[] { (0f, 0.34f, 0f, 0f), (0.34f, 0.5f, 0f, 1f), (0.5f, 0.84f, 1f, 1f), (0.84f, 1f, 1f, 0f) };
        Color open = _shade;
        Vector3 rise = up * height;
        for (int i = 0; i < ribs; i++)
        {
            foreach ((float from, float to, float in0, float in1) in parts)
            {
                float x0 = (i + from) * step, x1 = (i + to) * step;
                Vector3 a = corner + along * x0 - front * (in0 * depth), b = corner + along * x1 - front * (in1 * depth);
                Vector3 normal = (front + along * ((in1 - in0) * depth / (x1 - x0))).Normalized();
                _shade.G = open.G * (1f - 0.34f * (in0 + in1) * 0.5f);
                Quad(material, a, a + rise, b + rise, b, normal, new Vector2(x0, 0f), new Vector2(x0, height), new Vector2(x1, height), new Vector2(x1, 0f));
            }
        }

        _shade = open;
    }

    /// <summary>
    /// A cloth hanging in folds, seen from both sides: <paramref name="corner"/> is its top left corner from the front, and it hangs
    /// <paramref name="height"/> down. Its folds are <paramref name="depth"/> either side of its line, gathered at the top and fuller at the hem.
    /// </summary>
    public void Draped(int material, Vector3 corner, Vector3 along, Vector3 front, float width, float height, float pitch, float depth, Random random)
    {
        const int across = 6;
        int folds = Math.Max(1, (int)MathF.Round(width / pitch)), n = folds * (Fine ? across : 4);
        float phase = (float)random.NextDouble() * Mathf.Tau, uneven = 0.7f + 0.5f * (float)random.NextDouble();
        Color open = _shade;
        // Where the cloth is t (0 to 1) along it and down it, and which way it faces there.
        (Vector3 At, Vector3 Normal, float Swing) Cloth(float t, int row)
        {
            float a = phase + t * folds * Mathf.Tau + uneven * MathF.Sin(t * 9f + phase), reach = depth * (row == 0 ? 0.55f : 1f);
            float lift = row == 0 ? 0f : 0.02f + 0.02f * MathF.Sin(t * 5f + phase * 2f);
            float slope = MathF.Cos(a) * reach * folds * Mathf.Tau / width;
            return (corner + along * (t * width) + front * (MathF.Sin(a) * reach) - Vector3.Up * (row == 0 ? 0f : height - lift),
                (front - along * slope).Normalized(), MathF.Sin(a));
        }

        for (int i = 0; i < n; i++)
        {
            float t0 = (float)i / n, t1 = (float)(i + 1) / n, u0 = t0 * width * 1.3f, u1 = t1 * width * 1.3f;
            var tl = Cloth(t0, 0);
            var tr = Cloth(t1, 0);
            var bl = Cloth(t0, 1);
            var br = Cloth(t1, 1);
            foreach (float side in new[] { 1f, -1f })
            {
                void Put((Vector3 At, Vector3 Normal, float Swing) p, float u, float v)
                {
                    _shade.G = open.G * (0.8f + 0.2f * side * p.Swing);
                    Add(material, p.At, p.Normal * side, new Vector2(u, v));
                }

                Put(bl, u0, 0f);
                Put(side > 0f ? tl : tr, side > 0f ? u0 : u1, height);
                Put(side > 0f ? tr : tl, side > 0f ? u1 : u0, height);
                Put(bl, u0, 0f);
                Put(side > 0f ? tr : br, u1, side > 0f ? height : 0f);
                Put(side > 0f ? br : tr, u1, side > 0f ? 0f : height);
                TriangleCount += 2;
            }
        }

        _shade = open;
    }

    /// <summary>Four corners as two flat triangles, wound so each faces away from <paramref name="inside"/>.</summary>
    private void Quarry(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
    {
        One(a, b, c);
        One(a, c, d);
        void One(Vector3 p, Vector3 q, Vector3 r)
        {
            // Counter-clockwise from the side this points to, so the winding is turned round for Godot.
            Vector3 normal = (q - p).Cross(r - p).Normalized();
            if (normal.Dot(p - inside) < 0f)
            {
                (q, r) = (r, q);
                normal = -normal;
            }

            Vector3 u = (MathF.Abs(normal.Y) > 0.8f ? Vector3.Right : Vector3.Up.Cross(normal)).Normalized();
            Vector3 v = normal.Cross(u);
            Vector2 Uv(Vector3 at) => new(at.Dot(u), at.Dot(v));
            Tri(material, p, r, q, normal, Uv(p), Uv(r), Uv(q));
        }
    }
}
