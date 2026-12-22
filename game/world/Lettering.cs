using System;
using System.Collections.Generic;
using Godot;

namespace Pb.Game.World;

/// <summary>
/// Printed words: a heavy, square-shouldered block hand, each letter a few filled strokes laid flat on a face and merged
/// into the level's meshes. For a field's banners and signs, where <see cref="Markings"/>' stencil hand (its strokes cut
/// through) reads as sprayed on, and is hard to read small.
/// </summary>
public static class Lettering
{
    /// <summary>How thick a stroke is and the gaps between letters and words, for letters 1 tall.</summary>
    private const float Thick = 0.2f, Gap = 0.13f, Space = 0.42f;

    /// <summary>The pieces a rounded corner is turned in.</summary>
    private const int Turns = 4;

    // Where a stroke along the foot, the middle and the top of a letter runs, and one up its left side.
    private const float Foot = Thick * 0.5f, Middle = 0.5f, Top = 1f - Thick * 0.5f, Left = Thick * 0.5f;

    /// <summary>A letter's width and what it's drawn with: lines with their corners rounded, and slants cut level at both ends.</summary>
    private sealed record Glyph(float Width, (float Round, bool Closed, Vector2[] Points)[] Lines, (Vector2 From, Vector2 To)[] Slants);

    private static readonly Dictionary<char, Glyph> Glyphs = Hand();

    /// <summary>
    /// Writes <paramref name="text"/> (capitals, digits, dashes and spaces) centred on <paramref name="middle"/>, facing
    /// <paramref name="turn"/>'s +z, as large as fits <paramref name="width"/> × <paramref name="height"/> (m).
    /// </summary>
    public static void Write(ShapeMesh m, int material, string text, Vector3 middle, Basis turn, float width, float height)
    {
        float length = -Gap;
        foreach (char c in text)
        {
            length += Gap + (Glyphs.TryGetValue(c, out Glyph? g) ? g.Width : Space);
        }

        if (length <= 0f)
        {
            return;
        }

        float size = Mathf.Min(height, width / length), x = -length * 0.5f;
        Vector3 normal = turn * Vector3.Back;
        void Face(Vector2 a, Vector2 b, Vector2 c)
        {
            // Clockwise as it's read.
            if ((b - a).Cross(c - a) > 0f)
            {
                (b, c) = (c, b);
            }

            Vector3 On(Vector2 p) => middle + turn * new Vector3((x + p.X) * size, (p.Y - 0.5f) * size, 0f);
            m.Tri(material, On(a), On(b), On(c), normal, a * size, b * size, c * size);
        }

        foreach (char c in text)
        {
            if (!Glyphs.TryGetValue(c, out Glyph? g))
            {
                x += Space + Gap;
                continue;
            }

            foreach ((float round, bool closed, Vector2[] points) in g.Lines)
            {
                Strip(Rounded(points, round, closed), closed, Face);
            }

            // A slant's level ends are wider than the stroke, by how far it leans.
            foreach ((Vector2 from, Vector2 to) in g.Slants)
            {
                Vector2 along = to - from, half = new(Thick * 0.5f * along.Length() / MathF.Abs(along.Y), 0f);
                Face(from - half, from + half, to + half);
                Face(from - half, to + half, to - half);
            }

            x += g.Width + Gap;
        }
    }

    /// <summary>The line's corners turned at <paramref name="round"/>'s radius (0: left sharp).</summary>
    private static List<Vector2> Rounded(Vector2[] points, float round, bool closed)
    {
        var line = new List<Vector2>();
        for (int i = 0; i < points.Length; i++)
        {
            if (round <= 0f || (!closed && (i == 0 || i == points.Length - 1)))
            {
                line.Add(points[i]);
                continue;
            }

            Vector2 at = points[i], back = points[(i + points.Length - 1) % points.Length] - at, on = points[(i + 1) % points.Length] - at;
            Vector2 a = back.Normalized(), b = on.Normalized();
            for (int k = 0; k <= Turns; k++)
            {
                // Square corners only: a quarter circle about the point drawn in both ways.
                float t = Mathf.Pi * 0.5f * k / Turns;
                line.Add(at + (a + b) * round - b * (round * Mathf.Cos(t)) - a * (round * Mathf.Sin(t)));
            }
        }

        return line;
    }

