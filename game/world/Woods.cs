using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// Trees out beyond the level (presentation.jsonc "woods"), for the view only: copses of broadleaf trees
/// in the scrubland round the walls, so the view over them has something between the wall and the tree
/// lines on the horizon. Each tree has a trunk that tapers and leans, main branches forking out and up
/// with smaller ones off them, roots spreading at its foot, photographed bark (bark.gdshader), and leafy boughs over its
/// crown: crossed cards from a picture of four (scanned leaves laid along twigs by tools/art/foliage.py; painted at load,
/// <see cref="Paint"/>, without it), alpha-cut, lit as if the crown were round, darker inside it and underneath, light coming
/// through them from behind, swaying in the wind (leaves.gdshader). Wood is merged into one mesh, leaves into one MultiMesh,
/// dealt so that a preset can draw only a share of each tree's (bigger to make up). A level's own trees (<see cref="BuildStands"/>)
/// cast the leaves' shadows too, dappled, from a few cards each that are only ever drawn as shadows. The copses are kept
/// clear of the place itself and of its power and pole lines, and seeded by the place, so they're the same every time.
/// </summary>
public partial class Woods : Node3D
{
    public const int Variants = 4;

    private const int CellPx = 256;

    private static ImageTexture? _atlas;

    private readonly List<(MultiMesh Leaves, int Count)> _boughs = new();
    private readonly List<GeometryInstance3D> _shadows = new();
    private readonly List<GeometryInstance3D> _sprigs = new();
    private ShaderMaterial? _leafMaterial, _sprigMaterial;

    public int TreeCount { get; private set; }

    /// <summary>The ranges the level's own stands were built with (null for the copses out beyond it).</summary>
    private WoodsDef? _stands;

    /// <summary>
    /// The level's own stands drawn out to <paramref name="scale"/> of their ranges (the graphics preset's view scale):
    /// their wood, and their leaves further.
    /// </summary>
    public void ViewScale(float scale)
    {
        if (_stands is not { } def)
        {
            return;
        }

        foreach (Node child in GetChildren())
        {
            if (child is GeometryInstance3D g && !g.IsQueuedForDeletion() && !_shadows.Contains(g))
            {
                g.VisibilityRangeEnd = (_sprigs.Contains(g) ? def.HedgeRange_m : child is MultiMeshInstance3D ? def.StandLeafRange_m : def.StandWoodRange_m) * scale;
                g.VisibilityRangeEndMargin = def.StandFade_m * scale;
            }
        }
    }

    /// <summary>The share of each crown's boughs drawn, the ones left growing to fill it, and whether the leaves cast shadows (the graphics preset's).</summary>
    public void Leaves(float share, bool shadows)
    {
        foreach ((MultiMesh leaves, int count) in _boughs)
        {
            leaves.VisibleInstanceCount = Math.Clamp(Mathf.RoundToInt(count * share), 1, count);
        }

        float fill = 1f / MathF.Sqrt(Math.Clamp(share, 0.1f, 1f));
        _leafMaterial?.SetShaderParameter("fill", fill);
        _sprigMaterial?.SetShaderParameter("fill", MathF.Sqrt(fill));
        foreach (GeometryInstance3D shadow in _shadows)
        {
            shadow.Visible = shadows;
        }
    }

