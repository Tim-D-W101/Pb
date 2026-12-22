using System;
using Godot;
using Pb.Game.Core;

namespace Pb.Game.World;

/// <summary>
/// The country round a place (presentation.jsonc "horizon"): fields and woods rising into low hills, and rings of distant
/// tree lines standing on them, broken by open country, from a picture of a wood's edge (tools/art/foliage.py; jagged
/// silhouettes without it); with a few buildings far off among them (chimneys, sheds, a gasholder, flats), smoke drifting
/// off the chimneys marked to smoke. They're lit like the ground (normals up) so they don't flash where the sun faces them,
/// and fog does the rest. Used by the compound levels and the training ground.
/// </summary>
public static class Horizon
{
    /// <summary>The rings round <paramref name="center"/>, their outline seeded by <paramref name="seed"/>.</summary>
    public static MeshInstance3D Build(Vector3 center, int seed, HorizonDef horizon)
    {
        var noise = new FastNoiseLite
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            FractalOctaves = 3,
            Seed = seed,
        };
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Texture2D? picture = ArtFiles.Load<Texture2D>(horizon.Picture);
        var trees = new SurfaceTool();
        trees.Begin(Mesh.PrimitiveType.Triangles);
        Color baseColor = Color.FromHtml(horizon.Color);

        // How high the country has risen at a point.
        HillsDef? hills = horizon.Hills;
        float Rise(Vector3 p)
        {
            if (hills is null)
            {
                return 0f;
            }

            float d = new Vector2(p.X - center.X, p.Z - center.Z).Length();
            float t = Mathf.Clamp((d - hills.From_m) / (hills.To_m - hills.From_m), 0f, 1f);
            float roll = 0.5f + 0.5f * noise.GetNoise3D(p.X * 100f / hills.Size_m, p.Z * 100f / hills.Size_m, 311f);
            return Mathf.Pow(t, 0.7f) * Mathf.Lerp(hills.Height_m[0], hills.Height_m[1], Mathf.Clamp(roll * 1.3f - 0.15f, 0f, 1f));
        }

        for (int r = 0; r < horizon.Rings.Length; r++)
        {
            HorizonRingDef ring = horizon.Rings[r];
            int segments = Mathf.CeilToInt(Mathf.Tau * ring.Radius_m / 3f);
            float layer = r * 97f;

            // Noise sampled around the circle so the ring closes without a seam.
            Vector3 At(int i) => center + new Vector3(Mathf.Cos(Mathf.Tau * i / segments), 0f, Mathf.Sin(Mathf.Tau * i / segments)) * ring.Radius_m;
            float Height(Vector3 p)
            {
                float woods = 0.5f + 0.5f * noise.GetNoise3D(p.X * 0.012f, p.Z * 0.012f, layer);
                float crowns = noise.GetNoise3D(p.X * 0.25f, p.Z * 0.25f, layer + 40f);
                float edge = Mathf.Clamp((woods - ring.Gaps) / 0.06f, 0f, 1f);
                float tall = Mathf.Clamp(0.55f + 0.45f * crowns + 0.6f * (woods - 0.5f), 0f, 1f);
                return edge * Mathf.Lerp(ring.MinHeight_m, ring.MaxHeight_m, tall);
            }

            if (picture is not null)
            {
                TreeLine(trees, ring, picture, noise, layer, At, segments, Rise);
                continue;
            }

            for (int i = 0; i < segments; i++)
            {
                Vector3 p0 = At(i), p1 = At(i + 1);
                float h0 = Height(p0), h1 = Height(p1);
                if (h0 <= 0f && h1 <= 0f)
                {
                    continue;
                }

                Color shade = baseColor * (0.85f + 0.2f * (0.5f + 0.5f * noise.GetNoise3D(p0.X * 0.05f, p0.Z * 0.05f, layer + 80f)));
                shade.A = 1f;
                p0.Y += Rise(p0);
                p1.Y += Rise(p1);
                Vector3 t0 = p0 + Vector3.Up * h0, t1 = p1 + Vector3.Up * h1;
                Quad(tool, p0, t0, t1, p1, shade);
            }
        }

        Color landmark = Color.FromHtml(horizon.LandmarkColor ?? horizon.Color);
        foreach (LandmarkDef l in horizon.Landmarks ?? System.Array.Empty<LandmarkDef>())
        {
            Landmark(tool, center + Vector3.Up * Rise(center + Toward(l) * l.Distance_m), l, landmark);
        }

