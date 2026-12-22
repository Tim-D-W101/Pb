using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// A sports field's looks (the level's <c>field.dressing</c>; its pitch is <see cref="PitchGround"/>'s): nets all round on
/// the level's bounds, hung from cables between capped steel posts stayed to the ground, with a skirt along their foot;
/// the banners hung on them and the words on the club's signs (<see cref="Lettering"/>); and each end's bunkers in its own
/// side's fabric (<see cref="Fabrics"/>). Presentation only: the nets stop nothing themselves, the bounds do (a ball
/// leaving them is gone, and nobody walks out).
/// </summary>
public static class FieldDressing
{
    /// <summary>Banners hang this far in front of the nets, on the field's side (m), and their words this far off the cloth.</summary>
    private const float BannerStandoff = 0.04f, PrintStandoff = 0.012f;

    /// <summary>Pieces a cable's sag is drawn in, from one post to the next.</summary>
    private const int Sags = 6;

    /// <summary>
    /// The materials for <paramref name="prop"/>: <paramref name="material"/> itself, but if it's one of the field's bunkers
    /// or a piece of a start barrier, with its own fabric taken from the end (or the middle) it stands in.
    /// </summary>
    public static Func<string, int> Fabrics(LevelLayout level, PropInstance prop, Func<string, int> material)
    {
        if (level.Field is not { } field || level.FieldDressing is not { } d)
        {
            return material;
        }

        bool Is(FieldBunker b) => ReferenceEquals(b.Prop, prop.Type) && System.Numerics.Vector3.DistanceSquared(b.Position, prop.Position) < 1e-6f;
        bool Any(IReadOnlyList<FieldBunker>? bunkers)
        {
            for (int i = 0; bunkers is not null && i < bunkers.Count; i++)
            {
                if (Is(bunkers[i]))
                {
                    return true;
                }
            }

            return false;
        }

        if (!Any(field.StartWalls) && !Any(level.FieldLayout?.Bunkers))
        {
            return material;
        }

        string own = prop.Type.Colliders[0].MaterialId;
        string fabric = MathF.Abs(prop.Position.Z) <= d.Fabrics.Middle_m ? d.Fabrics.Middle : d.Fabrics.Ends[prop.Position.Z > 0f ? 0 : 1];
        return id => material(id == own ? fabric : id);
    }

