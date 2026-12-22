using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;
using SVector2 = System.Numerics.Vector2;
using SVector4 = System.Numerics.Vector4;

namespace Pb.Game.World;

/// <summary>
/// A sports field's pitch (the level's <c>field.dressing.pitch</c>): the ground material's photo of grass, mown in stripes,
/// worn to the soil where people start, stand and run, its lines and start boxes painted on, all by one shader
/// (pitch.gdshader) over a mask <see cref="PitchPainter"/> paints from the level itself, so a bunker that's moved takes its
/// worn patch with it. One quad and one draw call, as the plain ground is.
/// </summary>
public static class PitchGround
{
    /// <summary>Texels to a metre of the mask (7 cm each): the lines are drawn from how far off they are, so they're sharp all the same.</summary>
    private const float Sharp = 14f;

    /// <summary>The last pitch's mask, for its blades, which may be wanted later (a graphics preset picked in a round).</summary>
    private static (string Picture, ImageTexture Mask)? _mask;

    private static string Picture(LevelLayout level) => $"pitch {level.Id} {level.FieldLayout?.Id}";

    /// <summary>Begins painting the level's pitch on another core, if it has one, ahead of <see cref="For"/> (<see cref="PaintAhead"/>).</summary>
    public static void PaintEarly(LevelLayout level)
    {
        if (_mask?.Picture != Picture(level) && PlanOf(level) is { } plan)
        {
            PaintAhead.Begin(Picture(level), () => new PitchPainter(plan).Paint(ahead: true));
        }
    }

    /// <summary>The pitch's material, or null if the level isn't a field.</summary>
    public static Material? For(LevelLayout level) => Surface(level, "res://shaders/pitch.gdshader");

    /// <summary>The blades standing on it near the camera, in one draw call, or null if the level isn't a field or has none.</summary>
    public static Node3D? Blades(LevelLayout level)
    {
        if (level.FieldDressing?.Pitch is not { BladeSheets: > 0 } def || Surface(level, "res://shaders/pitch_blades.gdshader") is not { } material)
        {
            return null;
        }

        material.SetShaderParameter("sheets", (float)def.BladeSheets);
        material.SetShaderParameter("blade_m", def.BladeHeight_m);
        material.SetShaderParameter("cell_m", def.BladeSpacing_m);
        material.SetShaderParameter("reach_m", def.BladeReach_m);
        Pb.Sim.Collision.Aabb b = level.Bounds;
        var sheets = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = LevelBuilder.GroundMesh(new Vector2(b.Max.X - b.Min.X, b.Max.Z - b.Min.Z), new Vector3((b.Min.X + b.Max.X) * 0.5f, 0f, (b.Min.Z + b.Max.Z) * 0.5f)),
            InstanceCount = def.BladeSheets,
        };
        for (int k = 0; k < def.BladeSheets; k++)
        {
            sheets.SetInstanceTransform(k, new Transform3D(Basis.Identity, Vector3.Up * (def.BladeHeight_m * (k + 1) / def.BladeSheets)));
        }

