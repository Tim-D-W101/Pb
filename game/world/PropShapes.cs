using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// Detail models for props built in code (kit/props.jsonc "shape"), from each prop's own colliders
/// and the kit's materials: pallets made of boards, crates with battens, stacked tyres, ribbed
/// drums, sandbag walls, a burnt-out car, the water tower and so on. They're presentation only: the
/// colliders stay what paint and walking hit, so every shape keeps inside its colliders, give or
/// take a handle or a lip. A generated model (the prop's "model") is drawn instead when it loads;
/// with neither, the colliders are drawn as greybox. Each prop is varied by a seed from where it
/// stands, so two pallet stacks never look the same but a level always looks the same.
/// </summary>
public static partial class PropShapes
{
    private static readonly Dictionary<string, Action<Ctx>> Recipes = new(StringComparer.Ordinal)
    {
        ["pallets"] = Pallets,
        ["crate"] = Crate,
        ["tyres"] = Tyres,
        ["drum"] = Drum,
        ["sandbags"] = Sandbags,
        ["barrier"] = Barrier,
        ["desk"] = Desk,
        ["table_on_edge"] = TableOnEdge,
        ["filing_cabinet"] = FilingCabinet,
        ["racking"] = Racking,
        ["rubble"] = Rubble,
        ["scrap"] = Scrap,
        ["car_wreck"] = CarWreck,
        ["water_tower"] = WaterTower,
        ["cable_reel"] = CableReel,
        ["generator"] = Generator,
        ["pump"] = Pump,
        ["skip"] = Skip,
        ["forklift"] = Forklift,
        ["roller_door"] = RollerDoor,
        ["container"] = Container,
        ["box_van"] = BoxVan,
        ["open_wagon"] = OpenWagon,
        ["flat_wagon"] = FlatWagon,
        ["tank_wagon"] = TankWagon,
        ["shunter"] = Shunter,
        ["buffer_stop"] = BufferStop,
        ["sleeper_stack"] = SleeperStack,
        ["rail_stack"] = RailStack,
        ["lorry_trailer"] = LorryTrailer,
        ["pallet_racking"] = PalletRacking,
        ["roll_cage"] = RollCage,
        ["compressor"] = Compressor,
        ["ammonia_tank"] = AmmoniaTank,
        ["lorry_cab"] = LorryCab,
        ["hospital_bed"] = HospitalBed,
        ["curtain_screen"] = CurtainScreen,
        ["locker_bank"] = LockerBank,
        ["medical_trolley"] = MedicalTrolley,
        ["wheelchair"] = Wheelchair,
        ["bench"] = Bench,
        ["operating_table"] = OperatingTable,
        ["ambulance_wreck"] = AmbulanceWreck,
        ["fountain"] = Fountain,
        ["boiler"] = Boiler,
        ["chimney"] = Chimney,
        ["inflatable"] = Inflatable,
        ["inflatable_rolls"] = InflatableRolls,
        ["gazebo"] = Gazebo,
        ["feather_flag"] = FeatherFlag,
        ["floodlight_mast"] = FloodlightMast,
        ["scoreboard"] = Scoreboard,
        ["trestle_table"] = TrestleTable,
        ["clubhouse"] = Clubhouse,
        ["club_van"] = ClubVan,
        ["hedge_row"] = HedgeRow,
    };

    public static IEnumerable<string> Kinds => Recipes.Keys;

    public static bool Has(string kind) => Recipes.ContainsKey(kind);

    /// <summary>
    /// Adds the shape <paramref name="kind"/> for a prop of <paramref name="type"/> to <paramref name="mesh"/>,
    /// which is already placed at the prop. <paramref name="material"/> gives a kit material's index by id
    /// (−1 if the kit has none), for parts that aren't the colliders' own material.
    /// </summary>
    public static void Build(string kind, ShapeMesh mesh, PropType type, int seed, Func<string, int> material) =>
        Recipes[kind](new Ctx(mesh, type, seed, material));

    // ---------------------------------------------------------------- wood

    /// <summary>
    /// A stack of block pallets filling the collider, each a little askew; now and then a board is missing. One stack in five is
    /// a pool's painted pallets.
    /// </summary>
    private static void Pallets(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f;
        int count = Math.Max(1, (int)MathF.Round(size.Y / 0.144f));
        float step = size.Y / count;
        int wood = c.Pick((0.8f, c.Default), (0.12f, c.Mat("planks_green")), (0.08f, c.Mat("planks_red")));
        for (int i = 0; i < count; i++)
        {
            var offset = new Vector3(center.X + c.R(-0.025f, 0.025f), baseY + i * step, center.Z + c.R(-0.025f, 0.025f));
            Pallet(c, wood, size.X - 0.05f, size.Z - 0.05f, step / 0.144f, offset, new Basis(Vector3.Up, c.R(-0.035f, 0.035f)), i == count - 1);
        }
    }

    /// <summary>
    /// One pallet, lengthwise along X: three bottom boards, nine blocks, three stringer boards and
    /// seven deck boards across them, 0.144 m tall times <paramref name="scale"/>. Less light gets in between its decks, and
    /// onto the deck of one with another <paramref name="top"/> of it.
    /// </summary>
    private static void Pallet(Ctx c, int wood, float length, float width, float scale, Vector3 at, Basis turn, bool top)
    {
        float t = 0.022f * scale, block = 0.078f * scale;
        float zs = width * 0.5f - 0.05f, xs = length * 0.5f - 0.05f;
        Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);

        for (int r = -1; r <= 1; r++)
        {
            c.M.Light(r == 0 ? 0.35f : 0.8f);
            Slat(c, wood, P(0f, t * 0.5f, r * zs), new Vector3(length, t, 0.1f), turn);
            Slat(c, wood, P(0f, t * 1.5f + block, r * zs), new Vector3(length, t, 0.1f), turn);
            for (int k = -1; k <= 1; k++)
            {
                c.M.Light(r == 0 && k == 0 ? 0.2f : 0.65f);
                Slat(c, wood, P(k * xs, t + block * 0.5f, r * zs), new Vector3(0.1f, block, 0.12f), turn);
            }
        }

        c.M.Light(top ? 1f : 0.7f);
        Basis across = turn * new Basis(Vector3.Up, Mathf.Pi / 2f);
        for (int i = 0; i < 7; i++)
        {
            if (c.Chance(0.05f))
            {
                continue;
            }

            float x = Mathf.Lerp(-length * 0.5f + 0.07f, length * 0.5f - 0.07f, i / 6f);
            Vector3 middle = P(x, t * 2.5f + block, 0f);
            var size = new Vector3(width, t, c.R(0.09f, 0.14f));
            if (top)
            {
                Board(c, wood, middle, size, across);
            }
            else
            {
                Slat(c, wood, middle, size, across);
            }
        }