    /// <summary>The line drawn <see cref="Thick"/> wide, mitred at its corners.</summary>
    private static void Strip(List<Vector2> line, bool closed, Action<Vector2, Vector2, Vector2> face)
    {
        int n = line.Count;
        Vector2 Side(int i)
        {
            Vector2 into = (closed || i > 0 ? line[i] - line[(i + n - 1) % n] : line[i + 1] - line[i]).Normalized();
            Vector2 onward = (closed || i < n - 1 ? line[(i + 1) % n] - line[i] : line[i] - line[i - 1]).Normalized();
            var a = new Vector2(-into.Y, into.X);
            var b = new Vector2(-onward.Y, onward.X);
            Vector2 mitre = (a + b).Normalized();
            return mitre * (Thick * 0.5f / MathF.Max(mitre.Dot(a), 0.5f));
        }

        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            int j = (i + 1) % n;
            Vector2 s = Side(i), t = Side(j);
            face(line[i] - s, line[i] + s, line[j] + t);
            face(line[i] - s, line[j] + t, line[j] - t);
        }
    }

    private static Dictionary<char, Glyph> Hand()
    {
        const float W = 0.72f, Right = W - Thick * 0.5f;
        var hand = new Dictionary<char, Glyph>();
        static (float, bool, Vector2[]) Line(float round, params float[] xy) => (round, false, Points(xy));
        static (float, bool, Vector2[]) Ring(float round, params float[] xy) => (round, true, Points(xy));
        static (Vector2, Vector2) Slant(float x0, float y0, float x1, float y1) => (new Vector2(x0, y0), new Vector2(x1, y1));
        void Add(char c, float width, (float, bool, Vector2[])[] lines, params (Vector2, Vector2)[] slants) => hand[c] = new Glyph(width, lines, slants);

        (float, bool, Vector2[]) stem = Line(0f, Left, 0f, Left, 1f), post = Line(0f, Right, 0f, Right, 1f);
        (float, bool, Vector2[]) bowl = Line(0.2f, 0f, Top, Right, Top, Right, 0.43f, Left, 0.43f);
        (float, bool, Vector2[]) round = Ring(0.24f, Left, Foot, Left, Top, Right, Top, Right, Foot);
        Add('A', W, new[] { Line(0.24f, Left, 0f, Left, Top, Right, Top, Right, 0f), Line(0f, Left, 0.4f, Right, 0.4f) });
        Add('B', W, new[] { stem, Line(0.17f, 0f, Top, Right - 0.03f, Top, Right - 0.03f, Middle, Left, Middle), Line(0.17f, 0f, Foot, Right, Foot, Right, Middle, Left, Middle) });
        Add('C', W, new[] { Line(0.24f, Right, 0.68f, Right, Top, Left, Top, Left, Foot, Right, Foot, Right, 0.32f) });
        Add('D', W, new[] { stem, Line(0.28f, 0f, Top, Right, Top, Right, Foot, 0f, Foot) });
        Add('E', 0.62f, new[] { stem, Line(0f, 0f, Top, 0.62f, Top), Line(0f, 0f, Middle, 0.55f, Middle), Line(0f, 0f, Foot, 0.62f, Foot) });
        Add('F', 0.62f, new[] { stem, Line(0f, 0f, Top, 0.62f, Top), Line(0f, 0f, 0.47f, 0.55f, 0.47f) });
        Add('G', W, new[] { Line(0.24f, Right, 0.7f, Right, Top, Left, Top, Left, Foot, Right, Foot, Right, 0.52f), Line(0f, 0.36f, 0.42f, Right, 0.42f) });
        Add('H', W, new[] { stem, post, Line(0f, Left, Middle, Right, Middle) });
        Add('I', Thick, new[] { stem });
        Add('J', 0.66f, new[] { Line(0.2f, 0.56f, 1f, 0.56f, Foot, Left, Foot, Left, 0.34f) });
        Add('K', W, new[] { stem }, Slant(0.24f, 0.42f, W - 0.13f, 1f), Slant(0.36f, 0.56f, W - 0.12f, 0f));
        Add('L', 0.6f, new[] { stem, Line(0f, 0f, Foot, 0.6f, Foot) });
        Add('M', 0.94f, new[] { stem, Line(0f, 0.84f, 0f, 0.84f, 1f) }, Slant(0.12f, 1f, 0.47f, 0.3f), Slant(0.82f, 1f, 0.47f, 0.3f));
        Add('N', 0.76f, new[] { stem, Line(0f, 0.66f, 0f, 0.66f, 1f) }, Slant(0.12f, 1f, 0.64f, 0f));
        Add('O', W, new[] { round });
        Add('P', W, new[] { stem, bowl });
        Add('Q', W, new[] { round }, Slant(0.42f, 0.32f, 0.62f, -0.06f));
        Add('R', W, new[] { stem, bowl }, Slant(0.36f, 0.42f, W - 0.12f, 0f));
        Add('S', W, new[] { Line(0.17f, Right, 0.72f, Right, Top, Left, Top, Left, Middle, Right, Middle, Right, Foot, Left, Foot, Left, 0.28f) });
        Add('T', 0.7f, new[] { Line(0f, 0f, Top, 0.7f, Top), Line(0f, 0.35f, 0f, 0.35f, Top) });
        Add('U', W, new[] { Line(0.24f, Left, 1f, Left, Foot, Right, Foot, Right, 1f) });
        Add('V', 0.8f, Array.Empty<(float, bool, Vector2[])>(), Slant(0.11f, 1f, 0.4f, 0f), Slant(0.69f, 1f, 0.4f, 0f));
        Add('W', 1.12f, Array.Empty<(float, bool, Vector2[])>(), Slant(0.1f, 1f, 0.32f, 0f), Slant(0.56f, 0.9f, 0.32f, 0f), Slant(0.56f, 0.9f, 0.8f, 0f), Slant(1.02f, 1f, 0.8f, 0f));
        Add('X', 0.78f, Array.Empty<(float, bool, Vector2[])>(), Slant(0.12f, 1f, 0.66f, 0f), Slant(0.66f, 1f, 0.12f, 0f));
        Add('Y', 0.78f, new[] { Line(0f, 0.39f, 0f, 0.39f, 0.45f) }, Slant(0.12f, 1f, 0.39f, 0.4f), Slant(0.66f, 1f, 0.39f, 0.4f));
        Add('Z', 0.68f, new[] { Line(0f, 0f, Top, 0.68f, Top), Line(0f, 0f, Foot, 0.68f, Foot) }, Slant(0.54f, Top, 0.14f, Foot));
        Add('0', W, new[] { round });
        Add('1', 0.4f, new[] { Line(0f, 0.3f, 0f, 0.3f, 1f) }, Slant(0.26f, 1f, 0.08f, 0.74f));
        Add('2', W, new[] { Line(0.17f, Left, 0.7f, Left, Top, Right, Top, Right, Middle, Left, Middle, Left, Foot, W, Foot) });
        Add('3', W, new[] { Line(0.17f, Left, 0.74f, Left, Top, Right, Top, Right, Middle, 0.24f, Middle), Line(0.17f, 0.24f, Middle, Right, Middle, Right, Foot, Left, Foot, Left, 0.26f) });
        Add('4', 0.76f, new[] { Line(0f, 0.54f, 0f, 0.54f, 1f), Line(0f, 0f, 0.3f, 0.76f, 0.3f) }, Slant(0.48f, 1f, 0.13f, 0.3f));
        Add('5', W, new[] { Line(0f, 0f, Top, W - 0.04f, Top), Line(0f, Left, Middle, Left, 1f), Line(0.2f, 0f, 0.56f, Right, 0.56f, Right, Foot, Left, Foot, Left, 0.28f) });
        Add('6', W, new[] { Line(0.24f, Right, 0.72f, Right, Top, Left, Top, Left, 0.4f), Ring(0.19f, Left, Foot, Left, 0.54f, Right, 0.54f, Right, Foot) });
        Add('7', 0.68f, new[] { Line(0f, 0f, Top, 0.68f, Top) }, Slant(0.55f, 0.95f, 0.24f, 0f));
        Add('8', W, new[] { Ring(0.17f, Left, Foot, Left, Middle, Right, Middle, Right, Foot), Ring(0.17f, Left, Middle, Left, Top, Right, Top, Right, Middle) });
        Add('9', W, new[] { Line(0.24f, Left, 0.28f, Left, Foot, Right, Foot, Right, 0.6f), Ring(0.19f, Left, 0.46f, Left, Top, Right, Top, Right, 0.46f) });
        Add('-', 0.42f, new[] { Line(0f, 0f, Middle, 0.42f, Middle) });
        return hand;
    }

    private static Vector2[] Points(float[] xy)
    {
        var points = new Vector2[xy.Length / 2];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
        }

        return points;
    }
}
