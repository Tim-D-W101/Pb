using System.Globalization;

namespace Pb.Sim.Data;

// Data-file definitions for the level kit (kit/*.jsonc), buildings (kit/buildings/*.jsonc), levels
// (levels/*.jsonc) and the areas to play in (levels/areas.jsonc). Plan coordinates are [x, z] pairs in metres: x east, z south
// (north is −Z, the direction yaw 0 faces). Rectangles are [x0, z0, x1, z1].
#pragma warning disable CA1707 // Identifiers should not contain underscores: the suffix is the unit.

/// <summary>kit/kit.jsonc: which files hold the materials, prop types and building templates.</summary>
public sealed class KitIndexDef : IValidatable
{
    public string Materials { get; set; } = "";

    public string Props { get; set; } = "";

    /// <summary>The door leaves that door openings can carry (kit/doors.jsonc).</summary>
    [Optional]
    public string? Doors { get; set; }

    public string[] Buildings { get; set; } = Array.Empty<string>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Materials), Materials);
        v.NotEmpty(nameof(Props), Props);
        for (int i = 0; i < Buildings.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(Buildings[i]))
            {
                v.Item(nameof(Buildings), i).Error("path", "must not be empty");
            }
        }
    }
}

/// <summary>How a material is drawn while it has no texture: picks the procedural pattern in the shader.</summary>
public enum MaterialPattern
{
    Plain,
    Concrete,
    Block,
    Brick,
    Plaster,
    Corrugated,
    Metal,
    Rust,
    Asphalt,
    Dirt,
    Gravel,
    Wood,
    Tarp,
    Rubber,
    Glass,
    Grass,

    /// <summary>Knotted netting (see-through, so with an <c>alpha</c>): a square of cord every <c>tile_m</c>, <c>cord_m</c> thick.</summary>
    Net,
}

public sealed class MaterialsDef : IValidatable
{
    public MaterialDef[] Materials { get; set; } = Array.Empty<MaterialDef>();

    /// <summary>The fine grain every surface shows close up; none without it.</summary>
    [Optional]
    public GrainDef? Grain { get; set; }

    public void Validate(Validator v)
    {
        LevelDefChecks.UniqueIds(v, nameof(Materials), Materials, m => m.Id);
        Grain?.Validate(v.Scope(nameof(Grain)));
    }
}

/// <summary>
/// The grain drawn over a surface seen from closer than its photo has pixels for (<c>tools/art/surface_grain.py</c>): a
/// tiling picture, red its light and dark, green and blue its bumps. Looks only.
/// </summary>
public sealed class GrainDef : IValidatable
{
    public string Texture { get; set; } = "";

    /// <summary>What one repeat covers (m).</summary>
    public float Tile_m { get; set; }

    /// <summary>How much lighter and darker it makes a surface (0 none), and how strong its bumps are.</summary>
    public float Light { get; set; }

    public float Bumps { get; set; }

    /// <summary>The distance it has faded out by (m), on a 1080p screen at the usual field of view.</summary>
    public float FadeOut_m { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Texture), Texture);
        v.InRange(nameof(Tile_m), Tile_m, 0.02, 10);
        v.InRange(nameof(Light), Light, 0, 1);
        v.InRange(nameof(Bumps), Bumps, 0, 4);
        v.InRange(nameof(FadeOut_m), FadeOut_m, 0.5, 50);
    }
}

/// <summary>
/// One surface material. <c>surface</c> picks the paint physics row in break_model.jsonc; the rest is
/// presentation (the sim ignores it). Texture paths are optional: without them the shader draws a
/// procedural <c>pattern</c> in <c>color</c>.
/// </summary>
public sealed class MaterialDef : IValidatable
{
    public string Id { get; set; } = "";

    public string Surface { get; set; } = "";

    public string Color { get; set; } = "";

    public MaterialPattern Pattern { get; set; }

    public float Tile_m { get; set; }

    public float Roughness { get; set; }

    public float Weathering { get; set; }

    [Optional]
    public float Metallic { get; set; }

    [Optional]
    public float Alpha { get; set; } = 1f;

    /// <summary>The <see cref="MaterialPattern.Net"/> pattern's cord thickness (its squares are <c>tile_m</c> across).</summary>
    [Optional]
    public float Cord_m { get; set; }

    [Optional]
    public string? Albedo { get; set; }

    [Optional]
    public string? Normal { get; set; }

    [Optional]
    public string? RoughnessMap { get; set; }

    /// <summary>
    /// Shuffles the texture in broad patches so its repeat doesn't show as a grid over a large area.
    /// Only for surfaces without a regular pattern: bricks, planks or corrugations would come apart.
    /// </summary>
    [Optional]
    public bool BreakUpRepeat { get; set; }

    /// <summary>
    /// An sRGB colour multiplied with the texture, so one photo serves several materials (a burnt
    /// car's duller rust from the rusted-steel photo). White leaves it as it is.
    /// </summary>
    [Optional]
    public string? Tint { get; set; }

    /// <summary>
    /// The tint colours the photo's grey paint only and leaves its rust alone, so one photo of worn white paint makes a door
    /// blue and a container red, each rusting the same brown (<c>tools/art/cc0.py</c>, --neutral).
    /// </summary>
    [Optional]
    public bool TintPaintOnly { get; set; }

    /// <summary>A second photo of the same surface further gone, drawn over the first in broad patches by <see cref="Worn"/>.</summary>
    [Optional]
    public string? WornAlbedo { get; set; }

    /// <summary>How much of the surface shows <see cref="WornAlbedo"/>: 0 none, 1 nearly all of it.</summary>
    [Optional]
    public float Worn { get; set; }

    /// <summary>How deep the photo's bumps look: 1 is the normal map as it came.</summary>
    [Optional]
    public float Bumps { get; set; } = 1f;

    /// <summary>The file's <see cref="MaterialsDef.Grain"/>, handed on to each material as the kit loads.</summary>
    [Optional]
    public GrainDef? Grain { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(Surface), Surface);
        LevelDefChecks.HexColor(v, nameof(Color), Color);
        if (Tint is not null)
        {
            LevelDefChecks.HexColor(v, nameof(Tint), Tint);
        }
        if (Pattern == MaterialPattern.Net)
        {
            v.InRange(nameof(Cord_m), Cord_m, 0.0005, Tile_m * 0.5);
            if (Alpha >= 1f)
            {
                v.Error(nameof(Alpha), "netting is see-through: give it an alpha below 1");
            }
        }

        // A net's squares are a few centimetres; anything else repeats over more than that.
        v.InRange(nameof(Tile_m), Tile_m, Pattern == MaterialPattern.Net ? 0.005 : 0.05, 100);
        v.InRange(nameof(Roughness), Roughness, 0, 1);
        v.InRange(nameof(Weathering), Weathering, 0, 1);
        v.InRange(nameof(Metallic), Metallic, 0, 1);
        v.InRange(nameof(Alpha), Alpha, 0.05, 1);
        v.InRange(nameof(Worn), Worn, 0, 1);
        v.InRange(nameof(Bumps), Bumps, 0, 3);
        if (Worn > 0f && WornAlbedo is null)
        {
            v.Error(nameof(Worn), "needs a wornAlbedo to show");
        }
    }
}

public sealed class PropsDef : IValidatable
{
    public PropTypeDef[] Props { get; set; } = Array.Empty<PropTypeDef>();

    public void Validate(Validator v) => LevelDefChecks.UniqueIds(v, nameof(Props), Props, p => p.Id);
}

/// <summary>
/// A placeable prop. Its <c>colliders</c> are what paint and walking actually hit, so a generated 3D
/// model or a shape built in code can be swapped in without changing gameplay. With neither, the
/// colliders are drawn.
/// </summary>
public sealed class PropTypeDef : IValidatable
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    [Optional]
    public string? Model { get; set; }

    /// <summary>
    /// A detail model the game builds in code from the colliders (pallets, crate, tyres…; the game
    /// lists them). Drawn when there's no <see cref="Model"/>, or it doesn't load.
    /// </summary>
    [Optional]
    public string? Shape { get; set; }

    [Optional]
    public float ModelScale { get; set; } = 1f;

    [Optional]
    public float[]? ModelOffset_m { get; set; }

    [Optional]
    public float ModelYaw_deg { get; set; }

    /// <summary>
    /// For a <see cref="Model"/> made by script with paint of its own (tools/art/vehicles): the colours it comes in, each
    /// one a level places taking the next in turn. Left out, the model is drawn as it is.
    /// </summary>
    [Optional]
    public string[]? ModelPaints { get; set; }

    public ColliderDef[] Colliders { get; set; } = Array.Empty<ColliderDef>();

    /// <summary>Whether bots may use this prop as cover.</summary>
    [Optional]
    public bool Cover { get; set; } = true;

    /// <summary>Ladders on it that can be climbed (the game draws them from these numbers too).</summary>
    [Optional]
    public LadderDef[]? Ladders { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(DisplayName), DisplayName);
        v.InRange(nameof(ModelScale), ModelScale, 0.01, 100);
        if (ModelOffset_m is not null)
        {
            v.Vector(nameof(ModelOffset_m), ModelOffset_m);
        }

        for (int i = 0; ModelPaints is not null && i < ModelPaints.Length; i++)
        {
            LevelDefChecks.HexColor(v, $"{nameof(ModelPaints)}[{i}]", ModelPaints[i]);
        }

        if (Colliders.Length == 0)
        {
            v.Error(nameof(Colliders), "must list at least one collider");
        }

        for (int i = 0; i < Colliders.Length; i++)
        {
            Colliders[i].Validate(v.Item(nameof(Colliders), i));
        }

        for (int i = 0; Ladders is not null && i < Ladders.Length; i++)
        {
            Ladders[i].Validate(v.Item(nameof(Ladders), i));
        }
    }
}

/// <summary>
/// A climbable ladder on a prop, in the prop's frame: its foot (the middle of its bottom, in the plane of the rungs),
/// how high it climbs to the floor you step off onto, and which way a climber on it faces. A climber hangs in front of
/// it, facing it; stepping off at the top takes them on past it, onto what it climbs to.
/// </summary>
public sealed class LadderDef : IValidatable
{
    public float[] Foot_m { get; set; } = Array.Empty<float>();

    /// <summary>From the foot up to the floor at the top (or the top of what it climbs).</summary>
    public float Height_m { get; set; }

    /// <summary>The way a climber on it faces, in the prop's frame (0 = −Z, positive turns left).</summary>
    public float Facing_deg { get; set; }

    /// <summary>Between the stiles.</summary>
    [Optional]
    public float Width_m { get; set; } = 0.42f;

    /// <summary>How far the stiles carry on above the top, as handholds for stepping off (drawn only).</summary>
    [Optional]
    public float Rails_m { get; set; }

    /// <summary>How far past the ladder, the way the climber faces, stepping off at the top takes them.</summary>
    [Optional]
    public float Exit_m { get; set; } = 0.7f;

    /// <summary>How far back from the rungs its brackets reach, to what it's fixed to (drawn only).</summary>
    [Optional]
    public float Bracket_m { get; set; } = 0.15f;

    public void Validate(Validator v)
    {
        v.Vector(nameof(Foot_m), Foot_m);
        v.InRange(nameof(Height_m), Height_m, 0.5, 40);
        v.InRange(nameof(Facing_deg), Facing_deg, -360, 360);
        v.InRange(nameof(Width_m), Width_m, 0.25, 1.2);
        v.InRange(nameof(Rails_m), Rails_m, 0, 2);
        v.InRange(nameof(Exit_m), Exit_m, 0.2, 3);
        v.InRange(nameof(Bracket_m), Bracket_m, 0, 1);
    }
}

