using System;
using System.Collections.Generic;
using Godot;
using Pb.Sim.Data;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// The roofs' finish: the gables, barge boards, ridge and milky sheets of a pitched roof (kit/buildings roof "pitch"), whose
/// slopes the level kit builds; the coping on a parapet and the band round a flat roof's edge ("trim"); and what stands on a
/// flat roof ("roofPlant").
/// </summary>
public static partial class BuildingDetails
{
    /// <summary>What the milky sheets and the rooflights' glass are drawn in.</summary>
    private const string RooflightMaterial = "rooflight";

    /// <summary>Barge and fascia boards: how thick, and how deep the ones up the gables are (m).</summary>
    private const float BoardThickness = 0.028f, BargeDepth = 0.17f;

    /// <summary>A coping's height, and how far it overhangs its parapet each side; its stones' length and the joints between them (m).</summary>
    private const float CopingHeight = 0.07f, CopingReach = 0.045f, CopingLength = 1.8f, Joint = 0.008f;

    /// <summary>A parapet's thickness, as the level kit builds it (m).</summary>
    private const float ParapetThickness = 0.2f;

    /// <summary>The band round a flat roof: its sheets' length, and how far out it stands, clear of the gutter behind it (m).</summary>
    private const float FasciaLength = 3.6f, FasciaReach = 0.1f;

    private sealed partial class Building
    {
        /// <summary>
        /// What finishes a pitched roof: a gable's face at each end over the boxes paint breaks on, boards round the eaves and
        /// up the gables, a capping along the ridge, and milky sheets let into the slopes.
        /// </summary>
        public void Pitch(PitchDef pitch, int sheets, int gables, int trim, int milky)
        {
            bool alongX = _roof.Size.X >= _roof.Size.Y;
            float u0 = alongX ? _roof.Position.X : _roof.Position.Y, u1 = alongX ? _roof.End.X : _roof.End.Y;
            float v0 = alongX ? _roof.Position.Y : _roof.Position.X, v1 = alongX ? _roof.End.Y : _roof.End.X;
            float ridge = (v0 + v1) * 0.5f, span = (v1 - v0) * 0.5f, peak = _roofTop + pitch.Rise_m;
            Vector3 Plan(float u, float y, float v) => alongX ? new Vector3(u, y, v) : new Vector3(v, y, u);
            Vector3 run = alongX ? Vector3.Right : Vector3.Back;
            float slope = MathF.Atan2(pitch.Rise_m, span);

            foreach (float end in new[] { -1f, 1f })
            {
                float face = end < 0f ? u0 + KitGeometry.GableInset : u1 - KitGeometry.GableInset;
                Vector3 outward = _turn * (run * end);
                ShapeMesh mesh = Mesh(Plan(face, _roofTop, ridge), _roofBottom);
                Vector3 across = Vector3.Up.Cross(outward);
                Vector2 Uv(Vector3 p) => new(p.Dot(across), p.Y);
                Vector3 a = World(Plan(face, _roofTop - 0.01f, v0)), b = World(Plan(face, _roofTop - 0.01f, v1)), c = World(Plan(face, peak, ridge));
                // Clockwise seen from outside.
                if ((c - a).Cross(b - a).Dot(outward) > 0f)
                {
                    (a, b) = (b, a);
                }

                mesh.Tri(gables, a, c, b, outward, Uv(a), Uv(c), Uv(b));
                if (pitch.Open)
                {
                    // Seen from inside as well.
                    Vector3 back = outward * -KitGeometry.GableThickness;
                    mesh.Tri(gables, a + back, b + back, c + back, -outward, Uv(a), Uv(b), Uv(c));
                }

                if (trim < 0)
                {
                    continue;
                }

                // The barge boards, their tops a little above the slopes they cover the ends of, and the board under them.
                float at = (end < 0f ? u0 : u1) + end * BoardThickness * 0.3f;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 eave = Plan(at, _roofTop, side < 0f ? v0 : v1), top = Plan(at, peak, ridge);
                    Vector3 up = (top - eave).Normalized(), normal = up.Cross(run) * (up.Cross(run).Y < 0f ? -1f : 1f);
                    Vector3 middle = (eave + top) * 0.5f + normal * (0.025f - BargeDepth * 0.5f);
                    Bevelled(mesh, trim, middle, new Vector3(BoardThickness, BargeDepth, eave.DistanceTo(top) + 0.03f), new Basis(up.Cross(normal) * -1f, normal, up).Orthonormalized());
                }

                float height = _roofTop - _roofBottom + 0.02f;
                Bevelled(mesh, trim, Plan(at, _roofTop - height * 0.5f + 0.005f, ridge), Plan(BoardThickness, height, 2f * span + 2f * BoardThickness), Basis.Identity);
            }

