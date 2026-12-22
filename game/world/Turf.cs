#nullable enable
using System;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Core;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// Turf: the blades of grass underfoot (presentation.jsonc "turf"). One square of blades, <see cref="TurfDef.Tile_m"/> on a
/// side, is laid out over and over round whoever is looking, following them, so a field a kilometre wide costs what they can
/// see of it and nothing at load. The shader (turf.gdshader) reads a plan of the place to know where grass grows, how tall and
/// how dry (<see cref="TurfMap"/>), stands each tuft on the rolling ground, and gives it the colour the ground has there
/// (ground_tone.gdshaderinc), so near blades run into the photographed turf further off without a line. Tufts thin out with
/// distance and the ones left get wider, so the field keeps its look for a tenth of the blades.
/// Kept low (<see cref="TurfDef.HeightMax_m"/>): the sim's sight knows nothing of grass, so it must never hide anybody.
/// </summary>
public partial class Turf : Node3D
{
    /// <summary>Copies of the square of blades with fewer and fewer of them, for squares further and further off.</summary>
    private static readonly float[] Shares = { 1f, 0.62f, 0.38f, 0.23f, 0.14f, 0.08f };

    /// <summary>What a tuft takes of a MultiMesh's buffer.</summary>
    private const int Floats = 20;

    /// <summary>Beyond this share of the drawing distance the blades are single triangles.</summary>
    private const float PlainFrom = 0.3f;

    private readonly MultiMesh?[] _near = new MultiMesh?[Shares.Length];
    private readonly MultiMesh?[] _far = new MultiMesh?[Shares.Length];
    private MultiMeshInstance3D[] _slots = Array.Empty<MultiMeshInstance3D>();
    private TurfMap? _map;
    private Terrain? _terrain;
    private TurfDef _def = null!;
    private int _across;
    private float _distance;
    private float _density;
    private Vector3 _laidFrom = new(float.MaxValue, 0f, 0f);

    public ShaderMaterial? Material { get; private set; }

    /// <summary>Takes the plan of a place, ready to be laid out once <see cref="ApplyPreset"/> says how much.</summary>
    public void Build(TurfMap map, Terrain? terrain, TurfDef def, Vector2 wind, WeedsDef weeds)
    {
        _map = map;
        _terrain = terrain;
        _def = def;
        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/turf.gdshader") };
        Material.SetShaderParameter("plan", ImageTexture.CreateFromImage(Plain(map.Picture)));
        Material.SetShaderParameter("plan_from", map.From);
        Material.SetShaderParameter("plan_size", new Vector2(map.Width, map.Height) * map.Cell);
        if (terrain is not null)
        {
            Material.SetShaderParameter("heights", Heights(terrain));
            Material.SetShaderParameter("heights_from", new Vector2(terrain.MinX, terrain.MinZ) - Vector2.One * (terrain.Cell * 0.5f));
            Material.SetShaderParameter("heights_size", new Vector2(terrain.Cols, terrain.Rows) * terrain.Cell);
        }

        Material.SetShaderParameter("height", new Vector2(def.HeightMin_m, def.HeightMax_m));
        Material.SetShaderParameter("blade_width", def.BladeWidth_m);
        Material.SetShaderParameter("lush", Color.FromHtml(def.LushColor));
        Material.SetShaderParameter("straw", Color.FromHtml(def.StrawColor));
        Material.SetShaderParameter("root_shade", def.RootShade);
        Material.SetShaderParameter("tip_light", def.TipLight);
        Material.SetShaderParameter("clump_size", def.ClumpSize_m);
        Material.SetShaderParameter("sway", def.WindSway_m);
        Material.SetShaderParameter("wind_speed", weeds.WindSpeed);
        Material.SetShaderParameter("gust_size", weeds.GustSize_m);
        Material.SetShaderParameter("wind_dir", wind.Normalized());
        Material.SetShaderParameter("push_reach", weeds.PushReach_m);
        _laidFrom = new Vector3(float.MaxValue, 0f, 0f);
    }