public enum ColliderShape
{
    Box,
    Cylinder,
    /// <summary>An A-frame prism in a box of size_m (base width, height, length): its ridge runs along the length.</summary>
    Wedge,
    /// <summary>A lying tube, radius_m round and length_m from tip to tip, along the collider's Z.</summary>
    Capsule,
}

/// <summary>A prop collider in the prop's frame (origin on the ground, facing −Z).</summary>
public sealed class ColliderDef : IValidatable
{
    public ColliderShape Shape { get; set; }

    public float[] Center_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float[]? Size_m { get; set; }

    [Optional]
    public float Radius_m { get; set; }

    [Optional]
    public float Height_m { get; set; }

    /// <summary>A capsule's length, tip to tip (m).</summary>
    [Optional]
    public float Length_m { get; set; }

    /// <summary>[about X, about Y, about Z] in degrees, applied Z, then X, then Y (Godot's default order).</summary>
    [Optional]
    public float[]? Rotation_deg { get; set; }

    public string Material { get; set; } = "";

    /// <summary>Whether it blocks walking as well as paint.</summary>
    [Optional]
    public bool Walk { get; set; } = true;

    /// <summary>Whether paint (and sight) meets it; false for a walking block only (the gap under a wagon, say).</summary>
    [Optional]
    public bool Paint { get; set; } = true;

    public void Validate(Validator v)
    {
        v.Vector(nameof(Center_m), Center_m);
        v.NotEmpty(nameof(Material), Material);
        if (!Walk && !Paint)
        {
            v.Error(nameof(Paint), "a collider must block walking, paint or both");
        }

        if (Rotation_deg is not null)
        {
            v.Vector(nameof(Rotation_deg), Rotation_deg);
        }

        switch (Shape)
        {
            case ColliderShape.Box:
            case ColliderShape.Wedge:
                LevelDefChecks.PositiveVector(v, nameof(Size_m), Size_m, 3);
                break;
            case ColliderShape.Cylinder:
                v.InRange(nameof(Radius_m), Radius_m, 0.005, 50);
                v.InRange(nameof(Height_m), Height_m, 0.005, 100);
                break;
            case ColliderShape.Capsule:
                v.InRange(nameof(Radius_m), Radius_m, 0.005, 50);
                v.InRange(nameof(Length_m), Length_m, Radius_m * 2.0, 100);
                break;
        }
    }
}

/// <summary>
/// A building template in its own frame: walls by storey, upper floors and roof slabs with holes,
/// stairs, columns and props. Levels place it with a position and yaw.
/// </summary>
public sealed class BuildingDef : IValidatable
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>Floor-to-floor height of each storey, bottom up.</summary>
    public float[] Storeys_m { get; set; } = Array.Empty<float>();

    public float SlabThickness_m { get; set; }

    /// <summary>Outline used for the ground-floor finish: [x0, z0, x1, z1].</summary>
    public float[] Footprint_m { get; set; } = Array.Empty<float>();

    public string FloorMaterial { get; set; } = "";

    /// <summary>
    /// Material of the frames the game draws in this building's windows and doors (presentation
    /// only: the openings stay open to paint). Omit for bare openings.
    /// </summary>
    [Optional]
    public string? Frames { get; set; }

    /// <summary>
    /// Material of the gutters along the roof's eaves and the downpipes from them (presentation only;
    /// a parapet roof gets just the downpipes). Omit for none.
    /// </summary>
    [Optional]
    public string? Gutters { get; set; }

    /// <summary>Steel trusses under the roof (presentation only). Omit for none.</summary>
    [Optional]
    public TrussesDef? Trusses { get; set; }

    /// <summary>
    /// Material of the fittings on the outside walls: lamps over the doors, junction boxes, vents and
    /// pipes (presentation only). Omit for none.
    /// </summary>
    [Optional]
    public string? Fittings { get; set; }

    /// <summary>
    /// Material of the fluorescent fittings on every storey's ceiling, some hanging askew and some gone
    /// (presentation only). Omit for none.
    /// </summary>
    [Optional]
    public string? CeilingLights { get; set; }

    /// <summary>Material of the skirting boards along the foot of the inside walls (presentation only). Omit for none.</summary>
    [Optional]
    public string? Skirting { get; set; }

    /// <summary>What finishes the outside: sills, lintels, copings, a plinth, a band round the eaves (presentation only). Omit for none.</summary>
    [Optional]
    public TrimDef? Trim { get; set; }

    /// <summary>What stands on a flat roof: cooling units, vents, ducts, rooflights (presentation only). Omit for a bare roof.</summary>
    [Optional]
    public RoofPlantDef? RoofPlant { get; set; }

    /// <summary>Paint on the floors and walls: lines, hatched areas, stencilled numbers, striped columns (presentation only).</summary>
    [Optional]
    public MarkingsDef? Markings { get; set; }

    public WallDef[] Walls { get; set; } = Array.Empty<WallDef>();

    [Optional]
    public SlabDef[]? Floors { get; set; }

    [Optional]
    public RoofDef? Roof { get; set; }

    [Optional]
    public StairDef[]? Stairs { get; set; }

    [Optional]
    public ColumnDef[]? Columns { get; set; }

    [Optional]
    public PropPlacementDef[]? Props { get; set; }

    [Optional]
    public AreaDef[]? Areas { get; set; }

    public float TotalHeight
    {
        get
        {
            float sum = 0f;
            foreach (float h in Storeys_m)
            {
                sum += h;
            }

            return sum;
        }
    }

    /// <summary>How high a wall's foot stands above the ground floor, and how tall it is: its own, or its storey's.</summary>
    public float WallBase(WallDef w) => float.IsNaN(w.BaseElevation_m) ? StoreyBase(w.Storey) : w.BaseElevation_m;

    public float WallHeight(WallDef w) => float.IsNaN(w.Height_m) ? Storeys_m[Math.Clamp(w.Storey, 0, Storeys_m.Length - 1)] : w.Height_m;

    public float StoreyBase(int storey)
    {
        float sum = 0f;
        for (int i = 0; i < storey && i < Storeys_m.Length; i++)
        {
            sum += Storeys_m[i];
        }

        return sum;
    }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(DisplayName), DisplayName);
        if (Storeys_m.Length == 0)
        {
            v.Error(nameof(Storeys_m), "must list at least one storey");
        }

        for (int i = 0; i < Storeys_m.Length; i++)
        {
            if (!(Storeys_m[i] >= 1.5f && Storeys_m[i] <= 30f))
            {
                v.Error(nameof(Storeys_m), $"storey {i} height must be in [1.5, 30] (got {Storeys_m[i].ToString("0.###", CultureInfo.InvariantCulture)})");
            }
        }

        v.InRange(nameof(SlabThickness_m), SlabThickness_m, 0.02, 2);
        LevelDefChecks.Rect(v, nameof(Footprint_m), Footprint_m);
        v.NotEmpty(nameof(FloorMaterial), FloorMaterial);
        for (int i = 0; i < Walls.Length; i++)
        {
            Validator item = v.Item(nameof(Walls), i);
            Walls[i].Validate(item);
            if (Walls[i].Storey < 0 || Walls[i].Storey >= Math.Max(1, Storeys_m.Length))
            {
                item.Error(nameof(WallDef.Storey), $"must be a storey index in [0, {Storeys_m.Length - 1}]");
            }
        }

        LevelDefChecks.Items(v, nameof(Floors), Floors);
        Roof?.Validate(v.Scope(nameof(Roof)));
        Trusses?.Validate(v.Scope(nameof(Trusses)));
        Markings?.Validate(v.Scope(nameof(Markings)));
        LevelDefChecks.Items(v, nameof(Stairs), Stairs);
        LevelDefChecks.Items(v, nameof(Columns), Columns);
        LevelDefChecks.Items(v, nameof(Props), Props);
        LevelDefChecks.Items(v, nameof(Areas), Areas);
    }
}

public enum OpeningKind
{
    Door,
    Window,
    Gap,
}

public enum WallStyle
{
    /// <summary>A solid wall: piers, sills and lintels around its openings.</summary>
    Solid,

    /// <summary>
    /// An open railing: posts, a top rail, a mid rail and a toe board, all <c>thickness_m</c> thick.
    /// Paint and sight pass between the members; only gap openings are allowed.
    /// </summary>
    Railing,
}

/// <summary>
/// A wall run: a polyline in plan, extruded from its base elevation, with door and window openings
/// cut into its segments. Segment k runs from point k to point k+1 (and the last back to the first
/// when <c>closed</c>). Corners must turn by 90° or less.
/// </summary>
public sealed class WallDef : IValidatable
{
    /// <summary>Building walls only: the storey whose floor is the wall's base and whose height is its default height.</summary>
    [Optional]
    public int Storey { get; set; }

    /// <summary>Overrides the base elevation (required for level walls).</summary>
    [Optional]
    public float BaseElevation_m { get; set; } = float.NaN;

    /// <summary>Overrides the height (required for level walls).</summary>
    [Optional]
    public float Height_m { get; set; } = float.NaN;

    public float[][] Points_m { get; set; } = Array.Empty<float[]>();

    [Optional]
    public bool Closed { get; set; }

    public float Thickness_m { get; set; }

    public string Material { get; set; } = "";

    [Optional]
    public OpeningDef[]? Openings { get; set; }

    [Optional]
    public WallStyle Style { get; set; }

    /// <summary>Railings only: the largest gap between posts.</summary>
    [Optional]
    public float PostSpacing_m { get; set; } = 1.5f;

    /// <summary>Piers, coping, barbed wire and rubble the game draws on the wall (presentation only).</summary>
    [Optional]
    public WallDressingDef? Dressing { get; set; }

    public int SegmentCount => Points_m.Length < 2 ? 0 : Closed ? Points_m.Length : Points_m.Length - 1;

    public void Validate(Validator v)
    {
        if (Points_m.Length < 2)
        {
            v.Error(nameof(Points_m), "needs at least two points");
        }

        for (int i = 0; i < Points_m.Length; i++)
        {
            v.Vector(nameof(Points_m) + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", Points_m[i], 2);
        }

        if (Closed && Points_m.Length < 3)
        {
            v.Error(nameof(Closed), "a closed wall needs at least three points");
        }

        v.InRange(nameof(Thickness_m), Thickness_m, 0.01, 5);
        v.InRange(nameof(PostSpacing_m), PostSpacing_m, 0.3, 10);
        v.NotEmpty(nameof(Material), Material);
        if (!float.IsNaN(BaseElevation_m))
        {
            v.InRange(nameof(BaseElevation_m), BaseElevation_m, -10, 200);
        }

        if (!float.IsNaN(Height_m))
        {
            v.InRange(nameof(Height_m), Height_m, 0.05, 100);
        }

        LevelDefChecks.Items(v, nameof(Openings), Openings);
        Dressing?.Validate(v.Scope(nameof(Dressing)));
        foreach (int gate in Dressing?.FallenGates ?? System.Array.Empty<int>())
        {
            if (Openings is null || gate < 0 || gate >= Openings.Length || Openings[gate].Kind != OpeningKind.Gap)
            {
                v.Scope(nameof(Dressing)).Error(nameof(WallDressingDef.FallenGates), $"{gate} must be the index of one of the wall's gap openings");
            }
        }

        for (int i = 0; Openings is not null && i < Openings.Length; i++)
        {
            if (Openings[i].Segment < 0 || Openings[i].Segment >= SegmentCount)
            {
                v.Item(nameof(Openings), i).Error(nameof(OpeningDef.Segment), $"must be a segment index in [0, {SegmentCount - 1}]");
            }
        }
    }
}

/// <summary>
/// What the game draws on a wall run besides the wall (presentation only; paint and walking see just
/// the wall): piers this far apart (0 for none), this wide, standing a little proud of the wall, a
/// coping course along its top, barbed wire on brackets leaning out (away from the middle of a closed
/// run), hanging loose at the breaks, broken blocks on the ground either side of each break, and gates
/// lying off their hinges outside the gaps listed in fallenGates.
/// </summary>
public sealed class WallDressingDef : IValidatable
{
    [Optional]
    public float PierSpacing_m { get; set; }

