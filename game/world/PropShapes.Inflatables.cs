using System;
using Godot;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// The Sports Ground's inflatable bunkers (kit/props.jsonc shapes "inflatable" and "inflatable_rolls"): each collider drawn
/// as an air-filled one of its shape (<see cref="BunkerShapes"/>: a can, a tower, a cake, a brick or wing, a wedge, a lying
/// tube, a barrier of rolls), in its material's nylon with white panels, pegged down where it stands on the ground. A piece
/// standing on another (a temple's roof) has no pegs. They keep to their colliders, so paint lands on what you see.
/// </summary>
public static partial class PropShapes
{
    /// <summary>The kit material of a bunker's contrasting panels.</summary>
    private const string PanelFabric = "nylon_white";

    private static void Inflatable(Ctx c) => Inflate(c, rolls: false);

    private static void InflatableRolls(Ctx c) => Inflate(c, rolls: true);

    private static void Inflate(Ctx c, bool rolls)
    {
        for (int i = 0; i < c.Count; i++)
        {
            PropColliderTemplate collider = c.Type.Colliders[i];
            // Asked for by its id, so a field's own colours can stand in for the prop's (FieldDressing.Fabrics).
            var look = new BunkerShapes.Look(c.Mat(collider.MaterialId), c.Mat(PanelFabric), c.Mat("strap_black"), c.Mat("steel_galvanised"),
                new Vector2(MathF.Round(c.R(0f, 60f)), MathF.Round(c.R(0f, 60f))));
            Vector3 size = c.Size(i);
            Basis rot = c.Rot(i);
            // Built standing on its own foot (y = 0) and placed so its middle is the collider's.
            float halfUp = collider.Kind == PrimitiveKind.Capsule ? collider.HalfExtents.X : collider.HalfExtents.Y;
            Vector3 foot = c.Center(i) - rot.Y * halfUp;
            bool pegged = foot.Y < 0.05f;
            var part = new ShapeMesh();
            float radius = collider.HalfExtents.X, height = collider.HalfExtents.Y * 2f;
            switch (collider.Kind)
            {
                case PrimitiveKind.Cylinder when radius > height * 0.7f:
                    BunkerShapes.Cake(part, radius, height, look, pegged);
                    break;
                case PrimitiveKind.Cylinder:
                    BunkerShapes.Can(part, radius, height, look, height > 2f, pegged);
                    break;
                case PrimitiveKind.Wedge:
                    BunkerShapes.Wedge(part, size, look, pegged);
                    break;
                case PrimitiveKind.Capsule:
                    BunkerShapes.Tube(part, radius, collider.HalfExtents.Z * 2f, look, pegged);
                    break;
                default:
                    if (rolls)
                    {
                        BunkerShapes.Rolls(part, size, look, pegged);
                    }
                    else
                    {
                        BunkerShapes.Brick(part, size, look, c.Count == 1, pegged);
                    }

                    break;
            }

            c.M.Absorb(part, new Transform3D(rot, foot), m => m, sewn: true);
        }
    }
}
