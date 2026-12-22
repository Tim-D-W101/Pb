using System;
using System.Collections.Generic;
using Godot;

namespace Pb.Game.World;

/// <summary>
/// What stands round the Sports Ground, outside its nets (kit/props.jsonc): the pits' gazebos and trestle tables, feather
/// flags, floodlight masts, the scoreboard, the clubhouse, the members' vans and the clipped hedge. Seen from the field
/// and never reached, so each is a few hundred triangles in the kit's own materials, merged into the level's chunks.
/// </summary>
public static partial class PropShapes
{
    /// <summary>A pop-up gazebo: legs at the corners of its canopy's box, the canopy peaked over it, a scalloped valance round its edge.</summary>
    private static void Gazebo(Ctx c)
    {
        int canopy = c.Default, trim = c.Mat(PanelFabric), legs = c.Mat("steel_galvanised");
        Vector3 size = c.Size(), top = c.Center() + Vector3.Up * (size.Y * 0.5f);
        float hx = size.X * 0.5f, hz = size.Z * 0.5f, eaves = top.Y - size.Y, peak = top.Y;
        var corners = new[] { new Vector3(-hx, eaves, -hz), new Vector3(hx, eaves, -hz), new Vector3(hx, eaves, hz), new Vector3(-hx, eaves, hz) };
        const int Steps = 6;
        for (int k = 0; k < 4; k++)
        {
            Vector3 a = corners[k], b = corners[(k + 1) % 4];
            Vector3 outward = ((a + b) * 0.5f * new Vector3(1f, 0f, 1f)).Normalized(), along = (b - a).Normalized();
            float half = a.DistanceTo(b) * 0.5f;
            // The roof's side, from its eave to the peak, sagging a little between its ribs as cloth does.
            Vector3 On(float across, float up)
            {
                float width = 1f - up, sag = 0.07f * Mathf.Sin(Mathf.Pi * up) * (1f - across * across);
                float y = Mathf.Lerp(eaves, peak, MathF.Pow(up, 1.12f)) - sag;
                Vector3 edge = (a + b) * 0.5f * width + along * (half * width * across);
                return new Vector3(edge.X, y, edge.Z);
            }

            Sheet(c.M, canopy, Steps, Steps, On, outward + Vector3.Up);
            // The valance hanging from the eave in scallops.
            Sheet(c.M, trim, Steps * 4, 1, (across, up) =>
            {
                float scallop = MathF.Abs(Mathf.Sin((across + 1f) * 0.5f * Mathf.Pi * 6f));
                return (a + b) * 0.5f + along * (half * across) + outward * 0.012f + Vector3.Up * (0.02f - (1f - up) * (0.2f + 0.07f * scallop));
            }, outward);
            // A leg down from each corner to a weighted foot, and the scissor braces under the eave.
            var foot = new Vector3(a.X, 0f, a.Z) * 0.985f;
            c.M.Bar(legs, foot, new Vector3(foot.X, eaves, foot.Z), 0.035f, 0.035f);
            c.M.Box(c.Mat("plastic_black"), foot + Vector3.Up * 0.05f, new Vector3(0.3f, 0.1f, 0.3f));
            Vector3 low = Vector3.Down * 0.36f, inset = Vector3.Down * 0.03f;
            Vector3 middle = (a + b) * 0.5f;
            c.M.Rod(legs, a * 0.985f + low, middle * 0.985f + inset, 0.009f, 4, caps: false);
            c.M.Rod(legs, a * 0.985f + inset, middle * 0.985f + low, 0.009f, 4, caps: false);
            c.M.Rod(legs, b * 0.985f + low, middle * 0.985f + inset, 0.009f, 4, caps: false);
            c.M.Rod(legs, b * 0.985f + inset, middle * 0.985f + low, 0.009f, 4, caps: false);
        }
    }