    [Optional]
    public float PierSize_m { get; set; } = 0.45f;

    /// <summary>The piers' material; the wall's when left out.</summary>
    [Optional]
    public string? PierMaterial { get; set; }

    [Optional]
    public string? Coping { get; set; }

    [Optional]
    public string? Wire { get; set; }

    [Optional]
    public bool Rubble { get; set; }

    /// <summary>Openings (indices into the wall's openings, each a gap) whose gate lies off its hinges on the ground outside.</summary>
    [Optional]
    public int[]? FallenGates { get; set; }

    public void Validate(Validator v)
    {
        if (PierSpacing_m != 0f)
        {
            v.InRange(nameof(PierSpacing_m), PierSpacing_m, 1, 50);
        }

        v.InRange(nameof(PierSize_m), PierSize_m, 0.1, 2);
    }
}

/// <summary>An opening in one wall segment, centred <c>at_m</c> metres from the segment's start point.</summary>
public sealed class OpeningDef : IValidatable
{
    public int Segment { get; set; }

    public float At_m { get; set; }

    public float Width_m { get; set; }

    public OpeningKind Kind { get; set; }

    /// <summary>Height of the opening's bottom above the wall base.</summary>
    [Optional]
    public float Sill_m { get; set; }

    /// <summary>Opening height; omitted means up to the top of the wall (no lintel).</summary>
    [Optional]
    public float Height_m { get; set; } = float.NaN;

    /// <summary>Door openings only: the door hung in it (omit for an empty doorway).</summary>
    [Optional]
    public DoorLeafDef? Leaf { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(At_m), At_m, 0, 1000);
        v.InRange(nameof(Width_m), Width_m, 0.2, 100);
        v.InRange(nameof(Sill_m), Sill_m, 0, 50);
        if (!float.IsNaN(Height_m))
        {
            v.InRange(nameof(Height_m), Height_m, 0.2, 100);
        }

        if (Leaf is not null)
        {
            Leaf.Validate(v.Scope(nameof(Leaf)));
            if (Kind != OpeningKind.Door)
            {
                v.Error(nameof(Leaf), "only door openings take a leaf");
            }

            if (float.IsNaN(Height_m))
            {
                v.Error(nameof(Leaf), "a door with a leaf needs height_m");
            }

            if (Width_m / (Leaf.Double ? 2f : 1f) < 0.3f)
            {
                v.Error(nameof(Leaf), "each leaf must be at least 0.3 m wide");
            }
        }
    }
}

public enum DoorHinge
{
    /// <summary>On the edge of the opening nearer the segment's start point.</summary>
    Start,

    /// <summary>On the edge nearer the segment's end point.</summary>
    End,
}

public enum DoorSwing
{
    /// <summary>Into the side on your left, looking along the segment from its start to its end.</summary>
    Left,

    Right,

    /// <summary>Either way: away from whoever opens it (a swing door).</summary>
    Both,
}

public enum DoorStart
{
    /// <summary>Shut, open or ajar by chance each round (rules.jsonc "doors.randomStart").</summary>
    Random,

    Shut,

    Open,

    /// <summary>Partly open (rules.jsonc "doors.ajar").</summary>
    Ajar,
}

/// <summary>
/// A door hung in a door opening: which kind of leaf (kit/doors.jsonc), its hinge edge and the side it swings to (or,
/// sliding, the edge it slides towards and the face it slides on), one leaf or a pair, and how it starts the round.
/// </summary>
public sealed class DoorLeafDef : IValidatable
{
    public string Door { get; set; } = "";

    [Optional]
    public DoorHinge Hinge { get; set; }

    [Optional]
    public DoorSwing Swing { get; set; }

    /// <summary>Slides along the wall instead of swinging (towards its hinge edge, on its swing side).</summary>
    [Optional]
    public bool Sliding { get; set; }

    /// <summary>Two leaves, hinged at both edges and opened together.</summary>
    [Optional]
    public bool Double { get; set; }

    [Optional]
    public DoorStart Start { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Door), Door);
        if (Sliding && Swing == DoorSwing.Both)
        {
            v.Error(nameof(Swing), "a sliding door slides on one face: left or right, not both");
        }

        if (Sliding && Double)
        {
            v.Error(nameof(Double), "sliding doors are single leaves");
        }
    }
}

/// <summary>kit/doors.jsonc: the kinds of door leaf.</summary>
public sealed class DoorsDef : IValidatable
{
    public DoorKindDef[] Doors { get; set; } = Array.Empty<DoorKindDef>();

    public void Validate(Validator v)
    {
        LevelDefChecks.UniqueIds(v, nameof(Doors), Doors, d => d.Id);
        LevelDefChecks.Items(v, nameof(Doors), Doors);
    }
}

/// <summary>One kind of door leaf: what it's made of, how thick, how fast it moves, how far it swings and how loud it is.</summary>
public sealed class DoorKindDef : IValidatable
{
    public string Id { get; set; } = "";

    public string Material { get; set; } = "";

    public float Thickness_m { get; set; }

    public float OpenTime_s { get; set; }

    public float CloseTime_s { get; set; }

    public float Swing_deg { get; set; }

    /// <summary>How far opening or shutting it carries (bots hear it within this, halved through walls).</summary>
    public float Noise_m { get; set; }

    /// <summary>How the game draws it (presentation only): panel, flush, steel, cold_room or swing.</summary>
    public string Style { get; set; } = "";

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(Material), Material);
        v.NotEmpty(nameof(Style), Style);
        v.InRange(nameof(Thickness_m), Thickness_m, 0.01, 0.4);
        v.InRange(nameof(OpenTime_s), OpenTime_s, 0.1, 10);
        v.InRange(nameof(CloseTime_s), CloseTime_s, 0.1, 10);
        v.InRange(nameof(Swing_deg), Swing_deg, 30, 180);
        v.InRange(nameof(Noise_m), Noise_m, 0, 100);
    }
}

/// <summary>A horizontal slab (upper floor, mezzanine, landing) with optional rectangular holes.</summary>
public sealed class SlabDef : IValidatable
{
    /// <summary>Elevation of the slab's top surface.</summary>
    public float Elevation_m { get; set; }

    public float[] Rect_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float[][]? Holes_m { get; set; }

    [Optional]
    public float Thickness_m { get; set; } = float.NaN;

    [Optional]
    public string? Material { get; set; }

    /// <summary>What it looks like from the room below; <c>material</c> is then just a skin on top.</summary>
    [Optional]
    public string? CeilingMaterial { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Elevation_m), Elevation_m, -10, 200);
        LevelDefChecks.Rect(v, nameof(Rect_m), Rect_m);
        LevelDefChecks.Rects(v, nameof(Holes_m), Holes_m);
        if (!float.IsNaN(Thickness_m))
        {
            v.InRange(nameof(Thickness_m), Thickness_m, 0.02, 2);
        }
    }
}

/// <summary>Flat roof on top of the last storey, with holes (collapsed sections) and an optional parapet.</summary>
/// <summary>
/// Trusses spanning the roof's short way, this far apart, this deep, with purlins along the long way
/// under the roof. Over a hole in the roof they're broken off and hang down.
/// </summary>
public sealed class TrussesDef : IValidatable
{
    public string Material { get; set; } = "";

    public float Spacing_m { get; set; }

    public float Depth_m { get; set; }

    /// <summary>Pendant lamps hanging from each truss on cables (0 for none).</summary>
    [Optional]
    public int LampsPerTruss { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Material), Material);
        v.InRange(nameof(Spacing_m), Spacing_m, 1, 20);
        v.InRange(nameof(Depth_m), Depth_m, 0.2, 3);
        v.InRange(nameof(LampsPerTruss), LampsPerTruss, 0, 20);
    }
}

/// <summary>
/// The finish on a building's outside walls and roof edge (presentation only), each a kit material and each left out when
/// it's omitted. They stand a few centimetres proud of the walls paint breaks on.
/// </summary>
public sealed class TrimDef : IValidatable
{
    /// <summary>A sill under every outside window, thrown clear of the wall.</summary>
    [Optional]
    public string? Sills { get; set; }

    /// <summary>A lintel over every outside window and door.</summary>
    [Optional]
    public string? Lintels { get; set; }

    /// <summary>A surround down the sides of every outside door and across its head.</summary>
    [Optional]
    public string? Doors { get; set; }

    /// <summary>Steel angles up the corners of the bays lorries back into (the openings over 2.4 m wide), as high as a bumper.</summary>
    [Optional]
    public string? Guards { get; set; }

    /// <summary>A band round the foot of the outside walls, <see cref="Plinth_m"/> high.</summary>
    [Optional]
    public string? Plinth { get; set; }

    [Optional]
    public float Plinth_m { get; set; } = 0.35f;

    /// <summary>A coping on a parapet, wider than the wall it caps.</summary>
    [Optional]
    public string? Coping { get; set; }

    /// <summary>A band round the edge of a flat roof, <see cref="Fascia_m"/> deep, over the gutters.</summary>
    [Optional]
    public string? Fascia { get; set; }

    [Optional]
    public float Fascia_m { get; set; } = 0.45f;

    /// <summary>Flashings down the corners and along the foot of the upper walls where they're clad in sheets.</summary>
    [Optional]
    public string? Flashings { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Plinth_m), Plinth_m, 0.05, 3);
        v.InRange(nameof(Fascia_m), Fascia_m, 0.05, 3);
    }
}

/// <summary>What stands on a flat roof (presentation only), spread over it clear of its holes by a seed from where the building is.</summary>
public sealed class RoofPlantDef : IValidatable
{
    /// <summary>What the units, vents and ducts are cased in.</summary>
    public string Material { get; set; } = "";

    /// <summary>Cooling units with a fan in the top, on rails.</summary>
    [Optional]
    public int Units { get; set; }

    /// <summary>Vent pipes with a cowl.</summary>
    [Optional]
    public int Vents { get; set; }

    /// <summary>Runs of square duct, on feet, turning down through the roof at each end.</summary>
    [Optional]
    public int Ducts { get; set; }

    /// <summary>Glazed rooflights on a kerb.</summary>
    [Optional]
    public int Rooflights { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Material), Material);
        v.InRange(nameof(Units), Units, 0, 20);
        v.InRange(nameof(Vents), Vents, 0, 40);
        v.InRange(nameof(Ducts), Ducts, 0, 10);
        v.InRange(nameof(Rooflights), Rooflights, 0, 20);
    }
}

/// <summary>
/// Worn paint on a building (presentation only), in plan metres in its frame: lines and hatched areas
/// on the ground floor, numbers stencilled on a floor or a wall, and stripes round the foot of the
/// ground floor's columns, all in this colour unless a stencil gives its own.
/// </summary>
public sealed class MarkingsDef : IValidatable
{
    /// <summary>The paint's colour, as #rrggbb.</summary>
    public string Color { get; set; } = "";