    /// <summary>
    /// Grows the copses round <paramref name="place"/> (a plan rectangle, x and z), keeping
    /// <paramref name="def"/>'s clearance from it and from the lines of <paramref name="scenery"/>.
    /// </summary>
    public void Build(Rect2 place, int seed, WoodsDef def, SceneryDef? scenery)
    {
        foreach (Node child in GetChildren())
        {
            child.QueueFree();
        }

        var random = new Random(seed ^ 0x7EE5);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        var lines = new List<(Vector2 A, Vector2 B)>();
        foreach (LineDef line in (scenery?.PowerLines ?? Array.Empty<LineDef>()).Concat(scenery?.PoleLines ?? Array.Empty<LineDef>()))
        {
            for (int i = 0; i + 1 < line.Points_m.Length; i++)
            {
                lines.Add((new Vector2(line.Points_m[i][0], line.Points_m[i][1]), new Vector2(line.Points_m[i + 1][0], line.Points_m[i + 1][1])));
            }
        }

        Rect2 clear = place.Grow(def.Clearance_m);
        bool Free(Vector2 p, List<Vector2> trees)
        {
            if (clear.HasPoint(p))
            {
                return false;
            }

            foreach ((Vector2 a, Vector2 b) in lines)
            {
                if (p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, a, b)) < def.LineClearance_m)
                {
                    return false;
                }
            }

            foreach (Vector2 t in trees)
            {
                if (p.DistanceSquaredTo(t) < 9f)
                {
                    return false;
                }
            }