    /// <summary>How thick the turf is and how far off it's drawn: the preset's weed density and distance.</summary>
    public void ApplyPreset(GraphicsPresetDef preset)
    {
        if (_map is null || Material is null)
        {
            return;
        }

        float distance = MathF.Min(preset.WeedDistance_m * _def.DistanceShare, _def.DistanceMax_m);
        if (_density == preset.WeedDensity && _distance == distance)
        {
            return;
        }

        _density = preset.WeedDensity;
        _distance = distance;
        foreach (MultiMeshInstance3D slot in _slots)
        {
            slot.QueueFree();
        }

        _slots = Array.Empty<MultiMeshInstance3D>();
        Visible = _density > 0f && distance > 0f;
        if (!Visible)
        {
            return;
        }

        Material.SetShaderParameter("draw_distance", distance);
        Material.SetShaderParameter("thick_to", distance * _def.ThickShare);
        MakeSquares();
        _across = 2 * (int)MathF.Ceiling(distance / _def.Tile_m) + 1;
        _slots = new MultiMeshInstance3D[_across * _across];
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i] = new MultiMeshInstance3D
            {
                Name = $"Turf_{i}", MaterialOverride = Material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            };
            AddChild(_slots[i]);
        }

        _laidFrom = new Vector3(float.MaxValue, 0f, 0f);
    }

    /// <summary>Lays the squares out again round the camera whenever it has moved far enough to matter.</summary>
    public override void _Process(double delta)
    {
        if (_slots.Length == 0 || _map is null || GetViewport()?.GetCamera3D() is not { } camera)
        {
            return;
        }

        Vector3 eye = camera.GlobalPosition;
        if (new Vector2(eye.X - _laidFrom.X, eye.Z - _laidFrom.Z).LengthSquared() < 1f && MathF.Abs(eye.Y - _laidFrom.Y) < 1f)
        {
            return;
        }

        _laidFrom = eye;
        float tile = _def.Tile_m;
        int cx = (int)MathF.Floor(eye.X / tile), cz = (int)MathF.Floor(eye.Z / tile), reach = _across / 2;
        for (int j = cz - reach; j <= cz + reach; j++)
        {
            for (int i = cx - reach; i <= cx + reach; i++)
            {
                // Each square of ground always has the same node while it's in reach, so moving on relays only the far edge.
                MultiMeshInstance3D slot = _slots[Mod(j, _across) * _across + Mod(i, _across)];
                float x0 = i * tile, z0 = j * tile;
                float dx = MathF.Max(0f, MathF.Max(x0 - eye.X, eye.X - x0 - tile)), dz = MathF.Max(0f, MathF.Max(z0 - eye.Z, eye.Z - z0 - tile));
                (float low, float high) = _terrain?.RangeIn(x0, z0, x0 + tile, z0 + tile) ?? (0f, 0f);
                float dy = MathF.Max(0f, eye.Y - high - 0.5f);
                float d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                bool shown = d < _distance && _map.Any(x0, z0, x0 + tile, z0 + tile);
                if (slot.Visible != shown)
                {
                    slot.Visible = shown;
                }

                if (!shown)
                {
                    continue;
                }

                // The fewest blades that will do for the nearest of the square (the shader thins them the same way).
                float share = Share(d);
                int level = Shares.Length - 1;
                while (level > 0 && Shares[level] < share)
                {
                    level--;
                }

                MultiMesh? squares = (d > _distance * PlainFrom || _density < _def.CurvedFrom ? _far : _near)[level];
                if (slot.Multimesh != squares)
                {
                    slot.Multimesh = squares;
                }

                var at = new Vector3(x0, 0f, z0);
                if (slot.Position != at || slot.CustomAabb.Size.Y <= 0f)
                {
                    slot.Position = at;
                    slot.CustomAabb = new Godot.Aabb(new Vector3(-0.3f, low - 0.3f, -0.3f), new Vector3(tile + 0.6f, high - low + 1f, tile + 0.6f));
                }
            }
        }
    }

    /// <summary>The share of the tufts still standing <paramref name="d"/> metres off, as turf.gdshader has it.</summary>
    private float Share(float d)
    {
        float thick = _distance * _def.ThickShare;
        return d <= thick ? 1f : MathF.Pow(thick / d, 1.35f);
    }

    private static int Mod(int a, int n) => (a % n + n) % n;

    /// <summary>
    /// The square of tufts, thinned to each of <see cref="Shares"/>: a jittered grid dealt in a random order, each tuft's place
    /// in it (0 to 1) in its custom data, so a thinner copy is the same field with its later tufts gone.
    /// </summary>
    private void MakeSquares()
    {
        int side = Math.Max(1, (int)MathF.Round(_def.Tile_m * MathF.Sqrt(_def.Tufts_perM2 * _density)));
        int count = side * side;
        var rng = new Pcg32(0x7E2F, 0x91A55);
        var order = new int[count];
        for (int i = 0; i < count; i++)
        {
            order[i] = i;
        }

        for (int i = count - 1; i > 0; i--)
        {
            int j = (int)(rng.NextUInt() % (uint)(i + 1));
            (order[i], order[j]) = (order[j], order[i]);
        }

        // Transform (three rows of four), colour (white) and custom data. The phone's renderer reads custom data in the colour's
        // place when there's no colour, so it has one.
        var buffer = new float[count * Floats];
        float cell = _def.Tile_m / side;
        for (int k = 0; k < count; k++)
        {
            float x = (order[k] % side + rng.NextFloat()) * cell, z = (order[k] / side + rng.NextFloat()) * cell;
            float yaw = rng.NextFloat() * Mathf.Tau, c = MathF.Cos(yaw), s = MathF.Sin(yaw);
            int o = k * Floats;
            buffer[o] = c;
            buffer[o + 2] = s;
            buffer[o + 3] = x;
            buffer[o + 5] = 1f;
            buffer[o + 8] = -s;
            buffer[o + 10] = c;
            buffer[o + 11] = z;
            buffer.AsSpan(o + 12, 4).Fill(1f);
            buffer[o + 16] = (k + 0.5f) / count;
            buffer[o + 17] = rng.NextFloat();
            buffer[o + 18] = rng.NextFloat();
            buffer[o + 19] = rng.NextFloat();
        }

        ArrayMesh curved = TuftMesh(_def.Blades, false), plain = TuftMesh(_def.Blades, true);
        for (int i = 0; i < Shares.Length; i++)
        {
            int some = Math.Max(1, (int)MathF.Ceiling(count * Shares[i]));
            _near[i] = Square(curved, buffer, some);
            _far[i] = Square(plain, buffer, some);
        }
    }

    private static MultiMesh Square(ArrayMesh mesh, float[] buffer, int count) => new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseColors = true,
        UseCustomData = true,
        Mesh = mesh,
        InstanceCount = count,
        Buffer = buffer[..(count * Floats)],
    };

    /// <summary>
    /// A tuft of blades about a unit tall standing round the origin, leaning out and curving over. Each vertex is on its blade's
    /// middle line; UV.x is which side of it the vertex goes to (−1, 1, or 0 at the tip), UV.y how far up the blade it is, and
    /// the normal the way the blade faces (the shader gives it its width, so it can widen with distance).
    /// </summary>
    private static ArrayMesh TuftMesh(int blades, bool plain)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Pcg32(0xB1ADE, 7);
        for (int i = 0; i < blades; i++)
        {
            float a = Mathf.Tau * (i + rng.NextFloat() * 0.7f) / blades;
            var outward = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
            float height = rng.Range(0.62f, 1f), lean = rng.Range(0.15f, 0.75f), from = rng.Range(0.05f, 0.5f);
            float turn = a + rng.Symmetric(0.9f);
            var face = new Vector3(MathF.Cos(turn), 0f, MathF.Sin(turn));
            // How much each blade differs in colour from its neighbours, in the vertex colour.
            var tone = new Color(rng.NextFloat(), rng.NextFloat(), 0f);
            Vector3 On(float t) => outward * (from + lean * t * t) + Vector3.Up * (height * (t - 0.22f * lean * t * t));
            void V(float t, float side)
            {
                tool.SetNormal(face);
                tool.SetColor(tone);
                tool.SetUV(new Vector2(side, t));
                tool.AddVertex(On(t));
            }

            if (plain)
            {
                V(0f, -1f);
                V(1f, 0f);
                V(0f, 1f);
                continue;
            }

            const float Mid = 0.55f;
            V(0f, -1f);
            V(Mid, -1f);
            V(0f, 1f);
            V(0f, 1f);
            V(Mid, -1f);
            V(Mid, 1f);
            V(Mid, -1f);
            V(1f, 0f);
            V(Mid, 1f);
        }

        tool.Index();
        return tool.Commit();
    }

    private static Image Plain(Pixels p) => Image.CreateFromData(p.Width, p.Height, false, p.Format, p.Bytes);

    /// <summary>The rolling ground's grid of heights as a picture (half floats: 4 mm steps at the most, and every GPU can blend them).</summary>
    private static ImageTexture Heights(Terrain t)
    {
        var bytes = new byte[t.Cols * t.Rows * 2];
        for (int r = 0; r < t.Rows; r++)
        {
            for (int c = 0; c < t.Cols; c++)
            {
                BitConverter.TryWriteBytes(bytes.AsSpan((r * t.Cols + c) * 2), (Half)t.PointHeight(c, r));
            }
        }

        return ImageTexture.CreateFromImage(Image.CreateFromData(t.Cols, t.Rows, false, Image.Format.Rh, bytes));
    }
}