        var rings = new MeshInstance3D
        {
            Name = "Horizon",
            Mesh = tool.Commit(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                Roughness = 1f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        foreach (LandmarkDef l in horizon.Landmarks ?? System.Array.Empty<LandmarkDef>())
        {
            if (l.Smoke && horizon.Smoke is { } smoke)
            {
                rings.AddChild(Plume(center + Vector3.Up * Rise(center + Toward(l) * l.Distance_m), l, smoke));
            }
        }

        if (picture is not null && horizon.Rings.Length > 0)
        {
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/treeline.gdshader") };
            material.SetShaderParameter("picture", picture);
            rings.AddChild(new MeshInstance3D { Name = "TreeLines", Mesh = trees.Commit(), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        if (hills is not null)
        {
            rings.AddChild(Hills(center, hills, Rise));
        }

        return rings;
    }

    private static Vector3 Toward(LandmarkDef l) => new(Mathf.Sin(Mathf.DegToRad(l.Bearing_deg)), 0f, -Mathf.Cos(Mathf.DegToRad(l.Bearing_deg)));

    /// <summary>
    /// A ring's woods and hedgerows: the picture bent round it, a dozen metres to a face, standing as tall as the ring's trees
    /// are there and sinking away where there's open country.
    /// </summary>
    private static void TreeLine(SurfaceTool tool, HorizonRingDef ring, Texture2D picture, FastNoiseLite noise, float layer, Func<int, Vector3> at, int segments,
        Func<Vector3, float> rise)
    {
        const int Stride = 4;
        // The picture keeps its shape at the ring's middling height, and goes round a whole number of times.
        float long_ = (ring.MinHeight_m + ring.MaxHeight_m) * 0.5f * picture.GetWidth() / picture.GetHeight();
        float repeats = Mathf.Max(1f, Mathf.Round(Mathf.Tau * ring.Radius_m / long_));
        int faces = segments / Stride;
        (Vector3 Foot, float Tall, Color Shade) Post(int f)
        {
            Vector3 p = at(f % faces * segments / faces);
            float woods = 0.5f + 0.5f * noise.GetNoise3D(p.X * 0.012f, p.Z * 0.012f, layer);
            float edge = Mathf.Clamp((woods - ring.Gaps) / 0.06f, 0f, 1f);
            float tall = edge * Mathf.Lerp(ring.MinHeight_m, ring.MaxHeight_m, Mathf.Clamp(0.35f + 1.3f * (woods - 0.4f), 0f, 1f));
            float tone = 0.88f + 0.24f * (0.5f + 0.5f * noise.GetNoise3D(p.X * 0.05f, p.Z * 0.05f, layer + 80f));
            // Its foot a little into the ground.
            return (p + Vector3.Up * (rise(p) - 0.4f), tall, new Color(tone, tone, tone));
        }

        for (int f = 0; f < faces; f++)
        {
            (Vector3 p0, float h0, Color c0) = Post(f);
            (Vector3 p1, float h1, Color c1) = Post(f + 1);
            if (h0 <= 0.5f && h1 <= 0.5f)
            {
                continue;
            }

            float u0 = repeats * f / faces + layer, u1 = repeats * (f + 1) / faces + layer;
            foreach ((Vector3 p, float u, float v, Color c) in new[]
                     {
                         (p0, u0, 1f, c0), (p0 + Vector3.Up * h0, u0, 0f, c0), (p1 + Vector3.Up * h1, u1, 0f, c1),
                         (p0, u0, 1f, c0), (p1 + Vector3.Up * h1, u1, 0f, c1), (p1, u1, 1f, c1),
                     })
            {
                tool.SetNormal(Vector3.Up);
                tool.SetColor(c);
                tool.SetUV(new Vector2(u, v));
                tool.AddVertex(p);
            }
        }
    }

    /// <summary>The rising country itself: a broad ring of ground, finer near its inner edge.</summary>
    private static MeshInstance3D Hills(Vector3 center, HillsDef hills, Func<Vector3, float> rise)
    {
        const int Around = 120, Out = 16;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(int i, int j)
        {
            float a = Mathf.Tau * (i % Around) / Around, t = j / (float)Out;
            var p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Lerp(hills.From_m, hills.To_m, Mathf.Pow(t, 1.4f));
            // Its inner edge comes up out of the level ground; its outer one is the skyline.
            return p + Vector3.Up * (j == 0 ? -0.6f : rise(p));
        }

        for (int j = 0; j <= Out; j++)
        {
            for (int i = 0; i <= Around; i++)
            {
                tool.SetSmoothGroup(0);
                tool.AddVertex(At(i, j));
            }
        }

        const int Row = Around + 1;
        for (int j = 0; j < Out; j++)
        {
            for (int i = 0; i < Around; i++)
            {
                int a = j * Row + i, b = a + 1, c = a + Row, d = c + 1;
                foreach (int k in new[] { a, c, d, a, d, b })
                {
                    tool.AddIndex(k);
                }
            }
        }

        tool.GenerateNormals();
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/hills.gdshader") };
        material.SetShaderParameter("field_a", Color.FromHtml(hills.FieldColors[0]));
        material.SetShaderParameter("field_b", Color.FromHtml(hills.FieldColors[1]));
        material.SetShaderParameter("field_c", Color.FromHtml(hills.FieldColors[2]));
        material.SetShaderParameter("woods", Color.FromHtml(hills.WoodColor));
        material.SetShaderParameter("field_size", hills.Fields_m);
        material.SetShaderParameter("wood_share", hills.Woods);
        return new MeshInstance3D { Name = "Hills", Mesh = tool.Commit(), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>
    /// Smoke from a chimney's top: puffs rising and carried off on the wind in a slanting plume, each
    /// turning slowly, growing and thinning until it's gone. Already drawn out when the place loads.
    /// </summary>
    private static CpuParticles3D Plume(Vector3 center, LandmarkDef l, SmokeDef smoke)
    {
        float bearing = Mathf.DegToRad(l.Bearing_deg);
        var toward = new Vector3(Mathf.Sin(bearing), 0f, -Mathf.Cos(bearing));
        Vector3 top = center + toward * l.Distance_m + Vector3.Up * l.Height_m;
        var drift = new Vector3(smoke.Wind_mps[0], smoke.Rise_mps, smoke.Wind_mps[1]);
        float speed = drift.Length();
        var grow = new Curve();
        grow.AddPoint(new Vector2(0f, smoke.Size_m[0] / smoke.Size_m[1]));
        grow.AddPoint(new Vector2(1f, 1f));
        var fade = new Gradient();
        fade.SetColor(0, new Color(1f, 1f, 1f, 0f));
        fade.SetColor(1, new Color(1f, 1f, 1f, 0f));
        fade.AddPoint(0.08f, new Color(1f, 1f, 1f, 1f));
        fade.AddPoint(0.6f, new Color(1f, 1f, 1f, 0.75f));
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/smoke.gdshader") };
        material.SetShaderParameter("color", Color.FromHtml(smoke.Color));
        material.SetShaderParameter("opacity", smoke.Opacity);
        material.SetShaderParameter("puff", Puff());
        // CPU particles: a few dozen puffs cost nothing, and their pre-roll is dependable.
        return new CpuParticles3D
        {
            Name = "Smoke",
            Position = top,
            Amount = smoke.Puffs,
            Lifetime = smoke.Lifetime_s,
            Preprocess = smoke.Lifetime_s,
            LocalCoords = false,
            Mesh = new QuadMesh { Size = Vector2.One * smoke.Size_m[1], Material = material },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = l.Width_m * 0.3f,
            Direction = drift / speed,
            Spread = 7f,
            Gravity = Vector3.Zero,
            InitialVelocityMin = speed * 0.85f,
            InitialVelocityMax = speed * 1.15f,
            AngleMin = 0f,
            AngleMax = 360f,
            AngularVelocityMin = -4f,
            AngularVelocityMax = 4f,
            ScaleAmountCurve = grow,
            ColorRamp = fade,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static ImageTexture? _puff;

    /// <summary>A soft, lumpy puff of smoke (luminance and alpha), painted once.</summary>
    private static ImageTexture Puff()
    {
        if (_puff is not null)
        {
            return _puff;
        }

        const int size = 128;
        var noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.05f, FractalOctaves = 4, Seed = 5 };
        var bytes = new byte[size * size * 2];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float lumps = 0.5f + 0.5f * noise.GetNoise2D(x, y);
                float a = Mathf.Clamp(1f - r * (0.8f + 0.5f * lumps), 0f, 1f);
                a = a * a * (3f - 2f * a);
                int i = (y * size + x) * 2;
                bytes[i] = (byte)(Mathf.Clamp(0.82f + 0.18f * (1f - dy) * 0.5f + 0.1f * lumps, 0f, 1f) * 255f);
                bytes[i + 1] = (byte)(a * 255f);
            }
        }

        Image image = Image.CreateFromData(size, size, false, Image.Format.La8, bytes);
        image.GenerateMipmaps();
        _puff = ImageTexture.CreateFromImage(image);
        return _puff;
    }

    /// <summary>
    /// A building far off, facing the place's middle: a tapering chimney with a band near its top; a shed
    /// with a sawtooth roof; a gasholder's frame of standards and girders round a low drum; or a block of
    /// flats with a lift tower on its roof. Silhouettes, lit like the tree lines.
    /// </summary>
    private static void Landmark(SurfaceTool tool, Vector3 center, LandmarkDef l, Color color)
    {
        float bearing = Mathf.DegToRad(l.Bearing_deg);
        var toward = new Vector3(Mathf.Sin(bearing), 0f, -Mathf.Cos(bearing));
        Vector3 at = center + toward * l.Distance_m;
        // Its own frame: x across the view, z away from the middle.
        Vector3 x = Vector3.Up.Cross(toward).Normalized(), z = toward;
        float h = l.Height_m, w = l.Width_m;
        switch (l.Kind)
        {
            case "chimney":
                Tube(tool, at, w * 0.5f, w * 0.34f, 0f, h, color);
                Tube(tool, at, w * 0.38f, w * 0.38f, h * 0.9f, h * 0.94f, color * 0.85f);
                break;
            case "shed":
            {
                float d = w * 0.55f, wall = h * 0.62f;
                Block(tool, at, x, z, w, d, 0f, wall, color);
                int teeth = Mathf.Max(2, Mathf.RoundToInt(w / 14f));
                for (int i = 0; i < teeth; i++)
                {
                    float x0 = -w * 0.5f + w * i / teeth, x1 = x0 + w / teeth;
                    // Each tooth: a steep glazed face and a long slope, seen side on.
                    Vector3 a = at + x * x0 + Vector3.Up * wall, b = at + x * x1 + Vector3.Up * wall;
                    Vector3 peak = at + x * (x0 + (x1 - x0) * 0.2f) + Vector3.Up * h;
                    foreach (float side in new[] { -0.5f, 0.5f })
                    {
                        Vector3 off = z * (side * d);
                        Tri(tool, a + off, peak + off, b + off, color * 0.95f);
                    }

                    Quad(tool, a - z * d * 0.5f, peak - z * d * 0.5f, peak + z * d * 0.5f, a + z * d * 0.5f, color * 0.9f);
                    Quad(tool, peak - z * d * 0.5f, b - z * d * 0.5f, b + z * d * 0.5f, peak + z * d * 0.5f, color);
                }

                break;
            }

            case "gasholder":
            {
                float r = w * 0.5f;
                Tube(tool, at, r * 0.96f, r * 0.96f, 0f, h * 0.35f, color * 0.9f);
                const int Standards = 10;
                for (int i = 0; i < Standards; i++)
                {
                    float a = Mathf.Tau * i / Standards;
                    Vector3 foot = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    Block(tool, foot, x, z, 1.2f, 1.2f, 0f, h, color);
                }

                foreach (float y in new[] { h * 0.45f, h * 0.72f, h * 0.98f })
                {
                    Tube(tool, at, r + 0.4f, r + 0.4f, y - 0.7f, y, color);
                }

                break;
            }

            default:
                Block(tool, at, x, z, w, w * 0.4f, 0f, h, color);
                Block(tool, at + x * (w * 0.2f), x, z, w * 0.16f, w * 0.16f, h, h + h * 0.08f, color * 0.9f);
                break;
        }
    }

    /// <summary>An upright box in the frame (x across, z away), from <paramref name="y0"/> to <paramref name="y1"/>.</summary>
    private static void Block(SurfaceTool tool, Vector3 at, Vector3 x, Vector3 z, float w, float d, float y0, float y1, Color color)
    {
        Vector3 hx = x * (w * 0.5f), hz = z * (d * 0.5f), lo = Vector3.Up * y0, hi = Vector3.Up * y1;
        Vector3[] corners = { at - hx - hz, at + hx - hz, at + hx + hz, at - hx + hz };
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = corners[i], b = corners[(i + 1) % 4];
            Quad(tool, a + lo, a + hi, b + hi, b + lo, color * (i % 2 == 0 ? 1f : 0.9f));
        }

        Quad(tool, corners[0] + hi, corners[1] + hi, corners[2] + hi, corners[3] + hi, color);
    }

    /// <summary>An upright open tube about <paramref name="at"/>, its radius going from <paramref name="r0"/> to <paramref name="r1"/>.</summary>
    private static void Tube(SurfaceTool tool, Vector3 at, float r0, float r1, float y0, float y1, Color color)
    {
        const int Segments = 16;
        for (int i = 0; i < Segments; i++)
        {
            float a0 = Mathf.Tau * i / Segments, a1 = Mathf.Tau * (i + 1) / Segments;
            var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Quad(tool, at + d0 * r0 + Vector3.Up * y0, at + d0 * r1 + Vector3.Up * y1, at + d1 * r1 + Vector3.Up * y1, at + d1 * r0 + Vector3.Up * y0, color);
        }
    }

    private static void Quad(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        Tri(tool, a, b, c, color);
        Tri(tool, a, c, d, color);
    }

    private static void Tri(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        color.A = 1f;
        foreach (Vector3 v in new[] { a, b, c })
        {
            tool.SetNormal(Vector3.Up);
            tool.SetColor(color);
            tool.AddVertex(v);
        }
    }
}
