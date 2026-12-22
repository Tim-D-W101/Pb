using System;
using System.Collections.Generic;
using Godot;
using Pb.Sim.Data;

namespace Pb.Game.World;

/// <summary>
/// The finish on the outside walls (kit/buildings "trim", and "board" on their lettering): sills thrown clear of the wall
/// under the windows, lintels over them and the doors, a surround round each door, a plinth, the flashings of clad walls,
/// and sign boards. They stand at most a few centimetres proud, so paint still breaks where the wall is seen to be.
/// </summary>
public static partial class BuildingDetails
{
    /// <summary>How far the board behind a sign's lettering stands off its wall (m); the lettering goes on its face.</summary>
    public const float BoardDepth = 0.03f;

    /// <summary>A sill's height, how far it's thrown clear of the wall, and how far it runs past the window's sides (m).</summary>
    private const float SillHeight = 0.06f, SillReach = 0.045f, SillEar = 0.07f;

    /// <summary>A lintel's height, how far it stands proud, and what it bears on past the opening's sides (m).</summary>
    private const float LintelHeight = 0.2f, LintelReach = 0.012f, LintelBearing = 0.15f;

    /// <summary>A door surround's width and how far it stands proud (m).</summary>
    private const float SurroundWidth = 0.1f, SurroundReach = 0.022f;

    /// <summary>A doorstep's top stands this far above the ground, and it runs this far out from the wall (m).</summary>
    private const float StepHeight = 0.025f, StepReach = 0.34f;

    /// <summary>A plinth stands this proud (m), and the flashings on a clad wall this wide and proud.</summary>
    private const float PlinthReach = 0.022f, FlashingWidth = 0.09f, FlashingReach = 0.012f;

    /// <summary>An opening wider than this is a bay for lorries, with steel up its corners to this height (m).</summary>
    private const float BayWidth = 2.4f, GuardHeight = 1.15f, GuardWidth = 0.12f, GuardReach = 0.01f;

    /// <summary>How rounded the trim's edges are (m).</summary>
    private const float TrimBevel = 0.008f;

    private sealed partial class Building
    {
        /// <summary>One straight side of a closed outside wall, in plan: from A along Dir, facing Out.</summary>
        private readonly record struct Side(WallDef Wall, int Segment, Vector2 A, Vector2 Dir, Vector2 Out, float Length, float Base, float Height)
        {
            /// <summary>The plan point <paramref name="t"/> along the side and <paramref name="y"/> up, <paramref name="off"/> out from the wall's face.</summary>
            public Vector3 At(float t, float y, float off)
            {
                Vector2 p = A + Dir * t + Out * (Wall.Thickness_m * 0.5f + off);
                return new Vector3(p.X, y, p.Y);
            }

            /// <summary>X along the wall, Y up, Z out of it.</summary>
            public Basis Turn => new(Vector3.Up.Cross(Outward), Vector3.Up, Outward);

            public Vector3 Outward => new(Out.X, 0f, Out.Y);
        }

        /// <summary>The sides of the closed walls that have the weather on their outer face.</summary>
        private IEnumerable<Side> OutsideWalls()
        {
            foreach (WallDef w in _def.Walls)
            {
                if (!w.Closed || w.Style == WallStyle.Railing)
                {
                    continue;
                }

                float area = 0f;
                for (int s = 0; s < w.SegmentCount; s++)
                {
                    Vector2 p = Corner(w, s), q = Corner(w, s + 1);
                    area += p.X * q.Y - q.X * p.Y;
                }

                float from = _def.WallBase(w), height = MathF.Min(_def.WallHeight(w), _roofBottom - from);
                for (int s = 0; s < w.SegmentCount; s++)
                {
                    Vector2 a = Corner(w, s), b = Corner(w, s + 1);
                    float length = a.DistanceTo(b);
                    if (length < 0.4f)
                    {
                        continue;
                    }

                    Vector2 dir = (b - a) / length;
                    // Out is to the right of the way round for a wall listed anticlockwise in plan.
                    Vector2 outward = new Vector2(dir.Y, -dir.X) * (area > 0f ? 1f : -1f);
                    if (!Indoors((a + b) * 0.5f + outward * 0.8f))
                    {
                        yield return new Side(w, s, a, dir, outward, length, from, height);
                    }
                }
            }
        }