    public float LineWidth_m { get; set; }

    /// <summary>Lines on the ground floor: [x0, z0, x1, z1] each.</summary>
    [Optional]
    public float[][]? Lines_m { get; set; }

    /// <summary>Areas on the ground floor hatched with diagonal stripes: [x0, z0, x1, z1] each.</summary>
    [Optional]
    public float[][]? Hatches_m { get; set; }

    [Optional]
    public StencilDef[]? Stencils { get; set; }

    /// <summary>How high the stripes go round the foot of the ground floor's columns (0 for none).</summary>
    [Optional]
    public float ColumnStripes_m { get; set; }

    public void Validate(Validator v)
    {
        LevelDefChecks.Colour(v, nameof(Color), Color);
        v.InRange(nameof(LineWidth_m), LineWidth_m, 0.02, 1);
        for (int i = 0; Lines_m is not null && i < Lines_m.Length; i++)
        {
            v.Vector(nameof(Lines_m) + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", Lines_m[i], 4);
        }

        LevelDefChecks.Rects(v, nameof(Hatches_m), Hatches_m);
        LevelDefChecks.Items(v, nameof(Stencils), Stencils);
        v.InRange(nameof(ColumnStripes_m), ColumnStripes_m, 0, 5);
    }
}

/// <summary>
/// Capital letters, digits, spaces and dashes stencilled on a floor or, upright, on a wall: their middle at
/// [x, y, z] (y is the height of the floor or of the middle on the wall), each this tall. Yaw turns them as anything in the plan: at
/// 0 they read from the +Z side, a wall's at 0 facing +Z.
/// </summary>
public sealed class StencilDef : IValidatable
{
    public string Text { get; set; } = "";

    public float[] At_m { get; set; } = Array.Empty<float>();

    public float Size_m { get; set; }

    [Optional]
    public float Yaw_deg { get; set; }

    /// <summary>On a wall rather than the floor.</summary>
    [Optional]
    public bool Wall { get; set; }

    /// <summary>A colour of its own, as #rrggbb.</summary>
    [Optional]
    public string? Color { get; set; }

    /// <summary>On a wall: the kit material of a sign board behind the lettering (presentation only). Omit for paint on the wall itself.</summary>
    [Optional]
    public string? Board { get; set; }

    public void Validate(Validator v)
    {
        if (Board is not null && !Wall)
        {
            v.Error(nameof(Board), "only lettering on a wall has a board");
        }

        if (string.IsNullOrWhiteSpace(Text) || !Text.All(c => char.IsAsciiDigit(c) || c is >= 'A' and <= 'Z' or ' ' or '-'))
        {
            v.Error(nameof(Text), $"'{Text}' must be capital letters, digits, spaces and dashes");
        }

        v.Vector(nameof(At_m), At_m);
        v.InRange(nameof(Size_m), Size_m, 0.05, 5);
        v.InRange(nameof(Yaw_deg), Yaw_deg, -360, 360);
        if (Color is not null)
        {
            LevelDefChecks.Colour(v, nameof(Color), Color);
        }
    }
}

public sealed class RoofDef : IValidatable
{
    public float[] Rect_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float[][]? Holes_m { get; set; }

    public string Material { get; set; } = "";

    [Optional]
    public float Thickness_m { get; set; } = float.NaN;

    [Optional]
    public float Parapet_m { get; set; }

    [Optional]
    public string? ParapetMaterial { get; set; }

    /// <summary>What the roof looks like from inside; <c>material</c> is then just a skin on top.</summary>
    [Optional]
    public string? CeilingMaterial { get; set; }

    /// <summary>A pitched roof standing on the flat one (its slab is then the ceiling and the eaves). Omit for a flat roof.</summary>
    [Optional]
    public PitchDef? Pitch { get; set; }

    public void Validate(Validator v)
    {
        LevelDefChecks.Rect(v, nameof(Rect_m), Rect_m);
        LevelDefChecks.Rects(v, nameof(Holes_m), Holes_m);
        v.NotEmpty(nameof(Material), Material);
        v.InRange(nameof(Parapet_m), Parapet_m, 0, 5);
        if (!float.IsNaN(Thickness_m))
        {
            v.InRange(nameof(Thickness_m), Thickness_m, 0.02, 2);
        }

        if (Pitch is not null && Parapet_m > 0f)
        {
            v.Error(nameof(Pitch), "a roof has a pitch or a parapet, not both");
        }
    }
}

/// <summary>
/// Two slopes over a roof's rectangle, meeting at a ridge along its longer side, with a gable filling each end. Paint
/// breaks on it; nobody can get up there. Holes in the roof go through the slopes too.
/// </summary>
public sealed class PitchDef : IValidatable
{
    /// <summary>How far the ridge stands above the flat roof's top.</summary>
    public float Rise_m { get; set; }

    /// <summary>What the slopes are covered with.</summary>
    public string Material { get; set; } = "";

    /// <summary>What the gables are faced with.</summary>
    public string Gables { get; set; } = "";

    /// <summary>Material of the barge boards, fascias and ridge the game draws along its edges (presentation only). Omit for none.</summary>
    [Optional]
    public string? Trim { get; set; }

    /// <summary>How many milky sheets are let into each slope along its length (presentation only: paint breaks on them as on the rest).</summary>
    [Optional]
    public int Rooflights { get; set; }

    /// <summary>
    /// No flat roof under the slopes, only its rim on the walls: the room reaches up to them over its trusses, and daylight
    /// comes straight in through the roof's holes. For a shed or a barn; a room with a ceiling leaves it out.
    /// </summary>
    [Optional]
    public bool Open { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Rise_m), Rise_m, 0.2, 10);
        v.NotEmpty(nameof(Material), Material);
        v.NotEmpty(nameof(Gables), Gables);
        v.InRange(nameof(Rooflights), Rooflights, 0, 20);
    }
}

/// <summary>
/// A straight flight of stairs. <c>start_m</c> is the centre of the bottom step's front edge and the
/// flight climbs toward <c>yaw_deg</c> (0 = north, −Z; positive turns left).
/// </summary>
public sealed class StairDef : IValidatable
{
    public float[] Start_m { get; set; } = Array.Empty<float>();

    public float Yaw_deg { get; set; }

    public float Width_m { get; set; }

    public float Run_m { get; set; }

    public float Rise_m { get; set; }

    public int Steps { get; set; }

    [Optional]
    public float BaseElevation_m { get; set; }

    public string Material { get; set; } = "";

    public void Validate(Validator v)
    {
        v.Vector(nameof(Start_m), Start_m, 2);
        v.InRange(nameof(Yaw_deg), Yaw_deg, -360, 360);
        v.InRange(nameof(Width_m), Width_m, 0.5, 10);
        v.InRange(nameof(Run_m), Run_m, 0.5, 30);
        v.InRange(nameof(Rise_m), Rise_m, 0.2, 20);
        v.InRange(nameof(Steps), Steps, 2, 100);
        v.InRange(nameof(BaseElevation_m), BaseElevation_m, -10, 200);
        v.NotEmpty(nameof(Material), Material);
        if (Run_m > 0 && Rise_m / Run_m > 1.0f)
        {
            v.Error(nameof(Rise_m), "stairs steeper than 45° can't be walked");
        }
    }
}

public sealed class ColumnDef : IValidatable
{
    public float[] At_m { get; set; } = Array.Empty<float>();

    public float[] Size_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float BaseElevation_m { get; set; }

    public float Height_m { get; set; }

    public string Material { get; set; } = "";

    public void Validate(Validator v)
    {
        v.Vector(nameof(At_m), At_m, 2);
        LevelDefChecks.PositiveVector(v, nameof(Size_m), Size_m, 2);
        v.InRange(nameof(BaseElevation_m), BaseElevation_m, -10, 200);
        v.InRange(nameof(Height_m), Height_m, 0.05, 100);
        v.NotEmpty(nameof(Material), Material);
    }
}

public sealed class PropPlacementDef : IValidatable
{
    public string Prop { get; set; } = "";

    /// <summary>[x, y, z]: y lifts the prop (e.g. onto a mezzanine or another prop).</summary>
    public float[] Position_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float Yaw_deg { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Prop), Prop);
        v.Vector(nameof(Position_m), Position_m);
        v.InRange(nameof(Yaw_deg), Yaw_deg, -360, 360);
    }
}

/// <summary>A named region: callouts ("office, upstairs"), bot searches, and how well lit it is.</summary>
public sealed class AreaDef : IValidatable
{
    public string Name { get; set; } = "";

    public float[] Rect_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float MinY_m { get; set; } = -1f;

    [Optional]
    public float MaxY_m { get; set; } = 30f;

    [Optional]
    public bool Indoor { get; set; }

    /// <summary>0 = dark, 1 = open daylight. Darker areas take bots longer to spot you in.</summary>
    [Optional]
    public float Light { get; set; } = 1f;

    /// <summary>
    /// What the place sounds like inside (presentation only: one of the tones in presentation.jsonc "audio" →
    /// "ambience" → "tones"); empty for the default by size.
    /// </summary>
    [Optional]
    public string Tone { get; set; } = "";

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        LevelDefChecks.Rect(v, nameof(Rect_m), Rect_m);
        v.InRange(nameof(MaxY_m), MaxY_m, MinY_m, 500);
        v.InRange(nameof(Light), Light, 0, 1);
        if (Tone.Length > 0 && !Tone.All(c => c is >= 'a' and <= 'z'))
        {
            v.Error(nameof(Tone), $"'{Tone}' isn't a tone name (lower-case letters)");
        }
    }
}

/// <summary>levels/*.jsonc: one explorable level.</summary>
/// <summary>
/// Things out beyond a level, drawn by the game for the view (presentation only; nothing out there
/// can be reached or hit): power lines on lattice pylons and lines of wooden telegraph poles.
/// </summary>
public sealed class SceneryDef : IValidatable
{
    [Optional]
    public LineDef[]? PowerLines { get; set; }

    [Optional]
    public LineDef[]? PoleLines { get; set; }

    public void Validate(Validator v)
    {
        LevelDefChecks.Items(v, nameof(PowerLines), PowerLines);
        LevelDefChecks.Items(v, nameof(PoleLines), PoleLines);
    }
}

/// <summary>A line of towers or poles along plan points [x, z], this far apart, this tall, with wires between them.</summary>
public sealed class LineDef : IValidatable
{
    public float[][] Points_m { get; set; } = Array.Empty<float[]>();

    public float Spacing_m { get; set; }

    public float Height_m { get; set; }

    /// <summary>The towers' or poles' material, and the wires'.</summary>
    public string Material { get; set; } = "";

    public string Wire { get; set; } = "";

    public void Validate(Validator v)
    {
        if (Points_m.Length < 2)
        {
            v.Error(nameof(Points_m), "needs at least two points");
        }

        for (int i = 0; i < Points_m.Length; i++)
        {
            v.Vector(nameof(Points_m) + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", Points_m[i], 2);
        }

        v.InRange(nameof(Spacing_m), Spacing_m, 5, 1000);
        v.InRange(nameof(Height_m), Height_m, 2, 200);
        v.NotEmpty(nameof(Material), Material);
        v.NotEmpty(nameof(Wire), Wire);
    }
}

public sealed class LevelDef : IValidatable
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Description { get; set; } = "";

    /// <summary>Paint leaving this box is removed, and walking stops at its sides.</summary>
    public float[] BoundsMin_m { get; set; } = Array.Empty<float>();