    /// <summary>
    /// A sheet of cloth seen from both sides: <paramref name="at"/> gives its points for −1…1 across and 0…1 up, shaded
    /// smooth, <paramref name="outward"/> roughly the way its face looks.
    /// </summary>
    private static void Sheet(ShapeMesh m, int material, int across, int up, Func<float, float, Vector3> at, Vector3 outward)
    {
        var p = new Vector3[across + 1, up + 1];
        var uv = new Vector2[across + 1, up + 1];
        for (int j = 0; j <= up; j++)
        {
            for (int i = 0; i <= across; i++)
            {
                p[i, j] = at(-1f + 2f * i / across, j / (float)up);
                uv[i, j] = new Vector2(i == 0 ? 0f : uv[i - 1, j].X + p[i, j].DistanceTo(p[i - 1, j]), j == 0 ? 0f : uv[i, j - 1].Y + p[i, j].DistanceTo(p[i, j - 1]));
            }
        }

        Vector3 Normal(int i, int j)
        {
            Vector3 u = p[Math.Min(i + 1, across), j] - p[Math.Max(i - 1, 0), j], v = p[i, Math.Min(j + 1, up)] - p[i, Math.Max(j - 1, 0)];
            Vector3 n = u.Cross(v);
            n = n.LengthSquared() > 1e-12f ? n.Normalized() : outward.Normalized();
            return n.Dot(outward) < 0f ? -n : n;
        }

        for (int j = 0; j < up; j++)
        {
            for (int i = 0; i < across; i++)
            {
                void Face((int I, int J) x, (int I, int J) y, (int I, int J) z)
                {
                    Vector3 a = p[x.I, x.J], b = p[y.I, y.J], d = p[z.I, z.J];
                    if ((b - a).Cross(d - a).LengthSquared() < 1e-12f)
                    {
                        return;
                    }

                    // Clockwise from the front, and the same turned round for the back, a hair behind.
                    if ((b - a).Cross(d - a).Dot(outward) > 0f)
                    {
                        (y, z) = (z, y);
                        (b, d) = (d, b);
                    }

                    Vector3 na = Normal(x.I, x.J), nb = Normal(y.I, y.J), nd = Normal(z.I, z.J);
                    m.Smooth(material, a, na, uv[x.I, x.J], b, nb, uv[y.I, y.J], d, nd, uv[z.I, z.J]);
                    m.Smooth(material, a - na * 0.004f, -na, uv[x.I, x.J], d - nd * 0.004f, -nd, uv[z.I, z.J], b - nb * 0.004f, -nb, uv[y.I, y.J]);
                }

                Face((i, j), (i + 1, j), (i + 1, j + 1));
                Face((i, j), (i + 1, j + 1), (i, j + 1));
            }
        }
    }

    /// <summary>A feather flag: a pole on a cross foot bending over at its tip, and the tall curved sail it holds.</summary>
    private static void FeatherFlag(Ctx c)
    {
        int cloth = c.Default, trim = c.Mat(PanelFabric), pole = c.Mat("steel_galvanised");
        float height = c.Height();
        // The pole's bow: upright to two thirds, then over.
        Vector3 Pole(float t)
        {
            float over = MathF.Max(t - 0.62f, 0f) / 0.38f;
            return new Vector3(0.62f * over * over, height * t - 0.12f * over * over * height * 0.4f, 0f);
        }

        const int Lengths = 12;
        for (int k = 0; k < Lengths; k++)
        {
            c.M.Rod(pole, Pole(k / (float)Lengths), Pole((k + 1) / (float)Lengths), Mathf.Lerp(0.02f, 0.009f, k / (float)Lengths), 6, caps: false);
        }

        c.M.Bar(pole, new Vector3(-0.42f, 0.015f, 0f), new Vector3(0.42f, 0.015f, 0f), 0.05f, 0.02f);
        c.M.Bar(pole, new Vector3(0f, 0.015f, -0.42f), new Vector3(0f, 0.015f, 0.42f), 0.05f, 0.02f);
        // The sail from its foot at a fifth of the way up to the tip, bellying in the breeze: a band of the trim at its foot.
        float wave = c.R(0f, 6f);
        Vector3 Sail(float across, float up)
        {
            float t = Mathf.Lerp(0.16f, 1f, up);
            Vector3 mast = Pole(t);
            float width = 0.78f * MathF.Sqrt(MathF.Max(1f - MathF.Pow(up, 3f), 0f)) * (0.86f + 0.14f * up);
            float x = (across + 1f) * 0.5f;
            return new Vector3(MathF.Max(mast.X, 0f) + x * MathF.Max(width - mast.X * 0.55f, 0.02f), mast.Y - x * 0.16f * (1f - up), Mathf.Sin(up * 7f + x * 2.4f + wave) * 0.07f * x);
        }

        Sheet(c.M, trim, 4, 3, (a, u) => Sail(a, u * 0.2f), Vector3.Back);
        Sheet(c.M, cloth, 4, 14, (a, u) => Sail(a, 0.2f + 0.8f * u), Vector3.Back);
    }

