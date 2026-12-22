using System;
using System.Collections.Generic;
using Godot;

namespace Pb.Game.World;

/// <summary>
/// The Sports Ground's inflatables: panels of coated nylon sewn together and blown up, so each puffs out between its
/// seams and the seams pull in. Every shape is an outline carried along an axis (a can's circle up, a wedge's triangle
/// along its ridge, the barrier's stack of rolls from end to end), its ends rounded over and closed, and keeps inside its
/// collider: the middle of each panel reaches it, and a seam lies <see cref="Groove"/> or less within. Each stands on
/// y = 0 about its own middle; <c>PropShapes.Inflatables.cs</c> places them. The fabric's shader (inflatable.gdshader)
/// gets UV in metres (v along the seams) and, as UV2's y, how far each point is from its nearest seam.
/// </summary>
internal static class BunkerShapes
{
    /// <summary>How far a seam lies in from the middle of its panels (m).</summary>
    private const float Groove = 0.035f;

    /// <summary>Steps across one panel: closer together towards its seams, where it curves most.</summary>
    private const int Steps = 6;

    /// <summary>The same round a can or a cake, whose edge you see against the sky from close by.</summary>
    private const int RoundSteps = 10;

    /// <summary>
    /// The fabrics and fittings of one bunker (kit material indices): its own colour, its contrasting panels, the straps and
    /// the pegs; and a shift to its UVs (m), so the paint marks on it aren't another's.
    /// </summary>
    public readonly record struct Look(int Fabric, int Panel, int Strap, int Peg, Vector2 Shift);

    /// <summary>One place along the outline or the axis: where it is, how far in the puff has it there, its nearest seam and its panel.</summary>
    private readonly record struct Station(float At, float In, float ToSeam, int Panel, bool Seam);

    /// <summary>One ring of the shape: how far in from the outline and along the axis it is, which way it faces (out, along), its puff and its panel; on a <paramref name="Domed"/> one that facing is its shading too.</summary>
    private readonly record struct Ring(float Inset, float Along, float Out, float Up, float In, float ToSeam, int Panel, bool Seam, float Pleat, bool Domed = false);

    /// <summary>A closed outline in a plane, walked round by distance, that can be drawn in towards its middle.</summary>
    private abstract class Outline
    {
        public abstract float Length { get; }

        /// <summary>How far in it can be drawn before it's closed.</summary>
        public abstract float Reach { get; }

        /// <summary>The point <paramref name="at"/> metres round, drawn <paramref name="inset"/> in, and which way it faces.</summary>
        public abstract Vector2 Point(float at, float inset, out Vector2 normal);
    }

    private sealed class Circle(float radius) : Outline
    {
        public override float Length => Mathf.Tau * radius;

        public override float Reach => radius;

        public override Vector2 Point(float at, float inset, out Vector2 normal)
        {
            float a = at / radius;
            normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            return normal * MathF.Max(radius - inset, 0f);
        }
    }

    /// <summary>A rectangle with round corners, walked from the middle of its +x end towards +y.</summary>
    private sealed class Block(float hx, float hy, float corner) : Outline
    {
        private readonly float _x = hx - corner, _y = hy - corner, _arc = corner * Mathf.Pi * 0.5f;

        public override float Length => 4f * (_x + _y + _arc);

        public override float Reach => MathF.Min(hx, hy);

        /// <summary>Where the straight of the +y side starts.</summary>
        public float SideStart => _y + _arc;

        public float SideLength => 2f * _x;

        public float EndLength => 2f * (_y + _arc);

