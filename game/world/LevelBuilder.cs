using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Level;
using SVector3 = System.Numerics.Vector3;
using SQuaternion = System.Numerics.Quaternion;

namespace Pb.Game.World;

/// <summary>
/// Builds a compound level from its <see cref="LevelLayout"/>: greybox meshes merged per area chunk
/// and material, walking collision, occluders, per-room ambient light and prop models. Every piece
/// comes from the same primitives the sim collides paint with, so what you see is what you hit.
/// </summary>
public partial class LevelBuilder : Node3D
{
    /// <summary>Meshes are merged per chunk of this size (m) so frustum and occlusion culling still work.</summary>
    private const float ChunkSize = 24f;

    /// <summary>The scrubland around every level is this material.</summary>
    public const string SurroundingsMaterial = "grass_dry";

    /// <summary>What's left of the glass in window frames is this material.</summary>
    public const string GlassMaterial = "glass_dirty";

    /// <summary>Side of the scrubland square around the level (m).</summary>
    private const float SurroundingsSize = 4000f;

    private MaterialLibrary _materials = null!;

    /// <summary>The level's materials, as built (for dressing added after the level).</summary>
    public MaterialLibrary Materials => _materials;

    /// <summary>Bays of net, banners and signs a field's dressing built.</summary>
    public int FieldPieces { get; private set; }

    public int MeshCount { get; private set; }

    public int ColliderCount { get; private set; }

    /// <summary>How many props are drawn by shapes built in code (<see cref="PropShapes"/>), and their triangles.</summary>
    public int ShapeCount { get; private set; }

    public int ShapeTriangles { get; private set; }

    /// <summary>How many windows and doors got frames (<see cref="OpeningFrames"/>).</summary>
    public int FramedOpenings { get; private set; }

    /// <summary>How many buildings got gutters, downpipes or roof trusses (<see cref="BuildingDetails"/>).</summary>
    public int DressedBuildings { get; private set; }

    /// <summary>How many wall runs got piers, coping, wire or rubble (<see cref="WallDressing"/>).</summary>
    public int DressedWalls { get; private set; }

    /// <summary>How many inside wall faces got a skirting board (<see cref="Skirting"/>).</summary>
    public int SkirtedFaces { get; private set; }

    /// <summary>How many pylons and poles stand out beyond the level (<see cref="Scenery"/>).</summary>
    public int SceneryCount { get; private set; }

    /// <summary>How many trees stand out beyond the level (<see cref="Woods"/>).</summary>
    public int TreeCount { get; private set; }

    /// <summary>How many sprigs of leaves stand out of its hedges (<see cref="Hedges"/>).</summary>
    public int HedgeSprigs { get; private set; }

    /// <summary>The level's own woods (Thornwick's stands), if it has any, and its hedges' leaves.</summary>
    private Woods? _stands;

    /// <summary>The woods out beyond the level.</summary>
    private Woods? _copses;

    /// <summary>
    /// The woods as a graphics preset has them: the level's own drawn out to its view scale's share of their ranges, and how
    /// many of their leaves, and whether those cast shadows.
    /// </summary>
    public void ApplyPreset(GraphicsPresetDef preset)
    {
        _stands?.ViewScale(preset.ViewScale);
        _stands?.Leaves(preset.LeafDensity, preset.LeafShadows && preset.Shadows);
        _copses?.Leaves(preset.LeafDensity, false);
    }

    /// <summary>What lies round a level past its bounds: scrub, or the field it's in when its own ground is grass.</summary>
    public static string Surroundings(LevelLayout level) => level.GroundMaterial.Id == FieldMaterial ? FieldMaterial : SurroundingsMaterial;

    private const string FieldMaterial = "grass_field";

    /// <summary>Where rain runs off the buildings' and walls' details down their faces, for <see cref="RunOff"/>.</summary>
    public List<Drip> Drips { get; } = new();

    /// <summary>Where the free-standing walls' piers stand (middle, half-width), for things painted on those walls to keep clear of.</summary>
    public List<(Vector3 At, float Half)> Piers { get; } = new();

    /// <summary>Where the walls' barbed wire runs, strand by strand, for <see cref="SnaggedBags"/>.</summary>
    public List<WireStrand> Strands { get; } = new();

    /// <summary>The materials of the models that come in colours of their own, by model and colour, and how many of each are placed.</summary>
    private readonly Dictionary<(string Model, string Paint), ShaderMaterial?> _paints = new();
    private readonly Dictionary<string, int> _painted = new(StringComparer.Ordinal);

    /// <summary>
    /// Builds the level: its primitives, the props, and the buildings' frames and details from their
    /// templates (<see cref="LevelLayout.Buildings"/>).
    /// </summary>
    public void Build(LevelLayout level, MaterialLibrary materials, bool ambientProbes = true, HorizonDef? horizon = null, WoodsDef? woods = null,
        TerrainViewDef? terrainView = null, GroundEdgesDef? edges = null, RoomLightDef? rooms = null)
    {
        foreach (Part _ in BuildInParts(level, materials, ambientProbes, horizon, woods, terrainView, edges, rooms))
        {
        }
    }