    /// <summary>A floodlight mast: a tapered pole on a flanged foot, a crossarm of four lamps looking down along +z, a hatch and climbing pegs.</summary>
    private static void FloodlightMast(Ctx c)
    {
        int steel = c.Default, dark = c.Mat("steel_painted"), glass = c.Mat("panel_white");
        float r = c.Radius(), h = c.Height();
        c.M.Cylinder(c.Mat("concrete_floor"), new Vector3(0f, 0.06f, 0f), Basis.Identity, 0.42f, 0.12f, 16);
        c.M.Cylinder(steel, new Vector3(0f, 0.14f, 0f), Basis.Identity, 0.26f, 0.04f, 12);
        c.M.Lathe(steel, Vector3.Zero, Basis.Identity, new[] { new Vector2(r, 0.12f), new Vector2(r * 0.9f, h * 0.4f), new Vector2(r * 0.5f, h) }, 12);
        c.M.Box(dark, new Vector3(0f, 1.1f, r * 0.96f), new Vector3(0.12f, 0.4f, 0.02f));
        for (int k = 0; k < 14; k++)
        {
            float y = 3f + k * 0.6f;
            c.M.Rod(dark, new Vector3(-0.2f, y, 0f), new Vector3(0.2f, y, 0f), 0.01f, 4);
        }

        c.M.Bar(steel, new Vector3(-1.5f, h, 0f), new Vector3(1.5f, h, 0f), 0.09f, 0.09f);
        c.M.Bar(steel, new Vector3(0f, h - 0.7f, 0f), new Vector3(-1.0f, h, 0f), 0.05f, 0.05f);
        c.M.Bar(steel, new Vector3(0f, h - 0.7f, 0f), new Vector3(1.0f, h, 0f), 0.05f, 0.05f);
        var down = new Basis(Vector3.Right, Mathf.DegToRad(38f));
        for (int k = 0; k < 4; k++)
        {
            var at = new Vector3(-1.26f + k * 0.84f, h + 0.3f, 0.06f);
            c.M.Box(dark, at, new Vector3(0.62f, 0.46f, 0.16f), down);
            c.M.Box(glass, at + down * new Vector3(0f, 0f, 0.085f), new Vector3(0.55f, 0.39f, 0.012f), down);
            c.M.Box(dark, at + new Vector3(0f, -0.26f, -0.04f), new Vector3(0.05f, 0.2f, 0.05f));
        }
    }

    /// <summary>
    /// The scoreboard: a board on two posts, a panel in each side's colour under a header, a little roof over it (its words and
    /// numbers are the level's, field.dressing.banners, on its face at +z).
    /// </summary>
    private static void Scoreboard(Ctx c)
    {
        int board = c.Default, post = c.Mat("steel_galvanised"), white = c.Mat("panel_white");
        Vector3 size = c.Size(), at = c.Center();
        float hx = size.X * 0.5f, hy = size.Y * 0.5f, hz = size.Z * 0.5f;
        c.M.Box(board, at, size - new Vector3(0.06f, 0.06f, 0.05f));
        foreach (float s in new[] { -1f, 1f })
        {
            c.M.Box(post, new Vector3(s * (hx - 0.5f), at.Y * 0.5f, -hz - 0.03f), new Vector3(0.12f, at.Y, 0.1f));
            c.M.Box(c.Mat("concrete_floor"), new Vector3(s * (hx - 0.5f), 0.05f, -hz - 0.03f), new Vector3(0.45f, 0.1f, 0.45f));
            // A stay behind each post.
            c.M.Bar(post, new Vector3(s * (hx - 0.5f), at.Y - 0.3f, -hz - 0.06f), new Vector3(s * (hx - 0.5f), 0.05f, -hz - 1.3f), 0.06f, 0.06f);
            // Each side's panel, the south's (orange) on the left as you look at it.
            c.M.Box(c.Mat(s < 0f ? "nylon_orange" : "nylon_blue"), at + new Vector3(s * hx * 0.5f, -0.18f, hz - 0.012f), new Vector3(hx - 0.22f, size.Y - 0.66f, 0.024f));
        }

        foreach (float s in new[] { -1f, 1f })
        {
            c.M.Box(white, at + new Vector3(0f, s * (hy - 0.03f), 0f), new Vector3(size.X, 0.06f, size.Z));
            c.M.Box(white, at + new Vector3(s * (hx - 0.03f), 0f, 0f), new Vector3(0.06f, size.Y, size.Z));
        }

        c.M.Box(c.Mat("roof_felt"), at + new Vector3(0f, hy + 0.08f, 0.08f), new Vector3(size.X + 0.3f, 0.05f, size.Z + 0.5f), new Basis(Vector3.Right, 0.16f));
        // A walkway behind to change the numbers from.
        c.M.Box(c.Mat("wood_planks"), new Vector3(0f, at.Y - hy - 0.1f, -hz - 0.45f), new Vector3(size.X, 0.05f, 0.6f));
    }