    /// <summary>
    /// Builds it into the meshes <paramref name="meshFor"/> gives for each spot, and the netting into the ones
    /// <paramref name="sheetFor"/> gives (drawn without simpler levels of detail, which would stretch the cords or fold
    /// the sheets away); how many pieces it built.
    /// </summary>
    public static int Build(LevelLayout level, Func<string, int> material, Func<Vector3, ShapeMesh> meshFor, Func<Vector3, ShapeMesh> sheetFor)
    {
        if (level.Field is null || level.FieldDressing is not { } d)
        {
            return 0;
        }

        int pieces = 0;
        int net = material(d.Net), posts = material(d.Posts), cables = material(d.Cables), skirt = material(d.Skirt);
        Pb.Sim.Collision.Aabb b = level.Bounds;
        var corners = new[]
        {
            new Vector3(b.Min.X, 0f, b.Min.Z), new Vector3(b.Max.X, 0f, b.Min.Z), new Vector3(b.Max.X, 0f, b.Max.Z), new Vector3(b.Min.X, 0f, b.Max.Z),
        };
        for (int side = 0; side < 4; side++)
        {
            Vector3 from = corners[side], to = corners[(side + 1) % 4];
            float length = from.DistanceTo(to);
            Vector3 along = (to - from) / length;
            // The corners go round clockwise seen from above (north up), so this points out of the field.
            Vector3 outward = Vector3.Up.Cross(along);
            int bays = Math.Max(1, Mathf.RoundToInt(length / d.PostSpacing_m));
            for (int k = 0; k < bays; k++)
            {
                Vector3 a = from + along * (length * k / bays), c = from + along * (length * (k + 1) / bays);
                Vector3 middle = (a + c) * 0.5f;
                ShapeMesh m = meshFor(middle);
                m.Place(Transform3D.Identity, d.NetHeight_m);
                // The post at the bay's start (the corners' are the next side's first) in its socket, capped, stayed outside to a
                // peg: a corner's both ways, the rest every other one.
                Post(m, posts, cables, a, d, k == 0 ? new[] { outward, -along } : k % 2 == 0 ? new[] { outward } : Array.Empty<Vector3>());
                Panel(m, skirt, a + outward * 0.01f, c + outward * 0.01f, 0f, d.SkirtHeight_m, outward, true);
                // The cable the netting hangs from, sagging between the posts; one halfway up and one at the skirt hold it taut.
                float Sag(float t) => d.NetHeight_m - d.CableSag_m * 4f * t * (1f - t);
                ShapeMesh sheet = sheetFor(middle);
                sheet.Place(Transform3D.Identity, d.NetHeight_m);
                for (int s = 0; s < Sags; s++)
                {
                    float t0 = s / (float)Sags, t1 = (s + 1) / (float)Sags;
                    Vector3 p = a.Lerp(c, t0), q = a.Lerp(c, t1);
                    m.Rod(cables, p + Vector3.Up * Sag(t0), q + Vector3.Up * Sag(t1), 0.007f, 4, caps: false);
                    // The netting, one sheet seen from both sides, down from the cable.
                    float u0 = length * (k + t0) / bays, u1 = length * (k + t1) / bays;
                    Hang(sheet, net, p, q, Sag(t0), Sag(t1), outward, u0, u1);
                }

                m.Rod(cables, a + Vector3.Up * (d.NetHeight_m * 0.5f), c + Vector3.Up * (d.NetHeight_m * 0.5f), 0.005f, 4, caps: false);
                pieces++;
            }
        }

        // The banners, on the field's side of the nets, and the words of the signs outside them.
        foreach (FieldBannerDef banner in d.Banners)
        {
            var at = new Vector3(banner.At_m[0], banner.At_m[1], banner.At_m[2]);
            var turn = new Basis(Vector3.Up, Mathf.DegToRad(banner.Yaw_deg));
            Vector3 normal = turn * Vector3.Back, right = turn * Vector3.Right;
            float hw = banner.Size_m[0] * 0.5f, hh = banner.Size_m[1] * 0.5f;
            ShapeMesh m = meshFor(at);
            m.Place(Transform3D.Identity, at.Y + hh);
            Vector3 face = at + normal * BannerStandoff;
            Lettering.Write(m, material(banner.Print), banner.Text, (banner.Material is null ? at : face) + normal * PrintStandoff, turn, hw * 2f * 0.9f, hh * 2f * 0.56f);
            pieces++;
            if (banner.Material is null)
            {
                continue;
            }

            m.Box(material(banner.Material), face - normal * 0.005f, new Vector3(hw * 2f, hh * 2f, 0.01f), turn);
            // Hemmed along its top and foot, and tied to the netting at its corners and between.
            foreach (float y in new[] { -1f, 1f })
            {
                m.Box(material(banner.Material), face + Vector3.Up * (y * (hh - 0.02f)), new Vector3(hw * 2f, 0.04f, 0.016f), turn);
                int ties = Math.Max(2, Mathf.RoundToInt(hw * 2f / 1.2f));
                for (int k = 0; k <= ties; k++)
                {
                    float x = Mathf.Lerp(-hw + 0.04f, hw - 0.04f, k / (float)ties);
                    m.Rod(cables, face + right * x + Vector3.Up * (y * (hh - 0.02f)) + normal * 0.004f,
                        face - normal * BannerStandoff + right * x + Vector3.Up * (y * (hh + 0.07f)), 0.005f, 4, caps: false);
                }
            }
        }

        return pieces;
    }