        return new MultiMeshInstance3D
        {
            Name = "Blades", Multimesh = sheets, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static ShaderMaterial? Surface(LevelLayout level, string shader)
    {
        if (level.FieldDressing?.Pitch is not { } def || PlanOf(level) is not { } plan)
        {
            return null;
        }

        MaterialDef grass = level.GroundMaterial.Def;
        MaterialDef? worn = null;
        foreach (KitMaterial m in level.Materials)
        {
            if (m.Id == def.Worn)
            {
                worn = m.Def;
            }
        }

        var material = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        void Set(string name, Variant value) => material.SetShaderParameter(name, value);
        void Photo(string name, string? path)
        {
            Texture2D? photo = ArtFiles.Load<Texture2D>(path);
            Set($"has_{name}", photo is not null);
            if (photo is not null)
            {
                Set(name, photo);
            }
        }

        Photo("grass_tex", grass.Albedo);
        Photo("grass_normal", grass.Normal);
        Photo("worn_tex", worn?.Albedo);
        Set("grass_color", Conv.ParseColor(grass.Color, Colors.DarkGreen));
        Set("worn_color", Conv.ParseColor(worn?.Color ?? "", Colors.SaddleBrown));
        Set("grass_tile_m", grass.Tile_m);
        Set("worn_tile_m", worn?.Tile_m ?? 2f);
        Set("roughness_base", grass.Roughness);
        string picture = Picture(level);
        if (_mask?.Picture != picture)
        {
            _mask = (picture, PaintAhead.Take(picture, () => new PitchPainter(plan).Paint()).ToTexture());
        }

        Set("mask", _mask.Value.Mask);
        Set("mask_from", new Vector2(plan.Min.X, plan.Min.Y));
        Set("mask_size", new Vector2(plan.Max.X - plan.Min.X, plan.Max.Y - plan.Min.Y));
        Set("line_reach_m", PitchPainter.LineReach);
        Set("line_half_m", def.LineWidth_m * 0.5f);
        Set("line_color", Conv.ParseColor(def.LineColor, Colors.White));
        Set("stripe_m", def.Stripe_m);
        Set("stripe_contrast", def.StripeContrast);
        Set("box_south", Conv.ParseColor(def.BoxColors[0], Colors.White));
        Set("box_north", Conv.ParseColor(def.BoxColors[1], Colors.White));
        Set("box_paint", def.BoxPaint);
        return material;
    }

    private static PitchPainter.Plan? PlanOf(LevelLayout level)
    {
        if (level.Field is not { } field || level.FieldLayout is not { } layout || level.FieldDressing?.Pitch is not { } def)
        {
            return null;
        }

        var lines = new List<SVector4>();
        foreach (float[] l in def.Lines_m)
        {
            lines.Add(new SVector4(l[0], l[1], l[2], l[3]));
        }

        var bunkers = new List<PitchPainter.Bunker>();
        void Stand(IReadOnlyList<FieldBunker> all)
        {
            foreach (FieldBunker b in all)
            {
                // Each of its pieces on the ground, on the plan.
                PropInstance prop = level.Props[b.PropIndex];
                for (int i = prop.FirstPrimitive; i < prop.FirstPrimitive + prop.PrimitiveCount; i++)
                {
                    LevelPrimitive p = level.Primitives[i];
                    if (p.Bounds.Min.Y > 0.3f)
                    {
                        continue;
                    }

                    var half = new SVector2(p.HalfExtents.X, p.Kind == PrimitiveKind.Cylinder ? p.HalfExtents.X : p.HalfExtents.Z);
                    // The piece's own z axis on the plan gives how it's turned.
                    System.Numerics.Vector3 z = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, p.Rotation);
                    bunkers.Add(new PitchPainter.Bunker(new SVector2(p.Center.X, p.Center.Z), half, MathF.Atan2(z.X, z.Z), MathF.Abs(p.Center.Z) < 0.5f ? 0f : MathF.Sign(p.Center.Z)));
                }
            }
        }

        Stand(layout.Bunkers);
        Stand(field.StartWalls);
        var runs = new List<PitchPainter.Run>();
        foreach (FieldLane lane in layout.Lanes)
        {
            runs.Add(new PitchPainter.Run(new SVector2(lane.From.X, lane.From.Z), new SVector2(lane.To.X, lane.To.Z)));
        }

        var boxes = new List<SVector4>();
        for (int side = 0; side < 2; side++)
        {
            Pb.Sim.Collision.Aabb b = field.StartBoxOf(side, 0f, 1f);
            boxes.Add(new SVector4(b.Min.X, b.Min.Z, b.Max.X, b.Max.Z));
        }

        return new PitchPainter.Plan
        {
            Min = new SVector2(level.Bounds.Min.X, level.Bounds.Min.Z),
            Max = new SVector2(level.Bounds.Max.X, level.Bounds.Max.Z),
            Sharp = Sharp, Lines = lines, Bunkers = bunkers, Runs = runs, Boxes = boxes,
            WearStart = def.WearStart, WearBunkers = def.WearBunkers, WearRuns = def.WearRuns, WearReach = def.WearReach_m,
        };
    }
}