    public float[] BoundsMax_m { get; set; } = Array.Empty<float>();

    public string GroundMaterial { get; set; } = "";

    [Optional]
    public GroundPatchDef[]? GroundPatches { get; set; }

    /// <summary>Where you come in: one at random each round (scripted runs use the first).</summary>
    public SpawnDef[] PlayerSpawns { get; set; } = Array.Empty<SpawnDef>();

    /// <summary>The area (by name) inside which opponents dealt random starts begin.</summary>
    public string SpawnArea { get; set; } = "";

    /// <summary>Where eliminated opponents walk to before leaving the level.</summary>
    public float[] DeadZone_m { get; set; } = Array.Empty<float>();

    public BuildingPlacementDef[] Buildings { get; set; } = Array.Empty<BuildingPlacementDef>();

    [Optional]
    public WallDef[]? Walls { get; set; }

    [Optional]
    public PropPlacementDef[]? Props { get; set; }

    [Optional]
    public AreaDef[]? Areas { get; set; }

    public OpponentSpawnDef[] OpponentSpawns { get; set; } = Array.Empty<OpponentSpawnDef>();

    [Optional]
    public PatrolDef[]? Patrols { get; set; }

    [Optional]
    public PickupDef[]? Pickups { get; set; }

    /// <summary>Named camera positions: the briefing fly-over and screenshots.</summary>
    [Optional]
    public ViewpointDef[]? Viewpoints { get; set; }

    /// <summary>What the game draws out beyond the level (presentation only).</summary>
    [Optional]
    public SceneryDef? Scenery { get; set; }

    /// <summary>Paint on the open ground, in world [x, z]: lines, hatched areas, stencilled numbers (presentation only).</summary>
    [Optional]
    public MarkingsDef? Markings { get; set; }

    /// <summary>A sports field (the Sports Ground): its size, the sides' start boxes and barriers, and its layouts of bunkers.</summary>
    [Optional]
    public FieldDef? Field { get; set; }

    /// <summary>Where the objectives are played: the case's starting spots, the ways out and the rooms to hold.</summary>
    [Optional]
    public LevelObjectivesDef? Objectives { get; set; }

    /// <summary>Railway tracks: rails paint hits and feet step over, with sleepers drawn under them.</summary>
    [Optional]
    public TrackDef[]? Tracks { get; set; }

    /// <summary>Woods: trees scattered over rectangles (Phase 5: the woodsball site).</summary>
    [Optional]
    public TreeStandDef[]? Woods { get; set; }

    /// <summary>Roads and tracks to drive on: drawn on the ground, and the way bots drive.</summary>
    [Optional]
    public RoadDef[]? Roads { get; set; }

    /// <summary>Rolling ground (M5.8): hills, dips, banks and stream beds over the level; flat without it.</summary>
    [Optional]
    public TerrainDef? Terrain { get; set; }

    /// <summary>Where the vehicles stand when the round starts.</summary>
    [Optional]
    public VehiclePlacementDef[]? Vehicles { get; set; }

    /// <summary>The bots' grid spacing here, when not navigation.jsonc's (a big level's coarser grid loads faster).</summary>
    [Optional]
    public float NavCellSize_m { get; set; }

    /// <summary>
    /// Where in the level you can choose to play, in menu order: the whole of it (a place without a rect),
    /// or a part, with the round kept inside it. Every place is open.
    /// </summary>
    public PlaceDef[] Places { get; set; } = Array.Empty<PlaceDef>();

    /// <summary>Where the front line mode can be played, at most once in a place; the mode isn't offered on a level without any.</summary>
    [Optional]
    public FrontLineSiteDef[]? FrontLine { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(DisplayName), DisplayName);
        LevelDefChecks.Items(v, nameof(FrontLine), FrontLine);
        Objectives?.Validate(v.Scope(nameof(Objectives)));
        LevelDefChecks.Items(v, nameof(Tracks), Tracks);
        LevelDefChecks.Items(v, nameof(Woods), Woods);
        LevelDefChecks.Items(v, nameof(Roads), Roads);
        LevelDefChecks.Items(v, nameof(Vehicles), Vehicles);
        Terrain?.Validate(v.Scope(nameof(Terrain)));
        if (NavCellSize_m != 0f)
        {
            // Coarser than this and the kit's narrowest doors (0.9 m, less a bot's width each side) might fall between places.
            v.InRange(nameof(NavCellSize_m), NavCellSize_m, 0.2, 0.38);
        }
        LevelDefChecks.Items(v, nameof(Viewpoints), Viewpoints);
        if (Places.Length == 0 || Places[0].Rect_m is not null || Places[0].Id != "whole")
        {
            v.Error(nameof(Places), "must start with the whole level: a place called \"whole\" without a rect (your records keep it by that name)");
        }

        if (Places.Skip(1).Any(p => p.Rect_m is null && p.Layout is null))
        {
            v.Error(nameof(Places), "only the first place, the whole level, goes without a rect (or, on a field, a place for each layout)");
        }

        Field?.Validate(v.Scope(nameof(Field)));
        for (int i = 0; i < Places.Length; i++)
        {
            if (Places[i].Layout is { } layout && Field?.Layouts.Any(l => l.Id == layout) != true)
            {
                v.Item(nameof(Places), i).Error(nameof(PlaceDef.Layout), $"names no layout of the level's field ('{layout}')");
            }

            if (Places[i].Layout is not null && Places[i].Rect_m is not null)
            {
                v.Item(nameof(Places), i).Error(nameof(PlaceDef.Rect_m), "a layout of the field is played on the whole field");
            }
        }

        LevelDefChecks.UniqueIds(v, nameof(Places), Places, p => p.Id);
        Scenery?.Validate(v.Scope(nameof(Scenery)));
        Markings?.Validate(v.Scope(nameof(Markings)));
        v.Vector(nameof(BoundsMin_m), BoundsMin_m);
        v.Vector(nameof(BoundsMax_m), BoundsMax_m);
        if (BoundsMin_m is { Length: 3 } && BoundsMax_m is { Length: 3 } &&
            (BoundsMax_m[0] <= BoundsMin_m[0] || BoundsMax_m[1] <= BoundsMin_m[1] || BoundsMax_m[2] <= BoundsMin_m[2]))
        {
            v.Error(nameof(BoundsMax_m), "must be greater than boundsMin_m on every axis");
        }

        v.NotEmpty(nameof(GroundMaterial), GroundMaterial);
        LevelDefChecks.Items(v, nameof(GroundPatches), GroundPatches);
        if (PlayerSpawns.Length == 0)
        {
            v.Error(nameof(PlayerSpawns), "needs at least one spawn");
        }

        for (int i = 0; i < PlayerSpawns.Length; i++)
        {
            PlayerSpawns[i].Validate(v.Item(nameof(PlayerSpawns), i));
        }

        v.NotEmpty(nameof(SpawnArea), SpawnArea);
        if (SpawnArea.Length > 0 && Areas?.Any(a => a.Name == SpawnArea) != true)
        {
            v.Error(nameof(SpawnArea), $"names no area of this level ('{SpawnArea}')");
        }
        v.Vector(nameof(DeadZone_m), DeadZone_m);
        for (int i = 0; i < Buildings.Length; i++)
        {
            Buildings[i].Validate(v.Item(nameof(Buildings), i));
        }

        for (int i = 0; Walls is not null && i < Walls.Length; i++)
        {
            Validator item = v.Item(nameof(Walls), i);
            Walls[i].Validate(item);
            if (float.IsNaN(Walls[i].BaseElevation_m))
            {
                item.Error(nameof(WallDef.BaseElevation_m), "is required for level walls");
            }

            if (float.IsNaN(Walls[i].Height_m))
            {
                item.Error(nameof(WallDef.Height_m), "is required for level walls");
            }
        }

        LevelDefChecks.Items(v, nameof(Props), Props);
        LevelDefChecks.Items(v, nameof(Areas), Areas);
        LevelDefChecks.UniqueIds(v, nameof(OpponentSpawns), OpponentSpawns, s => s.Id);
        if (Patrols is not null)
        {
            LevelDefChecks.UniqueIds(v, nameof(Patrols), Patrols, p => p.Id);
        }

        if (Pickups is not null)
        {
            LevelDefChecks.UniqueIds(v, nameof(Pickups), Pickups, p => p.Id);
        }
    }
}

/// <summary>A patch of different ground (dirt, gravel, a concrete pad): drawn and hit by paint, not walked on separately.</summary>
public sealed class GroundPatchDef : IValidatable
{
    public float[] Rect_m { get; set; } = Array.Empty<float>();

    public string Material { get; set; } = "";

    /// <summary>
    /// A yard laid hard (concrete, asphalt): a track crossing it gives way to it, so wheels and paint meet the yard's
    /// own surface there (a farm lane running into a concrete farmyard).
    /// </summary>
    [Optional]
    public bool Paved { get; set; }

    public void Validate(Validator v)
    {
        LevelDefChecks.Rect(v, nameof(Rect_m), Rect_m);
        v.NotEmpty(nameof(Material), Material);
    }
}

public sealed class BuildingPlacementDef : IValidatable
{
    public string Building { get; set; } = "";

    /// <summary>World position of the building's local origin [x, y, z].</summary>
    public float[] Position_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float Yaw_deg { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Building), Building);
        v.Vector(nameof(Position_m), Position_m);
        v.InRange(nameof(Yaw_deg), Yaw_deg, -360, 360);
    }
}

/// <summary>
/// One place to play in a level: the whole of it, or the part inside <see cref="Rect_m"/> (x0, z0, x1, z1),
/// with invisible walls round it and the round's starts, patrols, pickups and walking off kept inside.
/// </summary>
/// <summary>How a field's layout is made whole from the half its file gives: mirrored across the halfway line, or turned half round its middle.</summary>
public enum FieldSymmetry
{
    Mirror,
    Rotate,
}

/// <summary>
/// A sports field: a rectangle of turf centred on the origin, its length along z between the two back lines. The side
/// starting at the +z end (the south) is side 0, the other side 1. Its layouts give the bunkers on side 0's half (z ≥ 0)
/// and say how the other half is made from it, so both sides play the same field.
/// </summary>
public sealed class FieldDef : IValidatable
{
    /// <summary>The field's width (x) and length (z, back line to back line), m.</summary>
    public float[] Size_m { get; set; } = Array.Empty<float>();

    /// <summary>Each side's start box behind its back line: [width, depth], m.</summary>
    public float[] StartBox_m { get; set; } = Array.Empty<float>();

    /// <summary>The solid cover each side starts behind, the same for both ends and in every layout.</summary>
    public FieldStartWallDef StartWall { get; set; } = new();

    public FieldLayoutDef[] Layouts { get; set; } = Array.Empty<FieldLayoutDef>();

    /// <summary>How the game dresses the field: its pitch, its bunkers' colours, the nets on the level's bounds and the banners on them (looks only).</summary>
    [Optional]
    public FieldDressingDef? Dressing { get; set; }

    public void Validate(Validator v)
    {
        Dressing?.Validate(v.Scope(nameof(Dressing)));
        LevelDefChecks.PositiveVector(v, nameof(Size_m), Size_m, 2);
        LevelDefChecks.PositiveVector(v, nameof(StartBox_m), StartBox_m, 2);
        StartWall.Validate(v.Scope(nameof(StartWall)));
        if (Layouts.Length == 0)
        {
            v.Error(nameof(Layouts), "needs at least one layout");
        }

        LevelDefChecks.UniqueIds(v, nameof(Layouts), Layouts, l => l.Id);
        for (int i = 0; i < Layouts.Length; i++)
        {
            Layouts[i].Validate(v.Item(nameof(Layouts), i));
            Layouts[i].CheckOnField(v.Item(nameof(Layouts), i), Size_m);
        }
    }
}