        c.M.Light(1f);
    }

    /// <summary>
    /// A crate of planks with battens round the edge of each side and the lid, and a diagonal brace; close up, iron straps
    /// round its corners, nail heads and a packing note.
    /// </summary>
    private static void Crate(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        const float t = 0.025f, w = 0.09f;
        int wood = c.Default, iron = c.Mat("cast_iron"), card = c.Mat("enamel_white"), ink = c.Mat("plastic_black");
        // The panels lie behind the battens, a little in their shade.
        c.M.Light(0.82f);
        c.M.Box(wood, center, size - new Vector3(2f * t, 2f * t, 2f * t));
        c.M.Light(1f);
        int noted = c.Rng.Next(4);

        void Side(int index, Vector3 normal, Vector3 right, Vector3 up)
        {
            float halfN = Mathf.Abs(normal.Dot(size)) * 0.5f;
            float halfW = Mathf.Abs(right.Dot(size)) * 0.5f;
            float halfH = Mathf.Abs(up.Dot(size)) * 0.5f;
            Vector3 o = center + normal * (halfN - t * 0.5f);

            void Batten(Vector3 from, Vector3 to)
            {
                Vector3 along = (to - from).Normalized();
                Board(c, wood, (from + to) * 0.5f, new Vector3((to - from).Length(), t, w), new Basis(along, normal, along.Cross(normal)));
            }

            float hh = halfH - w * 0.5f, hw = halfW - w * 0.5f;
            Batten(o - right * halfW + up * hh, o + right * halfW + up * hh);
            Batten(o - right * halfW - up * hh, o + right * halfW - up * hh);
            Batten(o - right * hw - up * (halfH - w), o - right * hw + up * (halfH - w));
            Batten(o + right * hw - up * (halfH - w), o + right * hw + up * (halfH - w));
            float flip = c.Chance(0.5f) ? 1f : -1f;
            Batten(o - right * flip * (halfW - w) - up * (halfH - w), o + right * flip * (halfW - w) + up * (halfH - w));
            if (!c.M.Fine)
            {
                return;
            }

            var face = new Basis(right, up, normal);
            Vector3 skin = center + normal * (halfN + 0.001f);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sy in new[] { -1f, 1f })
                {
                    // A strap round each corner, two nails in it.
                    Vector3 at = skin + right * (sx * (halfW - 0.075f)) + up * (sy * hh);
                    c.M.Box(iron, at, new Vector3(0.15f, 0.035f, 0.004f), face);
                    foreach (float n in new[] { -0.03f, 0.04f })
                    {
                        c.M.Box(iron, at + right * (sx * n), new Vector3(0.012f, 0.012f, 0.01f), face);
                    }
                }
            }

            if (index == noted)
            {
                // The packing note: a card pinned to the panel, a few lines of print too small to read.
                Vector3 at = center + normal * (halfN - t + 0.003f) + right * (-flip * halfW * 0.38f) + up * (halfH * 0.36f);
                c.M.Sticker(card, at, 0.17f, 0.12f, face);
                for (int line = 0; line < 4; line++)
                {
                    float wide = line == 0 ? 0.13f : c.R(0.06f, 0.13f);
                    c.M.Sticker(ink, at + up * (0.038f - line * 0.024f) + right * (wide * 0.5f - 0.068f) + normal * 0.0015f, wide, line == 0 ? 0.013f : 0.006f, face);
                }
            }
        }

        Side(0, Vector3.Forward, Vector3.Left, Vector3.Up);
        Side(1, Vector3.Back, Vector3.Right, Vector3.Up);
        Side(2, Vector3.Left, Vector3.Back, Vector3.Up);
        Side(3, Vector3.Right, Vector3.Forward, Vector3.Up);
        Side(4, Vector3.Up, Vector3.Right, Vector3.Forward);
    }

    /// <summary>
    /// A wooden cable drum on its rim, in the collider's frame (+Y along the axle): two flanges nailed up from planks, wound
    /// nearly full of old cable (paint breaks on the drum's outline, so there's something there to break on), and bolts
    /// through the flanges round an iron hub.
    /// </summary>
    private static void CableReel(Ctx c)
    {
        float r = c.Radius(), h = c.Height();
        Vector3 center = c.Center();
        Basis rot = c.Rot();
        int wood = c.Default, steel = c.Mat("steel_rust"), cable = c.Mat("rubber_plain");
        const float ft = 0.05f, plank = 0.2f;
        // Outline in (rot.Z, rot.X), extruded along the axle, so the planks run straight across the face, one on each plank of
        // the photo (wood_planks has four to its 0.8 m).
        var flangeBasis = new Basis(rot.Z, rot.X, rot.Y);
        var outline = new List<Vector2>();
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 fc = center + rot.Y * (s * (h * 0.5f - ft * 0.5f));
            if (c.M.Fine)
            {
                for (float low = -MathF.Ceiling(r / plank) * plank; low < r; low += plank)
                {
                    float y0 = MathF.Max(low + 0.003f, -r * 0.995f), y1 = MathF.Min(low + plank - 0.003f, r * 0.995f);
                    if (y1 - y0 < 0.03f)
                    {
                        continue;
                    }

                    outline.Clear();
                    float a0 = MathF.Asin(y0 / r), a1 = MathF.Asin(y1 / r);
                    Arc(outline, Vector2.Zero, r, a0, a1, 4);
                    Arc(outline, Vector2.Zero, r, Mathf.Pi - a1, Mathf.Pi - a0, 4);
                    c.M.Extrude(wood, fc + rot.Y * c.R(-0.002f, 0.002f), flangeBasis, outline, ft);
                }

                // Two battens nailed across the planks inside, seen through the gaps.
                c.M.Light(0.3f);
                c.M.Cylinder(wood, fc - rot.Y * (s * ft * 0.5f), rot, r * 0.95f, 0.012f, 24);
                c.M.Light(1f);
            }
            else
            {
                c.M.Extrude(wood, fc, flangeBasis, Circle(r, 22), ft);
            }

            c.M.Cylinder(steel, fc + rot.Y * (s * ft * 0.5f), rot, 0.085f, 0.014f, 14);
            c.M.Cylinder(cable, fc + rot.Y * (s * (ft * 0.5f + 0.004f)), rot, 0.04f, 0.014f, 12);
            for (int b = 0; b < 6; b++)
            {
                float a = b * Mathf.Tau / 6f + 0.3f;
                Vector3 radial = rot.X * Mathf.Cos(a) + rot.Z * Mathf.Sin(a);
                c.M.Cylinder(steel, fc + radial * (r * 0.62f), rot, 0.018f, ft + 0.035f, 6);
            }
        }

        // The cable, turn beside turn, between the flanges.
        float wound = r * c.R(0.84f, 0.93f), inside = h - 2f * ft;
        c.M.Light(0.8f);
        if (c.M.Fine)
        {
            int turns = Math.Max(4, (int)(inside / 0.062f));
            float half = inside / turns * 0.5f;
            var profile = new List<Vector2>();
            for (int i = 0; i < turns; i++)
            {
                float y = -inside * 0.5f + half * (2 * i + 1), sag = c.R(0f, 0.008f);
                profile.Add(new Vector2(wound - half, y - half));
                profile.Add(new Vector2(wound - half * 0.12f - sag, y - half * 0.42f));
                profile.Add(new Vector2(wound - half * 0.12f - sag, y + half * 0.42f));
            }

            profile.Add(new Vector2(wound - half, inside * 0.5f));
            c.M.Lathe(cable, center, rot, profile, 22);
        }
        else
        {
            c.M.Cylinder(cable, center, rot, wound, inside, 18, caps: false);
        }

        c.M.Light(1f);
    }

    // ---------------------------------------------------------------- stacks and walls

    /// <summary>Old tyres lying flat on each other, each a little off centre and tilted.</summary>
    private static void Tyres(Ctx c)
    {
        float radius = c.Radius(), height = c.Height();
        Vector3 center = c.Center();
        float baseY = center.Y - height * 0.5f;
        int count = Math.Max(1, (int)MathF.Round(height / 0.21f));
        float w = height / count;
        for (int i = 0; i < count; i++)
        {
            float outer = radius - c.R(0f, 0.04f);
            var at = new Vector3(center.X + c.R(-0.03f, 0.03f), baseY + w * (i + 0.5f), center.Z + c.R(-0.03f, 0.03f));
            Basis tilt = new Basis(Vector3.Right, c.R(-0.03f, 0.03f)) * new Basis(Vector3.Forward, c.R(-0.03f, 0.03f)) * new Basis(Vector3.Up, c.R(0f, Mathf.Tau));
            c.M.Lathe(c.Default, at, tilt, TyreProfile(outer, outer * 0.56f, w * 0.97f), 18);
        }
    }

    /// <summary>
    /// A tyre's cross-section as a closed loop in (radius, height), walked counter-clockwise so the
    /// lathe's surface faces out: up the tread, over the shoulder, in along the sidewall, round the
    /// bead, down the bore and back out underneath.
    /// </summary>
    private static List<Vector2> TyreProfile(float outer, float inner, float width)
    {
        float hw = width * 0.5f, rs = MathF.Min(0.05f, hw * 0.6f);
        const float rb = 0.015f;
        var p = new List<Vector2> { new(outer, -hw + rs) };
        Arc(p, new Vector2(outer - rs, hw - rs), rs, 0f, Mathf.Pi / 2f, 3);
        Arc(p, new Vector2(inner + rb, hw - rb), rb, Mathf.Pi / 2f, Mathf.Pi, 2);
        Arc(p, new Vector2(inner + rb, -hw + rb), rb, Mathf.Pi, 1.5f * Mathf.Pi, 2);
        Arc(p, new Vector2(outer - rs, -hw + rs), rs, 1.5f * Mathf.Pi, Mathf.Tau, 3);
        return p;
    }

    /// <summary>A steel drum with rolling hoops, a rim round its lid and two bungs; in the collider's frame, so a tipped one lies down.</summary>
    private static void Drum(Ctx c)
    {
        float r = c.Radius(), h = c.Height(), hh = h * 0.5f;
        Vector3 center = c.Center();
        Basis rot = c.Rot();
        var p = new List<Vector2> { new(0f, -hh), new(r - 0.012f, -hh), new(r, -hh + 0.012f) };
        foreach (float f in new[] { 1f / 3f, 2f / 3f })
        {
            float y = -hh + h * f;
            p.Add(new Vector2(r, y - 0.022f));
            p.Add(new Vector2(r + 0.009f, y - 0.008f));
            p.Add(new Vector2(r + 0.009f, y + 0.008f));
            p.Add(new Vector2(r, y + 0.022f));
        }

        p.Add(new Vector2(r, hh - 0.012f));
        p.Add(new Vector2(r + 0.004f, hh));
        p.Add(new Vector2(r - 0.014f, hh));
        p.Add(new Vector2(r - 0.018f, hh - 0.014f));
        p.Add(new Vector2(0f, hh - 0.014f));
        c.M.Lathe(c.Default, center, rot, p, 22);
        c.M.Cylinder(c.Default, center + rot * new Vector3(r * 0.55f, hh - 0.008f, 0f), rot, 0.032f, 0.014f, 8);
        c.M.Cylinder(c.Default, center + rot * new Vector3(-r * 0.6f, hh - 0.009f, 0.05f), rot, 0.022f, 0.012f, 8);
    }

    /// <summary>
    /// A sandbag wall: courses of bags two rows deep; every other course is shifted half a bag, with
    /// a bag laid across both rows at each end to close the bond.
    /// </summary>
    private static void Sandbags(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f;
        int courses = Math.Max(1, (int)MathF.Round(size.Y / 0.155f));
        float ch = size.Y / courses;
        int perRow = Math.Max(1, (int)MathF.Round(size.X / 0.6f));
        float bagL = size.X / perRow, bagW = size.Z * 0.5f;
        for (int k = 0; k < courses; k++)
        {
            float y = baseY + ch * (k + 0.5f);
            bool shifted = k % 2 == 1 && perRow > 1;
            for (int row = 0; row < 2; row++)
            {
                float z = center.Z + (row - 0.5f) * bagW;
                int n = shifted ? perRow - 1 : perRow;
                for (int i = 0; i < n; i++)
                {
                    float x = center.X - size.X * 0.5f + bagL * (i + (shifted ? 1f : 0.5f));
                    Bag(c, new Vector3(x, y, z), new Vector3(bagL * 0.98f, ch * 1.12f, bagW * 0.97f), 0f);
                }
            }

            if (shifted)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Bag(c, new Vector3(center.X + side * (size.X * 0.5f - bagL * 0.25f), y, center.Z),
                        new Vector3(size.Z * 0.97f, ch * 1.12f, bagL * 0.48f), Mathf.Pi / 2f);
                }
            }
        }
    }

    private static void Bag(Ctx c, Vector3 at, Vector3 size, float yaw)
    {
        Basis turn = new Basis(Vector3.Up, yaw + c.R(-0.06f, 0.06f)) * new Basis(Vector3.Right, c.R(-0.04f, 0.04f)) * new Basis(Vector3.Forward, c.R(-0.05f, 0.05f));
        var jitter = new Vector3(c.R(-0.015f, 0.015f), c.R(-0.006f, 0.006f), c.R(-0.015f, 0.015f));
        c.M.Pillow(c.Default, at + jitter, size * c.R(0.95f, 1.02f), turn, 3.2f, 5, 9);
    }

    /// <summary>A precast safety barrier: a foot, the steep toe slope, a near-vertical face and a narrow top, with two lifting loops.</summary>
    private static void Barrier(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f;
        float sx = size.Z / 0.6f, sy = size.Y / 0.82f;
        var outline = new List<Vector2>();
        foreach ((float x, float y) in new[] { (-0.3f, 0f), (0.3f, 0f), (0.3f, 0.075f), (0.205f, 0.33f), (0.09f, 0.8f), (0.075f, 0.82f), (-0.075f, 0.82f), (-0.09f, 0.8f), (-0.205f, 0.33f), (-0.3f, 0.075f) })
        {
            outline.Add(new Vector2(x * sx, y * sy));
        }

        // Outline across the barrier (Z, up), extruded along its length (X).
        var basis = new Basis(Vector3.Back, Vector3.Up, Vector3.Left);
        c.M.Extrude(c.Default, new Vector3(center.X, baseY, center.Z), basis, outline, size.X - 0.01f);
        int steel = c.Mat("steel_rust");
        foreach (float s in new[] { -0.3f, 0.3f })
        {
            Ring(c, steel, new Vector3(center.X + s * size.X, baseY + size.Y, center.Z), Vector3.Right, Vector3.Up, 0.05f, 0.009f, 0f, Mathf.Pi, 8, 5);
        }
    }

    // ---------------------------------------------------------------- office

    /// <summary>
    /// A steel office desk: a top with an edging strip, a drawer pedestal on the right, a side panel on the left and a modesty
    /// panel at the front.
    /// </summary>
    private static void Desk(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f;
        int steel = c.Mat("steel_painted"), wood = c.Default, chrome = c.Mat("steel_galvanised");
        float hx = size.X * 0.5f, hz = size.Z * 0.5f;
        c.M.Bevelled(wood, new Vector3(center.X, baseY + size.Y - 0.016f, center.Z), new Vector3(size.X, 0.032f, size.Z), 0.005f, 0.6f);

        float pw = 0.42f, ph = size.Y - 0.032f;
        var pc = new Vector3(center.X + hx - pw * 0.5f - 0.01f, baseY + ph * 0.5f, center.Z);
        c.M.Bevelled(steel, pc + Vector3.Up * 0.025f, new Vector3(pw, ph - 0.05f, size.Z - 0.04f), 0.006f, 0.6f);
        c.M.Light(0.3f);
        c.M.Box(steel, pc - Vector3.Up * (ph * 0.5f - 0.025f), new Vector3(pw - 0.05f, 0.05f, size.Z - 0.1f));
        c.M.Light(1f);
        float dh = (ph - 0.09f) / 3f;
        for (int i = 0; i < 3; i++)
        {
            var front = new Vector3(pc.X, baseY + 0.07f + dh * (i + 0.5f), center.Z + hz - 0.012f);
            c.M.Bevelled(steel, front, new Vector3(pw - 0.04f, dh - 0.012f, 0.018f), 0.004f, 0.6f);
            Handle(c, chrome, front + new Vector3(0f, dh * 0.2f, 0.009f), Vector3.Right, Vector3.Back, 0.12f, 0.02f);
        }

        c.M.Bevelled(steel, new Vector3(center.X - hx + 0.025f, baseY + ph * 0.5f, center.Z), new Vector3(0.03f, ph, size.Z - 0.04f), 0.004f, 0.6f);
        c.M.Box(steel, new Vector3(center.X - pw * 0.5f, baseY + ph - 0.24f, center.Z - hz + 0.04f), new Vector3(size.X - pw - 0.08f, 0.42f, 0.015f));

        // Left on top, each now and then: papers, a keyboard at the front (+Z, the sitting side), a phone at
        // the back right, a mug at the back left and a box file at the front left. All low, so nothing on a
        // desk looks like cover the desk isn't.
        float top = baseY + size.Y;
        int white = c.Mat("enamel_white"), black = c.Mat("plastic_black"), red = c.Mat("steel_red");
        Basis Turn(float most) => new(Vector3.Up, c.R(-most, most));
        Vector3 On(float x, float z, float y) => new(center.X + x, top + y, center.Z + z);
        int papers = (int)c.R(0f, 3.99f);
        for (int i = 0; i < papers; i++)
        {
            float thick = c.R(0.004f, 0.03f);
            c.M.Box(white, On(c.R(-hx + 0.18f, hx - 0.18f), c.R(-hz + 0.17f, hz - 0.17f), thick * 0.5f), new Vector3(0.21f, thick, 0.297f), Turn(0.6f));
        }

        if (c.R(0f, 1f) < 0.55f)
        {
            Basis turn = Turn(0.15f);
            Vector3 at = On(c.R(-0.15f, 0.15f), hz - 0.13f, 0.01f);
            c.M.Box(black, at, new Vector3(0.45f, 0.02f, 0.15f), turn);
            for (int row = 0; row < 4 && c.M.Fine; row++)
            {
                c.M.Bevelled(black, at + turn * new Vector3(0f, 0.013f, -0.048f + row * 0.032f), new Vector3(0.42f, 0.008f, 0.026f), turn, 0.003f, 0f);
            }
        }

        if (c.R(0f, 1f) < 0.35f)
        {
            Basis turn = Turn(0.4f);
            Vector3 at = On(hx - 0.2f, -hz + 0.18f, 0f);
            c.M.Bevelled(red, at + Vector3.Up * 0.03f, new Vector3(0.2f, 0.06f, 0.18f), turn, 0.015f, 0f);
            c.M.Bevelled(red, at + Vector3.Up * 0.07f + turn * new Vector3(0f, 0f, -0.04f), new Vector3(0.21f, 0.03f, 0.05f), turn, 0.012f, 0f);
        }

        if (c.R(0f, 1f) < 0.4f)
        {
            c.M.Cylinder(white, On(-hx + c.R(0.1f, 0.3f), -hz + c.R(0.08f, 0.2f), 0.0475f), Basis.Identity, 0.04f, 0.095f, 10);
        }

        if (c.R(0f, 1f) < 0.35f)
        {
            c.M.Box(red, On(-hx + 0.22f, hz - 0.2f, 0.035f), new Vector3(0.32f, 0.07f, 0.28f), Turn(0.3f));
        }
    }

    /// <summary>A big table tipped on its edge as a barricade: the top faces the front (−Z), its legs stick out behind.</summary>
    private static void TableOnEdge(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f;
        int wood = c.Default, steel = c.Mat("steel_painted");
        const float t = 0.04f;
        float back = center.Z - size.Z * 0.5f + t;
        Board(c, wood, new Vector3(center.X, center.Y, back - t * 0.5f), new Vector3(size.X, size.Y, t), Basis.Identity);
        // The apron under the top, then the legs, now pointing back.
        float inset = 0.09f;
        float x0 = center.X - size.X * 0.5f + inset, x1 = center.X + size.X * 0.5f - inset;
        float y0 = baseY + inset, y1 = baseY + size.Y - inset;
        float apron = back + 0.05f;
        c.M.Bar(steel, new Vector3(x0, y0, apron), new Vector3(x1, y0, apron), 0.03f, 0.1f);
        c.M.Bar(steel, new Vector3(x0, y1, apron), new Vector3(x1, y1, apron), 0.03f, 0.1f);
        c.M.Bar(steel, new Vector3(x0, y0, apron), new Vector3(x0, y1, apron), 0.03f, 0.1f);
        c.M.Bar(steel, new Vector3(x1, y0, apron), new Vector3(x1, y1, apron), 0.03f, 0.1f);
        float leg = c.R(0.38f, 0.5f);
        foreach (float x in new[] { x0, x1 })
        {
            foreach (float y in new[] { y0, y1 })
            {
                c.M.Bar(steel, new Vector3(x, y, back), new Vector3(x, y, back + leg), 0.045f, 0.045f);
            }
        }
    }

    /// <summary>
    /// A four-drawer steel filing cabinet, drawers to the front (−Z), in one of the office's few paints: cup handles, label
    /// holders, a lock; one drawer is often left open.
    /// </summary>
    private static void FilingCabinet(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f, hz = size.Z * 0.5f;
        int steel = c.Pick((0.5f, c.Default), (0.3f, c.Mat("steel_blue")), (0.2f, c.Mat("steel_white")));
        int chrome = c.Mat("steel_galvanised"), card = c.Mat("enamel_white");
        const float front = 0.022f;
        // The carcass, its front a dark slot round each drawer.
        c.M.Bevelled(steel, new Vector3(center.X, center.Y, center.Z + front * 0.5f), new Vector3(size.X, size.Y, size.Z - front), 0.008f, 0.75f);
        c.M.Light(0.25f);
        c.M.Box(steel, new Vector3(center.X, center.Y + 0.005f, center.Z - hz + front - 0.001f), new Vector3(size.X - 0.02f, size.Y - 0.05f, 0.004f));
        c.M.Light(1f);
        const int drawers = 4;
        float dh = (size.Y - 0.08f) / drawers;
        int open = c.Chance(0.6f) ? c.Rng.Next(drawers) : -1;
        for (int i = 0; i < drawers; i++)
        {
            float y = baseY + 0.05f + dh * (i + 0.5f);
            float pulled = i == open ? c.R(0.06f, 0.22f) : 0f;
            float fz = center.Z - hz + 0.01f - pulled;
            if (pulled > 0f)
            {
                c.M.Light(0.55f);
                c.M.Box(steel, new Vector3(center.X, y - 0.01f, fz + pulled * 0.5f + 0.01f), new Vector3(size.X - 0.06f, dh - 0.05f, pulled + 0.02f));
                c.M.Light(1f);
            }

            c.M.Bevelled(steel, new Vector3(center.X, y, fz), new Vector3(size.X - 0.03f, dh - 0.014f, 0.02f), Basis.Identity, 0.005f, 0.75f, OwnPatch(c));
            Handle(c, chrome, new Vector3(center.X, y + dh * 0.12f, fz - 0.01f), Vector3.Right, Vector3.Forward, 0.13f, 0.026f);
            c.M.Box(chrome, new Vector3(center.X, y + dh * 0.31f, fz - 0.012f), new Vector3(0.09f, 0.042f, 0.004f));
            c.M.Sticker(card, new Vector3(center.X, y + dh * 0.31f, fz - 0.0155f), 0.074f, 0.028f, ShapeMesh.Facing(Vector3.Forward));
        }

        c.M.Cylinder(chrome, new Vector3(center.X + size.X * 0.5f - 0.05f, baseY + size.Y - 0.035f, center.Z - hz + front), new Basis(Vector3.Right, Mathf.Pi / 2f), 0.011f, 0.02f, 8);
    }

    // ---------------------------------------------------------------- warehouse

    /// <summary>
    /// A bay of shelving: two laced upright frames with their rows of slots, three beam levels with timber decks, and whatever
    /// was left on them: cartons, sacks, paint tins.
    /// </summary>
    private static void Racking(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f, height = size.Y;
        int posts = c.Default, beams = c.Mat("steel_yellow"), wood = c.Mat("wood_planks"), card = c.Mat("cardboard");
        int sacks = c.Mat("sandbag"), tins = c.Mat("steel_galvanised"), dark = c.Mat("plastic_black");
        float hx = size.X * 0.5f - 0.05f, hz = size.Z * 0.5f - 0.04f;
        foreach (float sx in new[] { -1f, 1f })
        {
            float x = center.X + sx * hx;
            foreach (float sz in new[] { -1f, 1f })
            {
                c.M.Bevelled(posts, new Vector3(x, baseY + height * 0.5f, center.Z + sz * hz), new Vector3(0.08f, height, 0.07f), 0.008f, 0.8f);
                c.M.Box(posts, new Vector3(x, baseY + 0.006f, center.Z + sz * (hz - 0.01f)), new Vector3(0.1f, 0.012f, 0.1f));
                for (float y = 0.1f; y < height - 0.05f && c.M.Fine; y += 0.1f)
                {
                    c.M.Sticker(dark, new Vector3(x, baseY + y, center.Z + sz * (hz + 0.0365f)), 0.016f, 0.04f, ShapeMesh.Facing(Vector3.Back * sz));
                }
            }

            const int bays = 4;
            for (int b = 0; b <= bays; b++)
            {
                float y = baseY + 0.12f + (height - 0.24f) * b / bays;
                c.M.Bar(posts, new Vector3(x, y, center.Z - hz), new Vector3(x, y, center.Z + hz), 0.03f, 0.03f);
                if (b < bays)
                {
                    float y2 = baseY + 0.12f + (height - 0.24f) * (b + 1) / bays;
                    float from = b % 2 == 0 ? -hz : hz;
                    c.M.Bar(posts, new Vector3(x, y, center.Z + from), new Vector3(x, y2, center.Z - from), 0.025f, 0.025f);
                }
            }
        }

        foreach (float level in new[] { 0.12f, 0.95f, 1.8f })
        {
            float y = baseY + level * height / 2.5f;
            foreach (float sz in new[] { -1f, 1f })
            {
                c.M.Bevelled(beams, new Vector3(center.X, y, center.Z + sz * hz), new Vector3(2f * hx - 0.08f, 0.1f, 0.05f), 0.008f, 0.8f);
            }

            const int boards = 5;
            for (int k = 0; k < boards; k++)
            {
                float z = center.Z + (2f * hz) * ((k + 0.5f) / boards - 0.5f);
                Slat(c, wood, new Vector3(center.X, y + 0.06f, z), new Vector3(2f * hx - 0.1f, 0.022f, 2f * hz / boards - 0.008f), Basis.Identity);
            }

            float x = center.X - hx + 0.12f;
            float room = baseY + height - (y + 0.07f) - 0.04f;
            while (true)
            {
                float w = c.R(0.3f, 0.7f);
                if (x + w > center.X + hx - 0.1f)
                {
                    break;
                }

                if (c.Chance(0.75f))
                {
                    float h = MathF.Min(c.R(0.2f, 0.6f), room);
                    float d = c.R(0.4f, 2f * hz - 0.06f);
                    var foot = new Vector3(x + w * 0.5f, y + 0.07f, center.Z + c.R(-0.05f, 0.05f));
                    switch (c.Rng.Next(4))
                    {
                        case 0:
                            c.M.Pillow(sacks, foot + Vector3.Up * (h * 0.3f), new Vector3(w, h * 0.6f, d), new Basis(Vector3.Up, c.R(-0.2f, 0.2f)), 2.8f, 6, 12);
                            break;
                        case 1:
                            // Paint tins in twos, stacked two high where there's room.
                            for (int k = 0; k < 4; k++)
                            {
                                float r = MathF.Min(w * 0.24f, 0.11f);
                                float tall = r * 2.2f;
                                Vector3 at = foot + new Vector3((k % 2 - 0.5f) * r * 2.15f, tall * (0.5f + k / 2 * (room > 2.2f * tall ? 1f : 0f)), k / 2 * (room > 2.2f * tall ? 0f : r * 2.2f));
                                c.M.Cylinder(k % 3 == 0 ? beams : posts, at, Basis.Identity, r, tall - 0.012f, 14);
                                c.M.Cylinder(tins, at + Vector3.Up * (tall * 0.5f - 0.008f), Basis.Identity, r * 1.03f, 0.012f, 14);
                            }

                            break;
                        default:
                            Carton(c, card, foot + Vector3.Up * (h * 0.5f), new Vector3(w, h, d), c.R(-0.1f, 0.1f));
                            break;
                    }
                }

                x += w + c.R(0.03f, 0.2f);
            }
        }
    }

    /// <summary>
    /// An old forklift facing −Z: chassis, rounded counterweight, seat under an overhead guard, the
    /// mast in the mast collider with the forks lowered in front, and four solid tyres.
    /// </summary>
    private static void Forklift(Ctx c)
    {
        int yellow = c.Default, dark = c.Mat("steel_painted"), rubber = c.Mat("tyre_rubber"), rust = c.Mat("steel_rust");
        Vector3 bodySize = c.Size(0), body = c.Center(0);
        float baseY = body.Y - bodySize.Y * 0.5f;
        float zFront = body.Z - bodySize.Z * 0.5f, zBack = body.Z + bodySize.Z * 0.5f;
        float hx = bodySize.X * 0.5f;

        // Chassis and counterweight.
        c.M.Box(yellow, new Vector3(body.X, baseY + 0.42f, body.Z - 0.1f), new Vector3(bodySize.X - 0.14f, 0.5f, bodySize.Z - 0.6f));
        c.M.Pillow(yellow, new Vector3(body.X, baseY + 0.62f, zBack - 0.3f), new Vector3(bodySize.X - 0.04f, 0.78f, 0.58f), Basis.Identity, 6f, 6, 14);
        // Engine cover with the seat on it, and the dash with its steering wheel.
        c.M.Box(yellow, new Vector3(body.X, baseY + 0.78f, body.Z + 0.35f), new Vector3(bodySize.X - 0.3f, 0.22f, 0.8f));
        c.M.Pillow(rubber, new Vector3(body.X, baseY + 0.95f, body.Z + 0.42f), new Vector3(0.5f, 0.12f, 0.45f), Basis.Identity, 4f, 4, 10);
        c.M.Pillow(rubber, new Vector3(body.X, baseY + 1.18f, body.Z + 0.66f), new Vector3(0.5f, 0.42f, 0.1f), new Basis(Vector3.Right, -0.2f), 4f, 4, 10);
        c.M.Box(yellow, new Vector3(body.X, baseY + 0.86f, zFront + 0.35f), new Vector3(bodySize.X - 0.2f, 0.3f, 0.3f));
        c.M.Rod(dark, new Vector3(body.X, baseY + 0.95f, zFront + 0.42f), new Vector3(body.X, baseY + 1.2f, zFront + 0.62f), 0.025f);
        Ring(c, rubber, new Vector3(body.X, baseY + 1.21f, zFront + 0.63f), Vector3.Right, (Vector3.Up * 0.62f + Vector3.Back * 0.78f).Normalized(), 0.17f, 0.014f, 0f, Mathf.Tau, 16, 5);

        // Overhead guard: four posts and a roof grid.
        float gy = baseY + bodySize.Y + 0.5f;
        var front = new Vector3(hx - 0.06f, 0f, zFront + 0.22f);
        var rear = new Vector3(hx - 0.06f, 0f, zBack - 0.42f);
        foreach (float s in new[] { -1f, 1f })
        {
            c.M.Bar(dark, new Vector3(body.X + s * front.X, baseY + 0.9f, front.Z), new Vector3(body.X + s * front.X, gy, front.Z + 0.12f), 0.06f, 0.06f);
            c.M.Bar(dark, new Vector3(body.X + s * rear.X, baseY + 1.0f, rear.Z), new Vector3(body.X + s * rear.X, gy, rear.Z), 0.06f, 0.06f);
            c.M.Bar(dark, new Vector3(body.X + s * front.X, gy, front.Z + 0.12f), new Vector3(body.X + s * rear.X, gy, rear.Z), 0.05f, 0.05f);
        }

        for (int i = 0; i <= 4; i++)
        {
            float z = Mathf.Lerp(front.Z + 0.12f, rear.Z, i / 4f);
            c.M.Bar(dark, new Vector3(body.X - front.X, gy, z), new Vector3(body.X + front.X, gy, z), 0.04f, 0.03f);
        }

        // Tyres: big ones at the front, smaller ones under the counterweight.
        foreach (float s in new[] { -1f, 1f })
        {
            Wheel(c, rubber, rust, new Vector3(body.X + s * (hx - 0.11f), baseY + 0.3f, zFront + 0.42f), 0.3f, 0.2f);
            Wheel(c, rubber, rust, new Vector3(body.X + s * (hx - 0.1f), baseY + 0.24f, zBack - 0.4f), 0.24f, 0.17f);
        }

        if (c.Count < 2)
        {
            return;
        }

        // Mast: two channels, cross members and a lift cylinder; the carriage and forks lowered in front.
        Vector3 mastSize = c.Size(1), mast = c.Center(1);
        float mBase = mast.Y - mastSize.Y * 0.5f, mTop = mast.Y + mastSize.Y * 0.5f;
        float mx = mastSize.X * 0.5f - 0.06f;
        foreach (float s in new[] { -1f, 1f })
        {
            c.M.Box(dark, new Vector3(mast.X + s * mx, mast.Y, mast.Z), new Vector3(0.08f, mastSize.Y - 0.02f, 0.13f));
        }

        foreach (float f in new[] { 0.12f, 0.55f, 0.97f })
        {
            c.M.Box(dark, new Vector3(mast.X, Mathf.Lerp(mBase, mTop, f), mast.Z), new Vector3(2f * mx, 0.08f, 0.08f));
        }

        c.M.Rod(rust, new Vector3(mast.X, mBase + 0.1f, mast.Z + 0.06f), new Vector3(mast.X, mTop - 0.2f, mast.Z + 0.06f), 0.045f, 10);
        float cz = mast.Z - mastSize.Z * 0.5f - 0.03f;
        c.M.Box(dark, new Vector3(mast.X, mBase + 0.25f, cz), new Vector3(2f * mx + 0.06f, 0.4f, 0.05f));
        foreach (float s in new[] { -0.26f, 0.26f })
        {
            c.M.Box(dark, new Vector3(mast.X + s, mBase + 0.22f, cz - 0.04f), new Vector3(0.1f, 0.44f, 0.04f));
            c.M.Box(dark, new Vector3(mast.X + s, mBase + 0.02f, cz - 0.56f), new Vector3(0.1f, 0.04f, 1.04f));
        }
    }

    private static void Wheel(Ctx c, int rubber, int hub, Vector3 at, float radius, float width)
    {
        Basis axle = new Basis(Vector3.Back, -Mathf.Pi / 2f); // +Y along +X
        c.M.Lathe(rubber, at, axle, TyreProfile(radius, radius * 0.62f, width), 16);
        c.M.Cylinder(hub, at, axle, radius * 0.64f, width * 0.7f, 12);
    }

    /// <summary>
    /// A half-open roller door: the curtain of slats (the photo's), a rubber-lipped bottom rail with its lifting handles, and
    /// end locks up both sides, running in the frame's guides.
    /// </summary>
    private static void RollerDoor(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float bottom = center.Y - size.Y * 0.5f;
        int rail = c.Mat("steel_galvanised"), rubber = c.Mat("rubber_plain");
        c.M.Box(c.Default, new Vector3(center.X, center.Y + 0.05f, center.Z), new Vector3(size.X - 0.02f, size.Y - 0.1f, size.Z * 0.5f));
        c.M.Bevelled(rail, new Vector3(center.X, bottom + 0.075f, center.Z), new Vector3(size.X - 0.02f, 0.09f, size.Z), 0.008f, 0.5f);
        c.M.Box(rubber, new Vector3(center.X, bottom + 0.015f, center.Z), new Vector3(size.X - 0.02f, 0.03f, size.Z * 0.6f));
        foreach (float sz in new[] { -1f, 1f })
        {
            foreach (float x in new[] { -size.X * 0.28f, size.X * 0.28f })
            {
                Handle(c, rail, new Vector3(center.X + x, bottom + 0.24f, center.Z + sz * size.Z * 0.25f), Vector3.Right, new Vector3(0f, 0f, sz), 0.16f, 0.035f);
            }

            foreach (float sx in new[] { -1f, 1f })
            {
                c.M.Box(rail, new Vector3(center.X + sx * (size.X * 0.5f - 0.035f), center.Y, center.Z + sz * size.Z * 0.28f), new Vector3(0.05f, size.Y - 0.12f, 0.012f));
            }
        }
    }

    // ---------------------------------------------------------------- yard

    /// <summary>
    /// A shipping container: pressed steel walls and roof set inside a frame of corner posts and rails, cast corner fittings
    /// with their holes, forklift pockets, and on the +X end the two doors with gaskets, hinges, locking bars and their
    /// handles, a maker's plate and vents.
    /// </summary>
    private static void Container(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f, topY = baseY + size.Y;
        int mat = c.Default, dark = c.Mat("steel_rust"), black = c.Mat("rubber_plain"), bright = c.Mat("steel_galvanised");
        float hx = size.X * 0.5f, hz = size.Z * 0.5f;
        const float post = 0.16f, rail = 0.14f, set = 0.012f, depth = 0.036f, pitch = 0.278f;
        float run = size.X - 2f * post, wide = size.Z - 2f * post, high = size.Y - 2f * rail, low = baseY + rail;

        // Behind the ribs, so nothing shows through at their ends.
        c.M.Light(0.5f);
        c.M.Box(mat, center, new Vector3(size.X - 2f * (set + depth) - 0.004f, size.Y - 0.12f, size.Z - 2f * (set + depth) - 0.004f));
        c.M.Light(1f);
        c.M.Ribbed(mat, new Vector3(center.X - hx + post, low, center.Z + hz - set), Vector3.Right, Vector3.Up, Vector3.Back, run, high, pitch, depth);
        c.M.Ribbed(mat, new Vector3(center.X + hx - post, low, center.Z - hz + set), Vector3.Left, Vector3.Up, Vector3.Forward, run, high, pitch, depth);
        c.M.Ribbed(mat, new Vector3(center.X - hx + set, low, center.Z - hz + post), Vector3.Back, Vector3.Up, Vector3.Left, wide, high, pitch, depth);
        c.M.Ribbed(mat, new Vector3(center.X - hx + rail, topY - set, center.Z + hz - rail), Vector3.Right, Vector3.Forward, Vector3.Up, size.X - 2f * rail, size.Z - 2f * rail, pitch, 0.02f);

        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float sz in new[] { -1f, 1f })
            {
                c.M.Bevelled(mat, new Vector3(center.X + sx * (hx - post * 0.5f), center.Y, center.Z + sz * (hz - post * 0.5f)), new Vector3(post, size.Y - 0.2f, post), 0.014f, 0.9f);
            }
        }

        foreach (float y in new[] { baseY + rail * 0.5f, topY - rail * 0.5f })
        {
            foreach (float sz in new[] { -1f, 1f })
            {
                c.M.Bevelled(mat, new Vector3(center.X, y, center.Z + sz * (hz - rail * 0.5f)), new Vector3(size.X - 0.3f, rail - 0.01f, rail), 0.01f, 0.9f);
            }

            foreach (float sx in new[] { -1f, 1f })
            {
                c.M.Bevelled(mat, new Vector3(center.X + sx * (hx - rail * 0.5f), y, center.Z), new Vector3(rail, rail - 0.01f, size.Z - 0.3f), 0.01f, 0.9f);
                foreach (float sz in new[] { -1f, 1f })
                {
                    // A cast fitting at each corner, with the holes a crane or a lashing hooks into.
                    var at = new Vector3(center.X + sx * (hx - 0.088f), y < center.Y ? baseY + 0.059f : topY - 0.059f, center.Z + sz * (hz - 0.08f));
                    c.M.Bevelled(dark, at, new Vector3(0.176f, 0.118f, 0.162f), 0.012f, 0.4f);
                    if (c.M.Fine)
                    {
                        c.M.Bevelled(black, at + new Vector3(sx * 0.085f, 0f, 0f), new Vector3(0.008f, 0.062f, 0.08f), 0.004f, 0f);
                        c.M.Bevelled(black, at + new Vector3(0f, 0f, sz * 0.078f), new Vector3(0.09f, 0.062f, 0.008f), 0.004f, 0f);
                    }
                }
            }
        }

        // Forklift pockets through the bottom rails.
        foreach (float sz in new[] { -1f, 1f })
        {
            foreach (float x in new[] { -1.03f, 1.03f })
            {
                c.M.Sticker(black, new Vector3(center.X + x, baseY + rail * 0.5f + 0.005f, center.Z + sz * (hz + 0.002f)), 0.36f, 0.095f, ShapeMesh.Facing(Vector3.Back * sz));
            }
        }

        // Doors on the +X end: two leaves in a black gasket, each with ribs pressed into it, two locking bars and their gear.
        float ex = center.X + hx - 0.02f, leaf = (hz - post) - 0.014f;
        c.M.Box(black, new Vector3(ex - 0.012f, center.Y, center.Z), new Vector3(0.02f, high, wide));
        foreach (float sz in new[] { -1f, 1f })
        {
            float z = center.Z + sz * (hz - post) * 0.5f;
            c.M.Bevelled(mat, new Vector3(ex, center.Y, z), new Vector3(0.03f, high - 0.03f, leaf), 0.008f, 0.9f);
            for (int k = 0; k < 3; k++)
            {
                c.M.Bevelled(mat, new Vector3(ex + 0.014f, low + high * (0.2f + 0.3f * k), z), new Vector3(0.02f, 0.24f, leaf - 0.14f), 0.012f, 0.6f);
            }

            for (int k = 0; k < 4; k++)
            {
                // Hinges on the corner post.
                c.M.Bevelled(mat, new Vector3(ex + 0.012f, low + high * (0.1f + 0.265f * k), center.Z + sz * (hz - post - 0.02f)), new Vector3(0.026f, 0.12f, 0.13f), 0.006f, 0.9f);
            }

            foreach (float f in new[] { 0.3f, 0.74f })
            {
                float bz = center.Z + sz * f * (hz - post);
                c.M.Rod(bright, new Vector3(ex + 0.045f, low + 0.02f, bz), new Vector3(ex + 0.045f, topY - rail - 0.02f, bz), 0.017f, 8);
                foreach (float y in new[] { low + 0.03f, low + high * 0.36f, low + high * 0.68f, topY - rail - 0.03f })
                {
                    c.M.Bevelled(bright, new Vector3(ex + 0.032f, y, bz), new Vector3(0.045f, 0.07f, 0.085f), 0.006f, 0.3f);
                }

                // The handle, folded flat towards the doors' meeting edge and held in its catch.
                float y0 = baseY + (f < 0.5f ? 1.02f : 1.2f);
                c.M.Bar(bright, new Vector3(ex + 0.06f, y0, bz), new Vector3(ex + 0.06f, y0, bz + sz * -0.34f), 0.028f, 0.018f);
                c.M.Box(bright, new Vector3(ex + 0.045f, y0, bz - sz * 0.25f), new Vector3(0.05f, 0.08f, 0.03f));
            }
        }

        if (!c.M.Fine)
        {
            return;
        }

        // A maker's plate on one door, and a small vent high on each side.
        c.M.Sticker(bright, new Vector3(ex + 0.0175f, low + high * 0.06f, center.Z - (hz - post) * 0.52f), 0.2f, 0.13f, ShapeMesh.Facing(Vector3.Right));
        foreach (float sz in new[] { -1f, 1f })
        {
            var vent = new Vector3(center.X + sz * (hx - 0.6f), topY - 0.33f, center.Z + sz * (hz - set + 0.004f));
            c.M.Bevelled(mat, vent, new Vector3(0.22f, 0.12f, 0.024f), 0.006f, 0.6f);
            for (int k = 0; k < 3; k++)
            {
                c.M.Sticker(black, vent + new Vector3(0f, -0.03f + k * 0.03f, sz * 0.0135f), 0.17f, 0.01f, ShapeMesh.Facing(Vector3.Back * sz));
            }
        }
    }

    /// <summary>
    /// A burnt-out saloon facing −Z, sitting low on its hubs: the body is one side profile (wheel
    /// arches cut out) extruded across, then pillars and a roof, the gutted interior seen through the
    /// empty windows, bumpers, lamps and mirrors.
    /// </summary>
    private static void CarWreck(Ctx c)
    {
        int body = c.Default, rust = c.Mat("steel_rust"), soot = c.Mat("rubber_plain");
        Vector3 lowerSize = c.Size(0), lower = c.Center(0);
        float hx = lowerSize.X * 0.5f, hl = lowerSize.Z * 0.5f;
        float belt = lower.Y + lowerSize.Y * 0.5f;
        float sill = lower.Y - lowerSize.Y * 0.5f + 0.07f;
        // Lengthwise positions below are relative to the body's centre.
        float cabinFront = -0.85f, cabinBack = 1.25f, roofY = belt + 0.5f;
        if (c.Count > 1)
        {
            Vector3 cabinSize = c.Size(1), cabin = c.Center(1);
            cabinFront = cabin.Z - cabinSize.Z * 0.5f - lower.Z;
            cabinBack = cabin.Z + cabinSize.Z * 0.5f - lower.Z;
            roofY = cabin.Y + cabinSize.Y * 0.5f - 0.03f;
        }

        // The side profile (z, y), front at −Z, walked counter-clockwise: along the bottom (arches
        // cut out), up the tail, forward over the boot, the beltline and the bonnet, down the nose.
        float archR = 0.36f, archY = sill - 0.02f, frontAxle = lower.Z - hl * 0.63f, rearAxle = lower.Z + hl * 0.65f;
        var side = new List<Vector2> { new(lower.Z - hl + 0.1f, sill) };
        void Arch(float z)
        {
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Pi - Mathf.Pi * i / 8f;
                side.Add(new Vector2(z + Mathf.Cos(a) * archR, archY + MathF.Max(Mathf.Sin(a), 0.06f) * archR));
            }
        }

        Arch(frontAxle);
        Arch(rearAxle);
        foreach ((float z, float y) in new[]
        {
            (hl - 0.1f, sill), (hl, sill + 0.13f), (hl, sill + 0.42f), (hl - 0.05f, belt - 0.07f), (hl - 0.15f, belt - 0.02f),
            (cabinBack, belt), (cabinFront, belt), (-hl + 0.2f, belt - 0.11f), (-hl + 0.03f, belt - 0.17f), (-hl, belt - 0.33f), (-hl, sill + 0.16f),
        })
        {
            side.Add(new Vector2(lower.Z + z, y));
        }

        // Profile in (Z, up), extruded across the car (X).
        var across = new Basis(Vector3.Back, Vector3.Up, Vector3.Left);
        c.M.Extrude(body, new Vector3(lower.X, 0f, 0f), across, side, 2f * hx - 0.04f);

        // Wheel wells closed off on the inside, and the bare hubs it rests on.
        foreach (float z in new[] { frontAxle, rearAxle })
        {
            foreach (float s in new[] { -1f, 1f })
            {
                c.M.Box(soot, new Vector3(lower.X + s * (hx - 0.32f), archY + archR * 0.5f, z), new Vector3(0.02f, archR, 2f * archR));
                c.M.Cylinder(rust, new Vector3(lower.X + s * (hx - 0.12f), 0.19f, z + c.R(-0.03f, 0.03f)), new Basis(Vector3.Back, Mathf.Pi / 2f), 0.19f, 0.1f, 14);
                c.M.Cylinder(rust, new Vector3(lower.X + s * (hx - 0.2f), 0.19f, z), new Basis(Vector3.Back, Mathf.Pi / 2f), 0.08f, 0.14f, 8);
            }
        }

        // Pillars and roof.
        float roofFront = cabinFront + 0.55f, roofBack = cabinBack - 0.42f;
        float px = hx - 0.07f, rx = hx - 0.15f;
        foreach (float s in new[] { -1f, 1f })
        {
            c.M.Bar(body, new Vector3(lower.X + s * px, belt, lower.Z + cabinFront + 0.04f), new Vector3(lower.X + s * rx, roofY, lower.Z + roofFront), 0.07f, 0.06f);
            c.M.Bar(body, new Vector3(lower.X + s * px, belt, lower.Z + (cabinFront + cabinBack) * 0.5f + 0.1f), new Vector3(lower.X + s * rx, roofY, lower.Z + (cabinFront + cabinBack) * 0.5f + 0.1f), 0.08f, 0.06f);
            c.M.Bar(body, new Vector3(lower.X + s * px, belt, lower.Z + cabinBack - 0.04f), new Vector3(lower.X + s * rx, roofY, lower.Z + roofBack), 0.1f, 0.06f);
        }

        c.M.Pillow(body, new Vector3(lower.X, roofY, lower.Z + (roofFront + roofBack) * 0.5f), new Vector3(2f * rx + 0.08f, 0.07f, roofBack - roofFront + 0.1f), Basis.Identity, 7f, 4, 16);

        // The gutted interior: soot over the floor, seat frames, the dash and steering wheel.
        c.M.Box(soot, new Vector3(lower.X, belt + 0.003f, lower.Z + (cabinFront + cabinBack) * 0.5f), new Vector3(2f * hx - 0.12f, 0.006f, cabinBack - cabinFront - 0.1f));
        float seatZ = lower.Z + (cabinFront + cabinBack) * 0.5f + 0.05f;
        foreach (float s in new[] { -1f, 1f })
        {
            c.M.Box(rust, new Vector3(lower.X + s * 0.36f, belt + 0.18f, seatZ + 0.05f), new Vector3(0.44f, 0.36f, 0.06f), new Basis(Vector3.Right, -0.2f));
        }

        c.M.Box(rust, new Vector3(lower.X, belt + 0.14f, lower.Z + cabinBack - 0.25f), new Vector3(2f * hx - 0.3f, 0.28f, 0.06f), new Basis(Vector3.Right, -0.25f));
        c.M.Box(soot, new Vector3(lower.X, belt + 0.06f, lower.Z + cabinFront + 0.18f), new Vector3(2f * hx - 0.16f, 0.12f, 0.24f));
        Ring(c, rust, new Vector3(lower.X - 0.36f, belt + 0.2f, lower.Z + cabinFront + 0.36f), Vector3.Right, (Vector3.Up * 0.8f + Vector3.Back * 0.6f).Normalized(), 0.17f, 0.013f, 0f, Mathf.Tau, 14, 4);

        // Bumpers, lamps, grille, door handles and mirrors.
        c.M.Box(rust, new Vector3(lower.X, sill + 0.2f, lower.Z - hl - 0.03f), new Vector3(2f * hx - 0.1f, 0.12f, 0.08f));
        c.M.Box(rust, new Vector3(lower.X, sill + 0.24f, lower.Z + hl + 0.03f), new Vector3(2f * hx - 0.1f, 0.12f, 0.08f));
        foreach (float s in new[] { -1f, 1f })
        {
            c.M.Box(soot, new Vector3(lower.X + s * (hx - 0.3f), belt - 0.25f, lower.Z - hl - 0.002f), new Vector3(0.26f, 0.12f, 0.02f));
            c.M.Box(soot, new Vector3(lower.X + s * (hx - 0.28f), belt - 0.2f, lower.Z + hl + 0.002f), new Vector3(0.3f, 0.1f, 0.02f));
            foreach (float dz in new[] { -0.3f, 0.6f })
            {
                c.M.Box(rust, new Vector3(lower.X + s * (hx + 0.008f), belt - 0.12f, lower.Z + dz), new Vector3(0.016f, 0.03f, 0.12f));
            }

            c.M.Box(body, new Vector3(lower.X + s * (hx + 0.08f), belt + 0.08f, lower.Z + cabinFront + 0.12f), new Vector3(0.14f, 0.09f, 0.05f));
        }

        c.M.Box(soot, new Vector3(lower.X, belt - 0.25f, lower.Z - hl - 0.002f), new Vector3(0.62f, 0.12f, 0.02f));
    }

    /// <summary>
    /// A heap of scrap: corrugated sheets, pipes, girders, crumpled panels in old paint, a dead washing machine, a drum and a
    /// wheel rim, lying on a low mound and mostly hiding it.
    /// </summary>
    private static void Scrap(Ctx c)
    {
        Vector3 size = c.Size(0), center = c.Center(0);
        int rust = c.Default, sheet = c.Mat("corrugated_rust"), dark = c.Mat("steel_painted"), drum = c.Mat("drum_rust");
        int blue = c.Mat("steel_blue"), white = c.Mat("enamel_white"), black = c.Mat("rubber_plain");
        var mound = new Mound(c, center, size, 0.8f, rust);
        for (int i = 0; i < 9; i++)
        {
            mound.Lay(sheet, new Vector3(c.R(0.6f, 1.3f), 0.012f, c.R(0.4f, 0.9f)), 0f);
        }

        for (int i = 0; i < 9; i++)
        {
            (Vector3 at, Vector3 normal) = mound.Spot(0.04f);
            Vector3 along = normal.Cross(new Basis(Vector3.Up, c.R(0f, Mathf.Tau)) * Vector3.Right).Normalized();
            float half = c.R(0.35f, 0.8f), radius = c.R(0.025f, 0.06f);
            c.M.Rod(i % 3 == 0 ? dark : rust, at + normal * radius - along * half, at + normal * radius + along * half, radius, 10);
        }

        for (int i = 0; i < 14; i++)
        {
            int metal = (i % 4) switch { 0 => rust, 1 => blue, 2 => dark, _ => rust };
            mound.Break(metal, new Vector3(c.R(0.2f, 0.55f), c.R(0.06f, 0.26f), c.R(0.15f, 0.45f)), 0.15f);
        }

        var ibeam = new List<Vector2>
        {
            new(-0.06f, -0.08f), new(0.06f, -0.08f), new(0.06f, -0.07f), new(0.005f, -0.07f), new(0.005f, 0.07f), new(0.06f, 0.07f),
            new(0.06f, 0.08f), new(-0.06f, 0.08f), new(-0.06f, 0.07f), new(-0.005f, 0.07f), new(-0.005f, -0.07f), new(-0.06f, -0.07f),
        };
        for (int i = 0; i < 2; i++)
        {
            (Vector3 at, Vector3 normal) = mound.Spot(0.08f);
            Basis lie = Conv.BasisFromUp(normal, c.R(0f, Mathf.Tau)) * new Basis(Vector3.Right, Mathf.Pi / 2f);
            c.M.Extrude(rust, at, lie, ibeam, c.R(1.2f, 1.9f));
        }

        if (c.Chance(0.6f))
        {
            // A washing machine on its side, its round door towards the way it fell.
            (Vector3 at, Vector3 up) = mound.Spot(0f);
            Basis lie = Conv.BasisFromUp(up, c.R(0f, Mathf.Tau)) * new Basis(Vector3.Forward, c.R(-0.3f, 0.3f));
            Vector3 middle = at + up * 0.16f;
            c.M.Bevelled(white, middle, new Vector3(0.6f, 0.6f, 0.56f), lie, 0.02f, 0.5f);
            c.M.Cylinder(black, middle + lie.Z * 0.28f, lie * new Basis(Vector3.Right, Mathf.Pi / 2f), 0.17f, 0.03f, 18);
            c.M.Box(dark, middle + lie.Z * 0.282f + lie.Y * 0.24f, new Vector3(0.52f, 0.07f, 0.008f), lie);
        }

        (Vector3 rimAt, Vector3 rimUp) = mound.Spot(0.05f);
        Vector3 rimU = rimUp.Cross(Vector3.Forward).Normalized();
        Ring(c, dark, rimAt + rimUp * 0.05f, rimU, rimU.Cross(rimUp).Normalized(), 0.25f, 0.04f, 0f, Mathf.Tau, 14, 6);
        if (c.Chance(0.6f))
        {
            (Vector3 drumAt, Vector3 drumUp) = mound.Spot(0.2f);
            c.M.Cylinder(drum, drumAt + drumUp * 0.2f, Conv.BasisFromUp(drumUp.Cross(Vector3.Right).Normalized(), 0f), 0.28f, 0.85f, 16);
        }

        if (c.Count > 1)
        {
            Vector3 s1 = c.Size(1);
            c.M.Box(sheet, c.Center(1), new Vector3(s1.X, 0.012f, s1.Z), c.Rot(1));
        }
    }

    /// <summary>A heap of broken concrete in its own grit: ragged lumps lying all over it, a slab or two leaning on it, bricks and bent rebar.</summary>
    private static void Rubble(Ctx c)
    {
        Vector3 size = c.Size(0), center = c.Center(0);
        int concrete = c.Default, brick = c.Mat("brick_red"), rebar = c.Mat("steel_rust"), grit = c.Mat("gravel");
        var mound = new Mound(c, center, size, 0.9f, grit);
        int chunks = (int)(size.X * size.Z * (c.M.Fine ? 9f : 5f)) + 10;
        for (int i = 0; i < chunks; i++)
        {
            float s = c.R(0.1f, 0.42f);
            mound.Break(concrete, new Vector3(s * c.R(0.9f, 1.7f), s * c.R(0.35f, 0.75f), s * c.R(0.8f, 1.4f)), 0.3f);
        }

        for (int i = 1; i < c.Count; i++)
        {
            // The slabs, with the rods that held them sticking out of a broken end.
            Vector3 slab = c.Size(i) * 0.98f;
            c.M.Lump(concrete, c.Center(i), slab, c.Rot(i), 0.09f, c.Rng);
            for (int k = 0; k < 4; k++)
            {
                Vector3 from = c.Center(i) + c.Rot(i) * new Vector3(slab.X * 0.4f, c.R(-0.2f, 0.2f) * slab.Y, slab.Z * (k - 1.5f) * 0.22f);
                c.M.Rod(rebar, from, from + c.Rot(i) * new Vector3(c.R(0.15f, 0.3f), c.R(-0.08f, 0.08f), c.R(-0.05f, 0.05f)), 0.008f, 5);
            }
        }

        for (int i = 0; i < 18; i++)
        {
            mound.Lay(brick, new Vector3(i % 3 == 0 ? 0.12f : 0.22f, 0.065f, 0.105f), 0.25f);
        }

        for (int i = 0; i < 6; i++)
        {
            (Vector3 root, Vector3 normal) = mound.Spot(-0.05f);
            Vector3 dir = (normal + new Basis(Vector3.Up, c.R(0f, Mathf.Tau)) * new Vector3(c.R(0.3f, 0.8f), 0f, 0f)).Normalized();
            Vector3 bend = root + dir * c.R(0.3f, 0.6f);
            Vector3 tip = bend + (new Basis(Vector3.Up, c.R(-1f, 1f)) * dir + Vector3.Down * c.R(0.2f, 0.6f)).Normalized() * c.R(0.15f, 0.4f);
            c.M.Rod(rebar, root, bend, 0.008f, 5);
            c.M.Rod(rebar, bend, tip, 0.008f, 5);
        }
    }

    /// <summary>
    /// A low half-ellipsoid heap filling a box collider, with things laid on its surface: each sits
    /// where the heap is, tilted to its slope, sunk in by a share of its own height.
    /// </summary>
    private sealed class Mound
    {
        private readonly Ctx _c;
        private readonly Vector3 _base;
        private readonly Vector3 _half;

        public Mound(Ctx c, Vector3 center, Vector3 size, float fill, int material)
        {
            _c = c;
            _base = new Vector3(center.X, center.Y - size.Y * 0.5f, center.Z);
            _half = new Vector3(size.X * 0.47f, size.Y * fill, size.Z * 0.47f);
            // The heap itself, an exact ellipsoid so its surface is known; it's mostly hidden.
            c.M.Pillow(material, _base, _half * 2f, Basis.Identity, 2f, 6, 14);
        }

        /// <summary>A point on the heap (inside its outer rim) and the surface normal there, lifted by <paramref name="lift"/>.</summary>
        public (Vector3 At, Vector3 Normal) Spot(float lift)
        {
            float a = _c.R(0f, Mathf.Tau), r = MathF.Sqrt(_c.R(0f, 0.85f));
            float u = Mathf.Cos(a) * r, v = Mathf.Sin(a) * r;
            float h = MathF.Sqrt(MathF.Max(1f - u * u - v * v, 0f));
            var normal = new Vector3(u / _half.X, h / _half.Y, v / _half.Z).Normalized();
            Vector3 at = _base + new Vector3(u * _half.X, h * _half.Y, v * _half.Z);
            return (at + normal * lift, normal);
        }

        /// <summary>Lays a box on the heap, tilted to its slope, sunk in by <paramref name="sink"/> × its own height.</summary>
        public void Lay(int material, Vector3 size, float sink)
        {
            (Vector3 at, Vector3 normal) = Spot(0f);
            Basis lie = Conv.BasisFromUp(normal, _c.R(0f, Mathf.Tau)) * new Basis(Vector3.Right, _c.R(-0.25f, 0.25f));
            _c.M.Box(material, at + normal * (size.Y * (0.5f - sink)), size, lie);
        }

        /// <summary>The same with a broken lump that size.</summary>
        public void Break(int material, Vector3 size, float sink)
        {
            (Vector3 at, Vector3 normal) = Spot(0f);
            Basis lie = Conv.BasisFromUp(normal, _c.R(0f, Mathf.Tau)) * new Basis(Vector3.Right, _c.R(-0.35f, 0.35f));
            _c.M.Lump(material, at + normal * (size.Y * (0.5f - sink)), size, lie, 0.22f, _c.Rng);
        }
    }

    /// <summary>
    /// A builder's skip in yellow paint: sloping ends, pressed ribs, a rolled rim, lifting lugs and a chevron board each side,
    /// on two skids, and full of rubble and off-cuts to just below the rim (it stops paint all the way across).
    /// </summary>
    private static void Skip(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f, height = size.Y;
        int rust = c.Mat("steel_rust"), paint = c.Default, rubble = c.Mat("concrete_wall"), brick = c.Mat("brick_red"), wood = c.Mat("wood_planks");
        float topHalf = size.X * 0.5f, botHalf = topHalf - 0.5f, hz = size.Z * 0.5f;
        const float t = 0.035f, floor = 0.12f;
        foreach (float sz in new[] { -0.6f, 0.6f })
        {
            c.M.Bevelled(rust, new Vector3(center.X, baseY + floor * 0.5f, center.Z + sz * hz), new Vector3(2f * botHalf - 0.1f, floor, 0.1f), 0.01f, 0.4f);
        }

        c.M.Box(rust, new Vector3(center.X, baseY + floor + t * 0.5f, center.Z), new Vector3(2f * botHalf, t, size.Z - 2f * t));
        float side = hz - 0.045f;
        var trapezoid = new[] { new Vector2(-botHalf, floor), new Vector2(botHalf, floor), new Vector2(topHalf, height), new Vector2(-topHalf, height) };
        foreach (float sz in new[] { -1f, 1f })
        {
            c.M.Extrude(paint, new Vector3(center.X, baseY, center.Z + sz * (side - t * 0.5f)), Basis.Identity, trapezoid, t);
            for (int i = -2; i <= 2; i++)
            {
                // Ribs: folded channels, leaning out at the ends as the skip does.
                float x0 = i * botHalf * 0.42f, x1 = i * topHalf * 0.4f;
                c.M.Bar(paint, new Vector3(center.X + x0, baseY + floor + 0.02f, center.Z + sz * (side + 0.02f)), new Vector3(center.X + x1, baseY + height - 0.09f, center.Z + sz * (side + 0.02f)), 0.085f, 0.04f);
            }

            c.M.Bevelled(paint, new Vector3(center.X, baseY + height - 0.045f, center.Z + sz * (hz - 0.04f)), new Vector3(2f * topHalf, 0.09f, 0.08f), 0.014f, 0.95f);
            foreach (float sx in new[] { -1f, 1f })
            {
                // Lifting lugs for the lorry's chains.
                var lug = new Vector3(center.X + sx * botHalf * 0.86f, baseY + height * 0.6f, center.Z + sz * (hz - 0.02f));
                c.M.Cylinder(rust, lug, new Basis(Vector3.Right, Mathf.Pi / 2f), 0.06f, 0.07f, 12);
                c.M.Cylinder(rust, lug + new Vector3(0f, 0f, sz * 0.03f), new Basis(Vector3.Right, Mathf.Pi / 2f), 0.085f, 0.014f, 12);
            }
        }

        foreach (float sx in new[] { -1f, 1f })
        {
            c.M.Bar(paint, new Vector3(center.X + sx * botHalf, baseY + floor, center.Z), new Vector3(center.X + sx * (topHalf - 0.03f), baseY + height, center.Z), 2f * side - t, t);
            c.M.Bevelled(paint, new Vector3(center.X + sx * (topHalf - 0.04f), baseY + height - 0.045f, center.Z), new Vector3(0.08f, 0.09f, size.Z - 0.16f), 0.014f, 0.95f);
        }

        // The load: a heap of broken concrete, brick and timber.
        var inside = new Vector3(2f * topHalf - 0.2f, 0.42f, 2f * side - 0.12f);
        float level = baseY + height - 0.24f;
        c.M.Light(0.75f);
        c.M.Box(rubble, new Vector3(center.X, level - 0.02f, center.Z), new Vector3(2f * topHalf - 0.3f, 0.04f, 2f * side - t));
        var heap = new Mound(c, new Vector3(center.X, level + 0.13f, center.Z), new Vector3(inside.X, 0.26f, inside.Z), 0.75f, rubble);
        c.M.Light(1f);
        int lumps = c.M.Fine ? 34 : 14;
        for (int i = 0; i < lumps; i++)
        {
            float s = c.R(0.12f, 0.34f);
            heap.Break(i % 3 == 0 ? brick : rubble, new Vector3(s * c.R(0.9f, 1.5f), s * c.R(0.4f, 0.7f), s), 0.35f);
        }

        for (int i = 0; i < 4; i++)
        {
            heap.Lay(wood, new Vector3(c.R(0.6f, 1.3f), 0.03f, 0.11f), 0f);
        }
    }

    // ---------------------------------------------------------------- machinery

    /// <summary>A diesel generator: a skid, a canopy with louvres and doors on both sides, an exhaust stack and a control box.</summary>
    private static void Generator(Ctx c)
    {
        Vector3 size = c.Size(), center = c.Center();
        float baseY = center.Y - size.Y * 0.5f;
        int body = c.Default, rust = c.Mat("steel_rust");
        float hx = size.X * 0.5f, hz = size.Z * 0.5f;
        foreach (float sz in new[] { -1f, 1f })
        {
            c.M.Bevelled(rust, new Vector3(center.X, baseY + 0.05f, center.Z + sz * (hz - 0.06f)), new Vector3(size.X, 0.1f, 0.08f), 0.01f, 0.6f);
        }

        for (int i = -1; i <= 1; i++)
        {
            c.M.Bevelled(rust, new Vector3(center.X + i * (hx - 0.1f), baseY + 0.04f, center.Z), new Vector3(0.08f, 0.08f, size.Z - 0.1f), 0.01f, 0.6f);
        }

        float cy0 = baseY + 0.1f, ch = size.Y - 0.16f;
        c.M.Bevelled(body, new Vector3(center.X, cy0 + ch * 0.5f, center.Z), new Vector3(size.X - 0.08f, ch, size.Z - 0.06f), 0.01f, 0.6f);
        c.M.Bevelled(body, new Vector3(center.X, cy0 + ch + 0.02f, center.Z), new Vector3(size.X - 0.02f, 0.04f, size.Z - 0.02f), 0.01f, 0.6f);
        foreach (float sz in new[] { -1f, 1f })
        {
            float z = center.Z + sz * (hz - 0.03f);
            for (int i = 0; i < 7; i++)
            {
                c.M.Bevelled(body, new Vector3(center.X - hx * 0.45f, cy0 + 0.25f + i * 0.1f, z + sz * 0.012f), new Vector3(0.62f, 0.012f, 0.06f), new Basis(Vector3.Right, sz * 0.6f), 0.01f, 0.6f);
            }

            c.M.Bevelled(body, new Vector3(center.X + hx * 0.42f, cy0 + ch * 0.5f, z + sz * 0.006f), new Vector3(0.66f, ch - 0.22f, 0.012f), 0.01f, 0.6f);
            c.M.Bevelled(rust, new Vector3(center.X + hx * 0.42f + 0.26f, cy0 + ch * 0.55f, z + sz * 0.02f), new Vector3(0.03f, 0.12f, 0.025f), 0.01f, 0.6f);
        }

        float ex = center.X + hx * 0.62f, ez = center.Z + 0.18f;
        c.M.Rod(rust, new Vector3(ex, cy0 + ch, ez), new Vector3(ex, baseY + size.Y + 0.24f, ez), 0.05f, 12);
        c.M.Cylinder(rust, new Vector3(ex, baseY + size.Y + 0.26f, ez), Basis.Identity, 0.075f, 0.03f, 12);
        c.M.Bevelled(body, new Vector3(center.X + hx - 0.02f, cy0 + ch * 0.6f, center.Z), new Vector3(0.06f, 0.36f, 0.46f), 0.01f, 0.6f);
        Ring(c, rust, new Vector3(center.X, cy0 + ch + 0.04f, center.Z), Vector3.Right, Vector3.Up, 0.06f, 0.012f, 0f, Mathf.Pi, 8, 5);
    }

    /// <summary>
    /// A pump set on a concrete plinth: a steel bed, the pump casing with its pipes at one end, and
    /// the motor (the second collider) on a stand, finned along its length, coupled to the pump.
    /// </summary>
    private static void Pump(Ctx c)
    {
        Vector3 size = c.Size(0), center = c.Center(0);
        float baseY = center.Y - size.Y * 0.5f;
        int machine = c.Default, rust = c.Mat("steel_rust"), concrete = c.Mat("concrete_wall");
        int motor = c.Mat("steel_blue"), guard = c.Mat("steel_yellow"), bolt = c.Mat("steel_galvanised");
        float hx = size.X * 0.5f;
        c.M.Bevelled(concrete, new Vector3(center.X, baseY + 0.15f, center.Z), new Vector3(size.X, 0.3f, size.Z), 0.01f, 0.6f);
        c.M.Bevelled(rust, new Vector3(center.X, baseY + 0.34f, center.Z), new Vector3(size.X - 0.1f, 0.08f, size.Z - 0.2f), 0.01f, 0.6f);

        // The casing: a squat drum on its side, with the suction pipe going out the end and the
        // delivery pipe straight up and over, into the ground.
        float px = center.X - hx + 0.42f, py = baseY + 0.7f;
        Basis alongZ = new(Vector3.Right, Mathf.Pi / 2f);
        c.M.Cylinder(machine, new Vector3(px, py, center.Z), alongZ, 0.31f, 0.34f, 18);
        c.M.Bevelled(machine, new Vector3(px, baseY + 0.46f, center.Z), new Vector3(0.4f, 0.16f, 0.3f), 0.01f, 0.6f);
        Basis alongX = new(Vector3.Back, Mathf.Pi / 2f);
        c.M.Cylinder(rust, new Vector3(center.X - hx + 0.05f, py, center.Z), alongX, 0.12f, 0.12f, 12);
        c.M.Cylinder(rust, new Vector3(center.X - hx + 0.13f, py, center.Z), alongX, 0.17f, 0.03f, 14);
        c.M.Rod(rust, new Vector3(px, py + 0.25f, center.Z), new Vector3(px, baseY + size.Y + 0.25f, center.Z), 0.1f, 12);
        c.M.Cylinder(rust, new Vector3(px, py + 0.33f, center.Z), Basis.Identity, 0.15f, 0.03f, 14);

        if (c.Count < 2)
        {
            return;
        }

        float mr = c.Radius(1) * 0.9f, mh = c.Height(1);
        Vector3 mc = c.Center(1);
        Basis mrot = c.Rot(1);
        c.M.Cylinder(motor, mc, mrot, mr, mh * 0.78f, 18);
        c.M.Cylinder(motor, mc + mrot.Y * (mh * 0.43f), mrot, mr * 0.9f, mh * 0.1f, 18);
        for (int f = 0; f < 14; f++)
        {
            float a = f * Mathf.Tau / 14f;
            Vector3 radial = mrot.X * Mathf.Cos(a) + mrot.Z * Mathf.Sin(a);
            c.M.Box(motor, mc + radial * (mr + 0.012f), new Vector3(0.028f, mh * 0.66f, 0.01f), new Basis(radial, mrot.Y, radial.Cross(mrot.Y)));
        }

        float standTop = mc.Y - mr;
        c.M.Bevelled(machine, new Vector3(mc.X, (baseY + 0.38f + standTop) * 0.5f, mc.Z), new Vector3(mh * 0.6f, standTop - baseY - 0.38f, mr * 1.6f), 0.01f, 0.6f);
        Vector3 coupling = mc - mrot.Y * (mh * 0.5f + 0.08f);
        c.M.Bevelled(guard, coupling, new Vector3(0.22f, mr * 1.2f, mr * 1.4f), 0.03f, 0.8f);
        c.M.Bevelled(rust, new Vector3((coupling.X + px) * 0.5f, py, center.Z), new Vector3(MathF.Max(MathF.Abs(coupling.X - px) - 0.3f, 0.05f), 0.08f, 0.08f), 0.01f, 0.6f);
        // The motor's terminal box, and bolts round the casing's rim and the suction flange.
        c.M.Bevelled(motor, mc + new Vector3(0f, mr + 0.03f, 0f), new Vector3(0.24f, 0.12f, 0.2f), 0.01f, 0.6f);
        for (int i = 0; i < 10 && c.M.Fine; i++)
        {
            float a = i * Mathf.Tau / 10f;
            var round = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            c.M.Cylinder(bolt, new Vector3(px, py, center.Z) + round * 0.27f, alongZ, 0.014f, 0.37f, 6);
            c.M.Cylinder(bolt, new Vector3(center.X - hx + 0.13f, py, center.Z) + new Vector3(0f, round.X, round.Y) * 0.148f, alongX, 0.01f, 0.05f, 6);
        }
    }

    /// <summary>
    /// The water tower: four legs braced with struts and crossed tie rods, a catwalk round the tank with railings (but for
    /// the gap where the ladder comes up), a riveted tank with hoops and a flat roof with a hatch, and its ladders.
    /// </summary>
    private static void WaterTower(Ctx c)
    {
        int steel = c.Default, tankMat = c.Mat("steel_painted");
        var legs = new List<Vector3>();
        var railings = new List<int>();
        float legHeight = 0f, legWidth = 0.3f;
        int platform = -1, tank = -1;
        for (int i = 0; i < c.Count; i++)
        {
            if (c.IsCylinder(i))
            {
                tank = i;
            }
            else if (!c.Paints(i))
            {
                railings.Add(i);
            }
            else if (c.Size(i).Y > 4f)
            {
                legs.Add(c.Center(i));
                legHeight = c.Size(i).Y;
                legWidth = c.Size(i).X;
            }
            else
            {
                platform = i;
            }
        }

        foreach (Vector3 leg in legs)
        {
            c.M.Box(steel, leg, new Vector3(legWidth * 0.8f, legHeight, legWidth * 0.8f));
        }

        // Struts and tie rods round the outside, between neighbouring legs.
        if (legs.Count >= 3)
        {
            Vector3 mid = Vector3.Zero;
            foreach (Vector3 leg in legs)
            {
                mid += leg;
            }

            mid /= legs.Count;
            legs.Sort((a, b) => Mathf.Atan2(a.Z - mid.Z, a.X - mid.X).CompareTo(Mathf.Atan2(b.Z - mid.Z, b.X - mid.X)));
            float bottom = legs[0].Y - legHeight * 0.5f;
            const int bays = 4;
            for (int i = 0; i < legs.Count; i++)
            {
                Vector3 a = legs[i], b = legs[(i + 1) % legs.Count];
                for (int k = 0; k <= bays; k++)
                {
                    float y = bottom + 0.3f + (legHeight - 0.5f) * k / bays;
                    c.M.Bar(steel, new Vector3(a.X, y, a.Z), new Vector3(b.X, y, b.Z), 0.1f, 0.1f);
                    if (k < bays)
                    {
                        float y2 = bottom + 0.3f + (legHeight - 0.5f) * (k + 1) / bays;
                        c.M.Rod(steel, new Vector3(a.X, y, a.Z), new Vector3(b.X, y2, b.Z), 0.02f, 4);
                        c.M.Rod(steel, new Vector3(b.X, y, b.Z), new Vector3(a.X, y2, a.Z), 0.02f, 4);
                    }
                }
            }
        }

        if (platform >= 0)
        {
            c.M.Box(steel, c.Center(platform), new Vector3(c.Size(platform).X, c.Size(platform).Y * 0.7f, c.Size(platform).Z));
        }

        // Each railing a post every metre or so, with a top rail and a knee rail.
        foreach (int i in railings)
        {
            Vector3 size = c.Size(i), center = c.Center(i);
            Vector3 along = size.X >= size.Z ? new Vector3(size.X * 0.5f - 0.03f, 0f, 0f) : new Vector3(0f, 0f, size.Z * 0.5f - 0.03f);
            float foot = center.Y - size.Y * 0.5f, top = center.Y + size.Y * 0.5f;
            Vector3 a = center - along, b = center + along;
            int posts = Math.Max(1, (int)MathF.Ceiling(along.Length() * 2f / 1.05f));
            for (int k = 0; k <= posts; k++)
            {
                Vector3 post = a.Lerp(b, k / (float)posts);
                c.M.Rod(steel, new Vector3(post.X, foot, post.Z), new Vector3(post.X, top, post.Z), 0.025f, 5);
            }

            c.M.Bar(steel, new Vector3(a.X, top, a.Z), new Vector3(b.X, top, b.Z), 0.045f, 0.045f);
            c.M.Bar(steel, new Vector3(a.X, (foot + top) * 0.5f, a.Z), new Vector3(b.X, (foot + top) * 0.5f, b.Z), 0.03f, 0.03f);
        }

        if (tank >= 0)
        {
            // Hoops round the side, a lip round the flat roof (you can stand on it), and a hatch by the ladder's top.
            float r = c.Radius(tank), hh = c.Height(tank) * 0.5f;
            var p = new List<Vector2> { new(0f, -hh), new(r - 0.1f, -hh), new(r, -hh + 0.1f) };
            foreach (float f in new[] { 0.25f, 0.55f, 0.85f })
            {
                float y = -hh + 2f * hh * f;
                p.Add(new Vector2(r, y - 0.05f));
                p.Add(new Vector2(r + 0.025f, y - 0.025f));
                p.Add(new Vector2(r + 0.025f, y + 0.025f));
                p.Add(new Vector2(r, y + 0.05f));
            }

            p.Add(new Vector2(r, hh - 0.08f));
            p.Add(new Vector2(r + 0.05f, hh - 0.07f));
            p.Add(new Vector2(r + 0.05f, hh + 0.04f));
            p.Add(new Vector2(r - 0.04f, hh + 0.04f));
            p.Add(new Vector2(r - 0.05f, hh));
            p.Add(new Vector2(0f, hh));
            c.M.Lathe(tankMat, c.Center(tank), c.Rot(tank), p, 32);
            Vector3 tc = c.Center(tank);
            c.M.Box(steel, new Vector3(tc.X + r * 0.55f, tc.Y + hh + 0.03f, tc.Z), new Vector3(0.62f, 0.06f, 0.62f));
            c.M.Box(tankMat, new Vector3(tc.X + r * 0.55f, tc.Y + hh + 0.07f, tc.Z), new Vector3(0.5f, 0.03f, 0.5f));
        }

        Ladders(c, steel);
    }

    /// <summary>
    /// The prop's ladders (kit/props.jsonc "ladders"), from the same numbers that are climbed: two stiles carrying on above
    /// the top as handholds, a rung every 0.3 m, and brackets back to what it's fixed to every couple of metres.
    /// </summary>
    private static void Ladders(Ctx c, int material)
    {
        const float rung = 0.3f;
        foreach (LadderTemplate l in c.Type.Ladders)
        {
            Vector3 foot = l.Foot.ToGodot();
            (float s, float co) = MathF.SinCos(l.Facing);
            var forward = new Vector3(-s, 0f, -co);
            var across = new Vector3(co, 0f, -s);
            float half = l.Width * 0.5f;
            int brackets = Math.Max(1, (int)MathF.Ceiling(l.Height / 2.4f));
            foreach (float side in new[] { -half, half })
            {
                Vector3 at = foot + across * side;
                c.M.Rod(material, at, at + Vector3.Up * (l.Height + l.Rails), 0.02f, 5);
                for (int k = 0; k <= brackets && l.Bracket > 0.01f; k++)
                {
                    Vector3 y = Vector3.Up * Mathf.Lerp(0.6f, l.Height - 0.2f, k / (float)brackets);
                    c.M.Bar(material, at + y, at + y + forward * l.Bracket, 0.035f, 0.035f);
                }
            }

            for (float y = rung; y < l.Height + 0.01f; y += rung)
            {
                c.M.Rod(material, foot + across * -half + Vector3.Up * y, foot + across * half + Vector3.Up * y, 0.012f, 4, caps: false);
            }
        }
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>A board of planks: a box with its edges taken off, whose faces show a single plank of the wood's photo.</summary>
    private static void Board(Ctx c, int material, Vector3 center, Vector3 size, Basis basis) =>
        c.M.Bevelled(material, center, size, basis, 0.004f, 0.35f, PlankUv(c, material));

    /// <summary>A board where there are too many for each to have its edges taken off, or where nobody sees them.</summary>
    private static void Slat(Ctx c, int material, Vector3 center, Vector3 size, Basis basis) =>
        c.M.Box(material, center, size, basis, PlankUv(c, material));

    /// <summary>Somewhere on a photo of its own (m) for one of several parts alike, or each drawer and locker door would be rusted in the same place.</summary>
    private static Vector2 OwnPatch(Ctx c) => new(c.R(0f, 3f), c.R(0f, 3f));

    /// <summary>
    /// A bow handle on the surface at <paramref name="at"/>: a grip <paramref name="length"/> long standing <paramref name="reach"/>
    /// off it (along <paramref name="outward"/>) on two feet.
    /// </summary>
    private static void Handle(Ctx c, int material, Vector3 at, Vector3 along, Vector3 outward, float length, float reach)
    {
        var face = new Basis(along, outward.Cross(along), outward);
        c.M.Bevelled(material, at + outward * (reach - 0.004f), new Vector3(length, 0.014f, 0.008f), face, 0.003f, 0f);
        foreach (float s in new[] { -0.5f, 0.5f })
        {
            c.M.Box(material, at + along * (s * (length - 0.012f)) + outward * (reach * 0.5f - 0.002f), new Vector3(0.012f, 0.014f, reach - 0.004f), face);
        }
    }

    /// <summary>
    /// A UV offset that lands a board on one plank of its photo, so no joint between planks runs along it: a wood_planks one
    /// (up to 17 cm wide) has four planks to its 0.8 m tile, wood_crate's (up to 9 cm) eighteen to 1.6 m.
    /// </summary>
    private static Vector2 PlankUv(Ctx c, int material)
    {
        (float pitch, int planks) = material == c.Mat("wood_crate") ? (1.6f / 18f, 18) : (0.2f, 4);
        return new Vector2(c.R(0f, 3f), -pitch * (c.Rng.Next(planks) + 0.5f));
    }

    /// <summary>
    /// A torus arc: the ring runs from <paramref name="a0"/> to <paramref name="a1"/> in the plane of
    /// <paramref name="u"/> (angle 0) and <paramref name="v"/> (angle π/2), round <paramref name="center"/>.
    /// </summary>
    private static void Ring(Ctx c, int material, Vector3 center, Vector3 u, Vector3 v, float radius, float tube, float a0, float a1, int segments, int sides)
    {
        Vector3 n = u.Cross(v).Normalized();
        Vector3 At(float a, float b, out Vector3 normal)
        {
            Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
            normal = radial * Mathf.Cos(b) + n * Mathf.Sin(b);
            return center + radial * radius + normal * tube;
        }

        for (int i = 0; i < segments; i++)
        {
            float s0 = Mathf.Lerp(a0, a1, (float)i / segments), s1 = Mathf.Lerp(a0, a1, (float)(i + 1) / segments);
            for (int j = 0; j < sides; j++)
            {
                float b0 = Mathf.Tau * j / sides, b1 = Mathf.Tau * (j + 1) / sides;
                Vector3 p00 = At(s0, b0, out Vector3 n00), p10 = At(s1, b0, out Vector3 n10);
                Vector3 p11 = At(s1, b1, out Vector3 n11), p01 = At(s0, b1, out Vector3 n01);
                var uv00 = new Vector2(s0 * radius, b0 * tube);
                var uv10 = new Vector2(s1 * radius, b0 * tube);
                var uv11 = new Vector2(s1 * radius, b1 * tube);
                var uv01 = new Vector2(s0 * radius, b1 * tube);
                // Wind each triangle clockwise seen from outside, whichever way u and v turn.
                if ((p10 - p00).Cross(p11 - p00).Dot(n00 + n11) > 0f)
                {
                    c.M.Smooth(material, p00, n00, uv00, p11, n11, uv11, p10, n10, uv10);
                    c.M.Smooth(material, p00, n00, uv00, p01, n01, uv01, p11, n11, uv11);
                }
                else
                {
                    c.M.Smooth(material, p00, n00, uv00, p10, n10, uv10, p11, n11, uv11);
                    c.M.Smooth(material, p00, n00, uv00, p11, n11, uv11, p01, n01, uv01);
                }
            }
        }
    }

    private static void Arc(List<Vector2> points, Vector2 center, float radius, float a0, float a1, int steps)
    {
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(a0, a1, (float)i / steps);
            points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
    }

    private static Vector2[] Circle(float radius, int segments)
    {
        var points = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Tau * i / segments;
            points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        return points;
    }

    private static Basis RandomTilt(Ctx c, float tilt) =>
        new Basis(Vector3.Up, c.R(0f, Mathf.Tau)) * new Basis(Vector3.Right, c.R(-tilt, tilt)) * new Basis(Vector3.Forward, c.R(-tilt, tilt));

    /// <summary>What a recipe works from: the mesh, the prop type's colliders, a seeded random stream and the kit's materials.</summary>
    private sealed class Ctx
    {
        private readonly Func<string, int> _material;

        public Ctx(ShapeMesh mesh, PropType type, int seed, Func<string, int> material)
        {
            M = mesh;
            Type = type;
            Rng = new Random(seed);
            _material = material;
        }

        public ShapeMesh M { get; }

        public PropType Type { get; }

        public Random Rng { get; }

        public int Count => Type.Colliders.Count;

        /// <summary>The first collider's material: what the prop is mostly made of.</summary>
        public int Default => Type.Colliders[0].Material.Index;

        /// <summary>A kit material by id, or <see cref="Default"/> if the kit has none by that name.</summary>
        public int Mat(string id)
        {
            int index = _material(id);
            return index >= 0 ? index : Default;
        }

        public bool IsCylinder(int i) => Type.Colliders[i].Kind == PrimitiveKind.Cylinder;

        /// <summary>Whether paint meets collider <paramref name="i"/> (false: it only keeps feet in, like a railing).</summary>
        public bool Paints(int i) => Type.Colliders[i].Paint;

        public Vector3 Center(int i = 0) => Type.Colliders[i].Center.ToGodot();

        public Basis Rot(int i = 0)
        {
            System.Numerics.Quaternion q = Type.Colliders[i].Rotation;
            return new Basis(new Quaternion(q.X, q.Y, q.Z, q.W));
        }

        /// <summary>A box collider's size, or a cylinder's (diameter, height, diameter) along its own axes.</summary>
        public Vector3 Size(int i = 0)
        {
            Vector3 h = Type.Colliders[i].HalfExtents.ToGodot();
            return IsCylinder(i) ? new Vector3(h.X * 2f, h.Y * 2f, h.X * 2f) : h * 2f;
        }

        public float Radius(int i = 0) => Type.Colliders[i].HalfExtents.X;

        public float Height(int i = 0) => Type.Colliders[i].HalfExtents.Y * 2f;

        public float R(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

        public bool Chance(float p) => Rng.NextDouble() < p;

        /// <summary>One of these materials, each with its share of the chances (they should add up to 1).</summary>
        public int Pick(params (float Share, int Material)[] choices)
        {
            double roll = Rng.NextDouble();
            foreach ((float share, int material) in choices)
            {
                if ((roll -= share) < 0.0)
                {
                    return material;
                }
            }

            return choices[0].Material;
        }
    }
}