    /// <summary>A trestle table with a day's kit on it: paint pods standing in rows, cartons of paint, a cloth over one end.</summary>
    private static void TrestleTable(Ctx c)
    {
        Vector3 size = c.Size();
        int top = c.Mat("wood_laminate"), legs = c.Mat("steel_galvanised"), dark = c.Mat("plastic_black"), card = c.Mat("hardboard"), white = c.Mat("panel_white");
        float hx = size.X * 0.5f, hz = size.Z * 0.5f, h = size.Y;
        c.M.Box(top, new Vector3(0f, h - 0.018f, 0f), new Vector3(size.X, 0.036f, size.Z));
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * (hx - 0.22f);
            c.M.Bar(legs, new Vector3(x, 0f, -hz + 0.05f), new Vector3(x, h - 0.03f, hz - 0.1f), 0.028f, 0.028f);
            c.M.Bar(legs, new Vector3(x, 0f, hz - 0.05f), new Vector3(x, h - 0.03f, -hz + 0.1f), 0.028f, 0.028f);
        }

        string[] caps = { "nylon_orange", "nylon_blue", "nylon_yellow" };
        int cap = c.Mat(caps[c.Rng.Next(caps.Length)]);
        int pods = c.Rng.Next(5, 9);
        for (int k = 0; k < pods; k++)
        {
            var at = new Vector3(-hx + 0.16f + (k / 2) * 0.11f, h, -0.05f + (k % 2) * 0.13f);
            c.M.Cylinder(dark, at + Vector3.Up * 0.08f, Basis.Identity, 0.035f, 0.16f, 8);
            c.M.Cylinder(cap, at + Vector3.Up * 0.17f, Basis.Identity, 0.037f, 0.025f, 8);
        }

        for (int k = 0; k < 2; k++)
        {
            float y = h + 0.11f + k * 0.22f;
            c.M.Box(card, new Vector3(0.34f, y, 0.02f), new Vector3(0.36f, 0.215f, 0.28f), new Basis(Vector3.Up, c.R(-0.25f, 0.25f)));
        }