/// <summary>
/// The barrier at each end that a side starts behind: pieces of one kit prop in a row across the field, <see cref="Z_m"/> up
/// or down it from the middle, with gaps between them to leave by. Given once and stood at both ends, so neither side has
/// the better one.
/// </summary>
public sealed class FieldStartWallDef : IValidatable
{
    public string Prop { get; set; } = "";

    /// <summary>How far from the halfway line the row stands (m).</summary>
    public float Z_m { get; set; }

    /// <summary>The middle of each piece across the field (m), the same list mirrored: every −x has its x.</summary>
    public float[] X_m { get; set; } = Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Prop), Prop);
        v.InRange(nameof(Z_m), Z_m, 1, 200);
        if (X_m.Length == 0)
        {
            v.Error(nameof(X_m), "needs at least one piece");
        }

        foreach (float x in X_m)
        {
            if (!X_m.Any(other => MathF.Abs(other + x) < 0.01f))
            {
                v.Error(nameof(X_m), $"has a piece at {x} but none at {-x}: the barrier must be the same on both sides of the middle");
            }
        }
    }
}

/// <summary>
/// The field's looks (presentation only): its pitch, its bunkers' colours, nets all round on the level's bounds with a
/// skirt along their foot, banners hung on them, and the ground beyond.
/// </summary>
public sealed class FieldDressingDef : IValidatable
{
    /// <summary>Kit material of the ground all round the field, out to the horizon.</summary>
    public string Surroundings { get; set; } = "";

    public FieldPitchDef Pitch { get; set; } = new();

    public FieldFabricsDef Fabrics { get; set; } = new();

    public float NetHeight_m { get; set; }

    public float PostSpacing_m { get; set; }

    /// <summary>How thick the posts are (m), and how far out their stays are pegged.</summary>
    public float PostRadius_m { get; set; }

    public float StayReach_m { get; set; }

    /// <summary>How far the cables the netting hangs from sag between two posts (m).</summary>
    public float CableSag_m { get; set; }

    /// <summary>Kit materials: the netting (see-through), the posts, the cables and stays, the skirt along the foot, the pads round the posts' feet.</summary>
    public string Net { get; set; } = "";

    public string Posts { get; set; } = "";

    public string Cables { get; set; } = "";

    public string Skirt { get; set; } = "";

    public float SkirtHeight_m { get; set; }

    public FieldBannerDef[] Banners { get; set; } = Array.Empty<FieldBannerDef>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Surroundings), Surroundings);
        Pitch.Validate(v.Scope(nameof(Pitch)));
        Fabrics.Validate(v.Scope(nameof(Fabrics)));
        v.InRange(nameof(NetHeight_m), NetHeight_m, 1, 20);
        v.InRange(nameof(PostSpacing_m), PostSpacing_m, 1, 20);
        v.InRange(nameof(PostRadius_m), PostRadius_m, 0.01, 0.5);
        v.InRange(nameof(StayReach_m), StayReach_m, 0, 10);
        v.InRange(nameof(CableSag_m), CableSag_m, 0, 1);
        v.InRange(nameof(SkirtHeight_m), SkirtHeight_m, 0, 2);
        v.NotEmpty(nameof(Net), Net);
        v.NotEmpty(nameof(Posts), Posts);
        v.NotEmpty(nameof(Cables), Cables);
        v.NotEmpty(nameof(Skirt), Skirt);
        LevelDefChecks.Items(v, nameof(Banners), Banners);
    }
}

/// <summary>
/// The bunkers' colours: each end's bunkers and barrier in its own side's fabric and those near the halfway line in a
/// third, so you can always tell which way you're facing. Kit materials that stand in for the bunkers' own.
/// </summary>
public sealed class FieldFabricsDef : IValidatable
{
    /// <summary>Side 0's end (the south, +z), then side 1's.</summary>
    public string[] Ends { get; set; } = Array.Empty<string>();

    /// <summary>For bunkers within <see cref="Middle_m"/> of the halfway line.</summary>
    public string Middle { get; set; } = "";

    public float Middle_m { get; set; }

    public void Validate(Validator v)
    {
        if (Ends.Length != 2 || Ends.Any(string.IsNullOrEmpty))
        {
            v.Error(nameof(Ends), "needs two kit materials: the south end's, then the north end's");
        }

        v.NotEmpty(nameof(Middle), Middle);
        v.InRange(nameof(Middle_m), Middle_m, 0, 100);
    }
}

/// <summary>
/// The pitch's looks: mown in stripes across the field, worn down to the soil where people start, stand and run, and its
/// lines painted on (pitch.gdshader draws it from the ground material's photo and a mask game/world/PitchGround.cs paints).
/// </summary>
public sealed class FieldPitchDef : IValidatable
{
    /// <summary>How wide each mown stripe is, and how much lighter and darker than the grass they are (0: no stripes).</summary>
    public float Stripe_m { get; set; }

    public float StripeContrast { get; set; }

    /// <summary>
    /// The blades drawn standing near the camera on presets that show ground detail: how tall and how far apart (m), in how
    /// many sheets one over another, and how far from the camera (m) before the photo is left on its own.
    /// </summary>
    public float BladeHeight_m { get; set; }

    public float BladeSpacing_m { get; set; }

    public int BladeSheets { get; set; }

    public float BladeReach_m { get; set; }

    /// <summary>Kit material whose photo shows where the grass has worn away.</summary>
    public string Worn { get; set; } = "";

    /// <summary>How worn it is in the start boxes, round the bunkers and along the runs between them (0: not at all, 1: bare soil).</summary>
    public float WearStart { get; set; }

    public float WearBunkers { get; set; }

    public float WearRuns { get; set; }

    /// <summary>How far round a bunker the grass is worn (m).</summary>
    public float WearReach_m { get; set; }

    /// <summary>The painted lines: their colour, width, and where they run ([x0, z0, x1, z1]).</summary>
    public string LineColor { get; set; } = "";

    public float LineWidth_m { get; set; }

    public float[][] Lines_m { get; set; } = Array.Empty<float[]>();

    /// <summary>The start boxes' grass painted in their side's colour: the south one's, the north one's, and how strongly (0: not painted).</summary>
    public string[] BoxColors { get; set; } = Array.Empty<string>();

    public float BoxPaint { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Stripe_m), Stripe_m, 0.5, 50);
        v.InRange(nameof(StripeContrast), StripeContrast, 0, 1);
        v.InRange(nameof(BladeHeight_m), BladeHeight_m, 0.005, 0.2);
        v.InRange(nameof(BladeSpacing_m), BladeSpacing_m, 0.003, 0.2);
        v.InRange(nameof(BladeSheets), BladeSheets, 0, 24);
        v.InRange(nameof(BladeReach_m), BladeReach_m, 1, 60);
        v.NotEmpty(nameof(Worn), Worn);
        v.InRange(nameof(WearStart), WearStart, 0, 1);
        v.InRange(nameof(WearBunkers), WearBunkers, 0, 1);
        v.InRange(nameof(WearRuns), WearRuns, 0, 1);
        v.InRange(nameof(WearReach_m), WearReach_m, 0.1, 10);
        LevelDefChecks.HexColor(v, nameof(LineColor), LineColor);
        v.InRange(nameof(LineWidth_m), LineWidth_m, 0.02, 1);
        for (int i = 0; i < Lines_m.Length; i++)
        {
            v.Vector($"{nameof(Lines_m)}[{i}]", Lines_m[i], 4);
        }

        if (BoxColors.Length != 2)
        {
            v.Error(nameof(BoxColors), "needs two colours: the south box's, then the north box's");
        }

        foreach (string color in BoxColors)
        {
            LevelDefChecks.HexColor(v, nameof(BoxColors), color);
        }

        v.InRange(nameof(BoxPaint), BoxPaint, 0, 1);
    }
}

/// <summary>
/// A banner on the nets, or (without a <see cref="Material"/>) words painted on something already there: its middle and size,
/// the way it faces (yaw 0: towards +z), its cloth, its words and the colour they're printed in.
/// </summary>
public sealed class FieldBannerDef : IValidatable
{
    public string Text { get; set; } = "";

    public float[] At_m { get; set; } = Array.Empty<float>();

    public float[] Size_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float Yaw_deg { get; set; }

    /// <summary>The cloth's kit material, or left out for the words alone.</summary>
    [Optional]
    public string? Material { get; set; }

    /// <summary>The words' kit material; they're as large as fits <see cref="Size_m"/>, with a margin.</summary>
    public string Print { get; set; } = "";

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Text), Text);
        v.Vector(nameof(At_m), At_m);
        LevelDefChecks.PositiveVector(v, nameof(Size_m), Size_m, 2);
        v.NotEmpty(nameof(Print), Print);
    }
}

/// <summary>One layout of a field's bunkers: side 0's half of them, and how the other half is made.</summary>
public sealed class FieldLayoutDef : IValidatable
{
    /// <summary>The tags a bunker may carry, for the bots: how far up the field it is, and which side of it.</summary>
    public static readonly string[] Tags = { "back", "mid", "front", "snake", "wedge", "centre" };

    public string Id { get; set; } = "";

    public FieldSymmetry Symmetry { get; set; }

    /// <summary>The bunkers on side 0's half (z ≥ 0; one on the halfway line is its own twin when it's on the twin's spot).</summary>
    public FieldBunkerDef[] Bunkers { get; set; } = Array.Empty<FieldBunkerDef>();

    /// <summary>The lines runners cross that shooters watch (side 0's; each has its twin).</summary>
    public FieldLaneDef[] Lanes { get; set; } = Array.Empty<FieldLaneDef>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        if (Bunkers.Length == 0)
        {
            v.Error(nameof(Bunkers), "needs bunkers");
        }

        LevelDefChecks.Items(v, nameof(Bunkers), Bunkers);
        LevelDefChecks.Items(v, nameof(Lanes), Lanes);
    }

    /// <summary>Every bunker and lane on side 0's half of a field <paramref name="size"/> big.</summary>
    public void CheckOnField(Validator v, float[] size)
    {
        if (size is not { Length: 2 })
        {
            return;
        }

        float hx = size[0] * 0.5f, hz = size[1] * 0.5f;
        bool Inside(float[] p, float slack) => p is { Length: 2 } && MathF.Abs(p[0]) <= hx && p[1] >= -slack && p[1] <= hz;
        for (int i = 0; i < Bunkers.Length; i++)
        {
            if (!Inside(Bunkers[i].At_m, 0.01f))
            {
                v.Item(nameof(Bunkers), i).Error(nameof(FieldBunkerDef.At_m), "must be on side 0's half of the field (|x| ≤ width / 2, 0 ≤ z ≤ length / 2)");
            }
        }

        for (int i = 0; i < Lanes.Length; i++)
        {
            if (!Inside(Lanes[i].From_m, hz) || !Inside(Lanes[i].To_m, hz))
            {
                v.Item(nameof(Lanes), i).Error(nameof(FieldLaneDef.From_m), "must be on the field");
            }
        }
    }
}

/// <summary>A bunker of a layout: which kit prop, where on the plan, turned how, and its tags.</summary>
public sealed class FieldBunkerDef : IValidatable
{
    public string Prop { get; set; } = "";