        public override Vector2 Point(float at, float inset, out Vector2 normal)
        {
            // One half, from the middle of the +x end round to the middle of the −x end; the other is its mirror.
            float half = Length * 0.5f, s = Mathf.PosMod(at, Length);
            bool turned = s > half;
            s = turned ? Length - s : s;
            Vector2 core;
            if (s < _y)
            {
                (core, normal) = (new Vector2(_x, s), Vector2.Right);
            }
            else if (s < _y + _arc)
            {
                float a = (s - _y) / corner;
                (core, normal) = (new Vector2(_x, _y), new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
            else if (s < _y + _arc + 2f * _x)
            {
                (core, normal) = (new Vector2(_x - (s - _y - _arc), _y), Vector2.Down);
            }
            else if (s < _y + 2f * _arc + 2f * _x)
            {
                float a = Mathf.Pi * 0.5f + (s - _y - _arc - 2f * _x) / corner;
                (core, normal) = (new Vector2(-_x, _y), new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
            else
            {
                (core, normal) = (new Vector2(-_x, _y - (s - _y - 2f * _arc - 2f * _x)), Vector2.Left);
            }

            if (turned)
            {
                core.Y = -core.Y;
                normal.Y = -normal.Y;
            }

            if (inset <= corner)
            {
                return core + normal * (corner - inset);
            }

            float rx = MathF.Max(hx - inset, 0f), ry = MathF.Max(hy - inset, 0f);
            return new Vector2(Mathf.Clamp(core.X, -rx, rx), Mathf.Clamp(core.Y, -ry, ry));
        }
    }

    /// <summary>An upright triangle with round corners (a wedge's end), standing on y = 0, walked from the middle of its foot towards +x.</summary>
    private sealed class Gable : Outline
    {
        private readonly float _corner, _inner, _length;
        private readonly Vector2 _middle;
        private readonly Vector2[] _core;
        private readonly Vector2[] _out;
        private readonly float[] _sides;
        private readonly float[] _arcs;

        public Gable(float halfWidth, float height, float corner)
        {
            var corners = new[] { new Vector2(halfWidth, 0f), new Vector2(0f, height), new Vector2(-halfWidth, 0f) };
            float slope = MathF.Sqrt(halfWidth * halfWidth + height * height);
            float inradius = halfWidth * height / (halfWidth + slope);
            _corner = corner;
            _inner = inradius;
            _middle = new Vector2(0f, inradius);
            // The corners' centres: the triangle drawn in by the corner's radius, about its incentre.
            float shrink = (inradius - corner) / inradius;
            _core = new Vector2[3];
            _out = new Vector2[3];
            _sides = new float[3];
            _arcs = new float[3];
            for (int i = 0; i < 3; i++)
            {
                _core[i] = _middle + (corners[i] - _middle) * shrink;
            }

            for (int i = 0; i < 3; i++)
            {
                Vector2 along = corners[(i + 1) % 3] - corners[i];
                _sides[i] = along.Length() * shrink;
                _out[i] = new Vector2(along.Y, -along.X).Normalized();
            }

            for (int i = 0; i < 3; i++)
            {
                // The arc at corner i turns from the side before it to its own.
                _arcs[i] = corner * MathF.Abs(_out[(i + 2) % 3].AngleTo(_out[i]));
                _length += _sides[i] + _arcs[i];
            }
        }

        public override float Length => _length;

        public override float Reach => _inner;

        /// <summary>How far round each slope starts and how long it is: 0 the +x one, going up, 1 the −x one, coming down.</summary>
        public (float From, float Length) Slope(int side) => side == 0
            ? (_sides[2] * 0.5f + _arcs[0], _sides[0])
            : (_sides[2] * 0.5f + _arcs[0] + _sides[0] + _arcs[1], _sides[1]);

        public float RidgeArc => _arcs[1];

        public override Vector2 Point(float at, float inset, out Vector2 normal)
        {
            float s = Mathf.PosMod(at, _length);
            Vector2 core;
            float foot = _sides[2] * 0.5f;
            if (s < foot)
            {
                (core, normal) = (new Vector2(s, _core[0].Y), _out[2]);
            }
            else
            {
                s -= foot;
                (core, normal) = (new Vector2(s - foot, _core[0].Y), _out[2]);
                for (int i = 0; i < 3; i++)
                {
                    if (s < _arcs[i])
                    {
                        (core, normal) = (_core[i], _out[(i + 2) % 3].Rotated(_out[(i + 2) % 3].AngleTo(_out[i]) * s / _arcs[i]));
                        break;
                    }

                    s -= _arcs[i];
                    float side = i == 2 ? foot : _sides[i];
                    if (s < side)
                    {
                        (core, normal) = (_core[i].Lerp(_core[(i + 1) % 3], s / _sides[i]), _out[i]);
                        break;
                    }

                    s -= side;
                }
            }

            return inset <= _corner
                ? core + normal * (_corner - inset)
                : _middle + (core - _middle) * MathF.Max((_inner - inset) / (_inner - _corner), 0f);
        }
    }

    // ---------------------------------------------------------------- the shapes

    /// <summary>A can or a tower: gores up a cylinder, its top domed and closed; a can's lid and a band high on a tower are in the other fabric.</summary>
    public static void Can(ShapeMesh m, float radius, float height, Look look, bool tall, bool pegged)
    {
        const float Rim = 0.16f;
        int gores = Math.Max(6, (int)MathF.Round(Mathf.Tau * radius / 0.75f));
        var outline = new Circle(radius);
        List<Station> round = Panels(0f, outline.Length, gores, RoundSteps);
        float low = height * (tall ? 0.52f : 0.38f), high = height * (tall ? 0.8f : 0.76f);
        var rings = new List<Ring>();
        Foot(rings, 0.1f);
        Straight(rings, new[] { 0.1f, low, high, height - Rim }, 0);
        Close(rings, height, Rim, outline.Reach, 3, 0.05f);
        Loft(m, outline, round, rings, null, Vector3.Zero, look.Shift,
            (_, band) => tall ? band == 1 ? look.Panel : look.Fabric : band >= 2 ? look.Panel : look.Fabric);
        for (int k = 0; pegged && k < 4; k++)
        {
            float a = Mathf.Tau * (k + 0.5f) / 4f;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Tie(m, d * (radius - 0.01f) + Vector3.Up * 0.38f, d, look);
        }

        Valve(m, new Vector3(0f, 0.3f, -(radius - 0.02f)), Vector3.Forward, look);
    }

    /// <summary>A cake: a low wide drum, its gores in the two fabrics by turns.</summary>
    public static void Cake(ShapeMesh m, float radius, float height, Look look, bool pegged)
    {
        const float Rim = 0.2f;
        int gores = Math.Max(6, 2 * (int)MathF.Round(Mathf.Tau * radius / 1.4f));
        var outline = new Circle(radius);
        var rings = new List<Ring>();
        Foot(rings, 0.12f);
        Straight(rings, new[] { 0.12f, height - Rim }, 0);
        Close(rings, height, Rim, outline.Reach, 5, 0.06f);
        Loft(m, outline, Panels(0f, outline.Length, gores, RoundSteps), rings, null, Vector3.Zero, look.Shift, (gore, _) => gore % 2 == 0 ? look.Fabric : look.Panel);
        for (int k = 0; pegged && k < 5; k++)
        {
            float a = Mathf.Tau * (k + 0.25f) / 5f;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Tie(m, d * (radius - 0.01f) + Vector3.Up * 0.34f, d, look);
        }
    }

    /// <summary>
    /// A block (a brick, a wing, a temple's foot): panels side by side up its faces and over its top, the middle one of
    /// each face in the other fabric if <paramref name="striped"/>.
    /// </summary>
    public static void Brick(ShapeMesh m, Vector3 size, Look look, bool striped, bool pegged)
    {
        const float Corner = 0.17f;
        float rim = MathF.Min(0.17f, size.Y * 0.3f);
        float hx = size.X * 0.5f, hz = size.Z * 0.5f;
        var outline = new Block(hx, hz, Corner);
        int across = Math.Max(3, (int)MathF.Round(outline.SideLength / 0.48f) | 1);
        // Round it from the middle of the +x end: half that end, the +z side's panels, the −x end in two, the −z side's, the other half.
        var round = new List<Station>();
        float end = outline.EndLength * 0.5f;
        Append(round, 0f, end, 1, 0);
        Append(round, end, outline.SideLength, across, 1);
        Append(round, end + outline.SideLength, 2f * end, 2, 1 + across);
        Append(round, 3f * end + outline.SideLength, outline.SideLength, across, 3 + across);
        Append(round, 3f * end + 2f * outline.SideLength, end, 1, 3 + 2 * across);
        int middle = 1 + across / 2, back = 3 + across + across / 2;
        var rings = new List<Ring>();
        Foot(rings, 0.1f);
        Straight(rings, new[] { 0.1f, size.Y - rim }, 0);
        Close(rings, size.Y, rim, outline.Reach, 2, 0.03f);
        Loft(m, outline, round, rings, null, Vector3.Zero, look.Shift, (panel, _) => striped && (panel == middle || panel == back) ? look.Panel : look.Fabric);
        foreach (float side in pegged ? new[] { -1f, 1f } : Array.Empty<float>())
        {
            foreach (float face in new[] { -1f, 1f })
            {
                Tie(m, new Vector3(side * (hx - Corner - 0.05f), 0.36f, face * (hz - 0.01f)), new Vector3(side * 0.35f, 0f, face).Normalized(), look);
            }
        }

        if (pegged)
        {
            Valve(m, new Vector3(hx - 0.02f, 0.3f, 0.12f), Vector3.Right, look);
        }
    }

    /// <summary>The barrier a side starts behind: fat rolls lying along X one on another, the middle one in the other fabric.</summary>
    public static void Rolls(ShapeMesh m, Vector3 size, Look look, bool pegged)
    {
        float hx = size.X * 0.5f, hz = size.Z * 0.5f, hy = size.Y * 0.5f;
        const float Corner = 0.2f;
        // The end-on outline: x across the barrier (its z), y up it.
        var outline = new Block(hz, hy, Corner);
        // Its two upright faces are the block's ends, walked from halfway up the +z one: a roll and a half up each face.
        int rolls = 3;
        float face = 2f * hy - 2f * Corner, pitch = (face + 2f * Corner) / rolls;
        float middleHalf = pitch * 0.5f, over = outline.EndLength * 0.5f - middleHalf;
        var round = new List<Station>();
        // Middle roll's upper half on the +z face, the top roll over to the other face, the middle roll whole, the bottom one, and back.
        Half(round, 0f, middleHalf, 0, rising: true);
        Append(round, middleHalf, 2f * over + outline.SideLength, 1, 1, Steps * 2);
        Append(round, middleHalf + 2f * over + outline.SideLength, 2f * middleHalf, 1, 2);
        Append(round, 3f * middleHalf + 2f * over + outline.SideLength, 2f * over + outline.SideLength, 1, 3, Steps * 2);
        Half(round, outline.Length - middleHalf, middleHalf, 0, rising: false);
        var rings = new List<Ring>();
        const float Rim = 0.16f;
        End(rings, -hx, Rim, outline.Reach, 2, 0.03f, first: true);
        // Three lengths sewn end to end.
        Straight(rings, new[] { -hx + Rim, -hx * 0.36f, hx * 0.36f, hx - Rim }, 0);
        End(rings, hx, Rim, outline.Reach, 2, 0.03f, first: false);
        // Outline x → world z, outline y → up, along → world x.
        var frame = new Basis(Vector3.Back, Vector3.Up, Vector3.Right);
        Loft(m, outline, round, rings, frame, new Vector3(0f, hy, 0f), look.Shift, (roll, _) => roll is 0 or 2 ? look.Panel : look.Fabric);
        foreach (float side in pegged ? new[] { -1f, 1f } : Array.Empty<float>())
        {
            foreach (float front in new[] { -1f, 1f })
            {
                Tie(m, new Vector3(side * hx * 0.7f, size.Y / 3f, front * (hz - 0.03f)), new Vector3(0f, 0f, front), look);
            }
        }

        if (pegged)
        {
            Valve(m, new Vector3(hx - 0.006f, 0.23f, 0f), Vector3.Right, look);
        }
    }

    /// <summary>A wedge, its ridge along Z: panels round it by turns in the two fabrics, its ends puffed.</summary>
    public static void Wedge(ShapeMesh m, Vector3 size, Look look, bool pegged)
    {
        const float Corner = 0.1f;
        float hw = size.X * 0.5f, hz = size.Z * 0.5f;
        var outline = new Gable(hw, size.Y, Corner);
        (float from0, float slope) = outline.Slope(0);
        (float from1, float _) = outline.Slope(1);
        var round = new List<Station>();
        // The foot's half, each slope as one panel with a seam up at the ridge, the foot's other half.
        Append(round, 0f, from0, 1, 0);
        Append(round, from0, slope + outline.RidgeArc * 0.5f, 1, 1, Steps + 2);
        Append(round, from1 - outline.RidgeArc * 0.5f, slope + outline.RidgeArc * 0.5f, 1, 2, Steps + 2);
        Append(round, from1 + slope, outline.Length - from1 - slope, 1, 3);
        const float Rim = 0.13f;
        var rings = new List<Ring>();
        End(rings, -hz, Rim, outline.Reach, 2, 0.03f, first: true);
        int panels = Math.Max(3, (int)MathF.Round((size.Z - 2f * Rim) / 0.42f) | 1);
        var stops = new float[panels + 1];
        for (int i = 0; i <= panels; i++)
        {
            stops[i] = Mathf.Lerp(-hz + Rim, hz - Rim, i / (float)panels);
        }

        Straight(rings, stops, 0);
        End(rings, hz, Rim, outline.Reach, 2, 0.03f, first: false);
        Loft(m, outline, round, rings, new Basis(Vector3.Right, Vector3.Up, Vector3.Back), Vector3.Zero, look.Shift,
            (_, panel) => panel == panels / 2 ? look.Panel : look.Fabric);
        foreach (float end in pegged ? new[] { -1f, 1f } : Array.Empty<float>())
        {
            foreach (float side in new[] { -1f, 1f })
            {
                // On the slope a third of the way up.
                float y = 0.34f, x = hw * (1f - y / size.Y);
                Tie(m, new Vector3(side * (x - 0.02f), y, end * (hz - 0.22f)), new Vector3(side, 0f, end * 0.3f).Normalized(), look);
            }
        }
    }

    /// <summary>A length of snake: a tube lying along Z on the ground with rounded ends, sewn in rings, the middle one in the other fabric.</summary>
    public static void Tube(ShapeMesh m, float radius, float length, Look look, bool pegged)
    {
        float half = length * 0.5f - radius;
        var outline = new Circle(radius);
        // Round it in enough steps to be round: no seams along it.
        const int Around = 28;
        var round = new List<Station>();
        for (int i = 0; i <= Around; i++)
        {
            round.Add(new Station(outline.Length * i / Around, 0f, 1f, 0, false));
        }

        int panels = Math.Max(3, (int)MathF.Round(half * 2f / 0.5f) | 1);
        var stops = new float[panels + 1];
        for (int i = 0; i <= panels; i++)
        {
            stops[i] = Mathf.Lerp(-half, half, i / (float)panels);
        }

        var rings = new List<Ring>();
        End(rings, -half - radius, radius, radius, 0, 0f, first: true);
        Straight(rings, stops, 0);
        End(rings, half + radius, radius, radius, 0, 0f, first: false);
        Loft(m, outline, round, rings, new Basis(Vector3.Right, Vector3.Up, Vector3.Back), Vector3.Up * radius, look.Shift,
            (_, ring) => ring == panels / 2 ? look.Panel : look.Fabric);
        foreach (float end in pegged ? new[] { -1f, 1f } : Array.Empty<float>())
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Tie(m, new Vector3(side * radius * 0.93f, radius * 0.68f, end * half * 0.72f), new Vector3(side, 0f, 0f), look);
            }
        }
    }

    // ---------------------------------------------------------------- how they're built

    /// <summary><paramref name="count"/> panels side by side round an outline, numbered from 0.</summary>
    private static List<Station> Panels(float from, float length, int count, int steps = Steps)
    {
        var into = new List<Station>();
        Append(into, from, length, count, 0, steps);
        return into;
    }

    private static void Append(List<Station> into, float from, float length, int count, int panel, int steps = Steps)
    {
        float width = length / count;
        for (int p = 0; p < count; p++)
        {
            for (int k = into.Count == 0 ? 0 : 1; k <= steps; k++)
            {
                Station s = Across(from + p * width, width, k, steps);
                // A seam's station belongs to the panel after it; what's drawn between two stations is the later one's panel.
                into.Add(s with { Panel = panel + p });
            }
        }
    }

    /// <summary>Half a panel: from its middle to its seam (<paramref name="rising"/>), or from the seam to the middle.</summary>
    private static void Half(List<Station> into, float from, float length, int panel, bool rising)
    {
        const int Few = Steps / 2;
        for (int k = into.Count == 0 ? 0 : 1; k <= Few; k++)
        {
            Station s = rising ? Across(from - length, 2f * length, Few + k, Steps) : Across(from, 2f * length, k, Steps);
            into.Add(s with { Panel = panel });
        }
    }

    /// <summary>The <paramref name="k"/>th station across a panel: a circle's arc pulled in at both seams.</summary>
    private static Station Across(float from, float width, int k, int steps)
    {
        float t = -Mathf.Cos(Mathf.Pi * k / steps);
        float puff = MathF.Sqrt(MathF.Max(1f - t * t, 0f));
        return new Station(from + width * 0.5f * (1f + t), Groove * (1f - puff), width * 0.5f * (1f - MathF.Abs(t)), 0, k == 0 || k == steps);
    }

    /// <summary>The bottom edge: tucked under all round, to <paramref name="radius"/> up.</summary>
    private static void Foot(List<Ring> into, float radius)
    {
        for (int k = 0; k < 3; k++)
        {
            float a = Mathf.Lerp(-Mathf.Pi * 0.5f, 0f, k / 3f);
            into.Add(new Ring(radius * (1f - Mathf.Cos(a)), radius * (1f + Mathf.Sin(a)), Mathf.Cos(a), Mathf.Sin(a), 0f, 1f, 0, false, 1f));
        }
    }

    /// <summary>
    /// The straight run through <paramref name="stops"/>: one length, or (more than two stops) panels between them with a
    /// seam round at each stop, numbered from <paramref name="panel"/>.
    /// </summary>
    private static void Straight(List<Ring> into, float[] stops, int panel)
    {
        if (stops.Length == 2)
        {
            into.Add(new Ring(0f, stops[0], 1f, 0f, 0f, 1f, panel, false, 1f));
            into.Add(new Ring(0f, (stops[0] + stops[1]) * 0.5f, 1f, 0f, 0f, 1f, panel, false, 1f));
            into.Add(new Ring(0f, stops[1], 1f, 0f, 0f, 1f, panel, false, 1f));
            return;
        }

        for (int p = 0; p + 1 < stops.Length; p++)
        {
            for (int k = p == 0 ? 0 : 1; k <= Steps; k++)
            {
                Station s = Across(stops[p], stops[p + 1] - stops[p], k, Steps);
                into.Add(new Ring(0f, s.At, 1f, 0f, s.In, s.ToSeam, panel + p, s.Seam, 1f));
            }
        }
    }

    /// <summary>The top rounded over by <paramref name="rim"/> and closed, its middle <paramref name="dome"/> above its edge.</summary>
    private static void Close(List<Ring> into, float top, float rim, float reach, int across, float dome)
    {
        int panel = into[^1].Panel + 1;
        for (int k = 1; k <= 4; k++)
        {
            float a = Mathf.Pi * 0.5f * k / 4f;
            into.Add(new Ring(rim * (1f - Mathf.Cos(a)), top - dome - (rim - dome) * (1f - Mathf.Sin(a)), Mathf.Cos(a), Mathf.Sin(a), 0f, 1f, panel, false, 1f));
        }

        // How steeply the dome falls away there: shaded by it, the closed-in outline's corners don't show as creases.
        float Slope(float t) => 2f * dome * (1f - t) / (reach - rim);
        for (int k = 1; k <= across; k++)
        {
            float t = k / (float)across;
            into.Add(new Ring(Mathf.Lerp(rim, reach, t), top - dome * (1f - t) * (1f - t), Slope(t), 1f, 0f, 1f, panel, false, 1f - 0.8f * t, true));
        }
    }

    /// <summary>An end of something lying down, at <paramref name="tip"/> along its axis: rounded over and closed as a top is.</summary>
    private static void End(List<Ring> into, float tip, float rim, float reach, int across, float dome, bool first)
    {
        float way = first ? -1f : 1f;
        var rings = new List<Ring>();
        int steps = rim > 0.3f ? 6 : 4;
        for (int k = 1; k <= steps; k++)
        {
            float a = Mathf.Pi * 0.5f * k / steps;
            rings.Add(new Ring(rim * (1f - Mathf.Cos(a)), tip - way * (dome + (rim - dome) * (1f - Mathf.Sin(a))), Mathf.Cos(a), way * Mathf.Sin(a), 0f, 1f, first ? -1 : 1000, false, 1f));
        }

        // How steeply the dome falls away there: shaded by it, the closed-in outline's corners don't show as creases.
        float Slope(float t) => 2f * dome * (1f - t) / (reach - rim);
        for (int k = 1; k <= across; k++)
        {
            float t = k / (float)across;
            rings.Add(new Ring(Mathf.Lerp(rim, reach, t), tip - way * dome * (1f - t) * (1f - t), Slope(t), way, 0f, 1f, first ? -1 : 1000, false, 1f - 0.8f * t, true));
        }

        if (first)
        {
            rings.Reverse();
        }

        into.AddRange(rings);
    }

    /// <summary>
    /// Draws the closed outline carried through the rings, about <paramref name="origin"/>: up from the ground, the outline
    /// on the plan, or <paramref name="lying"/>, whose axes take (outline x, outline y, along) to the bunker's own. Each panel
    /// is shaded smooth within itself and creased at its seams, and drawn in the material its place round and along gives.
    /// </summary>
    private static void Loft(ShapeMesh m, Outline outline, List<Station> round, List<Ring> rings, Basis? lying, Vector3 origin,
        Vector2 shift, Func<int, int, int> material)
    {
        bool upright = lying is null;
        Basis frame = lying ?? Basis.Identity;
        int nu = round.Count, nv = rings.Count;
        var at = new Vector3[nu, nv];
        var facing = new Vector3[nu, nv];
        for (int j = 0; j < nv; j++)
        {
            Ring ring = rings[j];
            for (int i = 0; i < nu; i++)
            {
                Station s = round[i];
                Vector2 p = outline.Point(s.At, ring.Inset, out Vector2 n);
                Vector3 local = upright ? new Vector3(p.X, ring.Along, p.Y) : new Vector3(p.X, p.Y, ring.Along);
                Vector3 normal = upright ? new Vector3(n.X * ring.Out, ring.Up, n.Y * ring.Out) : new Vector3(n.X * ring.Out, n.Y * ring.Out, ring.Up);
                float inward = MathF.Max(s.In * ring.Pleat, ring.In);
                at[i, j] = origin + (upright ? local - normal * inward : frame * (local - normal * inward));
                facing[i, j] = upright ? normal : frame * normal;
            }
        }

        // Each cell's own normal, the way it faces, so its corners can be shaded with their neighbours on the same panel.
        int cu = nu - 1, cv = nv - 1;
        var cell = new Vector3[cu, cv];
        for (int j = 0; j < cv; j++)
        {
            for (int i = 0; i < cu; i++)
            {
                Vector3 n = (at[i + 1, j + 1] - at[i, j]).Cross(at[i, j + 1] - at[i + 1, j]);
                Vector3 toward = facing[i, j] + facing[i + 1, j] + facing[i, j + 1] + facing[i + 1, j + 1];
                cell[i, j] = n.Dot(toward) < 0f ? -n : n;
            }
        }

        Vector3 Shade(int i, int j, int ci, int cj)
        {
            if (rings[j].Domed)
            {
                return facing[i, j].Normalized();
            }

            Vector3 sum = Vector3.Zero;
            for (int b = j - 1; b <= j; b++)
            {
                if (b < 0 || b >= cv || (b != cj && rings[j].Seam))
                {
                    continue;
                }

                for (int a = i - 1; a <= i; a++)
                {
                    int wrapped = Mathf.PosMod(a, cu);
                    if (wrapped != ci && round[i].Seam)
                    {
                        continue;
                    }

                    sum += cell[wrapped, b];
                }
            }

            return sum.LengthSquared() > 1e-14f ? sum.Normalized() : facing[i, j].LengthSquared() > 1e-10f ? facing[i, j].Normalized() : Vector3.Up;
        }

        float along0 = 0f;
        for (int j = 0; j < cv; j++)
        {
            // Metres along the skin, for the UVs, so the fabric isn't stretched over the rounded ends.
            float step = new Vector2(rings[j + 1].Inset - rings[j].Inset, rings[j + 1].Along - rings[j].Along).Length();
            for (int i = 0; i < cu; i++)
            {
                Vector3 p00 = at[i, j], p10 = at[i + 1, j], p11 = at[i + 1, j + 1], p01 = at[i, j + 1];
                int fabric = material(round[i + 1].Panel, rings[j + 1].Panel);
                // Seen from outside, clockwise: against the way the cell faces.
                bool flip = (p10 - p00).Cross(p11 - p00).Dot(cell[i, j]) + (p11 - p00).Cross(p01 - p00).Dot(cell[i, j]) > 0f;
                void Corner(int a, int b)
                {
                    float seam = MathF.Min(round[a].ToSeam, rings[b].ToSeam);
                    m.Sewn(fabric, at[a, b], Shade(a, b, i, j), shift + new Vector2(round[a].At, along0 + (b > j ? step : 0f)), seam);
                }

                void Triangle((int A, int B) x, (int A, int B) y, (int A, int B) z)
                {
                    if ((at[y.A, y.B] - at[x.A, x.B]).Cross(at[z.A, z.B] - at[x.A, x.B]).LengthSquared() < 1e-12f)
                    {
                        return; // closed to a point or a line there
                    }

                    Corner(x.A, x.B);
                    Corner(flip ? z.A : y.A, flip ? z.B : y.B);
                    Corner(flip ? y.A : z.A, flip ? y.B : z.B);
                }

                Triangle((i, j), (i + 1, j), (i + 1, j + 1));
                Triangle((i, j), (i + 1, j + 1), (i, j + 1));
            }

            along0 += step;
        }
    }

    /// <summary>A tie-down: a reinforced patch on the fabric, a strap from it out to the ground and the peg that holds it.</summary>
    private static void Tie(ShapeMesh m, Vector3 from, Vector3 outward, Look look)
    {
        const float Reach = 0.42f;
        Vector3 peg = new Vector3(from.X, 0f, from.Z) + outward * Reach;
        Basis face = ShapeMesh.BasisAlong(outward);
        m.Cylinder(look.Strap, from + outward * 0.006f, face, 0.045f, 0.014f, 10);
        m.Bar(look.Strap, from + outward * 0.012f, peg + Vector3.Up * 0.035f, 0.026f, 0.005f);
        // The loop back on itself through its buckle, a hand's length down.
        Vector3 buckle = from.Lerp(peg, 0.42f) + Vector3.Up * 0.008f;
        m.Box(look.Peg, buckle, new Vector3(0.036f, 0.045f, 0.012f), ShapeMesh.BasisAlong((peg - from).Normalized()));
        // The peg leans away from the pull, its head bent over the strap.
        Vector3 lean = (Vector3.Up - outward * 0.35f).Normalized();
        Vector3 head = peg - lean * 0.04f + lean * 0.13f;
        m.Rod(look.Peg, peg - lean * 0.06f, head, 0.008f, 6);
        m.Rod(look.Peg, head, head - outward * 0.05f, 0.007f, 5);
    }

    /// <summary>The filling valve: a stubby cap on a patch.</summary>
    private static void Valve(ShapeMesh m, Vector3 at, Vector3 outward, Look look)
    {
        Basis face = ShapeMesh.BasisAlong(outward);
        m.Cylinder(look.Panel, at + outward * 0.004f, face, 0.075f, 0.014f, 14);
        m.Cylinder(look.Strap, at + outward * 0.02f, face, 0.032f, 0.03f, 10);
    }
}