        // More of them under the table.
        c.M.Box(card, new Vector3(c.R(-0.4f, 0.4f), 0.11f, 0f), new Vector3(0.36f, 0.22f, 0.28f), new Basis(Vector3.Up, c.R(-0.5f, 0.5f)));
        c.M.Box(dark, new Vector3(0.66f, h + 0.1f, -0.04f), new Vector3(0.26f, 0.2f, 0.2f), new Basis(Vector3.Up, c.R(-0.4f, 0.4f)));
        c.M.Box(white, new Vector3(0.66f, h + 0.205f, -0.04f), new Vector3(0.1f, 0.012f, 0.03f));
    }

    /// <summary>The clubhouse: a timber hut under a pitched felt roof, white trim, a door between windows, and a veranda along +z.</summary>
    private static void Clubhouse(Ctx c)
    {
        Vector3 size = c.Size();
        int wall = c.Default, white = c.Mat("panel_white"), felt = c.Mat("roof_felt"), glass = c.Mat("plastic_black"), deck = c.Mat("wood_laminate"), door = c.Mat("enamel_blue");
        float hx = size.X * 0.5f, hz = size.Z * 0.5f, h = size.Y;
        const float Rise = 1.25f, Porch = 1.9f;
        c.M.Box(wall, new Vector3(0f, h * 0.5f, 0f), size);
        // Its boards, each lapped over the one below.
        const float Course = 0.18f;
        int courses = Mathf.CeilToInt(h / Course);
        for (int k = 0; k < courses; k++)
        {
            float y = (k + 0.5f) * h / courses;
            foreach (float s in new[] { -1f, 1f })
            {
                c.M.Box(wall, new Vector3(0f, y, s * hz), new Vector3(size.X, h / courses + 0.02f, 0.016f), new Basis(Vector3.Right, s * -0.09f));
                c.M.Box(wall, new Vector3(s * hx, y, 0f), new Vector3(0.016f, h / courses + 0.02f, size.Z), new Basis(Vector3.Back, s * 0.09f));
            }
        }

        // The gable ends over the walls, and the roof over all, oversailing.
        var gable = new[] { new Vector2(-hz, 0f), new Vector2(hz, 0f), new Vector2(0f, Rise) };
        c.M.Extrude(wall, new Vector3(0f, h, 0f), new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), gable, size.X - 0.02f);
        float slope = MathF.Atan2(Rise, hz), run = MathF.Sqrt(Rise * Rise + hz * hz) + 0.35f;
        foreach (float s in new[] { -1f, 1f })
        {
            var tilt = new Basis(Vector3.Right, s * slope);
            Vector3 along = tilt * (Vector3.Back * s);
            c.M.Box(felt, new Vector3(0f, h + Rise + 0.04f, 0f) + along * (run * 0.5f), new Vector3(size.X + 0.7f, 0.07f, run), tilt);
            foreach (float e in new[] { -1f, 1f })
            {
                c.M.Box(white, new Vector3(e * (hx + 0.35f), h + Rise - 0.02f, 0f) + along * (run * 0.5f), new Vector3(0.05f, 0.18f, run + 0.02f), tilt);
                c.M.Box(white, new Vector3(e * (hx + 0.005f), h * 0.5f, s * (hz + 0.005f)), new Vector3(0.12f, h, 0.12f));
            }
        }

        // The veranda: a deck, posts and a lean-to roof.
        float front = hz + Porch;
        c.M.Box(deck, new Vector3(0f, 0.12f, hz + Porch * 0.5f), new Vector3(size.X, 0.24f, Porch));
        c.M.Box(deck, new Vector3(0f, 0.06f, front + 0.2f), new Vector3(1.8f, 0.12f, 0.4f));
        var lean = new Basis(Vector3.Right, 0.16f);
        c.M.Box(felt, new Vector3(0f, h - 0.13f, hz + Porch * 0.5f + 0.1f), new Vector3(size.X + 0.4f, 0.06f, Porch + 0.35f), lean);
        c.M.Box(white, new Vector3(0f, h - 0.36f, front + 0.2f), new Vector3(size.X + 0.4f, 0.2f, 0.05f));
        for (int k = 0; k <= 5; k++)
        {
            float x = Mathf.Lerp(-hx + 0.08f, hx - 0.08f, k / 5f);
            c.M.Box(white, new Vector3(x, (h - 0.3f) * 0.5f, front - 0.06f), new Vector3(0.1f, h - 0.3f, 0.1f));
            if (k is < 5 and not 2)
            {
                float next = Mathf.Lerp(-hx + 0.08f, hx - 0.08f, (k + 1) / 5f);
                foreach (float y in new[] { 0.62f, 1.02f })
                {
                    c.M.Bar(white, new Vector3(x, y, front - 0.06f), new Vector3(next, y, front - 0.06f), 0.05f, 0.05f);
                }
            }
        }

        // The door and the windows, framed.
        void Framed(int infill, Vector3 at, float width, float height, bool barred)
        {
            c.M.Box(white, at, new Vector3(width + 0.18f, height + 0.18f, 0.05f));
            c.M.Box(infill, at + Vector3.Back * 0.012f, new Vector3(width, height, 0.05f));
            if (barred)
            {
                c.M.Box(white, at + Vector3.Back * 0.02f, new Vector3(0.04f, height, 0.05f));
                c.M.Box(white, at + Vector3.Back * 0.02f, new Vector3(width, 0.04f, 0.05f));
            }
        }

        Framed(door, new Vector3(0f, 0.24f + 1.0f, hz + 0.02f), 1.5f, 1.95f, false);
        foreach (float x in new[] { -3.4f, -1.9f, 1.9f, 3.4f })
        {
            Framed(glass, new Vector3(x, 1.5f, hz + 0.02f), 1.0f, 0.9f, true);
        }

        // Its sign, standing on the veranda's edge (the words are the level's: field.dressing.banners).
        c.M.Box(white, new Vector3(0f, h + 0.08f, front + 0.2f), new Vector3(4.4f, 0.62f, 0.06f));
    }

    /// <summary>A van, its nose towards −z: a rounded body leaning in towards its roof, windows, a stripe, lights, bumpers and wheels.</summary>
    private static void ClubVan(Ctx c)
    {
        int paint = c.Default, glass = c.Mat("plastic_black"), black = c.Mat("rubber_plain"), tyre = c.Mat("tyre_rubber"), steel = c.Mat("steel_galvanised");
        Vector3 size = c.Size(), at = c.Center();
        float hx = size.X * 0.5f, hz = size.Z * 0.5f, foot = at.Y - size.Y * 0.5f + 0.18f, top = at.Y + size.Y * 0.5f;
        const float Lean = 0.07f, Wheel = 0.33f;
        float front = -hz, back = hz, axleF = front + 0.85f, axleB = back - 1.05f;
        // The side, nose to the left (x here is −z… along the van): counter-clockwise, arches cut round the wheels.
        var side = new List<Vector2>();
        void ArchOver(float z)
        {
            for (int k = 0; k <= 6; k++)
            {
                float a = Mathf.Pi - Mathf.Pi * k / 6f;
                side.Add(new Vector2(z + Mathf.Cos(a) * (Wheel + 0.07f), foot + 0.04f + Mathf.Sin(a) * (Wheel + 0.05f)));
            }
        }

        side.Add(new Vector2(front + 0.06f, foot));
        ArchOver(axleF);
        ArchOver(axleB);
        side.AddRange(new[]
        {
            new Vector2(back - 0.05f, foot), new Vector2(back, foot + 0.2f), new Vector2(back - 0.02f, top - 0.18f), new Vector2(back - 0.16f, top - 0.02f),
            new Vector2(back - 0.5f, top), new Vector2(front + 1.75f, top), new Vector2(front + 1.45f, top - 0.05f), new Vector2(front + 0.62f, top - 0.86f),
            new Vector2(front + 0.12f, top - 1.04f), new Vector2(front, top - 1.25f), new Vector2(front - 0.02f, foot + 0.22f),
        });
        float Half(float y) => hx - 0.02f - MathF.Max(y - foot - 0.5f, 0f) * Lean;
        List<int> faces = ShapeMesh.Triangulate(side);
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 n = new Vector3(s, Lean, 0f).Normalized();
            for (int i = 0; i < faces.Count; i += 3)
            {
                Vector2 p = side[faces[i]], q = side[faces[i + 1]], r = side[faces[i + 2]];
                Vector3 On(Vector2 v) => new(s * Half(v.Y), v.Y, v.X);
                if (s > 0f)
                {
                    c.M.Tri(paint, On(p), On(q), On(r), n, p, q, r);
                }
                else
                {
                    c.M.Tri(paint, On(p), On(r), On(q), n, p, r, q);
                }
            }
        }

        for (int i = 0; i < side.Count; i++)
        {
            Vector2 p = side[i], q = side[(i + 1) % side.Count];
            Vector2 d = (q - p).Normalized();
            var n = new Vector3(0f, -d.X, d.Y);
            Vector3 pl = new(-Half(p.Y), p.Y, p.X), pr = new(Half(p.Y), p.Y, p.X), ql = new(-Half(q.Y), q.Y, q.X), qr = new(Half(q.Y), q.Y, q.X);
            // The screen is the slope from the bonnet to the roof.
            bool screen = MathF.Abs(p.Y - (top - 0.05f)) < 0.001f && q.Y < p.Y;
            bool cw = (qr - pr).Cross(ql - pr).Dot(n) < 0f;
            int material = screen ? glass : paint;
            if (cw)
            {
                c.M.Quad(material, pr, qr, ql, pl, n, new Vector2(hx, 0f), new Vector2(hx, 1f), new Vector2(-hx, 1f), new Vector2(-hx, 0f));
            }
            else
            {
                c.M.Quad(material, pr, pl, ql, qr, n, new Vector2(hx, 0f), new Vector2(-hx, 0f), new Vector2(-hx, 1f), new Vector2(hx, 1f));
            }
        }

        foreach (float s in new[] { -1f, 1f })
        {
            var leaning = new Basis(Vector3.Back, s * MathF.Atan(Lean));
            // The cab's side window, the sliding door's shut line and handle, a stripe low along the side, the mirror.
            float y = top - 0.52f;
            var window = new[] { new Vector2(front + 0.98f, y - 0.32f), new Vector2(front + 1.82f, y - 0.32f), new Vector2(front + 1.82f, y + 0.3f), new Vector2(front + 1.5f, y + 0.3f) };
            c.M.Extrude(glass, new Vector3(s * (Half(y) - 0.002f), 0f, 0f), new Basis(new Vector3(0f, 0f, 1f), Vector3.Up, new Vector3(-1f, 0f, 0f)), window, 0.02f);
            c.M.Box(black, new Vector3(s * (Half(1.2f) + 0.001f), 1.2f, front + 1.95f), new Vector3(0.008f, 1.5f, 0.015f), leaning);
            c.M.Box(black, new Vector3(s * (Half(1.2f) + 0.001f), 1.2f, front + 3.1f), new Vector3(0.008f, 1.5f, 0.015f), leaning);
            c.M.Box(black, new Vector3(s * (Half(1.15f) + 0.012f), 1.15f, front + 2.1f), new Vector3(0.02f, 0.03f, 0.16f));
            c.M.Box(c.Mat("nylon_orange"), new Vector3(s * (Half(0.92f) + 0.002f), 0.92f, front + 2.6f), new Vector3(0.008f, 0.1f, 3.6f), leaning);
            c.M.Box(black, new Vector3(s * (hx + 0.12f), top - 0.72f, front + 0.98f), new Vector3(0.14f, 0.24f, 0.09f));
            foreach (float z in new[] { axleF, axleB })
            {
                var hub = new Vector3(s * (hx - 0.14f), Wheel, z);
                Basis axle = ShapeMesh.BasisAlong(Vector3.Right);
                c.M.Cylinder(tyre, hub, axle, Wheel, 0.22f, 20);
                c.M.Cylinder(steel, hub + Vector3.Right * (s * 0.112f), axle, Wheel * 0.62f, 0.01f, 14);
            }

            c.M.Box(c.Mat("panel_white"), new Vector3(s * (hx - 0.3f), top - 1.36f, front - 0.01f), new Vector3(0.36f, 0.18f, 0.05f));
            c.M.Box(c.Mat("container_red"), new Vector3(s * (hx - 0.12f), 1.25f, back + 0.005f), new Vector3(0.1f, 0.42f, 0.03f));
            c.M.Box(glass, new Vector3(s * 0.4f, top - 0.5f, back - 0.004f), new Vector3(0.6f, 0.46f, 0.02f));
        }

        c.M.Box(black, new Vector3(0f, foot + 0.1f, front - 0.03f), new Vector3(size.X - 0.06f, 0.24f, 0.12f));
        c.M.Box(black, new Vector3(0f, foot + 0.1f, back + 0.03f), new Vector3(size.X - 0.06f, 0.2f, 0.12f));
        c.M.Box(black, new Vector3(0f, foot + 0.42f, front - 0.015f), new Vector3(0.95f, 0.16f, 0.03f));
        c.M.Box(black, new Vector3(0f, foot + 0.02f, 0f), new Vector3(size.X - 0.3f, 0.1f, size.Z - 0.3f));
        c.M.Box(c.Mat("panel_white"), new Vector3(0f, foot + 0.24f, front - 0.1f), new Vector3(0.52f, 0.11f, 0.012f));
        c.M.Box(c.Mat("steel_yellow"), new Vector3(0f, foot + 0.36f, back + 0.02f), new Vector3(0.52f, 0.11f, 0.012f));
    }

    /// <summary>A length of clipped hedge: a soft-edged block along X, bumpy where the clippers missed.</summary>
    private static void HedgeRow(Ctx c)
    {
        Vector3 size = c.Size();
        float hx = size.X * 0.5f + 0.12f, hz = size.Z * 0.5f, h = size.Y;
        int leaves = c.Default;
        // Its section, foot to foot over the top; each point pushed about by a noise that carries on into the next length.
        var section = new[]
        {
            new Vector2(-hz * 0.86f, 0f), new Vector2(-hz, h * 0.3f), new Vector2(-hz * 0.98f, h * 0.62f), new Vector2(-hz * 0.9f, h * 0.88f), new Vector2(-hz * 0.6f, h * 0.99f),
            new Vector2(0f, h * 1.02f), new Vector2(hz * 0.6f, h * 0.99f), new Vector2(hz * 0.9f, h * 0.88f), new Vector2(hz * 0.98f, h * 0.62f), new Vector2(hz, h * 0.3f), new Vector2(hz * 0.86f, 0f),
        };
        const int Along = 18;
        float phase = c.R(0f, 50f);
        Vector3 At(int i, int j)
        {
            float x = Mathf.Lerp(-hx, hx, i / (float)Along);
            Vector2 p = section[j];
            float bump = 0.07f * Mathf.Sin(x * 2.3f + j * 1.7f + phase) + 0.05f * Mathf.Sin(x * 5.1f - j * 2.9f + phase * 1.7f);
            Vector2 outward = (p - new Vector2(0f, h * 0.45f)).Normalized();
            p += outward * (j is 0 or 10 ? 0f : bump);
            // The ends are clipped round too.
            float end = MathF.Max(MathF.Abs(x) - (hx - 0.25f), 0f) / 0.25f;
            return new Vector3(x, p.Y * (1f - 0.06f * end * end), p.X * (1f - 0.18f * end * end));
        }

        Vector3 Normal(int i, int j)
        {
            Vector3 u = At(Math.Min(i + 1, Along), j) - At(Math.Max(i - 1, 0), j);
            Vector3 v = At(i, Math.Min(j + 1, section.Length - 1)) - At(i, Math.Max(j - 1, 0));
            Vector3 n = v.Cross(u).Normalized();
            return n.Dot(At(i, j) - new Vector3(At(i, j).X, h * 0.45f, 0f)) < 0f ? -n : n;
        }

        var run = new float[section.Length];
        for (int j = 1; j < section.Length; j++)
        {
            run[j] = run[j - 1] + section[j].DistanceTo(section[j - 1]);
        }

        for (int i = 0; i < Along; i++)
        {
            for (int j = 0; j + 1 < section.Length; j++)
            {
                Vector3 a = At(i, j), b = At(i + 1, j), d = At(i + 1, j + 1), e = At(i, j + 1);
                Vector2 Uv(int ii, int jj) => new(Mathf.Lerp(-hx, hx, ii / (float)Along) + phase, run[jj]);
                bool cw = (b - a).Cross(d - a).Dot(Normal(i, j)) < 0f;
                if (cw)
                {
                    c.M.Smooth(leaves, a, Normal(i, j), Uv(i, j), b, Normal(i + 1, j), Uv(i + 1, j), d, Normal(i + 1, j + 1), Uv(i + 1, j + 1));
                    c.M.Smooth(leaves, a, Normal(i, j), Uv(i, j), d, Normal(i + 1, j + 1), Uv(i + 1, j + 1), e, Normal(i, j + 1), Uv(i, j + 1));
                }
                else
                {
                    c.M.Smooth(leaves, a, Normal(i, j), Uv(i, j), d, Normal(i + 1, j + 1), Uv(i + 1, j + 1), b, Normal(i + 1, j), Uv(i + 1, j));
                    c.M.Smooth(leaves, a, Normal(i, j), Uv(i, j), e, Normal(i, j + 1), Uv(i, j + 1), d, Normal(i + 1, j + 1), Uv(i + 1, j + 1));
                }
            }
        }

        // Its ends, where a gap shows them.
        foreach (int i in new[] { 0, Along })
        {
            var face = new List<Vector2>();
            for (int j = 0; j < section.Length; j++)
            {
                Vector3 p = At(i, j);
                face.Add(new Vector2(p.Z, p.Y));
            }

            face.Reverse();
            List<int> t = ShapeMesh.Triangulate(face);
            float s = i == 0 ? -1f : 1f;
            for (int n = 0; n < t.Count; n += 3)
            {
                Vector2 a = face[t[n]], b = face[t[n + 1]], d = face[t[n + 2]];
                Vector3 On(Vector2 v) => new(s * hx, v.Y, v.X);
                if (s > 0f)
                {
                    c.M.Tri(leaves, On(a), On(b), On(d), Vector3.Right, a, b, d);
                }
                else
                {
                    c.M.Tri(leaves, On(a), On(d), On(b), Vector3.Left, a, d, b);
                }
            }
        }
    }
}