            // The eaves' boards and the ridge, in lengths, each in the mesh of where it is.
            float length = u1 - u0;
            int pieces = Math.Max(1, (int)MathF.Ceiling(length / FasciaLength));
            for (int i = 0; i < pieces; i++)
            {
                float from = u0 + length * i / pieces, to = u0 + length * (i + 1) / pieces, mid = (from + to) * 0.5f;
                if (trim >= 0)
                {
                    float height = _roofTop - _roofBottom + 0.02f;
                    foreach (float v in new[] { v0 - BoardThickness * 0.3f, v1 + BoardThickness * 0.3f })
                    {
                        Vector3 board = Plan(mid, _roofTop - height * 0.5f + 0.005f, v);
                        Bevelled(Mesh(board, _roofBottom), trim, board, Plan(to - from - Joint, height, BoardThickness), Basis.Identity);
                    }
                }

                // The ridge: a capping folded over it, each leg lying on its slope, and none where the slope has fallen in.
                foreach (float side in new[] { -1f, 1f })
                {
                    const float leg = 0.2f;
                    Vector3 down = Plan(0f, -MathF.Sin(slope), side * MathF.Cos(slope));
                    Vector3 normal = Plan(0f, MathF.Cos(slope), side * MathF.Sin(slope));
                    foreach ((float a, float b) in Unholed(from, to, ridge + side * 0.05f, alongX))
                    {
                        Vector3 crown = Plan((a + b) * 0.5f, peak, ridge);
                        Bevelled(Mesh(crown, _roofBottom), trim >= 0 ? trim : sheets, crown + down * (leg * 0.5f - 0.01f) + normal * 0.012f,
                            new Vector3(b - a + 0.01f, 0.026f, leg), new Basis(normal.Cross(down), normal, down));
                    }
                }
            }