    /// <summary>The parts <see cref="BuildInParts"/> builds the level in, in their order.</summary>
    public enum Part
    {
        /// <summary>The props (models, or shapes built in code) and the buildings' and walls' details.</summary>
        Props,

        /// <summary>The meshes of everything built in code, and the ground.</summary>
        Shapes,

        /// <summary>The horizon and the woods, the plain meshes, and what walking collides with.</summary>
        Surroundings,
    }

    /// <summary>
    /// <see cref="Build"/> a part at a time (Phase 7, the loading bar): each step says which part comes next and builds it
    /// when asked for the step after, so whoever's building can draw a frame in between. The level is whole once it has
    /// been run to its end.
    /// </summary>
    public IEnumerable<Part> BuildInParts(LevelLayout level, MaterialLibrary materials, bool ambientProbes = true, HorizonDef? horizon = null,
        WoodsDef? woods = null, TerrainViewDef? terrainView = null, GroundEdgesDef? edges = null, RoomLightDef? rooms = null)
    {
        _terrainView = terrainView;
        var clock = new Pb.Game.Core.LoadClock();
        clock.Wait();
        yield return Part.Props;
        clock.Resume();
        foreach (Node child in GetChildren())
        {
            child.QueueFree();
        }

        _materials = materials;
        Drips.Clear();
        Piers.Clear();
        Strands.Clear();
        _painted.Clear();
        MeshCount = 0;
        ColliderCount = 0;
        ShapeTriangles = 0;

        // Props: a generated model if it loads, else the shape built in code, else the colliders as greybox.
        var render = new List<LevelPrimitive>();
        var missingModels = new HashSet<int>();
        var shapes = new Dictionary<(int Cx, int Cz), ShapeMesh>();
        var materialIds = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (KitMaterial m in level.Materials)
        {
            materialIds[m.Id] = m.Index;
        }

        ShapeCount = 0;
        foreach (PropInstance prop in level.Props)
        {
            bool drawn = prop.Type.HasModel && TryPlaceModel(prop);
            if (!drawn && prop.Type.HasShape)
            {
                drawn = TryBuildShape(level, prop, shapes, FieldDressing.Fabrics(level, prop, id => materialIds.TryGetValue(id, out int index) ? index : -1));
            }

            if (!drawn && prop.Type.HasVisual)
            {
                for (int i = prop.FirstPrimitive; i < prop.FirstPrimitive + prop.PrimitiveCount; i++)
                {
                    missingModels.Add(i);
                }
            }
        }

        // The buildings' frames in their openings, gutters and trusses.
        var frames = new Dictionary<int, int>();
        foreach (PlacedBuilding b in level.Buildings)
        {
            if (b.Template.Def.Frames is { } id && materialIds.TryGetValue(id, out int index))
            {
                frames[b.Owner] = index;
            }
        }

        clock.Lap("props");
        int glass = materialIds.TryGetValue(GlassMaterial, out int g) ? g : -1;
        FramedOpenings = OpeningFrames.Build(level, owner => frames.TryGetValue(owner, out int m) ? m : -1, glass, at => ChunkMesh(shapes, at.X, at.Z));
        DressedBuildings = BuildingDetails.Build(level, id => materialIds.TryGetValue(id, out int index) ? index : -1, at => ChunkMesh(shapes, at.X, at.Z), Drips);
        DressedWalls = WallDressing.Build(level, id => materialIds.TryGetValue(id, out int index) ? index : -1, at => ChunkMesh(shapes, at.X, at.Z), Drips, Piers, Strands);
        SkirtedFaces = Skirting.Build(level, id => materialIds.TryGetValue(id, out int index) ? index : -1, at => ChunkMesh(shapes, at.X, at.Z));
        SceneryCount = Scenery.Build(level, id => materialIds.TryGetValue(id, out int index) ? index : -1, at => ChunkMesh(shapes, at.X, at.Z));
        var sheets = new Dictionary<(int Cx, int Cz), ShapeMesh>();
        FieldPieces = FieldDressing.Build(level, id => materialIds.TryGetValue(id, out int index) ? index : -1, at => ChunkMesh(shapes, at.X, at.Z),
            at => ChunkMesh(sheets, at.X, at.Z));

        clock.Lap("details");
        clock.Wait();
        yield return Part.Shapes;
        clock.Resume();
        foreach (((int cx, int cz), ShapeMesh shape) in shapes)
        {
            var mesh = new ArrayMesh();
            shape.Commit(mesh, m => _materials[m]);
            AddChild(new MeshInstance3D { Name = $"Props_{cx}_{cz}", Mesh = ShapeMesh.WithLods(mesh) });
            ShapeTriangles += shape.TriangleCount;
            MeshCount++;
        }

        // See-through sheets (a field's netting) as they are, casting no shadow: a net's would be a faint dapple, not a wall's.
        foreach (((int cx, int cz), ShapeMesh sheet) in sheets)
        {
            var mesh = new ArrayMesh();
            sheet.Commit(mesh, m => _materials[m]);
            AddChild(new MeshInstance3D { Name = $"Sheets_{cx}_{cz}", Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            ShapeTriangles += sheet.TriangleCount;
            MeshCount++;
        }

        for (int i = 0; i < level.Primitives.Count; i++)
        {
            LevelPrimitive p = level.Primitives[i];
            if (p.Has(PrimitiveFlags.Render) || missingModels.Contains(i))
            {
                render.Add(p);
            }
        }

        clock.Lap("shape meshes");
        BuildGround(level);
        clock.Lap("ground");
        clock.Wait();
        yield return Part.Surroundings;
        clock.Resume();
        if (horizon is not null)
        {
            Pb.Sim.Collision.Aabb b = level.Bounds;
            AddChild(Horizon.Build(new Vector3((b.Min.X + b.Max.X) * 0.5f, 0f, (b.Min.Z + b.Max.Z) * 0.5f), StableHash(level.Id), horizon));
        }

        TreeCount = 0;
        if (woods is not null)
        {
            Pb.Sim.Collision.Aabb b = level.Bounds;
            var trees = _copses = new Woods { Name = "Woods" };
            AddChild(trees);
            trees.Build(new Rect2(b.Min.X, b.Min.Z, b.Max.X - b.Min.X, b.Max.Z - b.Min.Z), StableHash(level.Id), woods, level.Scenery);
            TreeCount = trees.TreeCount;
            // The level's own woods, where the sim has their trunks, and its hedges' leaves.
            var stands = _stands = new Woods { Name = "Stands" };
            AddChild(stands);
            stands.BuildStands(level.Trees, woods);
            TreeCount += stands.TreeCount;
            HedgeSprigs = Hedges.Build(stands, level, woods);
        }

        clock.Lap("horizon and woods");
        if (edges is not null)
        {
            TerrainTriangles += GroundEdges.Build(this, level, render, _materials, edges);
        }

        BuildMeshes(render);
        clock.Lap("meshes");
        BuildCollision(level);
        BuildOccluders(level);
        if (ambientProbes && rooms is not null)
        {
            BuildAmbientProbes(level, rooms);
        }

        clock.Lap("colliders");
        BuildTimes = clock.Parts;
    }

    /// <summary>How long each part of the last <see cref="Build"/> took.</summary>
    public string BuildTimes { get; private set; } = "";

    /// <summary>The dedicated server: only what walking needs (the level's walking colliders and the ground), nothing drawn.</summary>
    public void BuildWalking(LevelLayout level)
    {
        foreach (Node child in GetChildren())
        {
            child.QueueFree();
        }

        ColliderCount = 0;
        AddGroundBody(level);
        BuildCollision(level);
    }

    /// <summary>Triangles in the rolling ground's meshes (M5.8), when the level has one.</summary>
    public int TerrainTriangles { get; private set; }

    private TerrainViewDef? _terrainView;

    private void BuildGround(LevelLayout level)
    {
        Pb.Sim.Collision.Aabb b = level.Bounds;
        var size = new Vector2(b.Max.X - b.Min.X, b.Max.Z - b.Min.Z);
        var center = new Vector3((b.Min.X + b.Max.X) * 0.5f, 0f, (b.Min.Z + b.Max.Z) * 0.5f);

        // The playable ground, plus scrubland reaching well past where fog swallows it (the sky below
        // the horizon is fog-coloured, so there's no visible edge).
        int grass = FindMaterial(level, Surroundings(level), level.GroundMaterial.Index);
        if (level.Terrain is { } terrain)
        {
            // The rolling ground over the level, and the scrubland round it (not under it, where it would show in the dips).
            var ground = new Node3D { Name = "Ground" };
            AddChild(ground);
            TerrainTriangles = TerrainMesh.Build(ground, terrain, m => _materials[m], (m, order) => _materials.EdgeVariant(m, order));
            TerrainMesh.Water(ground, terrain, _terrainView ?? new TerrainViewDef());
            float h = SurroundingsSize * 0.5f;
            foreach ((string name, Vector2 from, Vector2 to) in new[]
                     {
                         ("North", new Vector2(center.X - h, center.Z - h), new Vector2(center.X + h, b.Min.Z)),
                         ("South", new Vector2(center.X - h, b.Max.Z), new Vector2(center.X + h, center.Z + h)),
                         ("West", new Vector2(center.X - h, b.Min.Z), new Vector2(b.Min.X, b.Max.Z)),
                         ("East", new Vector2(b.Max.X, b.Min.Z), new Vector2(center.X + h, b.Max.Z)),
                     })
            {
                AddChild(new MeshInstance3D
                {
                    Name = $"Surroundings{name}",
                    Mesh = GroundMesh(to - from, new Vector3((from.X + to.X) * 0.5f, 0f, (from.Y + to.Y) * 0.5f)),
                    MaterialOverride = _materials[grass],
                    Position = new Vector3(0f, -0.03f, 0f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Name = "Ground",
                Mesh = GroundMesh(size, center),
                MaterialOverride = PitchGround.For(level) ?? _materials[level.GroundMaterial.Index],
            });

            AddChild(new MeshInstance3D
            {
                Name = "Surroundings",
                Mesh = GroundMesh(new Vector2(SurroundingsSize, SurroundingsSize), center),
                // A field lies in a club's mown grass, not scrub.
                MaterialOverride = _materials[FindMaterial(level, level.FieldDressing?.Surroundings ?? string.Empty, grass)],
                Position = new Vector3(0f, -0.03f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        AddGroundBody(level);
    }

    /// <summary>What the feet stand on: the rolling ground's height map (with a plane well under it, just in case), or level ground.</summary>
    private void AddGroundBody(LevelLayout level)
    {
        var body = new StaticBody3D { Name = "GroundBody" };
        if (level.Terrain is { } terrain)
        {
            (HeightMapShape3D shape, Transform3D at) = TerrainMesh.Collider(terrain);
            body.AddChild(new CollisionShape3D { Shape = shape, Transform = at });
            body.AddChild(new CollisionShape3D
            {
                Shape = new WorldBoundaryShape3D(), Position = new Vector3(0f, terrain.MinHeight - 2f, 0f),
            });
        }
        else
        {
            body.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
        }

        AddChild(body);
    }

    /// <summary>FNV-1a: a hash of the level id that's the same on every run (string.GetHashCode isn't).</summary>
    internal static int StableHash(string s)
    {
        uint h = 2166136261;
        foreach (char c in s)
        {
            h = (h ^ c) * 16777619;
        }

        return (int)(h & 0x7fffffff);
    }

    private void BuildMeshes(List<LevelPrimitive> primitives)
    {
        var groups = new Dictionary<(int Cx, int Cz, int Material), SurfaceTool>();
        foreach (LevelPrimitive p in primitives)
        {
            var key = ((int)MathF.Floor(p.Center.X / ChunkSize), (int)MathF.Floor(p.Center.Z / ChunkSize), p.Material);
            if (!groups.TryGetValue(key, out SurfaceTool? tool))
            {
                tool = new SurfaceTool();
                tool.Begin(Mesh.PrimitiveType.Triangles);
                groups[key] = tool;
            }

            if (p.Kind == PrimitiveKind.Cylinder)
            {
                AddCylinder(tool, p);
            }
            else
            {
                AddBox(tool, p);
            }
        }

        foreach (((int cx, int cz, int material), SurfaceTool tool) in groups)
        {
            tool.GenerateTangents();
            AddChild(new MeshInstance3D
            {
                Name = $"Mesh_{cx}_{cz}_{material}",
                Mesh = tool.Commit(),
                MaterialOverride = _materials[material],
                CastShadow = _materials.IsTransparent(material)
                    ? GeometryInstance3D.ShadowCastingSetting.Off
                    : GeometryInstance3D.ShadowCastingSetting.On,
            });
            MeshCount++;
        }
    }

    private void BuildCollision(LevelLayout level)
    {
        var body = new StaticBody3D { Name = "LevelBody" };
        foreach (LevelPrimitive p in level.Primitives)
        {
            if (!p.Has(PrimitiveFlags.Walk))
            {
                continue;
            }

            (Shape3D shape, Transform3D transform) = WalkingShape(p);
            body.AddChild(new CollisionShape3D { Shape = shape, Transform = transform });
            ColliderCount++;
        }

        AddChild(body);
    }

    private void BuildOccluders(LevelLayout level)
    {
        foreach (LevelPrimitive p in level.Primitives)
        {
            if (p.Has(PrimitiveFlags.Occluder) && p.Kind == PrimitiveKind.Box)
            {
                AddChild(new OccluderInstance3D
                {
                    Occluder = new BoxOccluder3D { Size = p.HalfExtents.ToGodot() * 2f },
                    Transform = TransformOf(p),
                });
            }
        }
    }

    /// <summary>
    /// Indoor areas get an interior reflection probe whose ambient light follows the area's light
    /// level (presentation.jsonc lighting "rooms"), so rooms are dimmer than the yard and the sun through their windows
    /// stands out even without GI, and nobody across one is ever lost in the dark.
    /// </summary>
    private void BuildAmbientProbes(LevelLayout level, RoomLightDef rooms)
    {
        foreach (AreaSpec area in level.Areas)
        {
            if (!area.Indoor)
            {
                continue;
            }

            Pb.Sim.Collision.Aabb b = area.Box;
            Vector3 size = (b.Max - b.Min).ToGodot();
            AddChild(new ReflectionProbe
            {
                Name = "Probe_" + area.Name.Replace(' ', '_').Replace(',', '_'),
                Position = ((b.Min + b.Max) * 0.5f).ToGodot(),
                Size = size + Vector3.One * (rooms.Blend_m * 2f),
                Interior = true,
                BoxProjection = true,
                UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
                AmbientMode = ReflectionProbe.AmbientModeEnum.Color,
                BlendDistance = rooms.Blend_m,
                AmbientColor = Color.FromHtml(rooms.Color),
                AmbientColorEnergy = rooms.EnergyFor(area.Name, area.Light),
                Intensity = rooms.Reflections,
            });
        }
    }

    private bool TryPlaceModel(PropInstance prop)
    {
        string? path = prop.Type.Def.Model;
        if (ArtFiles.Load<PackedScene>(path) is not { } scene)
        {
            return false;
        }

        Node3D model = scene.Instantiate<Node3D>();
        float[]? offset = prop.Type.Def.ModelOffset_m;
        model.Position = prop.Position.ToGodot() + (offset is { Length: 3 }
            ? new Basis(Vector3.Up, prop.Yaw) * new Vector3(offset[0], offset[1], offset[2])
            : Vector3.Zero);
        model.Rotation = new Vector3(0f, prop.Yaw + Mathf.DegToRad(prop.Type.Def.ModelYaw_deg), 0f);
        model.Scale = Vector3.One * prop.Type.Def.ModelScale;
        if (prop.Type.Def.ModelPaints is { Length: > 0 } paints)
        {
            int placed = _painted.GetValueOrDefault(path!);
            _painted[path!] = placed + 1;
            Paint(model, path!, paints[placed % paints.Length]);
        }

        AddChild(model);
        return true;
    }

    /// <summary>Draws a model made by script in one of its own paint colours, a material for each model and colour.</summary>
    private void Paint(Node3D model, string path, string paint)
    {
        if (!_paints.TryGetValue((path, paint), out ShaderMaterial? material))
        {
            material = VehicleModel.Load(path)?.Material(new Color(paint));
            _paints[(path, paint)] = material;
        }

        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false))
        {
            ((MeshInstance3D)node).MaterialOverride = material;
        }
    }

    /// <summary>
    /// Builds a prop's shape into the mesh of the chunk it stands in. An unknown shape is reported and
    /// the prop falls back to greybox.
    /// </summary>
    private bool TryBuildShape(LevelLayout level, PropInstance prop, Dictionary<(int Cx, int Cz), ShapeMesh> shapes, Func<string, int> material)
    {
        string kind = prop.Type.Def.Shape!;
        if (!PropShapes.Has(kind))
        {
            GD.PushError($"kit/props.jsonc: prop '{prop.Type.Id}' has an unknown shape '{kind}' (known: {string.Join(", ", PropShapes.Kinds)}); drawn as greybox");
            return false;
        }

        ShapeMesh mesh = ChunkMesh(shapes, prop.Position.X, prop.Position.Z);
        float top = prop.Position.Y;
        for (int i = prop.FirstPrimitive; i < prop.FirstPrimitive + prop.PrimitiveCount; i++)
        {
            top = MathF.Max(top, level.Primitives[i].Bounds.Max.Y);
        }

        mesh.Place(new Transform3D(new Basis(Vector3.Up, prop.Yaw), prop.Position.ToGodot()), top - prop.Position.Y);
        // The seed comes from where the prop stands, so each one differs but a level looks the same every time.
        int seed = StableHash(prop.Type.Id)
            ^ (int)MathF.Round(prop.Position.X * 10f) * 73856093
            ^ (int)MathF.Round(prop.Position.Y * 10f) * 19349663
            ^ (int)MathF.Round(prop.Position.Z * 10f) * 83492791;
        PropShapes.Build(kind, mesh, prop.Type, seed, material);
        ShapeCount++;
        return true;
    }

    /// <summary>The shape mesh of the chunk holding (<paramref name="x"/>, <paramref name="z"/>).</summary>
    private static ShapeMesh ChunkMesh(Dictionary<(int Cx, int Cz), ShapeMesh> shapes, float x, float z)
    {
        var key = ((int)MathF.Floor(x / ChunkSize), (int)MathF.Floor(z / ChunkSize));
        if (!shapes.TryGetValue(key, out ShapeMesh? mesh))
        {
            mesh = new ShapeMesh();
            shapes[key] = mesh;
        }

        return mesh;
    }

    private static int FindMaterial(LevelLayout level, string id, int fallback)
    {
        foreach (KitMaterial m in level.Materials)
        {
            if (m.Id == id)
            {
                return m.Index;
            }
        }

        return fallback;
    }

    private static Transform3D TransformOf(LevelPrimitive p) => new(new Basis(ToGodot(p.Rotation)), p.Center.ToGodot());

    /// <summary>
    /// The walking shape of a primitive and where it stands, matching its paint shape (<see cref="LevelPrimitive.CreateShape"/>):
    /// a wedge's prism through its box's bottom corners and the ridge along its top, a capsule along its own Z (Godot's
    /// along Y, so turned onto it).
    /// </summary>
    public static (Shape3D Shape, Transform3D Transform) WalkingShape(LevelPrimitive p)
    {
        Vector3 h = p.HalfExtents.ToGodot();
        switch (p.Kind)
        {
            case PrimitiveKind.Cylinder:
                return (new CylinderShape3D { Radius = h.X, Height = h.Y * 2f }, TransformOf(p));
            case PrimitiveKind.Wedge:
                return (new ConvexPolygonShape3D
                {
                    Points = new[]
                    {
                        new Vector3(-h.X, -h.Y, -h.Z), new Vector3(h.X, -h.Y, -h.Z), new Vector3(0f, h.Y, -h.Z),
                        new Vector3(-h.X, -h.Y, h.Z), new Vector3(h.X, -h.Y, h.Z), new Vector3(0f, h.Y, h.Z),
                    },
                }, TransformOf(p));
            case PrimitiveKind.Capsule:
                return (new CapsuleShape3D { Radius = h.X, Height = h.Z * 2f }, TransformOf(p) * new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2f), Vector3.Zero));
            default:
                return (new BoxShape3D { Size = h * 2f }, TransformOf(p));
        }
    }

    private static Quaternion ToGodot(SQuaternion q) => new(q.X, q.Y, q.Z, q.W);

    internal static ArrayMesh GroundMesh(Vector2 size, Vector3 center)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        float hx = size.X * 0.5f, hz = size.Y * 0.5f;
        Vector3 a = center + new Vector3(-hx, 0f, -hz);
        Vector3 b = center + new Vector3(hx, 0f, -hz);
        Vector3 c = center + new Vector3(hx, 0f, hz);
        Vector3 d = center + new Vector3(-hx, 0f, hz);
        // Clockwise when seen from above (Godot's front-face winding).
        foreach (Vector3 v in new[] { a, b, c, a, c, d })
        {
            tool.SetNormal(Vector3.Up);
            tool.SetUV(new Vector2(v.X, v.Z));
            tool.SetUV2(new Vector2(0f, 0f));
            tool.AddVertex(v);
        }

        tool.GenerateTangents();
        return tool.Commit();
    }

    /// <summary>
    /// Adds a box with world-space UVs in metres along each face's own axes (so patterns stay
    /// continuous across wall pieces and follow rotated props) and UV2 = (height above the box's
    /// base, box height) for the weathering shader.
    /// </summary>
    private static void AddBox(SurfaceTool tool, LevelPrimitive p)
    {
        Quaternion q = ToGodot(p.Rotation);
        var basis = new Basis(q);
        Vector3 ax = basis.X, ay = basis.Y, az = basis.Z;
        Vector3 c = p.Center.ToGodot();
        Vector3 h = p.HalfExtents.ToGodot();
        if (p.Kind == PrimitiveKind.Wedge)
        {
            AddWedge(tool, p);
            return;
        }

        if (p.Kind == PrimitiveKind.Capsule)
        {
            AddCapsule(tool, p);
            return;
        }

        Pb.Sim.Collision.Aabb bounds = p.Bounds;
        float baseY = bounds.Min.Y;
        float height = bounds.Max.Y - bounds.Min.Y;

        // (normal, A, B, extent along normal, extent along A, extent along B) with A × B = normal.
        Face(tool, c, ax, -az, ay, h.X, h.Z, h.Y, baseY, height);
        Face(tool, c, -ax, az, ay, h.X, h.Z, h.Y, baseY, height);
        Face(tool, c, az, ax, ay, h.Z, h.X, h.Y, baseY, height);
        Face(tool, c, -az, -ax, ay, h.Z, h.X, h.Y, baseY, height);
        Face(tool, c, ay, ax, -az, h.Y, h.X, h.Z, baseY, height);
        Face(tool, c, -ay, ax, az, h.Y, h.X, h.Z, baseY, height);
    }

    private static void Face(SurfaceTool tool, Vector3 center, Vector3 normal, Vector3 a, Vector3 b,
        float extentN, float extentA, float extentB, float baseY, float height)
    {
        Vector3 fc = center + normal * extentN;
        Vector3 p0 = fc - a * extentA - b * extentB;
        Vector3 p1 = fc + a * extentA - b * extentB;
        Vector3 p2 = fc + a * extentA + b * extentB;
        Vector3 p3 = fc - a * extentA + b * extentB;
        // With A × B = normal, p0→p1→p2 is counter-clockwise seen from outside; Godot wants clockwise.
        Vertex(tool, p0, normal, a, b, baseY, height);
        Vertex(tool, p2, normal, a, b, baseY, height);
        Vertex(tool, p1, normal, a, b, baseY, height);
        Vertex(tool, p0, normal, a, b, baseY, height);
        Vertex(tool, p3, normal, a, b, baseY, height);
        Vertex(tool, p2, normal, a, b, baseY, height);
    }

    private static void Vertex(SurfaceTool tool, Vector3 position, Vector3 normal, Vector3 a, Vector3 b, float baseY, float height)
    {
        tool.SetNormal(normal);
        tool.SetUV(new Vector2(position.Dot(a), position.Dot(b)));
        tool.SetUV2(new Vector2(position.Y - baseY, height));
        tool.AddVertex(position);
    }

    private static void AddCylinder(SurfaceTool tool, LevelPrimitive p)
    {
        var basis = new Basis(ToGodot(p.Rotation));
        Vector3 axis = basis.Y;
        Vector3 u = basis.X, w = basis.Z;
        Vector3 c = p.Center.ToGodot();
        float r = p.HalfExtents.X;
        float hh = p.HalfExtents.Y;
        int segments = Math.Clamp((int)(r * 40f), 12, 32);
        Pb.Sim.Collision.Aabb bounds = p.Bounds;
        float baseY = bounds.Min.Y;
        float height = bounds.Max.Y - bounds.Min.Y;

        void V(Vector3 pos, Vector3 n, Vector2 uv)
        {
            tool.SetNormal(n);
            tool.SetUV(uv);
            tool.SetUV2(new Vector2(pos.Y - baseY, height));
            tool.AddVertex(pos);
        }

        for (int i = 0; i < segments; i++)
        {
            float t0 = Mathf.Tau * i / segments, t1 = Mathf.Tau * (i + 1) / segments;
            Vector3 d0 = u * Mathf.Cos(t0) + w * Mathf.Sin(t0);
            Vector3 d1 = u * Mathf.Cos(t1) + w * Mathf.Sin(t1);
            Vector3 b0 = c + d0 * r - axis * hh, b1 = c + d1 * r - axis * hh;
            Vector3 top0 = c + d0 * r + axis * hh, top1 = c + d1 * r + axis * hh;
            float s0 = t0 * r, s1 = t1 * r;
            // Side quad (clockwise from outside), then the two cap triangles.
            V(b0, d0, new Vector2(s0, -hh)); V(b1, d1, new Vector2(s1, -hh)); V(top1, d1, new Vector2(s1, hh));
            V(b0, d0, new Vector2(s0, -hh)); V(top1, d1, new Vector2(s1, hh)); V(top0, d0, new Vector2(s0, hh));

            Vector3 tc = c + axis * hh, bc = c - axis * hh;
            V(tc, axis, Vector2.Zero); V(top0, axis, new Vector2(d0.Dot(u), d0.Dot(w)) * r); V(top1, axis, new Vector2(d1.Dot(u), d1.Dot(w)) * r);
            V(bc, -axis, Vector2.Zero); V(b1, -axis, new Vector2(d1.Dot(u), d1.Dot(w)) * r); V(b0, -axis, new Vector2(d0.Dot(u), d0.Dot(w)) * r);
        }
    }

    /// <summary>A wedge's prism: its base, its two slopes up to the ridge and its two triangular ends (UVs in metres along each).</summary>
    private static void AddWedge(SurfaceTool tool, LevelPrimitive p)
    {
        var basis = new Basis(ToGodot(p.Rotation));
        Vector3 c = p.Center.ToGodot(), h = p.HalfExtents.ToGodot();
        Vector3 ax = basis.X, ay = basis.Y, az = basis.Z;
        Vector3 L(float x, float y, float z) => c + ax * x + ay * y + az * z;
        Pb.Sim.Collision.Aabb bounds = p.Bounds;
        float baseY = bounds.Min.Y, height = bounds.Max.Y - bounds.Min.Y;
        Vector3 bl0 = L(-h.X, -h.Y, -h.Z), br0 = L(h.X, -h.Y, -h.Z), r0 = L(0f, h.Y, -h.Z);
        Vector3 bl1 = L(-h.X, -h.Y, h.Z), br1 = L(h.X, -h.Y, h.Z), r1 = L(0f, h.Y, h.Z);
        Vector3 right = (ax * (2f * h.Y) + ay * h.X).Normalized(), left = (-ax * (2f * h.Y) + ay * h.X).Normalized();
        Vector3 upRight = (r0 - br0).Normalized(), upLeft = (r0 - bl0).Normalized();
        Quad(tool, bl0, br0, br1, bl1, -ay, ax, az, baseY, height);
        Quad(tool, br0, r0, r1, br1, right, upRight, az, baseY, height);
        Quad(tool, bl0, bl1, r1, r0, left, upLeft, az, baseY, height);
        Tri(tool, bl0, r0, br0, -az, ax, ay, baseY, height);
        Tri(tool, bl1, br1, r1, az, ax, ay, baseY, height);
    }

    /// <summary>A capsule lying along its own Z: rings round a tube, rounded off at each end (UVs in metres round and along it).</summary>
    private static void AddCapsule(SurfaceTool tool, LevelPrimitive p)
    {
        var basis = new Basis(ToGodot(p.Rotation));
        Vector3 c = p.Center.ToGodot();
        Vector3 axis = basis.Z, u = basis.X, w = basis.Y;
        float r = p.HalfExtents.X, half = p.HalfExtents.Z - r;
        int around = Math.Clamp((int)(r * 40f), 12, 32);
        const int cap = 6;
        Pb.Sim.Collision.Aabb bounds = p.Bounds;
        float baseY = bounds.Min.Y, height = bounds.Max.Y - bounds.Min.Y;

        // The profile from one tip to the other: (along the axis, radius, the normal's share along the axis).
        var profile = new List<(float Along, float Radius, float Nz, float Nr)>();
        for (int k = 0; k <= cap; k++)
        {
            float a = Mathf.Pi / 2f * (1f - k / (float)cap);
            profile.Add((-half - r * Mathf.Sin(a), r * Mathf.Cos(a), -Mathf.Sin(a), Mathf.Cos(a)));
        }

        for (int k = 0; k <= cap; k++)
        {
            float a = Mathf.Pi / 2f * (k / (float)cap);
            profile.Add((half + r * Mathf.Sin(a), r * Mathf.Cos(a), Mathf.Sin(a), Mathf.Cos(a)));
        }

        Vector3 At(int ring, int i, out Vector3 normal)
        {
            float phi = Mathf.Tau * i / around;
            Vector3 radial = u * Mathf.Cos(phi) + w * Mathf.Sin(phi);
            (float along, float radius, float nz, float nr) = profile[ring];
            normal = (axis * nz + radial * nr).Normalized();
            return c + axis * along + radial * radius;
        }

        void V(Vector3 pos, Vector3 n, int ring, int i)
        {
            tool.SetNormal(n);
            tool.SetUV(new Vector2(Mathf.Tau * i / around * r, profile[ring].Along));
            tool.SetUV2(new Vector2(pos.Y - baseY, height));
            tool.AddVertex(pos);
        }

        for (int ring = 0; ring + 1 < profile.Count; ring++)
        {
            for (int i = 0; i < around; i++)
            {
                Vector3 a = At(ring, i, out Vector3 na), b = At(ring, i + 1, out Vector3 nb);
                Vector3 d = At(ring + 1, i, out Vector3 nd), e = At(ring + 1, i + 1, out Vector3 ne);
                // Clockwise seen from outside (Godot's front faces): the outward normal against the triangle's own.
                Vector3 outward = (na + nb + nd + ne).Normalized();
                bool flip = (b - a).Cross(d - a).Dot(outward) > 0f;
                if (flip)
                {
                    V(a, na, ring, i); V(d, nd, ring + 1, i); V(b, nb, ring, i + 1);
                    V(b, nb, ring, i + 1); V(d, nd, ring + 1, i); V(e, ne, ring + 1, i + 1);
                }
                else
                {
                    V(a, na, ring, i); V(b, nb, ring, i + 1); V(d, nd, ring + 1, i);
                    V(b, nb, ring, i + 1); V(e, ne, ring + 1, i + 1); V(d, nd, ring + 1, i);
                }
            }
        }
    }

    /// <summary>A flat triangle facing <paramref name="normal"/> (wound clockwise from outside), UVs along <paramref name="a"/> and <paramref name="b"/>.</summary>
    private static void Tri(SurfaceTool tool, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 normal, Vector3 a, Vector3 b, float baseY, float height)
    {
        if ((p1 - p0).Cross(p2 - p0).Dot(normal) > 0f)
        {
            (p1, p2) = (p2, p1);
        }

        Vertex(tool, p0, normal, a, b, baseY, height);
        Vertex(tool, p1, normal, a, b, baseY, height);
        Vertex(tool, p2, normal, a, b, baseY, height);
    }

    private static void Quad(SurfaceTool tool, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Vector3 a, Vector3 b, float baseY, float height)
    {
        Tri(tool, p0, p1, p2, normal, a, b, baseY, height);
        Tri(tool, p0, p2, p3, normal, a, b, baseY, height);
    }
}