    public float[] At_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float Yaw_deg { get; set; }

    public string[] Tags { get; set; } = Array.Empty<string>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Prop), Prop);
        v.Vector(nameof(At_m), At_m, 2);
        foreach (string tag in Tags)
        {
            if (Array.IndexOf(FieldLayoutDef.Tags, tag) < 0)
            {
                v.Error(nameof(Tags), $"'{tag}' is not one of {string.Join(", ", FieldLayoutDef.Tags)}");
            }
        }
    }
}

/// <summary>A lane: a line across the field that players run along, and shooters watch.</summary>
public sealed class FieldLaneDef : IValidatable
{
    public string Name { get; set; } = "";

    public float[] From_m { get; set; } = Array.Empty<float>();

    public float[] To_m { get; set; } = Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.Vector(nameof(From_m), From_m, 2);
        v.Vector(nameof(To_m), To_m, 2);
    }
}

public sealed class PlaceDef : IValidatable
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Description { get; set; } = "";

    /// <summary>The play area on the plan; omitted for the whole level.</summary>
    [Optional]
    public float[]? Rect_m { get; set; }

    /// <summary>Where you come in (one at random each round); omitted for the level's own entries inside the rect.</summary>
    [Optional]
    public SpawnDef[]? PlayerSpawns { get; set; }

    /// <summary>Where the eliminated walk off to; omitted for the level's.</summary>
    [Optional]
    public float[]? DeadZone_m { get; set; }

    /// <summary>The starts' distances (rules.jsonc "spawning") are scaled by this here: a smaller place, closer starts (1 if left out).</summary>
    [Optional]
    public float SpawnScale { get; set; } = 1f;

    /// <summary>The viewpoint (by name) its picture in the menu is taken from; the first inside it if left out.</summary>
    [Optional]
    public string? Still { get; set; }

    /// <summary>On a field: which of its layouts of bunkers this place plays (the whole field; the first layout if left out).</summary>
    [Optional]
    public string? Layout { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(DisplayName), DisplayName);
        v.NotEmpty(nameof(Description), Description);
        if (Rect_m is not null && (Rect_m.Length != 4 || Rect_m[2] <= Rect_m[0] || Rect_m[3] <= Rect_m[1]))
        {
            v.Error(nameof(Rect_m), "must be [x0, z0, x1, z1] with x1 > x0 and z1 > z0");
        }

        for (int i = 0; PlayerSpawns is not null && i < PlayerSpawns.Length; i++)
        {
            PlayerSpawns[i].Validate(v.Item(nameof(PlayerSpawns), i));
        }

        if (DeadZone_m is not null)
        {
            v.Vector(nameof(DeadZone_m), DeadZone_m);
        }

        v.InRange(nameof(SpawnScale), SpawnScale, 0.2, 1);
    }
}

/// <summary>A place an opponent can start. The round's mode and size decide how many start; real rounds also start them at cover points.</summary>
public sealed class OpponentSpawnDef : IValidatable
{
    public string Id { get; set; } = "";

    public float[] Position_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float Yaw_deg { get; set; }

    /// <summary>Behaviours that may start here (sentry, patroller, rusher).</summary>
    public string[] Roles { get; set; } = Array.Empty<string>();

    [Optional]
    public string? Patrol { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.Vector(nameof(Position_m), Position_m);
        v.InRange(nameof(Yaw_deg), Yaw_deg, -360, 360);
        if (Roles.Length == 0)
        {
            v.Error(nameof(Roles), "must list at least one role");
        }
    }
}

public sealed class PatrolDef : IValidatable
{
    public string Id { get; set; } = "";

    /// <summary>Waypoints [x, y, z]; y is the floor the point is on.</summary>
    public float[][] Points_m { get; set; } = Array.Empty<float[]>();

    [Optional]
    public bool Loop { get; set; } = true;

    /// <summary>How long a patroller lingers at each waypoint.</summary>
    [Optional]
    public float Pause_s { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        if (Points_m.Length < 2)
        {
            v.Error(nameof(Points_m), "needs at least two points");
        }

        for (int i = 0; i < Points_m.Length; i++)
        {
            v.Vector(nameof(Points_m) + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", Points_m[i]);
        }

        v.InRange(nameof(Pause_s), Pause_s, 0, 120);
    }
}

public sealed class ViewpointDef : IValidatable
{
    public string Name { get; set; } = "";

    public float[] Position_m { get; set; } = Array.Empty<float>();

    public float Yaw_deg { get; set; }

    public float Pitch_deg { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.Vector(nameof(Position_m), Position_m);
        v.InRange(nameof(Yaw_deg), Yaw_deg, -360, 360);
        v.InRange(nameof(Pitch_deg), Pitch_deg, -89, 89);
    }
}

public enum PickupKind
{
    Pod,
    Air,
}

public sealed class PickupDef : IValidatable
{
    public string Id { get; set; } = "";

    public PickupKind Kind { get; set; }

    public float[] Position_m { get; set; } = Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.Vector(nameof(Position_m), Position_m);
    }
}

/// <summary>
/// A level's objectives: where the case may start (Retrieve: one at random each round, each spot inside a named indoor
/// area, its building), the ways out with it (without any, round each player spawn) and the rooms to hold (Hold: area
/// names, every area of that name making up the room). A level offers each objective it has places for.
/// </summary>
public sealed class LevelObjectivesDef : IValidatable
{
    [Optional]
    public float[][] CaseSpots_m { get; set; } = Array.Empty<float[]>();

    [Optional]
    public ExitDef[]? Exits { get; set; }

    [Optional]
    public string[] HoldRooms { get; set; } = Array.Empty<string>();

    public void Validate(Validator v)
    {
        for (int i = 0; i < CaseSpots_m.Length; i++)
        {
            v.Vector($"{nameof(CaseSpots_m)}[{i}]", CaseSpots_m[i]);
        }

        LevelDefChecks.Items(v, nameof(Exits), Exits);
        if (HoldRooms.Distinct(StringComparer.Ordinal).Count() != HoldRooms.Length)
        {
            v.Error(nameof(HoldRooms), "lists a room twice");
        }
    }
}

/// <summary>
/// A railway track along a polyline in plan ([x, z] points, at <see cref="Elevation_m"/>): two rails of the given profile
/// <see cref="Gauge_m"/> apart (inside faces), which paint and sight meet but walking steps over, and sleepers under them
/// (drawn by the game, looks only) in the sleeper material.
/// </summary>
public sealed class TrackDef : IValidatable
{
    public float[][] Points_m { get; set; } = Array.Empty<float[]>();

    [Optional]
    public float Elevation_m { get; set; }

    /// <summary>Between the rails' inside faces (standard gauge by default).</summary>
    [Optional]
    public float Gauge_m { get; set; } = 1.435f;

    [Optional]
    public float RailHeight_m { get; set; } = 0.15f;

    [Optional]
    public float RailWidth_m { get; set; } = 0.07f;

    public string RailMaterial { get; set; } = "";

    public string SleeperMaterial { get; set; } = "";

    public void Validate(Validator v)
    {
        if (Points_m.Length < 2)
        {
            v.Error(nameof(Points_m), "needs at least two points");
        }

        for (int i = 0; i < Points_m.Length; i++)
        {
            v.Vector($"{nameof(Points_m)}[{i}]", Points_m[i], 2);
        }

        v.InRange(nameof(Gauge_m), Gauge_m, 0.3, 3);
        v.InRange(nameof(RailHeight_m), RailHeight_m, 0.02, 0.5);
        v.InRange(nameof(RailWidth_m), RailWidth_m, 0.01, 0.3);
        v.NotEmpty(nameof(RailMaterial), RailMaterial);
        v.NotEmpty(nameof(SleeperMaterial), SleeperMaterial);
    }
}

/// <summary>A way out with the case: carried within the rules' exit radius of it, the case is out.</summary>
public sealed class ExitDef : IValidatable
{
    public string Name { get; set; } = "";

    public float[] At_m { get; set; } = Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.Vector(nameof(At_m), At_m);
    }
}

/// <summary>
/// The areas to play in (levels/areas.jsonc), in menu order. Every area is open, and so is every place
/// in it (its level file's "places"): nothing is unlocked by playing another.
/// </summary>
public sealed class AreaListDef : IValidatable
{
    public AreaEntryDef[] Areas { get; set; } = Array.Empty<AreaEntryDef>();

    /// <summary>What the records in the menu count (records are only for you to beat: they unlock nothing).</summary>
    [Optional]
    public RecordsDef Records { get; set; } = new();

    public void Validate(Validator v)
    {
        if (Areas.Length == 0)
        {
            v.Error(nameof(Areas), "must list at least one area");
        }

        LevelDefChecks.UniqueIds(v, nameof(Areas), Areas, l => l.Id);
        Records.Validate(v.Scope(nameof(Records)));
    }
}

/// <summary>What the records in the menu count: accuracy only from rounds with at least <see cref="AccuracyMinShots"/> shots.</summary>
public sealed class RecordsDef : IValidatable
{
    [Optional]
    public int AccuracyMinShots { get; set; } = 10;

    public void Validate(Validator v) => v.InRange(nameof(AccuracyMinShots), AccuracyMinShots, 1, 1000);
}

/// <summary>One area: its level file, its difficulty tiers, and the roster scripted solo runs fill.</summary>
public sealed class AreaEntryDef : IValidatable
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>The level file.</summary>
    public string File { get; set; } = "";

    /// <summary>Difficulty tiers, easiest first.</summary>
    public TierDef[] Tiers { get; set; } = Array.Empty<TierDef>();

    /// <summary>
    /// Opponent spawn ids that scripted solo runs over the whole level (smoke tests, demos) fill in this
    /// order, so they play out the same every time; real rounds deal random starts instead.
    /// </summary>
    public string[] Roster { get; set; } = Array.Empty<string>();

    /// <summary>
    /// The place the menu has picked when you haven't played this area last (an id from the level's "places"): a smaller
    /// part of a big area, where a first round finds its opponents sooner. The first place, the whole area, if left out.
    /// </summary>
    [Optional]
    public string? FirstPlace { get; set; }

    /// <summary>
    /// The mode the menu has picked when you haven't played this area last (an id from rules.jsonc "modes"): what the area
    /// is best at. The first mode if left out.
    /// </summary>
    [Optional]
    public string? FirstMode { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(DisplayName), DisplayName);
        v.NotEmpty(nameof(File), File);
        if (Tiers.Length == 0)
        {
            v.Error(nameof(Tiers), "an area needs at least one difficulty tier");
        }

        if (Roster.Length == 0)
        {
            v.Error(nameof(Roster), "an area needs a roster for scripted runs");
        }

        if (Roster.Distinct(StringComparer.Ordinal).Count() != Roster.Length)
        {
            v.Error(nameof(Roster), "lists a spawn twice");
        }

        LevelDefChecks.UniqueIds(v, nameof(Tiers), Tiers, t => t.Id);
    }
}

/// <summary>
/// One difficulty tier of an area: how good the bots are, how long the round lasts and what everyone
/// carries. Never how many there are: the mode and size are picked separately.
/// </summary>
public sealed class TierDef : IValidatable
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public float TimeLimit_s { get; set; }

    public int StartPods { get; set; }

    /// <summary>Spare pods every bot starts with, teammates and opponents alike.</summary>
    public int BotPods { get; set; }

    public bool Pickups { get; set; }

    /// <summary>Which bot difficulty tier (bots/difficulty.jsonc) every bot plays at.</summary>
    public string Bots { get; set; } = "";

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(DisplayName), DisplayName);
        v.NotEmpty(nameof(Bots), Bots);
        v.InRange(nameof(TimeLimit_s), TimeLimit_s, 30, 7200);
        v.InRange(nameof(StartPods), StartPods, 0, 10);
        v.InRange(nameof(BotPods), BotPods, 0, 10);
    }
}

