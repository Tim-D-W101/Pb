using System.Numerics;
using Pb.Sim.Collision;
using Pb.Sim.Core;
using Pb.Sim.Data;

namespace Pb.Sim.Level;

/// <summary>
/// Builds a <see cref="LevelLayout"/> from a level file and the kit: places buildings, wall runs and
/// props, then resolves spawns, patrol routes, areas and pickups. Reference errors name the level
/// file and key; geometry inside kit files was already checked when the kit loaded.
/// </summary>
public static class LevelFactory
{
    /// <summary>Thickness of the invisible walking walls along the level bounds.</summary>
    private const float BoundaryThickness = 1f;

    public static LevelLayout Build(LevelDef def, string file, KitCatalog kit)
    {
        var errors = new Validator(file);
        var sink = new PrimitiveSink { DoorKinds = kit.Doors };
        var owners = new List<string>();
        var props = new List<PropInstance>();
        var ladders = new List<LadderSpec>();
        var buildings = new List<PlacedBuilding>();
        var walls = new List<PlacedWall>();
        var areas = new List<AreaSpec>();
        var materials = kit.Materials.ToDictionary(m => m.Id, StringComparer.Ordinal);

        int Owner(string name)
        {
            owners.Add(name);
            return owners.Count - 1;
        }

        MaterialRef Material(Validator scope, string property, string? id) => KitCatalog.ResolveMaterial(materials, scope, property, id);

        // The rolling ground first (M5.8): everything outdoors stands on it.
        var levelBounds = new Aabb(Validator.ToVector3(def.BoundsMin_m), Validator.ToVector3(def.BoundsMax_m));
        Terrain? terrain = null;
        if (def.Terrain is { } shape && materials.TryGetValue(def.GroundMaterial, out KitMaterial? groundKind))
        {
            // The ground patches (a wood's leaf litter, a yard) become the terrain's own cover there, lying over its hills.
            Validator scope = errors.Scope(nameof(LevelDef.Terrain));
            var patches = new List<(Vector4, SurfaceId, int)>();
            for (int i = 0; def.GroundPatches is not null && i < def.GroundPatches.Length; i++)
            {
                MaterialRef m = Material(errors.Item(nameof(LevelDef.GroundPatches), i), nameof(GroundPatchDef.Material), def.GroundPatches[i].Material);
                patches.Add((KitGeometry.Rect(def.GroundPatches[i].Rect_m), kit.Materials[m.Index].Surface, m.Index));
            }

            var beds = new List<(SurfaceId, int)>();
            for (int i = 0; shape.Streams is not null && i < shape.Streams.Length; i++)
            {
                MaterialRef bed = Material(scope.Item(nameof(TerrainDef.Streams), i), nameof(TerrainStreamDef.Material), shape.Streams[i].Material);
                beds.Add((kit.Materials[bed.Index].Surface, bed.Index));
            }

            terrain = Terrain.Build(shape, levelBounds, def.Roads ?? Array.Empty<RoadDef>(), shape.RoadMargin_m, (groundKind.Surface, groundKind.Index),
                patches, beds);
        }

        Vector3 Lift(Vector3 p) => terrain?.Lift(p) ?? p;

        void PlaceProp(Validator scope, PropPlacementDef placement, PlanFrame parent, string ownerPrefix)
        {
            if (!kit.Props.TryGetValue(placement.Prop, out PropType? type))
            {
                scope.Error(nameof(PropPlacementDef.Prop), $"unknown prop '{placement.Prop}'");
                return;
            }

            Vector3 position = parent.ToWorld(Validator.ToVector3(placement.Position_m));
            if (terrain is not null && ownerPrefix.Length == 0)
            {
                // Out on the rolling ground: standing on the lowest of the ground under it, not floating off a slope.
                float reach = 0.3f;
                foreach (PropColliderTemplate c in type.Colliders)
                {
                    reach = MathF.Max(reach, MathF.Sqrt(c.Center.X * c.Center.X + c.Center.Z * c.Center.Z) + MathF.Max(c.HalfExtents.X, c.HalfExtents.Z));
                }

                position.Y += terrain.LowestUnder(position.X, position.Z, reach);
            }

            float yaw = parent.Yaw + placement.Yaw_deg * Units.DegreesToRadians;
            int first = sink.Items.Count;
            var frame = new PlanFrame(position, yaw);
            int owner = Owner($"{ownerPrefix}prop:{type.Id}#{props.Count}");
            KitGeometry.Prop(sink, frame, type, owner);
            foreach (LadderTemplate l in type.Ladders)
            {
                ladders.Add(new LadderSpec
                {
                    Foot = frame.ToWorld(l.Foot),
                    Height = l.Height,
                    Facing = yaw + l.Facing,
                    Width = l.Width,
                    Exit = l.Exit,
                    Rails = l.Rails,
                    Surface = type.Colliders[0].Material.Surface,
                    Owner = owner,
                });
            }

            props.Add(new PropInstance
            {
                Type = type,
                Position = position,
                Yaw = yaw,
                FirstPrimitive = first,
                PrimitiveCount = sink.Items.Count - first,
            });
        }

        // Ground.
        if (!materials.TryGetValue(def.GroundMaterial, out KitMaterial? ground))
        {
            errors.Error(nameof(LevelDef.GroundMaterial), $"unknown material '{def.GroundMaterial}'");
            ground = kit.Materials[0];
        }

        for (int i = 0; terrain is null && def.GroundPatches is not null && i < def.GroundPatches.Length; i++)
        {
            GroundPatchDef patch = def.GroundPatches[i];
            Validator item = errors.Item(nameof(LevelDef.GroundPatches), i);
            MaterialRef m = Material(item, nameof(GroundPatchDef.Material), patch.Material);
            // A thin slab just above the ground: paint sees its surface, walking doesn't notice the 4 mm. (On rolling
            // ground the patches are the terrain's own cover instead.)
            KitGeometry.Slab(sink, PlanFrame.Identity, KitGeometry.Rect(patch.Rect_m), Array.Empty<Vector4>(), 0.004f, 0.05f, m,
                PrimitiveFlags.Paint | PrimitiveFlags.Render, PrimitiveRole.GroundPatch, Owner($"patch#{i}"));
        }

        // Buildings.
        for (int i = 0; i < def.Buildings.Length; i++)
        {
            BuildingPlacementDef placement = def.Buildings[i];
            Validator item = errors.Item(nameof(LevelDef.Buildings), i);
            if (!kit.Buildings.TryGetValue(placement.Building, out BuildingTemplate? template))
            {
                item.Error(nameof(BuildingPlacementDef.Building), $"unknown building '{placement.Building}'");
                continue;
            }

            var frame = new PlanFrame(Lift(Validator.ToVector3(placement.Position_m)), placement.Yaw_deg * Units.DegreesToRadians);
            int owner = Owner($"{template.Id}#{i}");
            buildings.Add(new PlacedBuilding(template, owner, frame));
            BuildBuilding(sink, frame, template.Def, materials, owner, areas, (scope, p) => PlaceProp(scope, p, frame, $"{template.Id}#{i}/"));
        }

        // Free-standing wall runs (perimeter, yard walls).
        for (int i = 0; def.Walls is not null && i < def.Walls.Length; i++)
        {
            WallDef wall = def.Walls[i];
            Validator item = errors.Item(nameof(LevelDef.Walls), i);
            MaterialRef m = Material(item, nameof(WallDef.Material), wall.Material);
            KitGeometry.CheckWall(wall, wall.Height_m, item);
            KitCatalog.CheckLeaves(wall, kit.Doors, item);
            if (wall.Dressing is { } dressing)
            {
                Validator dressed = item.Scope(nameof(WallDef.Dressing));
                foreach ((string key, string? id) in new[] { (nameof(WallDressingDef.PierMaterial), dressing.PierMaterial),
                             (nameof(WallDressingDef.Coping), dressing.Coping), (nameof(WallDressingDef.Wire), dressing.Wire) })
                {
                    if (id is not null)
                    {
                        Material(dressed, key, id);
                    }
                }
            }

            if (!float.IsNaN(wall.BaseElevation_m) && !float.IsNaN(wall.Height_m))
            {
                int owner = Owner($"wall#{i}");
                walls.Add(new PlacedWall(wall, owner, PlanFrame.Identity));
                (float low, float high) = terrain is null ? (0f, 0f) : GroundAlong(terrain, wall.Points_m, wall.Closed);
                KitGeometry.WallRun(sink, PlanFrame.Identity, wall, wall.BaseElevation_m + low, wall.Height_m + (high - low), m, owner);
            }
        }

        // Scenery beyond the level: only its materials matter here.
        foreach ((string key, LineDef[]? lines) in new[] { (nameof(SceneryDef.PowerLines), def.Scenery?.PowerLines), (nameof(SceneryDef.PoleLines), def.Scenery?.PoleLines) })
        {
            for (int i = 0; lines is not null && i < lines.Length; i++)
            {
                Validator item = errors.Scope(nameof(LevelDef.Scenery)).Item(key, i);
                Material(item, nameof(LineDef.Material), lines[i].Material);
                Material(item, nameof(LineDef.Wire), lines[i].Wire);
            }
        }

        // Props.
        for (int i = 0; def.Props is not null && i < def.Props.Length; i++)
        {
            PlaceProp(errors.Item(nameof(LevelDef.Props), i), def.Props[i], PlanFrame.Identity, string.Empty);
        }

        // Tracks: two rails along each, paint only (feet step over them); the game draws them and their sleepers.
        var tracks = new List<TrackSpec>();
        for (int i = 0; def.Tracks is not null && i < def.Tracks.Length; i++)
        {
            TrackDef t = def.Tracks[i];
            Validator item = errors.Item(nameof(LevelDef.Tracks), i);
            MaterialRef rail = Material(item, nameof(TrackDef.RailMaterial), t.RailMaterial);
            MaterialRef sleeper = Material(item, nameof(TrackDef.SleeperMaterial), t.SleeperMaterial);
            if (t.Points_m.Length < 2 || t.Points_m.Any(p => p is not { Length: 2 }))
            {
                continue; // already reported
            }

            Vector3[] points = t.Points_m.Select(p => new Vector3(p[0], t.Elevation_m, p[1])).ToArray();
            int owner = Owner($"track {i + 1}");
            for (int k = 1; k < points.Length; k++)
            {
                Vector3 a = points[k - 1], b = points[k];
                Vector3 along = b - a;
                float length = along.Length();
                if (length < 1e-3f)
                {
                    continue;
                }

                along /= length;
                var across = new Vector3(-along.Z, 0f, along.X);
                Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(along.X, along.Z));
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 centre = (a + b) * 0.5f + across * (side * (t.Gauge_m + t.RailWidth_m) * 0.5f) + new Vector3(0f, t.RailHeight_m * 0.5f, 0f);
                    sink.AddBox(PlanFrame.Identity, centre, turn, new Vector3(t.RailWidth_m * 0.5f, t.RailHeight_m * 0.5f, length * 0.5f), rail,
                        PrimitiveFlags.Paint, PrimitiveRole.Rail, owner);
                }
            }