            return true;
        }

        var wood = new ShapeMesh();
        wood.Place(Transform3D.Identity, 10f);
        var clumps = new List<(Transform3D Transform, Color Tint, Color Custom)>();
        var trees = new List<Vector2>();
        Color[] leaves = Array.ConvertAll(def.LeafColors, c => Color.FromHtml(c).SrgbToLinear());
        float perimeter = 2f * (clear.Size.X + clear.Size.Y);
        for (int c = 0; c < def.Copses; c++)
        {
            // A point round the cleared rectangle, then out from it.
            Vector2 centre = Vector2.Zero;
            bool found = false;
            for (int attempt = 0; attempt < 20 && !found; attempt++)
            {
                float along = R(0f, perimeter), out_ = MathF.Pow(R(0f, 1f), 1.4f) * def.Reach_m + 6f;
                centre = Around(clear, along, out_);
                found = Free(centre, trees);
            }

            if (!found)
            {
                continue;
            }

            int count = random.Next(def.TreesPerCopse[0], def.TreesPerCopse[1] + 1);
            float spread = R(def.Spread_m[0], def.Spread_m[1]);
            Color leaf = leaves[random.Next(leaves.Length)];
            for (int k = 0, attempt = 0; k < count && attempt < count * 8; attempt++)
            {
                float a = R(0f, Mathf.Tau), r = spread * MathF.Sqrt(R(0f, 1f));
                var at = new Vector2(centre.X + MathF.Cos(a) * r, centre.Y + MathF.Sin(a) * r);
                if (!Free(at, trees))
                {
                    continue;
                }

                trees.Add(at);
                // Most trees in a copse share its colour; a few are another kind.
                Color tint = random.NextDouble() < 0.75 ? leaf : leaves[random.Next(leaves.Length)];
                // A few young ones among them.
                float height = R(def.Height_m[0], def.Height_m[1]) * (random.NextDouble() < 0.25 ? R(0.4f, 0.65f) : 1f);
                Tree(wood, clumps, new Vector3(at.X, 0f, at.Y), height, tint, random, def.BarkTile_m);
                k++;
            }
        }

        TreeCount = trees.Count;
        if (trees.Count == 0)
        {
            return;
        }

        Material bark = Bark(def);
        var mesh = new ArrayMesh();
        wood.Commit(mesh, _ => bark);
        AddChild(new MeshInstance3D { Name = "Wood", Mesh = ShapeMesh.WithLods(mesh) });

        // The leaves' shadows would mostly fall outside the walls, and alpha-cut cards are dear to cast.
        AddChild(new MultiMeshInstance3D
        {
            Name = "Leaves", Multimesh = Boughs(ClumpMesh(), clumps, random), MaterialOverride = LeafMaterial(def),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// <summary>The boughs in one MultiMesh, in a random order, so drawing the first so many thins every crown alike.</summary>
    private MultiMesh Boughs(ArrayMesh mesh, List<(Transform3D Transform, Color Tint, Color Custom)> clumps, Random random)
    {
        for (int i = clumps.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (clumps[i], clumps[j]) = (clumps[j], clumps[i]);
        }

        var multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = mesh,
        };
        var buffer = new float[clumps.Count * 20];
        for (int i = 0; i < clumps.Count; i++)
        {
            (Transform3D at, Color tint, Color custom) = clumps[i];
            Span<float> f = buffer.AsSpan(i * 20, 20);
            (f[0], f[1], f[2], f[3]) = (at.Basis.X.X, at.Basis.Y.X, at.Basis.Z.X, at.Origin.X);
            (f[4], f[5], f[6], f[7]) = (at.Basis.X.Y, at.Basis.Y.Y, at.Basis.Z.Y, at.Origin.Y);
            (f[8], f[9], f[10], f[11]) = (at.Basis.X.Z, at.Basis.Y.Z, at.Basis.Z.Z, at.Origin.Z);
            (f[12], f[13], f[14], f[15]) = (tint.R, tint.G, tint.B, tint.A);
            (f[16], f[17], f[18], f[19]) = (custom.R, custom.G, custom.B, custom.A);
        }

        multimesh.InstanceCount = clumps.Count;
        multimesh.Buffer = buffer;
        _boughs.Add((multimesh, clumps.Count));
        return multimesh;
    }

    /// <summary>The hedges' sprigs (<see cref="Hedges"/>), a square of them a node, thinned with the trees' boughs.</summary>
    public void AddSprigs(Dictionary<(int, int), List<(Transform3D, Color, Color)>> chunks, WoodsDef def)
    {
        ShaderMaterial material = _sprigMaterial = LeafMaterial(def, def.Sway_m * 0.12f);
        ArrayMesh card = CardMesh();
        var deal = new Random(0x5B216);
        foreach (((int x, int z), var sprigs) in chunks)
        {
            var node = new MultiMeshInstance3D
            {
                Name = $"Sprigs_{x}_{z}", Multimesh = Boughs(card, sprigs, deal), MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(node);
            _sprigs.Add(node);
        }
    }

    private ShaderMaterial LeafMaterial(WoodsDef def) => _leafMaterial = LeafMaterial(def, def.Sway_m);

    /// <summary>The leaves' material: the picture of boughs, or one painted here when it isn't there.</summary>
    internal static ShaderMaterial LeafMaterial(WoodsDef def, float sway)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/leaves.gdshader") };
        material.SetShaderParameter("atlas", ArtFiles.Load<Texture2D>(def.LeafPicture) ?? (_atlas ??= Paint(new Random(0x7EE5))));
        material.SetShaderParameter("cells", (float)Variants);
        material.SetShaderParameter("sway", sway);
        return material;
    }

    /// <summary>Photographed bark, or a plain colour without the photo.</summary>
    private static Material Bark(WoodsDef def)
    {
        if (ArtFiles.Load<Texture2D>(def.BarkAlbedo) is not { } albedo)
        {
            return new StandardMaterial3D { AlbedoColor = Color.FromHtml(def.BarkColor), Roughness = 0.95f };
        }

        var bark = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/bark.gdshader") };
        bark.SetShaderParameter("albedo_tex", albedo);
        if (ArtFiles.Load<Texture2D>(def.BarkNormal) is { } normal)
        {
            bark.SetShaderParameter("normal_tex", normal);
        }

        bark.SetShaderParameter("tile", def.BarkTile_m);
        bark.SetShaderParameter("tint", Color.FromHtml(def.BarkTint));
        bark.SetShaderParameter("moss", Color.FromHtml(def.MossColor));
        bark.SetShaderParameter("moss_share", def.Moss);
        return bark;
    }

    /// <summary>
    /// A level's own woods (<see cref="LevelLayout.Trees"/>): each tree where the sim has its trunk, as thick and upright
    /// as the sim's cylinder (paint meets that), its look dealt from the tree's own number; in squares
    /// <see cref="WoodsDef.StandChunk_m"/> on a side, each square's wood and leaves drawn only so far off.
    /// </summary>
    public void BuildStands(IReadOnlyList<TreeSpec> trees, WoodsDef def)
    {
        _sprigs.Clear();
        foreach (Node child in GetChildren())
        {
            child.QueueFree();
        }

        _stands = def;
        _boughs.Clear();
        _shadows.Clear();

        TreeCount = trees.Count;
        if (trees.Count == 0)
        {
            return;
        }

        Color[] leaves = Array.ConvertAll(def.LeafColors, c => Color.FromHtml(c).SrgbToLinear());
        var chunks = new Dictionary<(int, int), (ShapeMesh Wood, List<(Transform3D, Color, Color)> Clumps)>();
        foreach (TreeSpec tree in trees)
        {
            var key = ((int)MathF.Floor(tree.Foot.X / def.StandChunk_m), (int)MathF.Floor(tree.Foot.Z / def.StandChunk_m));
            if (!chunks.TryGetValue(key, out var chunk))
            {
                var wood = new ShapeMesh();
                wood.Place(Transform3D.Identity, 10f);
                chunk = (wood, new List<(Transform3D, Color, Color)>());
                chunks[key] = chunk;
            }

            var random = new Random(tree.Look);
            // Neighbouring trees mostly share a colour (a stand of one kind), with the odd other one among them.
            Color tint = random.NextDouble() < 0.7 ? leaves[(key.Item1 * 7 + key.Item2 * 13 & 0x7fffffff) % leaves.Length] : leaves[random.Next(leaves.Length)];
            Tree(chunk.Wood, chunk.Clumps, tree.Foot.ToGodot(), tree.Height, tint, random, def.BarkTile_m, tree.Radius);
        }

        Material bark = Bark(def);
        ShaderMaterial material = LeafMaterial(def);
        ShaderMaterial shade = LeafMaterial(def, def.Sway_m);
        shade.SetShaderParameter("dapple", def.Dapple);
        ArrayMesh clump = ClumpMesh(), card = CardMesh();
        var deal = new Random(0x1EAF);
        foreach (((int cx, int cz), (ShapeMesh wood, List<(Transform3D Transform, Color Tint, Color Custom)> clumps)) in chunks)
        {
            var mesh = new ArrayMesh();
            wood.Commit(mesh, _ => bark);
            AddChild(new MeshInstance3D
            {
                Name = $"Wood_{cx}_{cz}", Mesh = ShapeMesh.WithLods(mesh), VisibilityRangeEnd = def.StandWoodRange_m,
                VisibilityRangeEndMargin = def.StandFade_m, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self,
            });
            AddChild(new MultiMeshInstance3D
            {
                Name = $"Leaves_{cx}_{cz}", Multimesh = Boughs(clump, clumps, deal), MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = def.StandLeafRange_m,
                VisibilityRangeEndMargin = def.StandFade_m, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self,
            });
        }

        // The crowns' shadows: a few big boughs lying through each, drawn into the shadow maps and nowhere else.
        foreach (var square in trees.GroupBy(t => ((int)MathF.Floor(t.Foot.X / def.StandChunk_m), (int)MathF.Floor(t.Foot.Z / def.StandChunk_m))))
        {
            var lying = new List<Transform3D>();
            foreach (TreeSpec tree in square)
            {
                float height = tree.Height, crown = height * 0.36f;
                for (int i = 0; i < def.ShadowCards; i++)
                {
                    float a = (float)deal.NextDouble() * Mathf.Tau, r = crown * 0.62f * MathF.Sqrt((i + (float)deal.NextDouble()) / def.ShadowCards);
                    var at = new Vector3(tree.Foot.X + MathF.Cos(a) * r, tree.Foot.Y + height * Mathf.Lerp(0.42f, 0.9f, (float)deal.NextDouble()), tree.Foot.Z + MathF.Sin(a) * r);
                    var basis = new Basis(Vector3.Up, (float)deal.NextDouble() * Mathf.Tau) * new Basis(Vector3.Right, Mathf.Pi * 0.5f + ((float)deal.NextDouble() - 0.5f) * 0.9f) *
                                Basis.FromScale(Vector3.One * crown * Mathf.Lerp(0.95f, 1.35f, (float)deal.NextDouble()));
                    lying.Add(new Transform3D(basis, at));
                }
            }

            var cards = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = card };
            cards.InstanceCount = lying.Count;
            for (int i = 0; i < lying.Count; i++)
            {
                cards.SetInstanceTransform(i, lying[i]);
                cards.SetInstanceCustomData(i, new Color(0f, 1f, 0f, deal.Next(Variants)));
            }

            var shadow = new MultiMeshInstance3D
            {
                Name = $"LeafShadows_{square.Key.Item1}_{square.Key.Item2}", Multimesh = cards, MaterialOverride = shade, Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
            };
            AddChild(shadow);
            _shadows.Add(shadow);
        }
    }

    /// <summary>The point <paramref name="along"/> metres round the edge of <paramref name="rect"/>, then <paramref name="out_"/> metres out from it.</summary>
    private static Vector2 Around(Rect2 rect, float along, float out_)
    {
        float w = rect.Size.X, h = rect.Size.Y;
        if (along < w)
        {
            return new Vector2(rect.Position.X + along, rect.Position.Y - out_);
        }

        along -= w;
        if (along < h)
        {
            return new Vector2(rect.End.X + out_, rect.Position.Y + along);
        }

        along -= h;
        if (along < w)
        {
            return new Vector2(rect.End.X - along, rect.End.Y + out_);
        }

        along -= w;
        return new Vector2(rect.Position.X - out_, rect.End.Y - along);
    }

    /// <summary>
    /// One tree at <paramref name="root"/>: a leaning, tapering trunk with a flare at its foot, main
    /// branches from the crown's base reaching out and up towards its edge with two smaller ones off
    /// each, and leaf clumps scattered through the outer part of the crown (an ellipsoid).
    /// </summary>
    private static void Tree(ShapeMesh wood, List<(Transform3D, Color, Color)> clumps, Vector3 root, float height, Color tint, Random random,
        float barkTile, float trunkRadius = 0f)
    {
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        float leanAngle = R(0f, Mathf.Tau);
        // A level's tree stands as straight and as thick as the sim's trunk (paint meets that); the rest lean a little.
        var lean = trunkRadius > 0f ? Vector3.Zero : new Vector3(MathF.Cos(leanAngle), 0f, MathF.Sin(leanAngle)) * R(0f, 0.07f);
        float radius = trunkRadius > 0f ? trunkRadius : height * R(0.017f, 0.023f);
        float crownBase = height * R(0.24f, 0.36f);
        Vector3 Trunk(float y) => root + Vector3.Up * y + lean * y;

        // The trunk in a few tapering lengths, from a flared foot to a thin leader.
        float[] stops = { -0.1f, 0.14f, 0.5f, crownBase, height * 0.62f, height * 0.85f };
        float[] radii = trunkRadius > 0f
            ? new[] { radius * 1.5f, radius * 1.18f, radius, radius * 0.95f, radius * 0.6f, radius * 0.2f }
            : new[] { radius * 1.7f, radius * 1.3f, radius, radius * 0.85f, radius * 0.55f, radius * 0.2f };
        // Turned in one piece, a whole number of the bark's photo round it, so the bark runs unbroken from its foot to its top.
        Vector3 up = Vector3.Up + lean;
        float stretch = up.Length();
        Vector2[] trunk = stops.Zip(radii, (y, r) => new Vector2(r, y * stretch)).ToArray();
        float girth = barkTile * MathF.Max(1f, MathF.Round(Mathf.Tau * radius / barkTile));
        wood.Lathe(0, root, ShapeMesh.BasisAlong(up / stretch), trunk, 9, around: girth);

        // Roots spreading from its foot into the ground, low enough to step over (a ball that hits one meets the ground there).
        int roots = trunkRadius > 0f ? random.Next(3, 6) : 0;
        for (int i = 0; i < roots; i++)
        {
            float a = Mathf.Tau * (i + R(-0.3f, 0.3f)) / roots;
            var out_ = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
            float reach = radius * R(2.2f, 3.4f);
            Taper(wood, root + out_ * radius * 0.7f + Vector3.Up * R(0.12f, 0.22f), root + out_ * reach + Vector3.Down * 0.07f, radius * R(0.34f, 0.46f), radius * 0.1f, 6);
        }

        Vector3 centre = Trunk(Mathf.Lerp(crownBase, height, 0.52f));
        var size = new Vector3(height * R(0.3f, 0.42f), (height - crownBase) * 0.55f, height * R(0.3f, 0.42f));
        Vector3 OnCrown(Vector3 direction, float reach) => centre + direction * size * reach;

        int mains = random.Next(5, 9);
        float turn = R(0f, Mathf.Tau);
        for (int i = 0; i < mains; i++)
        {
            float a = turn + Mathf.Tau * (i + R(-0.3f, 0.3f)) / mains;
            float rise = R(0.05f, 0.75f);
            var direction = new Vector3(MathF.Cos(a), rise, MathF.Sin(a)).Normalized();
            float from = R(crownBase * 0.95f, height * 0.62f);
            Vector3 start = Trunk(from), end = OnCrown(direction, R(0.7f, 0.92f));
            float r0 = Mathf.Lerp(radius * 0.55f, radius * 0.3f, (from - crownBase) / MathF.Max(height * 0.62f - crownBase, 0.1f));
            Vector3 elbow = start.Lerp(end, 0.5f) + Vector3.Up * R(0f, 0.08f) * height;
            Taper(wood, start, elbow, r0, r0 * 0.65f, 6);
            Taper(wood, elbow, end, r0 * 0.65f, r0 * 0.15f, 5);
            for (int s = 0; s < 2; s++)
            {
                Vector3 fork = start.Lerp(elbow, R(0.6f, 1f));
                Vector3 side = OnCrown((direction + new Vector3(R(-0.7f, 0.7f), R(0f, 0.6f), R(-0.7f, 0.7f))).Normalized(), R(0.75f, 0.95f));
                Taper(wood, fork, side, r0 * 0.4f, r0 * 0.08f, 4);
            }
        }

        // Boughs through the outer crown, more of them on top; lit as if the crown were round, darker inside it and underneath.
        // Each tree's are of one kind (beech or oak, two pictures of each).
        int count = (int)(BoughsPerTree * MathF.Pow(height / 12f, 1.5f)) + random.Next(0, 16);
        int kind = random.Next(2) * 2;
        for (int i = 0; i < count; i++)
        {
            var direction = new Vector3(R(-1f, 1f), R(-0.6f, 1f), R(-1f, 1f));
            if (direction.LengthSquared() < 0.05f)
            {
                continue;
            }

            direction = direction.Normalized();
            float reach = MathF.Pow(R(0.08f, 1f), 0.38f);
            Vector3 at = OnCrown(direction, reach);
            float scale = height * R(0.145f, 0.215f);
            // Turned every way, so the boughs don't all hang like a fir's.
            var basis = new Basis(Vector3.Up, R(0f, Mathf.Tau)) * new Basis(Vector3.Right, R(-0.9f, 0.9f)) * new Basis(Vector3.Back, R(0f, Mathf.Tau)) *
                Basis.FromScale(Vector3.One * scale);
            Vector3 normal = (direction / size).Normalized();
            float light = Mathf.Lerp(0.55f, 1f, Mathf.Clamp(reach * 1.5f - 0.5f, 0f, 1f)) * Mathf.Lerp(0.78f, 1.06f, Mathf.Clamp(direction.Y * 0.7f + 0.5f, 0f, 1f));
            Color shade = tint * (light * R(0.88f, 1.1f));
            clumps.Add((new Transform3D(basis, at), shade with { A = 1f }, new Color(normal.X, normal.Y, normal.Z, kind + random.Next(2))));
        }
    }

    /// <summary>Boughs on a tree 12 m tall, all of them drawn at a leaf density of 1.</summary>
    private const float BoughsPerTree = 96f;

    /// <summary>A tapering length of trunk or branch from <paramref name="a"/> (radius <paramref name="ra"/>) to <paramref name="b"/>.</summary>
    private static void Taper(ShapeMesh mesh, Vector3 a, Vector3 b, float ra, float rb, int segments)
    {
        Vector3 axis = b - a;
        float length = axis.Length();
        if (length < 1e-3f)
        {
            return;
        }

        var profile = new[] { new Vector2(ra, -length * 0.5f), new Vector2(rb, length * 0.5f) };
        mesh.Lathe(0, (a + b) * 0.5f, ShapeMesh.BasisAlong(axis / length), profile, segments);
    }

    /// <summary>Two unit cards crossed at right angles about the vertical, centred on the origin, UV across each (v down).</summary>
    private static ArrayMesh ClumpMesh()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        foreach (Vector3 across in new[] { Vector3.Right, Vector3.Back })
        {
            Vector3 a = -across * 0.5f + Vector3.Up * 0.5f, b = across * 0.5f + Vector3.Up * 0.5f;
            Vector3 c = across * 0.5f - Vector3.Up * 0.5f, d = -across * 0.5f - Vector3.Up * 0.5f;
            Vector3 normal = across.Cross(Vector3.Up);
            foreach ((Vector3 p, Vector2 uv) in new[] { (a, Vector2.Zero), (b, Vector2.Right), (c, Vector2.One), (a, Vector2.Zero), (c, Vector2.One), (d, Vector2.Down) })
            {
                tool.SetNormal(normal);
                tool.SetUV(uv);
                tool.AddVertex(p);
            }
        }

        return tool.Commit();
    }

    /// <summary>One unit card facing +z, centred on the origin.</summary>
    internal static ArrayMesh CardMesh()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var a = new Vector3(-0.5f, 0.5f, 0f);
        var b = new Vector3(0.5f, 0.5f, 0f);
        var c = new Vector3(0.5f, -0.5f, 0f);
        var d = new Vector3(-0.5f, -0.5f, 0f);
        foreach ((Vector3 p, Vector2 uv) in new[] { (a, Vector2.Zero), (b, Vector2.Right), (c, Vector2.One), (a, Vector2.Zero), (c, Vector2.One), (d, Vector2.Down) })
        {
            tool.SetNormal(Vector3.Back);
            tool.SetUV(uv);
            tool.AddVertex(p);
        }

        return tool.Commit();
    }

    /// <summary>
    /// Four clumps of leaves side by side, for when the picture of boughs isn't there: a hundred or so small pointed leaves each, scattered through
    /// a lumpy round blob, thicker in the middle, lighter towards the top and darker underneath, with
    /// thin twigs among them, in a leaf's green.
    /// </summary>
    private static ImageTexture Paint(Random random)
    {
        int width = CellPx * Variants;
        var cover = new float[width * CellPx];
        var shade = new float[width * CellPx];
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (int v = 0; v < Variants; v++)
        {
            var middle = new Vector2(v * CellPx + CellPx * 0.5f, CellPx * 0.5f);
            // Twigs first, from the bottom of the clump outwards.
            for (int t = 0; t < 7; t++)
            {
                Vector2 from = middle + new Vector2(R(-20f, 20f), R(30f, 70f));
                Vector2 to = middle + new Vector2(R(-95f, 95f), R(-95f, 40f));
                for (float s = 0f; s <= 1f; s += 0.004f)
                {
                    Vector2 p = from.Lerp(to, s);
                    Stamp(cover, shade, width, v, p, 1.4f - s * 0.8f, 0.35f);
                }
            }

            float p1 = R(0f, Mathf.Tau), p2 = R(0f, Mathf.Tau);
            int leaves = random.Next(130, 180);
            for (int k = 0; k < leaves; k++)
            {
                // A spot in the lumpy blob, more of them towards its middle.
                float a = R(0f, Mathf.Tau);
                float edge = 112f * (1f + 0.14f * MathF.Sin(3f * a + p1) + 0.08f * MathF.Sin(5f * a + p2));
                float r = edge * MathF.Pow(R(0f, 1f), 0.6f);
                Vector2 at = middle + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r * 0.9f);
                float length = R(12f, 20f), half = length * R(0.22f, 0.32f), angle = R(0f, Mathf.Tau);
                // Lighter towards the top, a little darker towards the rim (the clump's own shade).
                float tone = R(0.55f, 1f) * (1.08f - 0.3f * (at.Y / CellPx)) * (1f - 0.18f * (r / edge));
                Leaf(cover, shade, width, v, at, length, half, angle, Math.Clamp(tone, 0.3f, 1f));
            }
        }

        var bytes = new byte[width * CellPx * 4];
        for (int i = 0; i < width * CellPx; i++)
        {
            float tone = Math.Clamp(shade[i], 0f, 1f) * 255f;
            bytes[i * 4] = (byte)(tone * 0.48f);
            bytes[i * 4 + 1] = (byte)(tone * 0.62f);
            bytes[i * 4 + 2] = (byte)(tone * 0.26f);
            bytes[i * 4 + 3] = (byte)(Math.Clamp(cover[i], 0f, 1f) * 255f);
        }

        Image image = Image.CreateFromData(width, CellPx, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A pointed leaf: widest a third of the way along, a little darker along its midrib.</summary>
    private static void Leaf(float[] cover, float[] shade, int width, int cell, Vector2 at, float length, float half, float angle, float tone)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        int x0 = Math.Max(cell * CellPx + 1, (int)(at.X - length)), x1 = Math.Min((cell + 1) * CellPx - 2, (int)(at.X + length));
        int y0 = Math.Max(1, (int)(at.Y - length)), y1 = Math.Min(CellPx - 2, (int)(at.Y + length));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                Vector2 d = new Vector2(x + 0.5f, y + 0.5f) - at;
                float u = (d.X * c + d.Y * s) / length + 0.5f, w = -d.X * s + d.Y * c;
                if (u < 0f || u > 1f)
                {
                    continue;
                }

                float bladeHalf = half * MathF.Sin(MathF.PI * MathF.Pow(u, 0.7f));
                float inside = Math.Clamp(bladeHalf - MathF.Abs(w) + 0.5f, 0f, 1f);
                if (inside <= 0f)
                {
                    continue;
                }

                int i = y * width + x;
                float t = tone * (MathF.Abs(w) < 0.7f ? 0.82f : 1f) * (w > 0f ? 0.9f : 1f);
                shade[i] = Mathf.Lerp(shade[i], t, inside);
                cover[i] = MathF.Max(cover[i], inside);
            }
        }
    }

    private static void Stamp(float[] cover, float[] shade, int width, int cell, Vector2 p, float radius, float tone)
    {
        int x0 = Math.Max(cell * CellPx + 1, (int)(p.X - radius - 1f)), x1 = Math.Min((cell + 1) * CellPx - 2, (int)(p.X + radius + 1f));
        int y0 = Math.Max(1, (int)(p.Y - radius - 1f)), y1 = Math.Min(CellPx - 2, (int)(p.Y + radius + 1f));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float inside = Math.Clamp(radius + 0.5f - p.DistanceTo(new Vector2(x + 0.5f, y + 0.5f)), 0f, 1f);
                if (inside > 0f)
                {
                    int i = y * width + x;
                    shade[i] = Mathf.Lerp(shade[i], tone, inside);
                    cover[i] = MathF.Max(cover[i], inside);
                }
            }
        }
    }
}