        private static Vector2 Corner(WallDef w, int i) => new(w.Points_m[i % w.Points_m.Length][0], w.Points_m[i % w.Points_m.Length][1]);

        /// <summary>Whether a plan point is inside the building: a closed wall within another (a room, a shaft) has no weather on it.</summary>
        private bool Indoors(Vector2 p)
        {
            foreach (WallDef w in _def.Walls)
            {
                if (!w.Closed || w.Style == WallStyle.Railing)
                {
                    continue;
                }

                bool inside = false;
                for (int s = 0; s < w.SegmentCount; s++)
                {
                    Vector2 a = Corner(w, s), b = Corner(w, s + 1);
                    if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                    {
                        inside = !inside;
                    }
                }

                if (inside)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The trim round the outside walls; <paramref name="material"/> resolves a kit material's id.</summary>
        public void Trim(TrimDef trim, Func<string, int> material)
        {
            int Of(string? id) => id is null ? -1 : material(id);
            int sills = Of(trim.Sills), lintels = Of(trim.Lintels), doors = Of(trim.Doors), plinth = Of(trim.Plinth), flashings = Of(trim.Flashings),
                guards = Of(trim.Guards);
            foreach (Side side in OutsideWalls())
            {
                // Sheets on the upper walls, or on all of them where the building has no lintels, are finished with flashings.
                bool clad = flashings >= 0 && (side.Base > 0.5f || lintels < 0);
                foreach (OpeningDef o in side.Wall.Openings ?? Array.Empty<OpeningDef>())
                {
                    if (o.Segment != side.Segment)
                    {
                        continue;
                    }

                    // A gap goes up to the top of its wall: nothing over it but the next wall.
                    bool open = float.IsNaN(o.Height_m) || o.Kind == OpeningKind.Gap;
                    float foot = side.Base + o.Sill_m, head = open ? side.Base + side.Height : foot + o.Height_m;
                    if (o.Kind == OpeningKind.Window)
                    {
                        if (clad)
                        {
                            Flash(side, flashings, o.At_m, o.Width_m, foot, head);
                        }
                        else if (lintels >= 0 && head + LintelHeight <= side.Base + side.Height + 0.05f)
                        {
                            Panel(side, lintels, o.At_m, head + LintelHeight * 0.5f, o.Width_m + 2f * LintelBearing, LintelHeight, LintelReach);
                        }

                        if ((clad ? flashings : sills) is var sill and >= 0)
                        {
                            Sill(side, sill, o, foot);
                        }
                    }
                    else
                    {
                        bool bay = o.Width_m > BayWidth;
                        if (o.Kind == OpeningKind.Door && !bay && MathF.Abs(foot) < 0.05f && Math.Max(plinth, sills) is var stone and >= 0)
                        {
                            Doorstep(side, stone, o);
                        }

                        if (open)
                        {
                            // Only its corners are guarded, below.
                        }
                        else if (clad)
                        {
                            Flash(side, flashings, o.At_m, o.Width_m, foot, head);
                        }
                        else
                        {
                            if (doors >= 0 && !bay)
                            {
                                Surround(side, doors, o, foot, head);
                            }

                            float over = doors >= 0 && !bay ? head + SurroundWidth : head;
                            if (lintels >= 0 && over + LintelHeight <= side.Base + side.Height + 0.05f)
                            {
                                Panel(side, lintels, o.At_m, over + LintelHeight * 0.5f, o.Width_m + 2f * LintelBearing, LintelHeight, LintelReach);
                            }
                        }

                        if (guards >= 0 && bay && foot < 1.6f)
                        {
                            Guard(side, guards, o.At_m - o.Width_m * 0.5f, 1f, foot);
                            Guard(side, guards, o.At_m + o.Width_m * 0.5f, -1f, foot);
                        }
                    }
                }

                if (clad)
                {
                    // Down the corner at the side's start (the side before it brings its own half), and along the foot of the sheets.
                    float top = side.Base + side.Height;
                    foreach (float t in new[] { FlashingWidth * 0.5f - side.Wall.Thickness_m * 0.5f, side.Length + side.Wall.Thickness_m * 0.5f - FlashingWidth * 0.5f })
                    {
                        Panel(side, flashings, t, (side.Base + top) * 0.5f, FlashingWidth, side.Height, FlashingReach);
                    }

                    if (side.Base > 0.5f)
                    {
                        Strip(side, flashings, side.Base + 0.03f, 0.07f, 0.03f, side.Base - 0.1f, side.Base + 0.1f);
                    }
                }

                if (plinth >= 0 && side.Base < 0.1f)
                {
                    Strip(side, plinth, side.Base + trim.Plinth_m * 0.5f - 0.1f, trim.Plinth_m + 0.2f, PlinthReach, side.Base, side.Base + trim.Plinth_m);
                }
            }
        }

        /// <summary>A flat piece on the wall's outer face, <paramref name="reach"/> proud, centred <paramref name="t"/> along it at height <paramref name="y"/>.</summary>
        private void Panel(Side side, int material, float t, float y, float width, float height, float reach)
        {
            // Let into the wall, so there's no gap behind it.
            const float set = 0.03f;
            Vector3 at = side.At(t, y, (reach - set) * 0.5f);
            Bevelled(Mesh(at, _roofBottom), material, at, new Vector3(width, height, reach + set), side.Turn);
        }

        /// <summary>A strip along the whole side, broken where an opening crosses the heights <paramref name="from"/> to <paramref name="to"/>.</summary>
        private void Strip(Side side, int material, float y, float height, float reach, float from, float to)
        {
            var breaks = new List<(float From, float To)>();
            foreach (OpeningDef o in side.Wall.Openings ?? Array.Empty<OpeningDef>())
            {
                float foot = side.Base + o.Sill_m, head = float.IsNaN(o.Height_m) ? float.MaxValue : foot + o.Height_m;
                if (o.Segment == side.Segment && foot < to && head > from)
                {
                    breaks.Add((o.At_m - o.Width_m * 0.5f, o.At_m + o.Width_m * 0.5f));
                }
            }

            breaks.Sort((a, b) => a.From.CompareTo(b.From));
            // Round the corners, past the wall's own thickness.
            float past = side.Wall.Thickness_m * 0.5f + reach, start = -past;
            foreach ((float gapFrom, float gapTo) in breaks)
            {
                if (gapFrom - start > 0.05f)
                {
                    Panel(side, material, (start + gapFrom) * 0.5f, y, gapFrom - start, height, reach);
                }

                start = MathF.Max(start, gapTo);
            }

            float end = side.Length + past;
            if (end - start > 0.05f)
            {
                Panel(side, material, (start + end) * 0.5f, y, end - start, height, reach);
            }
        }

        /// <summary>A sill through the wall's thickness, its nose thrown clear of the face with an ear past each side of the window.</summary>
        private void Sill(Side side, int material, OpeningDef o, float foot)
        {
            float depth = side.Wall.Thickness_m * 0.5f;
            Vector3 inner = side.At(o.At_m, foot + 0.004f - SillHeight * 0.5f, -depth * 0.5f);
            Vector3 nose = side.At(o.At_m, foot + 0.004f - SillHeight * 0.5f, (SillReach - 0.03f) * 0.5f);
            ShapeMesh mesh = Mesh(nose, _roofBottom);
            Box(mesh, material, inner, new Vector3(o.Width_m, SillHeight, depth), side.Turn);
            Bevelled(mesh, material, nose, new Vector3(o.Width_m + 2f * SillEar, SillHeight, SillReach + 0.03f), side.Turn);
        }

        /// <summary>A surround down both sides of a doorway and across its head.</summary>
        private void Surround(Side side, int material, OpeningDef o, float foot, float head)
        {
            foreach (float end in new[] { -1f, 1f })
            {
                Panel(side, material, o.At_m + end * (o.Width_m + SurroundWidth) * 0.5f, (foot + head) * 0.5f, SurroundWidth, head - foot, SurroundReach);
            }

            Panel(side, material, o.At_m, head + SurroundWidth * 0.5f, o.Width_m + 2f * SurroundWidth, SurroundWidth, SurroundReach);
        }

        /// <summary>A stone step at an outside door on the ground: a slab let into the ground, low enough for feet and paint not to notice.</summary>
        private void Doorstep(Side side, int material, OpeningDef o)
        {
            Vector3 at = side.At(o.At_m, StepHeight - 0.06f, StepReach * 0.5f - 0.02f);
            Bevelled(Mesh(at, _roofBottom), material, at, new Vector3(o.Width_m + 2f * SurroundWidth, 0.12f, StepReach + 0.04f), side.Turn);
        }

        /// <summary>Flashings down the sides of an opening in sheets and over its head, the one over the head thrown further out.</summary>
        private void Flash(Side side, int material, float at, float width, float foot, float head)
        {
            foreach (float end in new[] { -1f, 1f })
            {
                Panel(side, material, at + end * (width + FlashingWidth) * 0.5f, (foot + head) * 0.5f, FlashingWidth, head - foot, FlashingReach);
            }

            Panel(side, material, at, head + FlashingWidth * 0.5f, width + 2f * FlashingWidth, FlashingWidth, FlashingReach * 2.2f);
        }

        /// <summary>A steel angle up a bay's corner at <paramref name="t"/>: one leg on the wall's face, one into the opening (<paramref name="inward"/>).</summary>
        private void Guard(Side side, int material, float t, float inward, float foot)
        {
            float y = foot + GuardHeight * 0.5f;
            Panel(side, material, t - inward * GuardWidth * 0.5f, y, GuardWidth, GuardHeight, GuardReach);
            Vector3 leg = side.At(t + inward * GuardReach * 0.5f, y, GuardReach - GuardWidth * 0.5f);
            Box(Mesh(leg, _roofBottom), material, leg, new Vector3(GuardReach, GuardHeight, GuardWidth), side.Turn);
        }

        /// <summary>A board behind each piece of the building's lettering that asks for one.</summary>
        public void Boards(StencilDef[] stencils, Func<string, int> material)
        {
            foreach (StencilDef s in stencils)
            {
                if (s.Board is null || material(s.Board) is not (var board and >= 0))
                {
                    continue;
                }

                var turn = new Basis(Vector3.Up, Mathf.DegToRad(s.Yaw_deg));
                var at = new Vector3(s.At_m[0], s.At_m[1], s.At_m[2]);
                float width = Markings.TextWidth(s) + s.Size_m * 0.7f, height = s.Size_m * 1.5f;
                ShapeMesh mesh = Mesh(at, _roofBottom);
                Bevelled(mesh, board, at + turn * new Vector3(0f, 0f, BoardDepth * 0.5f - 0.01f), new Vector3(width, height, BoardDepth + 0.02f), turn);
            }
        }

        private void Bevelled(ShapeMesh mesh, int material, Vector3 plan, Vector3 size, Basis rotation, float bevel = TrimBevel) =>
            mesh.Bevelled(material, World(plan), size, _turn * rotation, bevel, wear: 0.5f, uvOffset: Offset(plan));

        /// <summary>Somewhere of its own on the photo for each piece, so neighbours in a row don't show the same marks.</summary>
        private static Vector2 Offset(Vector3 plan) => new(plan.X * 0.73f + plan.Z * 1.31f, plan.Y * 0.57f + plan.X * 0.29f);
    }
}