            tracks.Add(new TrackSpec
            {
                Points = points, Gauge = t.Gauge_m, RailHeight = t.RailHeight_m, RailWidth = t.RailWidth_m,
                RailMaterial = kit.Materials[rail.Index], SleeperMaterial = kit.Materials[sleeper.Index],
            });
        }

        // Woods: each trunk a cylinder paint, sight and walking meet, tall enough to hide behind (the crown is looks only).
        var trees = new List<TreeSpec>();
        for (int i = 0; def.Woods is not null && i < def.Woods.Length; i++)
        {
            TreeStandDef wood = def.Woods[i];
            MaterialRef bark = Material(errors.Item(nameof(LevelDef.Woods), i), "material", "tree_bark");
            int owner = Owner($"wood:{wood.Name}");
            foreach (TreeSpec grown in WoodsGrower.Grow(wood))
            {
                // On the rolling ground a trunk stands a little into it, so no slope shows under its foot.
                TreeSpec tree = terrain is null ? grown : grown with { Foot = grown.Foot with { Y = terrain.LowestUnder(grown.Foot.X, grown.Foot.Z, grown.Radius) - 0.15f } };
                float trunk = tree.Height * WoodsGrower.TrunkShare;
                sink.AddCylinder(PlanFrame.Identity, tree.Foot + new Vector3(0f, trunk * 0.5f, 0f), Quaternion.Identity, tree.Radius, trunk * 0.5f, bark,
                    PrimitiveFlags.Paint | PrimitiveFlags.Walk | PrimitiveFlags.Cover, PrimitiveRole.Column, owner);
                trees.Add(tree);
            }
        }

        // Roads: strips on the ground (paint sees their surface, as with ground patches), a disc at each bend.
        bool OnPaved(Vector3 p)
        {
            for (int i = 0; def.GroundPatches is not null && i < def.GroundPatches.Length; i++)
            {
                if (def.GroundPatches[i] is { Paved: true, Rect_m: { Length: 4 } r } && p.X >= r[0] && p.X <= r[2] && p.Z >= r[1] && p.Z <= r[3])
                {
                    return true;
                }
            }

            return false;
        }

        var roads = new List<RoadSpec>();
        for (int i = 0; def.Roads is not null && i < def.Roads.Length; i++)
        {
            RoadDef r = def.Roads[i];
            Validator item = errors.Item(nameof(LevelDef.Roads), i);
            MaterialRef m = Material(item, nameof(RoadDef.Material), r.Material);
            if (r.Points_m.Length < 2 || r.Points_m.Any(p => p is not { Length: 2 }))
            {
                continue; // already reported
            }

            Vector3[] points = r.Points_m.Select(p => Lift(new Vector3(p[0], 0f, p[1]))).ToArray();
            int owner = Owner($"road:{r.Name}");
            const float lift = 0.006f, half = 0.025f; // just above any ground patch under it
            for (int k = 1; k < points.Length; k++)
            {
                // In pieces short enough to lie on the rolling ground (one piece on level ground), each sloping as it does.
                Vector3 from = points[k - 1], to = points[k];
                float flat = MathF.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Z - from.Z) * (to.Z - from.Z));
                int pieces = terrain is null ? 1 : Math.Max(1, (int)MathF.Ceiling(flat / RoadPiece));
                for (int q = 0; q < pieces; q++)
                {
                    Vector3 a = Lift(Vector3.Lerp(from, to, q / (float)pieces) with { Y = 0f });
                    Vector3 b = Lift(Vector3.Lerp(from, to, (q + 1) / (float)pieces) with { Y = 0f });
                    float length = Vector3.Distance(a, b);
                    if (length < 1e-3f)
                    {
                        continue;
                    }

                    // Where it fords a stream, none: the wheels go through the bed's mud. Nor across a paved yard: the
                    // wheels are on its concrete.
                    Vector3 middle = (a + b) * 0.5f;
                    if ((terrain is not null && terrain.InBedAt(middle.X, middle.Z)) || OnPaved(middle))
                    {
                        continue;
                    }

                    Vector3 along = (b - a) / length;
                    Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(along.X, along.Z)) *
                                      Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.Asin(Math.Clamp(along.Y, -1f, 1f)));
                    // Raised by however far the ground under it bulges above the line between its ends, so it never shows
                    // through the track on a crest.
                    float bulge = 0f;
                    for (int s = 1; terrain is not null && s < 8; s++)
                    {
                        Vector3 on = Vector3.Lerp(a, b, s / 8f);
                        bulge = MathF.Max(bulge, terrain.HeightAt(on.X, on.Z) - on.Y);
                    }

                    // Each piece a hair longer than its share, so the joins over a crest don't open up.
                    sink.AddBox(PlanFrame.Identity, (a + b) * 0.5f + new Vector3(0f, lift - half + bulge, 0f), turn,
                        new Vector3(r.Width_m * 0.5f, half, length * 0.5f + (pieces > 1 ? 0.05f : 0f)), m,
                        PrimitiveFlags.Paint | PrimitiveFlags.Render, PrimitiveRole.GroundPatch, owner);
                }
            }

            for (int k = 1; k + 1 < points.Length; k++)
            {
                if ((terrain is not null && terrain.InBedAt(points[k].X, points[k].Z)) || OnPaved(points[k]))
                {
                    continue;
                }

                sink.AddCylinder(PlanFrame.Identity, points[k] + new Vector3(0f, lift - half, 0f), Quaternion.Identity, r.Width_m * 0.5f, half, m,
                    PrimitiveFlags.Paint | PrimitiveFlags.Render, PrimitiveRole.GroundPatch, owner);
            }

            roads.Add(new RoadSpec { Name = r.Name, Points = points, Width = r.Width_m, Material = kit.Materials[m.Index] });
        }

        var vehicles = new List<VehicleSpot>();
        for (int i = 0; def.Vehicles is not null && i < def.Vehicles.Length; i++)
        {
            VehiclePlacementDef v = def.Vehicles[i];
            vehicles.Add(new VehicleSpot(v.Vehicle, Lift(Validator.ToVector3(v.Position_m)), v.Yaw_deg * Units.DegreesToRadians));
        }

        // Invisible walking walls along the bounds.
        Aabb bounds = levelBounds;
        AddBoundary(sink, bounds, ground.Ref, Owner("bounds"));

        // Areas, spawns, patrols, pickups.
        for (int i = 0; def.Areas is not null && i < def.Areas.Length; i++)
        {
            AreaSpec area = ToArea(def.Areas[i], PlanFrame.Identity);
            if (terrain is not null)
            {
                // Over the rolling ground: from below its lowest to above its highest in the area.
                (float low, float high) = terrain.RangeIn(area.Box.Min.X, area.Box.Min.Z, area.Box.Max.X, area.Box.Max.Z);
                area = new AreaSpec
                {
                    Name = area.Name, Indoor = area.Indoor, Light = area.Light, Tone = area.Tone,
                    Box = new Aabb(area.Box.Min with { Y = area.Box.Min.Y + MathF.Min(low, 0f) }, area.Box.Max with { Y = area.Box.Max.Y + MathF.Max(high, 0f) }),
                };
            }

            areas.Add(area);
        }

        var patrols = new Dictionary<string, PatrolRoute>(StringComparer.Ordinal);
        for (int i = 0; def.Patrols is not null && i < def.Patrols.Length; i++)
        {
            PatrolDef p = def.Patrols[i];
            patrols[p.Id] = new PatrolRoute
            {
                Id = p.Id,
                Points = p.Points_m.Select(q => Lift(Validator.ToVector3(q))).ToArray(),
                Loop = p.Loop,
                Pause = p.Pause_s,
            };
            for (int k = 0; k < p.Points_m.Length; k++)
            {
                CheckInside(errors.Item(nameof(LevelDef.Patrols), i), nameof(PatrolDef.Points_m), Validator.ToVector3(p.Points_m[k]), bounds);
            }
        }

        var spawns = new List<OpponentSpawn>();
        for (int i = 0; i < def.OpponentSpawns.Length; i++)
        {
            OpponentSpawnDef s = def.OpponentSpawns[i];
            Validator item = errors.Item(nameof(LevelDef.OpponentSpawns), i);
            PatrolRoute? route = null;
            if (!string.IsNullOrEmpty(s.Patrol) && !patrols.TryGetValue(s.Patrol, out route))
            {
                item.Error(nameof(OpponentSpawnDef.Patrol), $"unknown patrol '{s.Patrol}'");
            }

            Vector3 position = Lift(Validator.ToVector3(s.Position_m));
            CheckInside(item, nameof(OpponentSpawnDef.Position_m), position, bounds);
            spawns.Add(new OpponentSpawn
            {
                Id = s.Id,
                Position = position,
                Yaw = s.Yaw_deg * Units.DegreesToRadians,
                Roles = s.Roles,
                Patrol = route,
            });
        }

        var pickups = new List<PickupSpec>();
        for (int i = 0; def.Pickups is not null && i < def.Pickups.Length; i++)
        {
            PickupDef p = def.Pickups[i];
            Vector3 position = Lift(Validator.ToVector3(p.Position_m));
            CheckInside(errors.Item(nameof(LevelDef.Pickups), i), nameof(PickupDef.Position_m), position, bounds);
            pickups.Add(new PickupSpec { Id = p.Id, Kind = p.Kind, Position = position });
        }

        var playerSpawns = new List<SpawnPoint>();
        for (int i = 0; i < def.PlayerSpawns.Length; i++)
        {
            Vector3 position = Lift(Validator.ToVector3(def.PlayerSpawns[i].Position_m));
            CheckInside(errors.Item(nameof(LevelDef.PlayerSpawns), i), nameof(SpawnDef.Position_m), position, bounds);
            playerSpawns.Add(new SpawnPoint(position, def.PlayerSpawns[i].Yaw_deg * Units.DegreesToRadians));
        }

        // A field's layouts, after everything of the level's own: each one's bunkers and their twins follow it, so a place can
        // play any of them; the level is built in the whole of it's.
        FieldSpec? field = null;
        FieldLayoutSpec? fieldLayout = null;
        if (def.Field is { } fieldDef)
        {
            if (fieldDef.Dressing is { } dressing)
            {
                Validator scope = errors.Scope(nameof(LevelDef.Field)).Scope(nameof(FieldDef.Dressing));
                foreach ((string property, string id) in new[]
                         {
                             (nameof(FieldDressingDef.Surroundings), dressing.Surroundings), (nameof(FieldPitchDef.Worn), dressing.Pitch.Worn),
                             (nameof(FieldDressingDef.Net), dressing.Net), (nameof(FieldDressingDef.Posts), dressing.Posts),
                             (nameof(FieldDressingDef.Cables), dressing.Cables), (nameof(FieldDressingDef.Skirt), dressing.Skirt),
                             (nameof(FieldFabricsDef.Middle), dressing.Fabrics.Middle),
                         }.Concat(dressing.Fabrics.Ends.Select(end => (nameof(FieldFabricsDef.Ends), end))))
                {
                    Material(scope, property, id);
                }

                for (int i = 0; i < dressing.Banners.Length; i++)
                {
                    Validator banner = scope.Item(nameof(FieldDressingDef.Banners), i);
                    Material(banner, nameof(FieldBannerDef.Print), dressing.Banners[i].Print);
                    if (dressing.Banners[i].Material is { } cloth)
                    {
                        Material(banner, nameof(FieldBannerDef.Material), cloth);
                    }
                }
            }

            // The barriers the sides start behind, one at each end: part of the level itself, whatever the layout.
            var startWalls = new List<FieldBunker>();
            for (int side = 0; side < 2; side++)
            {
                foreach (float x in fieldDef.StartWall.X_m)
                {
                    var at = new Vector3(x, 0f, side == 0 ? fieldDef.StartWall.Z_m : -fieldDef.StartWall.Z_m);
                    float yaw = side == 0 ? 0f : MathF.PI;
                    int before = props.Count;
                    PlaceProp(errors.Scope(nameof(LevelDef.Field)).Scope(nameof(FieldDef.StartWall)),
                        new PropPlacementDef { Prop = fieldDef.StartWall.Prop, Position_m = new[] { at.X, 0f, at.Z }, Yaw_deg = yaw * Units.RadiansToDegrees },
                        PlanFrame.Identity, "startwall:");
                    if (props.Count > before)
                    {
                        startWalls.Add(new FieldBunker(props[^1].Type, at, yaw, StartWallTags, side, props.Count - 1));
                    }
                }
            }

            int basePrimitives = sink.Items.Count, baseProps = props.Count;
            var layouts = new List<FieldLayoutSpec>();
            for (int i = 0; i < fieldDef.Layouts.Length; i++)
            {
                FieldLayoutDef ld = fieldDef.Layouts[i];
                Validator scope = errors.Scope(nameof(LevelDef.Field)).Item(nameof(FieldDef.Layouts), i);
                sink.Items.RemoveRange(basePrimitives, sink.Items.Count - basePrimitives);
                props.RemoveRange(baseProps, props.Count - baseProps);
                var bunkers = new List<FieldBunker>();
                for (int b = 0; b < ld.Bunkers.Length; b++)
                {
                    FieldBunkerDef bd = ld.Bunkers[b];
                    if (bd.At_m is not { Length: 2 } at)
                    {
                        continue;
                    }

                    var position = new Vector3(at[0], 0f, at[1]);
                    float yaw = bd.Yaw_deg * Units.DegreesToRadians;
                    (Vector3 twinPosition, float twinYaw) = FieldTwin(ld.Symmetry, position, yaw);
                    bool ownTwin = Vector3.Distance(position, twinPosition) < 0.01f;
                    for (int side = 0; side < (ownTwin ? 1 : 2); side++)
                    {
                        Vector3 p = side == 0 ? position : twinPosition;
                        float y = side == 0 ? yaw : twinYaw;
                        int before = props.Count;
                        PlaceProp(scope.Item(nameof(FieldLayoutDef.Bunkers), b),
                            new PropPlacementDef { Prop = bd.Prop, Position_m = new[] { p.X, 0f, p.Z }, Yaw_deg = y * Units.RadiansToDegrees }, PlanFrame.Identity,
                            $"layout:{ld.Id}:");
                        if (props.Count > before)
                        {
                            bunkers.Add(new FieldBunker(props[^1].Type, p, y, bd.Tags, ownTwin ? -1 : side, props.Count - 1));
                        }
                    }
                }

                var lanes = new List<FieldLane>();
                foreach (FieldLaneDef lane in ld.Lanes)
                {
                    if (lane.From_m is not { Length: 2 } f || lane.To_m is not { Length: 2 } t)
                    {
                        continue;
                    }

                    var from = new Vector3(f[0], 0f, f[1]);
                    var to = new Vector3(t[0], 0f, t[1]);
                    lanes.Add(new FieldLane(lane.Name, from, to, 0));
                    lanes.Add(new FieldLane(lane.Name, FieldTwin(ld.Symmetry, from, 0f).Position, FieldTwin(ld.Symmetry, to, 0f).Position, 1));
                }

                layouts.Add(new FieldLayoutSpec
                {
                    Id = ld.Id,
                    Symmetry = ld.Symmetry,
                    Primitives = sink.Items.Skip(basePrimitives).ToArray(),
                    Props = props.Skip(baseProps).ToArray(),
                    Bunkers = bunkers,
                    Lanes = lanes,
                });
            }

            if (layouts.Count > 0 && fieldDef.Size_m is { Length: 2 } size && fieldDef.StartBox_m is { Length: 2 } box)
            {
                field = new FieldSpec
                {
                    Size = new Vector2(size[0], size[1]),
                    StartBox = new Vector2(box[0], box[1]),
                    StartWalls = startWalls,
                    Layouts = layouts,
                    BasePrimitives = basePrimitives,
                    BaseProps = baseProps,
                };
                fieldLayout = field.Layout(def.Places.FirstOrDefault(p => p.Rect_m is null)?.Layout);
                sink.Items.RemoveRange(basePrimitives, sink.Items.Count - basePrimitives);
                sink.Items.AddRange(fieldLayout.Primitives);
                props.RemoveRange(baseProps, props.Count - baseProps);
                props.AddRange(fieldLayout.Props);
            }
        }

        AreaSpec spawnArea = areas.First(a => a.Name == def.SpawnArea);
        LevelObjectives objectives = def.Objectives is null ? LevelObjectives.None
            : ToObjectives(errors.Scope(nameof(LevelDef.Objectives)), def.Objectives, areas, playerSpawns, bounds, Lift);
        Vector3 deadZone = Lift(Validator.ToVector3(def.DeadZone_m));
        Viewpoint[] viewpoints = (def.Viewpoints ?? Array.Empty<ViewpointDef>())
            .Select(vp => new Viewpoint(vp.Name, Lift(Validator.ToVector3(vp.Position_m)), vp.Yaw_deg * Units.DegreesToRadians, vp.Pitch_deg * Units.DegreesToRadians))
            .ToArray();
        var places = new List<PlaceSpec>();
        for (int i = 0; i < def.Places.Length; i++)
        {
            places.Add(ToPlace(def.Places[i], errors.Item(nameof(LevelDef.Places), i), bounds, playerSpawns, deadZone, viewpoints, Lift));
        }

        // Where a front line can be played: each one's own cover is built as if it came last, then lifted out again, so it
        // stands there only while one is played (LevelLayout.ForFrontLine puts it back).
        var fronts = new List<FrontLineSite>();
        for (int i = 0; def.FrontLine is not null && i < def.FrontLine.Length; i++)
        {
            Validator item = errors.Item(nameof(LevelDef.FrontLine), i);
            FrontLineSiteDef site = def.FrontLine[i];
            int firstProp = props.Count, firstPrimitive = sink.Items.Count, firstOwner = owners.Count, firstLadder = ladders.Count;
            for (int k = 0; site.Props is not null && k < site.Props.Length; k++)
            {
                PlaceProp(item.Item(nameof(FrontLineSiteDef.Props), k), site.Props[k], PlanFrame.Identity, string.Empty);
            }

            if (ladders.Count > firstLadder)
            {
                item.Error(nameof(FrontLineSiteDef.Props), "nothing with a ladder: a front line's cover is put in after the ladders are");
                ladders.RemoveRange(firstLadder, ladders.Count - firstLadder);
            }

            if (ToFrontLine(site, item, places, bounds, Lift, props.GetRange(firstProp, props.Count - firstProp),
                    sink.Items.GetRange(firstPrimitive, sink.Items.Count - firstPrimitive), owners.GetRange(firstOwner, owners.Count - firstOwner)) is { } front)
            {
                if (fronts.Any(f => f.Place.Id == front.Place.Id))
                {
                    item.Error(nameof(FrontLineSiteDef.Place), $"'{front.Place.Id}' already has one");
                }

                fronts.Add(front);
            }

            props.RemoveRange(firstProp, props.Count - firstProp);
            sink.Items.RemoveRange(firstPrimitive, sink.Items.Count - firstPrimitive);
            owners.RemoveRange(firstOwner, owners.Count - firstOwner);
        }

        errors.ThrowIfErrors();

        return new LevelLayout
        {
            Id = def.Id,
            DisplayName = def.DisplayName,
            Description = def.Description,
            Bounds = bounds,
            GroundMaterial = ground,
            Materials = kit.Materials,
            Primitives = sink.Items,
            Apertures = sink.Apertures,
            Doors = sink.Doors,
            Props = props,
            Ladders = ladders,
            Buildings = buildings,
            Walls = walls,
            Scenery = def.Scenery,
            Markings = def.Markings,
            Field = field,
            FieldLayout = fieldLayout,
            FieldDressing = def.Field?.Dressing,
            Owners = owners,
            PlayerSpawns = playerSpawns,
            SpawnArea = spawnArea.Box,
            DeadZone = Validator.ToVector3(def.DeadZone_m),
            Areas = areas,
            OpponentSpawns = spawns,
            Patrols = patrols.Values.ToArray(),
            Pickups = pickups,
            Viewpoints = viewpoints,
            Objectives = objectives,
            Tracks = tracks,
            Trees = trees,
            Roads = roads,
            VehicleSpots = vehicles,
            Terrain = terrain,
            NavCellSize = def.NavCellSize_m,
            Places = places,
            Place = places.FirstOrDefault(p => p.Whole),
            FrontLines = fronts,
        };
    }

    /// <summary>
    /// A front line from its definition: the ground it's kept inside (its own rect, else its place's, else the level's) and
    /// each side's end facing the other's. Null when it's too wrong to build (the errors say why).
    /// </summary>
    private static FrontLineSite? ToFrontLine(FrontLineSiteDef d, Validator item, IReadOnlyList<PlaceSpec> places, Aabb bounds, Func<Vector3, Vector3> lift,
        IReadOnlyList<PropInstance> props, IReadOnlyList<LevelPrimitive> primitives, IReadOnlyList<string> owners)
    {
        PlaceSpec? place = places.FirstOrDefault(p => p.Id == d.Place);
        if (place is null)
        {
            item.Error(nameof(FrontLineSiteDef.Place), $"'{d.Place}' is none of this level's places");
            return null;
        }

        if (d.Ends.Length != 2 || d.Ends.Any(e => e.Barrier_m.Length != 2 || e.Barrier_m.Any(p => p is not { Length: 2 })))
        {
            return null; // the definition's own checks said so
        }

        Aabb rect = place.Bounds ?? bounds;
        if (d.Rect_m is { Length: 4 } r)
        {
            var own = new Aabb(new Vector3(r[0], rect.Min.Y, r[1]), new Vector3(r[2], rect.Max.Y, r[3]));
            if (own.Min.X < rect.Min.X || own.Min.Z < rect.Min.Z || own.Max.X > rect.Max.X || own.Max.Z > rect.Max.Z)
            {
                item.Error(nameof(FrontLineSiteDef.Rect_m), $"reaches outside '{place.Id}'");
            }

            rect = own;
        }

        var line = new (Vector3 A, Vector3 B, Vector3 Middle)[2];
        for (int e = 0; e < 2; e++)
        {
            float[][] b = d.Ends[e].Barrier_m;
            Vector3 a = new(b[0][0], 0f, b[0][1]), z = new(b[1][0], 0f, b[1][1]);
            line[e] = (a, z, (a + z) * 0.5f);
        }

        var ends = new FrontLineEnd[2];
        for (int e = 0; e < 2; e++)
        {
            Vector3 along = line[e].B - line[e].A;
            Vector3 forward = Vector3.Normalize(new Vector3(-along.Z, 0f, along.X));
            if (Vector3.Dot(forward, line[1 - e].Middle - line[e].Middle) < 0f)
            {
                forward = -forward;
            }

            ends[e] = new FrontLineEnd(lift(line[e].Middle), forward, along.Length() * 0.5f, d.Ends[e].Depth_m);
            foreach (Vector3 corner in new[] { line[e].A, line[e].B, line[e].A - forward * d.Ends[e].Depth_m, line[e].B - forward * d.Ends[e].Depth_m })
            {
                if (corner.X < rect.Min.X || corner.X > rect.Max.X || corner.Z < rect.Min.Z || corner.Z > rect.Max.Z)
                {
                    item.Item(nameof(FrontLineSiteDef.Ends), e).Error(nameof(FrontLineEndDef.Barrier_m),
                        $"its start area reaches outside the ground it's played on (at [{corner.X:0.#}, {corner.Z:0.#}])");
                    break;
                }
            }
        }

        for (int e = 0; e < 2; e++)
        {
            if (ends[e].Contains(ends[1 - e].Middle) || ends[e].Ahead(ends[1 - e].Middle) < 10f)
            {
                item.Error(nameof(FrontLineSiteDef.Ends), "the two barriers must face each other, at least 10 m apart");
                break;
            }
        }

        return new FrontLineSite
        {
            Place = new PlaceSpec
            {
                Id = place.Id,
                DisplayName = place.DisplayName,
                Description = place.Description,
                Bounds = rect,
                PlayerSpawns = ends.Select(e => new SpawnPoint(lift(e.AreaMiddle), e.Yaw)).ToArray(),
                DeadZone = lift(ends[0].AreaMiddle),
                SpawnScale = place.SpawnScale,
                Still = place.Still,
            },
            Ends = ends,
            Props = props,
            Primitives = primitives,
            Owners = owners,
        };
    }

    /// <summary>What a start barrier's pieces are tagged: they stand behind everything else.</summary>
    private static readonly string[] StartWallTags = { "back" };

    /// <summary>
    /// Where a field's bunker (or lane end) on side 0's half has its twin on the other: across the halfway line (z = 0), or
    /// half round the field's middle. Every bunker is the same front to back (along its own z), so its mirror image is
    /// itself turned the other way (−yaw); a snake's curve stays on the same side of the field.
    /// </summary>
    public static (Vector3 Position, float Yaw) FieldTwin(FieldSymmetry symmetry, Vector3 position, float yaw) => symmetry == FieldSymmetry.Mirror
        ? (new Vector3(position.X, position.Y, -position.Z), -yaw)
        : (new Vector3(-position.X, position.Y, -position.Z), yaw + MathF.PI);

    /// <summary>A place from its definition: its rect inside the level, with an entry, a walk-off spot and the viewpoint of its picture inside it.</summary>
    private static PlaceSpec ToPlace(PlaceDef d, Validator item, Aabb bounds, List<SpawnPoint> levelEntries, Vector3 levelDeadZone,
        IReadOnlyList<Viewpoint> viewpoints, Func<Vector3, Vector3> lift)
    {
        Aabb? rect = null;
        if (d.Rect_m is { Length: 4 } r && r[2] > r[0] && r[3] > r[1])
        {
            rect = new Aabb(new Vector3(r[0], bounds.Min.Y, r[1]), new Vector3(r[2], bounds.Max.Y, r[3]));
            if (r[0] < bounds.Min.X || r[2] > bounds.Max.X || r[1] < bounds.Min.Z || r[3] > bounds.Max.Z)
            {
                item.Error(nameof(PlaceDef.Rect_m), "reaches outside the level bounds");
            }
        }

        var place = new PlaceSpec
        {
            Id = d.Id,
            DisplayName = d.DisplayName,
            Description = d.Description,
            Bounds = rect,
            PlayerSpawns = d.PlayerSpawns?.Select(s => new SpawnPoint(lift(Validator.ToVector3(s.Position_m)), s.Yaw_deg * Units.DegreesToRadians)).ToArray(),
            DeadZone = d.DeadZone_m is { Length: 3 } z ? lift(Validator.ToVector3(z)) : null,
            SpawnScale = d.SpawnScale,
            Still = StillOf(d, item, rect, viewpoints),
            Layout = d.Layout,
        };

        IReadOnlyList<SpawnPoint> entries = place.PlayerSpawns ?? levelEntries.Where(s => place.Contains(s.Position)).ToArray();
        if (entries.Count == 0)
        {
            item.Error(nameof(PlaceDef.PlayerSpawns), "no entry inside the place: give it playerSpawns of its own");
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (!place.Contains(entries[i].Position))
            {
                item.Item(nameof(PlaceDef.PlayerSpawns), i).Error(nameof(SpawnDef.Position_m), "is outside the place's rect");
            }
        }

        if (!place.Contains(place.DeadZone ?? levelDeadZone))
        {
            item.Error(nameof(PlaceDef.DeadZone_m), place.DeadZone is null ? "needed: the level's dead zone is outside the place's rect" : "is outside the place's rect");
        }

        return place;
    }

    /// <summary>The viewpoint a place's picture is taken from: the one it names (inside it), or the first inside it.</summary>
    private static Viewpoint StillOf(PlaceDef d, Validator item, Aabb? rect, IReadOnlyList<Viewpoint> viewpoints)
    {
        bool Inside(Viewpoint v) => rect is not { } r || (v.Position.X >= r.Min.X && v.Position.X <= r.Max.X && v.Position.Z >= r.Min.Z && v.Position.Z <= r.Max.Z);
        if (d.Still is { } name)
        {
            foreach (Viewpoint v in viewpoints)
            {
                if (v.Name == name)
                {
                    if (!Inside(v))
                    {
                        item.Error(nameof(PlaceDef.Still), $"'{name}' is outside the place's rect");
                    }

                    return v;
                }
            }

            item.Error(nameof(PlaceDef.Still), $"names no viewpoint of the level ('{name}')");
            return default;
        }

        foreach (Viewpoint v in viewpoints)
        {
            if (Inside(v))
            {
                return v;
            }
        }

        item.Error(nameof(PlaceDef.Still), "no viewpoint inside the place for its picture in the menu: add one, or name one");
        return default;
    }

    /// <summary>
    /// The level's objectives: each case spot with the biggest indoor area round it (its building, or that storey of it),
    /// the ways out (by default one at each player spawn), and each room to hold from the areas of its name.
    /// </summary>
    private static LevelObjectives ToObjectives(Validator errors, LevelObjectivesDef def, IReadOnlyList<AreaSpec> areas,
        IReadOnlyList<SpawnPoint> playerSpawns, Aabb bounds, Func<Vector3, Vector3> lift)
    {
        var spots = new List<CaseSpot>();
        for (int i = 0; i < def.CaseSpots_m.Length; i++)
        {
            Vector3 at = lift(Validator.ToVector3(def.CaseSpots_m[i]));
            string key = $"{nameof(LevelObjectivesDef.CaseSpots_m)}[{i}]";
            CheckInside(errors, key, at, bounds);
            AreaSpec? building = areas.Where(a => a.Indoor && a.Box.Contains(at + new Vector3(0f, 0.1f, 0f))).MaxBy(a => a.Volume);
            if (building is null)
            {
                errors.Error(key, $"{at} isn't inside an indoor area (the case starts in a building)");
                continue;
            }

            spots.Add(new CaseSpot(at, building.Name, building.Box));
        }

        var exits = new List<ExitSpec>();
        for (int i = 0; def.Exits is not null && i < def.Exits.Length; i++)
        {
            Vector3 at = lift(Validator.ToVector3(def.Exits[i].At_m));
            CheckInside(errors.Item(nameof(LevelObjectivesDef.Exits), i), nameof(ExitDef.At_m), at, bounds);
            exits.Add(new ExitSpec(def.Exits[i].Name, at));
        }

        if (exits.Count == 0)
        {
            for (int i = 0; i < playerSpawns.Count; i++)
            {
                exits.Add(new ExitSpec($"way out {i + 1}", playerSpawns[i].Position));
            }
        }

        var rooms = new List<HoldRoom>();
        for (int i = 0; i < def.HoldRooms.Length; i++)
        {
            string name = def.HoldRooms[i];
            Aabb[] boxes = areas.Where(a => a.Name == name).Select(a => a.Box).ToArray();
            if (boxes.Length == 0)
            {
                errors.Error($"{nameof(LevelObjectivesDef.HoldRooms)}[{i}]", $"no area is called '{name}'");
                continue;
            }

            Aabb biggest = boxes.MaxBy(b => (b.Max.X - b.Min.X) * (b.Max.Z - b.Min.Z));
            // On its floor: the room's bottom, or the ground under it if that's higher (a ground floor's box starts a little below).
            var middle = new Vector3((biggest.Min.X + biggest.Max.X) * 0.5f, 0f, (biggest.Min.Z + biggest.Max.Z) * 0.5f);
            var centre = middle with { Y = MathF.Max(biggest.Min.Y, lift(middle).Y) };
            rooms.Add(new HoldRoom { Name = name, Boxes = boxes, Centre = centre });
        }

        return new LevelObjectives { CaseSpots = spots, Exits = exits, Rooms = rooms };
    }

    /// <summary>
    /// Generates one building: ground-floor finish, walls by storey, upper floors, roof and parapet,
    /// stairs, columns, props and room areas.
    /// </summary>
    public static void BuildBuilding(PrimitiveSink sink, PlanFrame frame, BuildingDef b, IReadOnlyDictionary<string, KitMaterial> materials,
        int owner, List<AreaSpec> areas, Action<Validator, PropPlacementDef> placeProp)
    {
        // Kit files were checked at load, so a missing reference here is a programming error.
        var unused = new Validator("(kit)");
        MaterialRef Material(string? id) => KitCatalog.ResolveMaterial(materials, unused, "material", id);

        MaterialRef floor = Material(b.FloorMaterial);
        // Ground floor: a thin slab whose top sits 2 mm above the ground, so paint hits the floor
        // material indoors while walking never notices the step.
        KitGeometry.Slab(sink, frame, KitGeometry.Rect(b.Footprint_m), Array.Empty<Vector4>(), 0.002f, 0.1f, floor,
            PrimitiveFlags.Paint | PrimitiveFlags.Render, PrimitiveRole.Floor, owner);

        foreach (WallDef w in b.Walls)
        {
            KitGeometry.WallRun(sink, frame, w, b.WallBase(w), b.WallHeight(w), Material(w.Material), owner);
        }

        foreach (SlabDef s in b.Floors ?? Array.Empty<SlabDef>())
        {
            float thickness = float.IsNaN(s.Thickness_m) ? b.SlabThickness_m : s.Thickness_m;
            KitGeometry.Slab(sink, frame, KitGeometry.Rect(s.Rect_m), KitGeometry.Rects(s.Holes_m), s.Elevation_m, thickness,
                Material(s.Material ?? b.FloorMaterial),
                PrimitiveFlags.Paint | PrimitiveFlags.Walk | PrimitiveFlags.Render | PrimitiveFlags.Occluder, PrimitiveRole.Floor, owner);
        }

        if (b.Roof is { } roof)
        {
            float thickness = float.IsNaN(roof.Thickness_m) ? b.SlabThickness_m : roof.Thickness_m;
            float top = b.TotalHeight + thickness;
            const PrimitiveFlags roofFlags = PrimitiveFlags.Paint | PrimitiveFlags.Walk | PrimitiveFlags.Render | PrimitiveFlags.Occluder;
            Vector4 rect = KitGeometry.Rect(roof.Rect_m);
            IReadOnlyList<Vector4> holes = KitGeometry.Rects(roof.Holes_m);
            if (roof.CeilingMaterial is { } ceiling)
            {
                // A 2 cm skin of roofing on top of a structural slab that shows from inside.
                const float skin = 0.02f;
                KitGeometry.Slab(sink, frame, rect, holes, top, skin, Material(roof.Material), roofFlags, PrimitiveRole.Roof, owner);
                KitGeometry.Slab(sink, frame, rect, holes, top - skin, thickness - skin, Material(ceiling), roofFlags, PrimitiveRole.Roof, owner);
            }
            else
            {
                // Open to the slopes, only the slab's rim is left, closing the eaves over the walls.
                KitGeometry.Slab(sink, frame, rect, roof.Pitch is { Open: true } ? new[] { KitGeometry.Inside(rect) } : holes, top, thickness,
                    Material(roof.Material), roofFlags, PrimitiveRole.Roof, owner);
            }

            if (roof.Pitch is { Open: true } slopes)
            {
                KitGeometry.SlopeHoles(sink, frame, rect, holes, top, slopes.Rise_m, owner);
                holes = Array.Empty<Vector4>();
            }

            foreach (Vector4 h in holes)
            {
                float x0 = MathF.Max(h.X, rect.X), z0 = MathF.Max(h.Y, rect.Y), x1 = MathF.Min(h.Z, rect.Z), z1 = MathF.Min(h.W, rect.W);
                if (x1 > x0 && z1 > z0)
                {
                    // U along the building's x, V along its −z, so U × V points up.
                    sink.Apertures.Add(new Aperture(ApertureKind.RoofHole,
                        frame.PlanToWorld(new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f), top - thickness * 0.5f),
                        Vector3.Transform(Vector3.UnitX, frame.Rotation), Vector3.Transform(-Vector3.UnitZ, frame.Rotation),
                        (x1 - x0) * 0.5f, (z1 - z0) * 0.5f, owner));
                }
            }

            if (roof.Pitch is { } pitch)
            {
                KitGeometry.PitchedRoof(sink, frame, rect, KitGeometry.Rects(roof.Holes_m), top, pitch.Rise_m, Material(pitch.Material), Material(pitch.Gables), owner);
            }

            if (roof.Parapet_m > 0f)
            {
                const float parapetThickness = 0.2f;
                float inset = parapetThickness * 0.5f;
                Vector4 r = KitGeometry.Rect(roof.Rect_m);
                var outline = new[]
                {
                    new Vector2(r.X + inset, r.Y + inset), new Vector2(r.Z - inset, r.Y + inset),
                    new Vector2(r.Z - inset, r.W - inset), new Vector2(r.X + inset, r.W - inset),
                };
                KitGeometry.Wall(sink, frame, outline, true, parapetThickness, top, roof.Parapet_m,
                    Material(roof.ParapetMaterial ?? roof.Material), Array.Empty<OpeningSpec>(), owner);
            }
        }

        foreach (StairDef s in b.Stairs ?? Array.Empty<StairDef>())
        {
            KitGeometry.Stairs(sink, frame, new Vector2(s.Start_m[0], s.Start_m[1]), s.Yaw_deg * Units.DegreesToRadians,
                s.Width_m, s.Run_m, s.Rise_m, s.Steps, s.BaseElevation_m, Material(s.Material), owner);
        }

        foreach (ColumnDef c in b.Columns ?? Array.Empty<ColumnDef>())
        {
            KitGeometry.Column(sink, frame, new Vector2(c.At_m[0], c.At_m[1]), new Vector2(c.Size_m[0], c.Size_m[1]),
                c.BaseElevation_m, c.Height_m, Material(c.Material), owner);
        }

        for (int i = 0; b.Props is not null && i < b.Props.Length; i++)
        {
            placeProp(unused.Item(nameof(BuildingDef.Props), i), b.Props[i]);
        }

        for (int i = 0; b.Areas is not null && i < b.Areas.Length; i++)
        {
            areas.Add(ToArea(b.Areas[i], frame));
        }
    }

    /// <summary>A track's pieces on the rolling ground are at most this long (m), so each lies on the ground under it.</summary>
    private const float RoadPiece = 1f;

    /// <summary>The lowest and highest the ground goes along a wall's line (sampled every metre).</summary>
    private static (float Low, float High) GroundAlong(Terrain terrain, float[][] points, bool closed)
    {
        float low = float.MaxValue, high = float.MinValue;
        int segments = points.Length < 2 ? 0 : closed ? points.Length : points.Length - 1;
        for (int k = 0; k < segments; k++)
        {
            float[] a = points[k], b = points[(k + 1) % points.Length];
            float length = MathF.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]));
            int steps = Math.Max(1, (int)MathF.Ceiling(length));
            for (int q = 0; q <= steps; q++)
            {
                float t = q / (float)steps;
                float h = terrain.HeightAt(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t);
                low = MathF.Min(low, h);
                high = MathF.Max(high, h);
            }
        }

        return low <= high ? (low, high) : (0f, 0f);
    }

    private static AreaSpec ToArea(AreaDef a, PlanFrame frame)
    {
        Vector4 r = KitGeometry.Rect(a.Rect_m);
        Span<Vector3> corners = stackalloc Vector3[]
        {
            frame.PlanToWorld(new Vector2(r.X, r.Y), a.MinY_m), frame.PlanToWorld(new Vector2(r.Z, r.Y), a.MinY_m),
            frame.PlanToWorld(new Vector2(r.Z, r.W), a.MaxY_m), frame.PlanToWorld(new Vector2(r.X, r.W), a.MaxY_m),
        };
        Aabb box = Aabb.FromPoints(corners);
        // Rotation can mix min/max heights; restore the vertical range explicitly.
        box = new Aabb(new Vector3(box.Min.X, frame.Origin.Y + a.MinY_m, box.Min.Z), new Vector3(box.Max.X, frame.Origin.Y + a.MaxY_m, box.Max.Z));
        return new AreaSpec { Name = a.Name, Box = box, Indoor = a.Indoor, Light = a.Light, Tone = a.Tone };
    }

    private static void AddBoundary(PrimitiveSink sink, Aabb bounds, MaterialRef material, int owner)
    {
        float height = bounds.Max.Y - bounds.Min.Y;
        float cy = (bounds.Max.Y + bounds.Min.Y) * 0.5f;
        float sx = bounds.Max.X - bounds.Min.X;
        float sz = bounds.Max.Z - bounds.Min.Z;
        float h = BoundaryThickness * 0.5f;
        void Wall(Vector3 center, Vector3 half) =>
            sink.AddBox(PlanFrame.Identity, center, Quaternion.Identity, half, material, PrimitiveFlags.Walk, PrimitiveRole.Boundary, owner);

        Wall(new Vector3(bounds.Min.X - h, cy, (bounds.Min.Z + bounds.Max.Z) * 0.5f), new Vector3(h, height * 0.5f, sz * 0.5f + BoundaryThickness));
        Wall(new Vector3(bounds.Max.X + h, cy, (bounds.Min.Z + bounds.Max.Z) * 0.5f), new Vector3(h, height * 0.5f, sz * 0.5f + BoundaryThickness));
        Wall(new Vector3((bounds.Min.X + bounds.Max.X) * 0.5f, cy, bounds.Min.Z - h), new Vector3(sx * 0.5f + BoundaryThickness, height * 0.5f, h));
        Wall(new Vector3((bounds.Min.X + bounds.Max.X) * 0.5f, cy, bounds.Max.Z + h), new Vector3(sx * 0.5f + BoundaryThickness, height * 0.5f, h));
    }

    private static void CheckInside(Validator scope, string property, Vector3 position, Aabb bounds)
    {
        if (!bounds.Contains(position))
        {
            scope.Error(property, "is outside the level bounds");
        }
    }
}