internal static class LevelDefChecks
{
    public static void UniqueIds<T>(Validator v, string property, T[] items, Func<T, string> id)
        where T : IValidatable
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < items.Length; i++)
        {
            Validator item = v.Item(property, i);
            items[i].Validate(item);
            string key = id(items[i]);
            if (!string.IsNullOrEmpty(key) && !seen.Add(key))
            {
                item.Error("id", $"duplicate id '{key}'");
            }
        }
    }

    public static void Items<T>(Validator v, string property, T[]? items)
        where T : IValidatable
    {
        for (int i = 0; items is not null && i < items.Length; i++)
        {
            items[i].Validate(v.Item(property, i));
        }
    }

    /// <summary>A colour written #rrggbb.</summary>
    public static void Colour(Validator v, string property, string? value)
    {
        if (value is not { Length: 7 } || value[0] != '#' || !value.Skip(1).All(char.IsAsciiHexDigit))
        {
            v.Error(property, $"'{value}' must be a colour written #rrggbb");
        }
    }

    public static void Rect(Validator v, string property, float[]? rect)
    {
        v.Vector(property, rect, 4);
        if (rect is { Length: 4 } && (rect[2] <= rect[0] || rect[3] <= rect[1]))
        {
            v.Error(property, "must be [x0, z0, x1, z1] with x1 > x0 and z1 > z0");
        }
    }

    public static void Rects(Validator v, string property, float[][]? rects)
    {
        for (int i = 0; rects is not null && i < rects.Length; i++)
        {
            Rect(v, property + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", rects[i]);
        }
    }

    public static void PositiveVector(Validator v, string property, float[]? value, int length)
    {
        v.Vector(property, value, length);
        if (value is not null && value.Length == length && value.Any(f => f <= 0f))
        {
            v.Error(property, "all sizes must be > 0");
        }
    }

    public static void HexColor(Validator v, string property, string value)
    {
        bool ok = value.Length is 7 or 9 && value[0] == '#' &&
                  value.AsSpan(1).ToString().All(Uri.IsHexDigit);
        if (!ok)
        {
            v.Error(property, $"must be a colour like \"#8a8a85\" (got \"{value}\")");
        }
    }
}

#pragma warning restore CA1707

/// <summary>
/// A wood: trees scattered over a rectangle of the plan (x0, z0, x1, z1), about one to every <see cref="Spacing_m"/>
/// square (a jittered grid, with a share of the cells left empty for glades), none in the clearings, dealt from
/// <see cref="Seed"/> so every copy of a round grows the same wood. Each trunk is a cylinder paint, sight and walking all
/// meet (the canopy above is looks only).
/// </summary>
public sealed class TreeStandDef : IValidatable
{
    public string Name { get; set; } = "";

    public float[] Rect_m { get; set; } = Array.Empty<float>();

    /// <summary>Mean distance between neighbouring trees.</summary>
    public float Spacing_m { get; set; }

    /// <summary>Share of the grid's cells with no tree (glades, the odd gap).</summary>
    [Optional]
    public float Gaps { get; set; } = 0.15f;

    /// <summary>The trunks' radius at the foot, least and most.</summary>
    public float[] TrunkRadius_m { get; set; } = Array.Empty<float>();

    /// <summary>The trees' height, least and most (the trunk's cylinder is the lower part of it).</summary>
    public float[] Height_m { get; set; } = Array.Empty<float>();

    /// <summary>Rectangles kept clear of trees: rides, clearings, a road through.</summary>
    [Optional]
    public float[][]? Clear_m { get; set; }

    public int Seed { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.Vector(nameof(Rect_m), Rect_m, 4);
        v.InRange(nameof(Spacing_m), Spacing_m, 1.5, 50);
        v.InRange(nameof(Gaps), Gaps, 0, 0.95);
        v.Vector(nameof(TrunkRadius_m), TrunkRadius_m, 2);
        v.Vector(nameof(Height_m), Height_m, 2);
        if (TrunkRadius_m.Length == 2 && (TrunkRadius_m[0] < 0.05f || TrunkRadius_m[1] < TrunkRadius_m[0] || TrunkRadius_m[1] > 1.5f))
        {
            v.Error(nameof(TrunkRadius_m), "needs 0.05 ≤ least ≤ most ≤ 1.5");
        }

        if (Height_m.Length == 2 && (Height_m[0] < 2f || Height_m[1] < Height_m[0] || Height_m[1] > 40f))
        {
            v.Error(nameof(Height_m), "needs 2 ≤ least ≤ most ≤ 40");
        }

        for (int i = 0; Clear_m is not null && i < Clear_m.Length; i++)
        {
            v.Vector($"{nameof(Clear_m)}[{i}]", Clear_m[i], 4);
        }
    }
}

/// <summary>
/// Rolling ground (M5.8): a height field over the level, from smooth hills and dips, banks along lines and a gentle
/// unevenness everywhere, held level on flats (under buildings, in yards, at the gates) and at the level's edge, with
/// stream beds cut into it. The sim's paint, sight and wheels, the bots' grid and walking all meet the same ground.
/// </summary>
public sealed class TerrainDef : IValidatable
{
    /// <summary>The height field's grid (m).</summary>
    public float Cell_m { get; set; } = 1f;

    [Optional]
    public TerrainHillDef[]? Hills { get; set; }

    [Optional]
    public TerrainRidgeDef[]? Ridges { get; set; }

    [Optional]
    public TerrainStreamDef[]? Streams { get; set; }

    [Optional]
    public TerrainFlatDef[]? Flats { get; set; }

    /// <summary>Round a flat the ground blends back to its own over this far (m).</summary>
    public float FlatMargin_m { get; set; }

    /// <summary>The ground comes back to level this far inside the level's bounds (the fence stands on the level).</summary>
    public float Edge_m { get; set; }

    /// <summary>A track's ground is level across it, blending back to the ground beside it over this far (m).</summary>
    public float RoadMargin_m { get; set; }

    /// <summary>Layers of gentle unevenness everywhere (the long swells of a field, the bumps a wheel feels).</summary>
    [Optional]
    public TerrainNoiseDef[]? Noise { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Cell_m), Cell_m, 0.25, 8);
        v.InRange(nameof(FlatMargin_m), FlatMargin_m, 0, 100);
        v.InRange(nameof(Edge_m), Edge_m, 0, 200);
        v.InRange(nameof(RoadMargin_m), RoadMargin_m, 0, 50);
        LevelDefChecks.Items(v, nameof(Hills), Hills);
        LevelDefChecks.Items(v, nameof(Ridges), Ridges);
        LevelDefChecks.Items(v, nameof(Streams), Streams);
        LevelDefChecks.Items(v, nameof(Flats), Flats);
        LevelDefChecks.Items(v, nameof(Noise), Noise);
    }
}

/// <summary>A smooth round hill (a dip, if its height is below zero): its middle, its radius and how high it rises there.</summary>
public sealed class TerrainHillDef : IValidatable
{
    public float[] At_m { get; set; } = Array.Empty<float>();

    public float Radius_m { get; set; }

    public float Height_m { get; set; }

    public void Validate(Validator v)
    {
        v.Vector(nameof(At_m), At_m, 2);
        v.InRange(nameof(Radius_m), Radius_m, 1, 1000);
        v.InRange(nameof(Height_m), Height_m, -30, 60);
    }
}

/// <summary>A bank along a line of points (x, z): so wide at its foot, so high along its crest.</summary>
public sealed class TerrainRidgeDef : IValidatable
{
    public float[][] Points_m { get; set; } = Array.Empty<float[]>();

    public float Width_m { get; set; }

    public float Height_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Width_m), Width_m, 0.5, 200);
        v.InRange(nameof(Height_m), Height_m, -30, 30);
        if (Points_m.Length < 2)
        {
            v.Error(nameof(Points_m), "needs at least two points");
        }

        for (int i = 0; i < Points_m.Length; i++)
        {
            v.Vector($"{nameof(Points_m)}[{i}]", Points_m[i], 2);
        }
    }
}

/// <summary>
/// A stream bed along a line of points (x, z): cut so deep into the ground, so wide at its bottom, its banks sloping up
/// over so far each side; its bottom of a ground material (mud).
/// </summary>
public sealed class TerrainStreamDef : IValidatable
{
    public string Name { get; set; } = "";

    public float[][] Points_m { get; set; } = Array.Empty<float[]>();

    public float Width_m { get; set; }

    public float Depth_m { get; set; }

    public float Banks_m { get; set; }

    public string Material { get; set; } = "";

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.NotEmpty(nameof(Material), Material);
        v.InRange(nameof(Width_m), Width_m, 0.5, 50);
        v.InRange(nameof(Depth_m), Depth_m, 0.05, 10);
        v.InRange(nameof(Banks_m), Banks_m, 0.1, 50);
        if (Points_m.Length < 2)
        {
            v.Error(nameof(Points_m), "needs at least two points");
        }

        for (int i = 0; i < Points_m.Length; i++)
        {
            v.Vector($"{nameof(Points_m)}[{i}]", Points_m[i], 2);
        }
    }
}

/// <summary>A rectangle (x0, z0, x1, z1) where the ground is held level at a height (under a building, a yard).</summary>
public sealed class TerrainFlatDef : IValidatable
{
    public float[] Rect_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float Height_m { get; set; }

    /// <summary>
    /// Level at the ground's own height at the rect's middle (its hills, banks and swells; before any flats) instead of
    /// <see cref="Height_m"/>: where tracks meet on a hillside, a level crossroads.
    /// </summary>
    [Optional]
    public bool Natural { get; set; }

    public void Validate(Validator v)
    {
        v.Vector(nameof(Rect_m), Rect_m, 4);
        v.InRange(nameof(Height_m), Height_m, -30, 60);
    }
}

/// <summary>A layer of gentle unevenness everywhere: bumps about so far across and so high (at most), from a seed.</summary>
public sealed class TerrainNoiseDef : IValidatable
{
    public float Size_m { get; set; }

    public float Height_m { get; set; }

    public uint Seed { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Size_m), Size_m, 1, 1000);
        v.InRange(nameof(Height_m), Height_m, 0, 20);
    }
}

/// <summary>A road or track: a line of points on the plan (x, z), so wide, of a ground material.</summary>
public sealed class RoadDef : IValidatable
{
    public string Name { get; set; } = "";

    public float[][] Points_m { get; set; } = Array.Empty<float[]>();

    public float Width_m { get; set; }

    public string Material { get; set; } = "";

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.InRange(nameof(Width_m), Width_m, 1, 20);
        if (Points_m.Length < 2)
        {
            v.Error(nameof(Points_m), "needs at least two points");
        }

        for (int i = 0; i < Points_m.Length; i++)
        {
            v.Vector($"{nameof(Points_m)}[{i}]", Points_m[i], 2);
        }
    }
}

/// <summary>A vehicle (vehicles.jsonc) standing at a place when the round starts.</summary>
public sealed class VehiclePlacementDef : IValidatable
{
    public string Vehicle { get; set; } = "";

    public float[] Position_m { get; set; } = Array.Empty<float>();

    [Optional]
    public float Yaw_deg { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Vehicle), Vehicle);
        v.Vector(nameof(Position_m), Position_m);
    }
}