            if (milky >= 0 && pitch.Rooflights > 0)
            {
                float reach = span / MathF.Cos(slope);
                for (int i = 0; i < pitch.Rooflights; i++)
                {
                    float u = u0 + length * (i + 0.5f) / pitch.Rooflights;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector3 at = Plan(u, _roofTop + pitch.Rise_m * 0.48f, ridge + side * span * 0.52f);
                        if (Over(at, 0.9f))
                        {
                            continue;
                        }

                        Vector3 down = Plan(0f, -MathF.Sin(slope), side * MathF.Cos(slope));
                        Vector3 normal = Plan(0f, MathF.Cos(slope), side * MathF.Sin(slope));
                        Box(Mesh(at, _roofBottom), milky, at + normal * 0.004f, new Vector3(1.1f, 0.02f, reach * 0.62f), new Basis(normal.Cross(down), normal, down));
                    }
                }
            }
        }

        /// <summary>
        /// What's left of a length along the roof, <paramref name="from"/> to <paramref name="to"/>, once its holes are cut out
        /// of it (at <paramref name="across"/>, the other way over the roof).
        /// </summary>
        private List<(float From, float To)> Unholed(float from, float to, float across, bool alongX)
        {
            var left = new List<(float From, float To)> { (from, to) };
            foreach (Rect2 hole in _holes)
            {
                (float u0, float u1, float v0, float v1) = alongX
                    ? (hole.Position.X, hole.End.X, hole.Position.Y, hole.End.Y) : (hole.Position.Y, hole.End.Y, hole.Position.X, hole.End.X);
                if (across <= v0 || across >= v1)
                {
                    continue;
                }

                for (int i = left.Count - 1; i >= 0; i--)
                {
                    (float a, float b) = left[i];
                    if (u1 <= a || u0 >= b)
                    {
                        continue;
                    }

                    left.RemoveAt(i);
                    if (b - u1 > 0.02f)
                    {
                        left.Insert(i, (u1, b));
                    }

                    if (u0 - a > 0.02f)
                    {
                        left.Insert(i, (a, u0));
                    }
                }
            }

            return left;
        }

        /// <summary>Whether a plan point is over one of the roof's holes, give or take <paramref name="margin"/>.</summary>
        private bool Over(Vector3 plan, float margin)
        {
            foreach (Rect2 hole in _holes)
            {
                if (hole.Grow(margin).HasPoint(new Vector2(plan.X, plan.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The four edges of the roof, each as its middle, its direction, the way out and its length.</summary>
        private IEnumerable<(Vector2 Middle, Vector2 Along, Vector2 Out, float Length)> Edges()
        {
            Vector2 c = _roof.GetCenter(), h = _roof.Size * 0.5f;
            yield return (new Vector2(c.X, _roof.Position.Y), Vector2.Right, Vector2.Up, 2f * h.X);
            yield return (new Vector2(c.X, _roof.End.Y), Vector2.Right, Vector2.Down, 2f * h.X);
            yield return (new Vector2(_roof.Position.X, c.Y), Vector2.Down, Vector2.Left, 2f * h.Y);
            yield return (new Vector2(_roof.End.X, c.Y), Vector2.Down, Vector2.Right, 2f * h.Y);
        }

        /// <summary>Coping stones along the top of the parapet, overhanging it each side, with a joint between each two.</summary>
        public void Coping(int material)
        {
            float top = _roofTop + _def.Roof!.Parapet_m;
            foreach ((Vector2 middle, Vector2 along, Vector2 outward, float edge) in Edges())
            {
                // The sides along x run over the corners; the others stop at them.
                float length = along.X != 0f ? edge + 2f * CopingReach : edge - 2f * (ParapetThickness + CopingReach);
                Pieces(material, middle - outward * (ParapetThickness * 0.5f), along, length, CopingLength, top + CopingHeight * 0.5f - 0.005f,
                    CopingHeight, ParapetThickness + 2f * CopingReach);
            }
        }

        /// <summary>A band of sheet round a flat roof's edge, over the gutters, with a capping along its top.</summary>
        public void Fascia(int material, float depth)
        {
            float top = _roofTop + 0.07f;
            foreach ((Vector2 middle, Vector2 along, Vector2 outward, float edge) in Edges())
            {
                float length = edge + 2f * FasciaReach;
                Pieces(material, middle + outward * FasciaReach, along, length, FasciaLength, top - depth * 0.5f, depth, 0.025f);
                Pieces(material, middle + outward * (FasciaReach * 0.5f), along, length + 0.04f, FasciaLength * 2f, top + 0.008f, 0.02f, FasciaReach + 0.06f);
            }
        }

        /// <summary>A run of pieces about <paramref name="each"/> long, end to end with a joint between them.</summary>
        private void Pieces(int material, Vector2 middle, Vector2 along, float length, float each, float y, float height, float depth)
        {
            int count = Math.Max(1, (int)MathF.Round(length / each));
            float piece = length / count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = middle + along * (piece * (i + 0.5f) - length * 0.5f);
                var at = new Vector3(p.X, y, p.Y);
                Vector3 size = along.X != 0f ? new Vector3(piece - Joint, height, depth) : new Vector3(depth, height, piece - Joint);
                Bevelled(Mesh(at, _roofBottom), material, at, size, Basis.Identity, 0.012f);
            }
        }

        /// <summary>
        /// Cooling units, cowled vents, ducts and rooflights on a flat roof, spread clear of its holes, its edges and each
        /// other. <paramref name="random"/> is their own, so changing them moves nothing else on the building.
        /// </summary>
        public void Plant(RoofPlantDef plant, int casing, int dark, int glass, Random random)
        {
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var taken = new List<Rect2>();
            // Room for something of this size in plan, or null when there's none left.
            Vector2? Room(Vector2 size)
            {
                const float edge = 0.9f;
                Rect2 free = _roof.Grow(-edge);
                for (int tries = 0; tries < 40; tries++)
                {
                    if (free.Size.X <= size.X || free.Size.Y <= size.Y)
                    {
                        return null;
                    }

                    var at = new Vector2(R(free.Position.X + size.X * 0.5f, free.End.X - size.X * 0.5f), R(free.Position.Y + size.Y * 0.5f, free.End.Y - size.Y * 0.5f));
                    var rect = new Rect2(at - size * 0.5f, size);
                    bool clear = true;
                    foreach (Rect2 other in taken)
                    {
                        clear &= !other.Grow(0.5f).Intersects(rect);
                    }

                    foreach (Rect2 hole in _holes)
                    {
                        clear &= !hole.Grow(0.6f).Intersects(rect);
                    }

                    if (clear)
                    {
                        taken.Add(rect);
                        return at;
                    }
                }

                return null;
            }

            bool alongX = _roof.Size.X >= _roof.Size.Y;
            Vector2 Long(float along, float across) => alongX ? new Vector2(along, across) : new Vector2(across, along);
            for (int i = 0; i < plant.Ducts; i++)
            {
                float length = MathF.Min(R(5f, 9f), (alongX ? _roof.Size.X : _roof.Size.Y) * 0.4f);
                if (Room(Long(length, 0.8f)) is { } at)
                {
                    Duct(casing, dark, at, Long(1f, 0f), length);
                }
            }

            for (int i = 0; i < plant.Units; i++)
            {
                if (Room(Long(2.1f, 1.3f)) is { } at)
                {
                    CoolingUnit(casing, dark, at, Long(1f, 0f), R(1.0f, 1.35f));
                }
            }

            for (int i = 0; i < plant.Rooflights; i++)
            {
                if (Room(new Vector2(1.8f, 1.8f)) is { } at)
                {
                    Rooflight(casing, glass, at);
                }
            }

            for (int i = 0; i < plant.Vents; i++)
            {
                if (Room(new Vector2(0.5f, 0.5f)) is { } at)
                {
                    Vent(casing, at, R(0.6f, 1.2f), R(0.07f, 0.13f));
                }
            }
        }

        /// <summary>A cooling unit on two rails: a cased box with louvres down its long sides and a guarded fan in the top.</summary>
        private void CoolingUnit(int casing, int dark, Vector2 at, Vector2 along, float height)
        {
            var turn = new Basis(new Vector3(along.X, 0f, along.Y), Vector3.Up, new Vector3(-along.Y, 0f, along.X));
            Vector3 foot = new(at.X, _roofTop, at.Y);
            ShapeMesh mesh = Mesh(foot, _roofBottom);
            Vector3 On(float x, float y, float z) => foot + turn * new Vector3(x, y, z);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                Box(mesh, dark, On(x, 0.06f, 0f), new Vector3(0.1f, 0.12f, 1.2f), turn);
            }

            float middle = 0.12f + height * 0.5f;
            Bevelled(mesh, casing, On(0f, middle, 0f), new Vector3(1.9f, height, 1.05f), turn, 0.02f);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(mesh, dark, On(0f, middle, side * 0.527f), new Vector3(1.6f, height - 0.3f, 0.006f), turn);
                Basis slat = turn * new Basis(Vector3.Right, side * 0.7f);
                int slats = (int)((height - 0.34f) / 0.11f);
                for (int i = 0; i < slats; i++)
                {
                    Box(mesh, casing, On(0f, 0.34f + i * 0.11f, side * 0.54f), new Vector3(1.6f, 0.07f, 0.008f), slat);
                }
            }

            // The fan's ring, what's dark inside it, and the guard's bars.
            foreach (float x in new[] { -0.46f, 0.46f })
            {
                Vector3 fan = On(x, 0.12f + height, 0f);
                mesh.Cylinder(casing, World(fan + Vector3.Up * 0.05f), _turn, 0.4f, 0.1f, 18, caps: false);
                mesh.Cylinder(dark, World(fan + Vector3.Up * 0.03f), _turn, 0.395f, 0.05f, 18);
                for (int i = -3; i <= 3; i++)
                {
                    float z = i * 0.11f, half = MathF.Sqrt(0.16f - z * z);
                    Box(mesh, casing, fan + turn * new Vector3(0f, 0.1f, z), new Vector3(2f * half, 0.012f, 0.012f), turn);
                }
            }
        }

        /// <summary>A vent pipe up through the roof with a cowl on it.</summary>
        private void Vent(int casing, Vector2 at, float height, float radius)
        {
            Vector3 foot = new(at.X, _roofTop, at.Y);
            ShapeMesh mesh = Mesh(foot, _roofBottom);
            mesh.Lathe(casing, World(foot), _turn, new[]
            {
                new Vector2(radius * 2f, 0f), new Vector2(radius * 1.15f, 0.12f), new Vector2(radius, 0.12f), new Vector2(radius, 0.12f),
                new Vector2(radius, height), new Vector2(radius, height), new Vector2(radius * 1.9f, height + radius * 0.3f), new Vector2(radius * 1.9f, height + radius * 0.3f),
                new Vector2(radius * 1.9f, height + radius * 0.9f), new Vector2(radius * 1.2f, height + radius * 1.7f), new Vector2(0f, height + radius * 2f),
            }, 14);
        }

        /// <summary>A square duct along the roof on feet, flanged where its lengths join, turning down through the roof at each end.</summary>
        private void Duct(int casing, int dark, Vector2 at, Vector2 along, float length)
        {
            const float size = 0.5f, clear = 0.4f;
            var turn = new Basis(new Vector3(along.X, 0f, along.Y), Vector3.Up, new Vector3(-along.Y, 0f, along.X));
            Vector3 foot = new(at.X, _roofTop, at.Y);
            ShapeMesh mesh = Mesh(foot, _roofBottom);
            Vector3 On(float x, float y, float z) => foot + turn * new Vector3(x, y, z);
            float y = clear + size * 0.5f;
            Bevelled(mesh, casing, On(0f, y, 0f), new Vector3(length, size, size), turn, 0.01f);
            foreach (float end in new[] { -1f, 1f })
            {
                Bevelled(mesh, casing, On(end * (length * 0.5f - size * 0.5f), clear * 0.5f, 0f), new Vector3(size, clear + 0.02f, size), turn, 0.01f);
                Box(mesh, casing, On(end * (length * 0.5f - size * 0.5f), 0.03f, 0f), new Vector3(size + 0.14f, 0.06f, size + 0.14f), turn);
            }

            int joints = Math.Max(1, (int)MathF.Round(length / 1.25f));
            for (int i = 1; i < joints; i++)
            {
                float x = -length * 0.5f + length * i / joints;
                Box(mesh, casing, On(x, y, 0f), new Vector3(0.035f, size + 0.06f, size + 0.06f), turn);
                if (i % 2 == 0)
                {
                    foreach (float z in new[] { -0.2f, 0.2f })
                    {
                        Box(mesh, dark, On(x + 0.1f, clear * 0.5f, z), new Vector3(0.04f, clear, 0.04f), turn);
                    }
                }
            }
        }

        /// <summary>A rooflight: a kerb with a shallow pyramid of glass on it, its bars along the edges.</summary>
        private void Rooflight(int casing, int glass, Vector2 at)
        {
            const float half = 0.75f, kerb = 0.28f, rise = 0.3f;
            Vector3 foot = new(at.X, _roofTop, at.Y);
            ShapeMesh mesh = Mesh(foot, _roofBottom);
            foreach (float side in new[] { -1f, 1f })
            {
                Bevelled(mesh, casing, foot + new Vector3(side * half, kerb * 0.5f, 0f), new Vector3(0.09f, kerb, 2f * half + 0.09f), Basis.Identity);
                Bevelled(mesh, casing, foot + new Vector3(0f, kerb * 0.5f, side * half), new Vector3(2f * half - 0.09f, kerb, 0.09f), Basis.Identity);
            }

            Vector3 peak = foot + Vector3.Up * (kerb + rise);
            var corners = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                corners[i] = foot + new Vector3(i is 0 or 3 ? -half : half, kerb, i < 2 ? -half : half);
                Bar(mesh, casing, corners[i], peak, 0.04f);
            }

            for (int i = 0; glass >= 0 && i < 4; i++)
            {
                Vector3 a = World(corners[i]), b = World(corners[(i + 1) % 4]), c = World(peak);
                Vector3 normal = (b - a).Cross(c - a).Normalized();
                // Clockwise seen from outside, which is up.
                (Vector3 p, Vector3 q) = normal.Y > 0f ? (b, a) : (a, b);
                normal *= normal.Y > 0f ? 1f : -1f;
                mesh.Tri(glass, p, q, c, normal, new Vector2(2f * half, 0f), Vector2.Zero, new Vector2(half, half));
            }
        }
    }
}