    /// <summary>A post in its socket with a cap and an eye for the cable, and a stay from its top out each of <paramref name="stays"/>' ways to a peg.</summary>
    private static void Post(ShapeMesh m, int steel, int cable, Vector3 at, FieldDressingDef d, Vector3[] stays)
    {
        float h = d.NetHeight_m, r = d.PostRadius_m;
        m.Cylinder(steel, at + Vector3.Up * (h * 0.5f + 0.02f), Basis.Identity, r, h + 0.04f, 10);
        m.Cylinder(steel, at + Vector3.Up * 0.12f, Basis.Identity, r * 1.5f, 0.24f, 10);
        m.Cylinder(steel, at + Vector3.Up * (h + 0.05f), Basis.Identity, r * 1.35f, 0.04f, 10);
        foreach (Vector3 way in stays)
        {
            Vector3 peg = at + way * d.StayReach_m, top = at + Vector3.Up * (h - 0.15f);
            m.Rod(cable, top, peg + Vector3.Up * 0.12f, 0.006f, 4, caps: false);
            // The turnbuckle near its foot, and the stake.
            Vector3 low = (peg + Vector3.Up * 0.12f).Lerp(top, 0.1f);
            m.Rod(steel, low, (peg + Vector3.Up * 0.12f).Lerp(top, 0.14f), 0.014f, 6);
            m.Rod(steel, peg - Vector3.Up * 0.05f, peg + Vector3.Up * 0.16f + way * 0.04f, 0.014f, 6);
        }
    }

    /// <summary>A strip of see-through netting from the ground up to its cable, seen from both sides (its material draws both).</summary>
    private static void Hang(ShapeMesh m, int material, Vector3 a, Vector3 c, float topA, float topC, Vector3 normal, float ua, float uc)
    {
        Vector3 a1 = a + Vector3.Up * topA, c1 = c + Vector3.Up * topC;
        if ((c - a).Cross(Vector3.Up).Dot(normal) > 0f)
        {
            m.Quad(material, a, a1, c1, c, normal, new Vector2(ua, 0f), new Vector2(ua, topA), new Vector2(uc, topC), new Vector2(uc, 0f));
        }
        else
        {
            m.Quad(material, a, c, c1, a1, normal, new Vector2(ua, 0f), new Vector2(uc, 0f), new Vector2(uc, topC), new Vector2(ua, topA));
        }
    }

    /// <summary>
    /// A flat sheet from <paramref name="a"/> to <paramref name="c"/> along the ground, <paramref name="y0"/> to
    /// <paramref name="y1"/> up, facing <paramref name="normal"/>, and the other way too if <paramref name="twoFaced"/>.
    /// </summary>
    private static void Panel(ShapeMesh m, int material, Vector3 a, Vector3 c, float y0, float y1, Vector3 normal, bool twoFaced)
    {
        if (y1 - y0 < 0.001f)
        {
            return;
        }

        Vector3 p0 = a + Vector3.Up * y0, p1 = c + Vector3.Up * y0, p2 = c + Vector3.Up * y1, p3 = a + Vector3.Up * y1;
        float u = a.DistanceTo(c);
        // Clockwise seen from the side the normal points to: a, its top, c's top, c.
        bool towards = (c - a).Cross(Vector3.Up).Dot(normal) > 0f;
        if (towards)
        {
            m.Quad(material, p0, p3, p2, p1, normal, new Vector2(0f, y0), new Vector2(0f, y1), new Vector2(u, y1), new Vector2(u, y0));
        }
        else
        {
            m.Quad(material, p0, p1, p2, p3, normal, new Vector2(0f, y0), new Vector2(u, y0), new Vector2(u, y1), new Vector2(0f, y1));
        }

        if (twoFaced)
        {
            Panel(m, material, a - normal * 0.002f, c - normal * 0.002f, y0, y1, -normal, false);
        }
    }
}
