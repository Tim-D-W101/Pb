using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// One Godot material per kit material, made the first time it's asked for (so its textures only load
/// if something uses it). Opaque materials use weathered.gdshader, which draws a procedural pattern
/// (concrete, brick, corrugated metal…) plus grime until a texture is supplied in
/// kit/materials.jsonc; see-through materials (alpha &lt; 1) use a plain transparent material.
/// </summary>
public sealed class MaterialLibrary
{
    private readonly Dictionary<int, MaterialDef> _defs = new();
    private readonly Dictionary<string, int> _ids = new(System.StringComparer.Ordinal);
    private readonly Dictionary<int, Material> _materials = new();
    private readonly Dictionary<(int Index, Color Color), Material> _recoloured = new();
    private readonly Dictionary<(int Index, int Order), Material> _edges = new();
    private readonly Dictionary<int, Shared?> _shared = new();
    private readonly Dictionary<int, Material> _byCorner = new();
    private readonly Shader _shader;
    private Shader? _edgeShader;
    private Shader? _inflatableShader;
    private readonly List<ShaderMaterial> _wobbly = new();
    private InflatablesDef? _inflatables;

    public MaterialLibrary(IReadOnlyList<KitMaterial> materials)
    {
        _shader = GD.Load<Shader>("res://shaders/weathered.gdshader");
        foreach (KitMaterial m in materials)
        {
            _defs[m.Index] = m.Def;
            _ids[m.Id] = m.Index;
        }
    }

    public Material this[int index]
    {
        get
        {
            if (!_materials.TryGetValue(index, out Material? material))
            {
                material = Create(_defs[index]);
                _materials[index] = material;
            }

            return material;
        }
    }

    public bool IsTransparent(int index) => this[index] is StandardMaterial3D;

    /// <summary>
    /// The material with ragged edges (weathered_edge.gdshader), for the rolling ground's cover drawn over the ground
    /// where they meet (M5.8): the same parameters, drawn only where the vertex colour's alpha beats a ragged threshold,
    /// and just in front of what's under it, by a step for its <paramref name="order"/> (1 and up) among the covers.
    /// </summary>
    public Material EdgeVariant(int index, int order)
    {
        if (_edges.TryGetValue((index, order), out Material? edge))
        {
            return edge;
        }

        edge = EdgeVariant(this[index], order);
        _edges[(index, order)] = edge;
        return edge;
    }

    /// <summary>The same for a material of the kit's in another colour (<see cref="Recoloured"/>), made each time it's asked for.</summary>
    public Material EdgeVariant(Material plain, int order)
    {
        if (plain is ShaderMaterial shaded)
        {
            _edgeShader ??= GD.Load<Shader>("res://shaders/weathered_edge.gdshader");
            var variant = new ShaderMaterial { Shader = _edgeShader };
            foreach (Godot.Collections.Dictionary uniform in _shader.GetShaderUniformList())
            {
                StringName name = uniform["name"].AsStringName();
                variant.SetShaderParameter(name, shaded.GetShaderParameter(name));
            }

            variant.SetShaderParameter("edge_nudge", 0.00008f * order);
            return variant;
        }

        return plain;
    }

    /// <summary>How a phone draws a material that shares its photos with others: by the <paramref name="Leader"/>'s
    /// <see cref="ByCorner"/>, its own <paramref name="Tint"/> at each corner and its UVs times <paramref name="Stretch"/>.</summary>
    public readonly record struct Shared(int Leader, Color Tint, float Stretch)
    {
        /// <summary>The colour at a corner with this much light in it (<see cref="ShapeMesh"/>'s shade, 1 in the open).</summary>
        public Color At(float light)
        {
            Color c = Tint.SrgbToLinear() * Mathf.Lerp(0.45f, 1f, light);
            return new Color(c, 1f).LinearToSrgb();
        }
    }

    /// <summary>
    /// On a phone (the Compatibility renderer), where draw calls cost most, the materials made of the same photos, tinted, are
    /// drawn as one: the kit's ten paint colours are one surface in a chunk instead of ten. Null for a material that shares
    /// nothing, and always on a computer. Their small differences in weathering are given up.
    /// </summary>
    public Shared? SharedAs(int index)
    {
        if (_shared.TryGetValue(index, out Shared? known))
        {
            return known;
        }

        Shared? shared = null;
        MaterialDef def = _defs[index];
        if (Phone && Shareable(def) && LoadTexture(def.Albedo) is not null)
        {
            // (The others with the same photo have it too: nothing's loaded for looking, only what the place is made of.)
            // The leader is the first by index, so it's the same whichever is asked for first.
            int leader = int.MaxValue, members = 0;
            foreach ((int other, MaterialDef d) in _defs)
            {
                if (Shareable(d) && d.Albedo == def.Albedo && d.Normal == def.Normal && d.RoughnessMap == def.RoughnessMap
                    && d.TintPaintOnly == def.TintPaintOnly && d.BreakUpRepeat == def.BreakUpRepeat && d.Metallic > 0f == def.Metallic > 0f)
                {
                    leader = System.Math.Min(leader, other);
                    members++;
                }
            }

            if (members > 1)
            {
                shared = new Shared(leader, Conv.ParseColor(def.Tint, Colors.White), _defs[leader].Tile_m / def.Tile_m);
            }
        }

        _shared[index] = shared;
        return shared;
    }

    /// <summary>The material of a shared surface: the leader's, its tint taken from each corner.</summary>
    public Material ByCorner(int leader)
    {
        if (!_byCorner.TryGetValue(leader, out Material? material))
        {
            material = (Material)this[leader].Duplicate();
            ((ShaderMaterial)material).SetShaderParameter("corner_tint", true);
            _byCorner[leader] = material;
        }

        return material;
    }

    /// <summary>Whether this run draws with the phone's renderer.</summary>
    internal static readonly bool Phone = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";

    /// <summary>Whether a tint is all that sets a material apart from the others with its photos.</summary>
    private static bool Shareable(MaterialDef def) => def.Alpha > 0.999f && def.Worn <= 0f && def.Albedo is not null && def.Normal is not null && def.RoughnessMap is not null;

    /// <summary>The index of the kit material with this id, or −1.</summary>
    public int Find(string id) => _ids.TryGetValue(id, out int index) ? index : -1;

    /// <summary>How inflatable fabric looks (presentation.jsonc <c>inflatables</c>), for the materials made so far and from here on.</summary>
    public void DressInflatables(InflatablesDef def)
    {
        _inflatables = def;
        foreach (ShaderMaterial fabric in _wobbly)
        {
            InflatableWobble.Prepare(fabric, def);
        }
    }

    /// <summary>The materials made so far whose fabric wobbles where a ball strikes it (an inflatable's, recoloured ones too).</summary>
    public IReadOnlyList<ShaderMaterial> Wobbly => _wobbly;

    /// <summary>
    /// The material in another colour: its procedural base colour replaced, or its photo tinted.
    /// Made once per colour.
    /// </summary>
    public Material Recoloured(int index, Color color)
    {
        if (_recoloured.TryGetValue((index, color), out Material? material))
        {
            return material;
        }

        material = (Material)this[index].Duplicate();
        if (material is ShaderMaterial shader)
        {
            shader.SetShaderParameter(shader.GetShaderParameter("use_textures").AsBool() ? "texture_tint" : "base_color", color);
            if (this[index] is ShaderMaterial plain && _wobbly.Contains(plain))
            {
                _wobbly.Add(shader);
            }
        }
        else if (material is StandardMaterial3D standard)
        {
            standard.AlbedoColor = new Color(color, standard.AlbedoColor.A);
        }

        _recoloured[(index, color)] = material;
        return material;
    }

    private Material Create(MaterialDef def)
    {
        Color color = Conv.ParseColor(def.Color, new Color(0.6f, 0.6f, 0.6f));
        if (def.Pattern == MaterialPattern.Net)
        {
            // Cords on nothing: the texture is one square of the net, its mipmaps averaging the cords into a veil as it
            // goes off into the distance. Seen from both sides, lit but hardly shiny.
            return new StandardMaterial3D
            {
                AlbedoColor = new Color(color, def.Alpha),
                AlbedoTexture = NetTexture(def.Cord_m / def.Tile_m),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                Uv1Scale = Vector3.One / def.Tile_m,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = def.Roughness,
                MetallicSpecular = 0.2f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }

        if (def.Alpha < 0.999f)
        {
            // The kit's UVs are in metres, so a texture repeats every tile_m. A roughness map holds the
            // roughness itself, so it isn't scaled down by the base value.
            Texture2D? roughnessMap = LoadTexture(def.RoughnessMap);
            return new StandardMaterial3D
            {
                AlbedoColor = new Color(color, def.Alpha),
                AlbedoTexture = LoadTexture(def.Albedo),
                RoughnessTexture = roughnessMap,
                Uv1Scale = Vector3.One / def.Tile_m,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = roughnessMap is null ? def.Roughness : 1f,
                Metallic = def.Metallic,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }

        if (def.Surface == InflatableWobble.Surface)
        {
            // Air-filled nylon has a shader of its own (inflatable.gdshader): seams, puckers, and the wobble when it's struck.
            _inflatableShader ??= GD.Load<Shader>("res://shaders/inflatable.gdshader");
            var fabric = new ShaderMaterial { Shader = _inflatableShader };
            fabric.SetShaderParameter("base_color", color);
            fabric.SetShaderParameter("roughness_base", def.Roughness);
            fabric.SetShaderParameter("weathering", def.Weathering);
            InflatableWobble.Prepare(fabric, _inflatables);
            _wobbly.Add(fabric);
            return fabric;
        }

        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("base_color", color);
        material.SetShaderParameter("pattern", (int)def.Pattern);
        material.SetShaderParameter("tile_m", def.Tile_m);
        material.SetShaderParameter("roughness_base", def.Roughness);
        material.SetShaderParameter("metallic_base", def.Metallic);
        material.SetShaderParameter("weathering", def.Weathering);

        Texture2D? albedo = LoadTexture(def.Albedo);
        Texture2D? normal = LoadTexture(def.Normal);
        Texture2D? roughness = LoadTexture(def.RoughnessMap);
        material.SetShaderParameter("use_textures", albedo is not null);
        if (albedo is not null)
        {
            material.SetShaderParameter("albedo_tex", albedo);
            material.SetShaderParameter("break_up", def.BreakUpRepeat);
            material.SetShaderParameter("texture_tint", Conv.ParseColor(def.Tint, Colors.White));
            material.SetShaderParameter("tint_paint_only", def.TintPaintOnly);
            if (def.Worn > 0f && LoadTexture(def.WornAlbedo) is { } worn)
            {
                material.SetShaderParameter("worn_tex", worn);
                material.SetShaderParameter("worn_share", def.Worn);
            }
        }

        material.SetShaderParameter("has_normal_tex", normal is not null);
        if (normal is not null)
        {
            material.SetShaderParameter("normal_tex", normal);
            material.SetShaderParameter("bumps", def.Bumps);
        }

        material.SetShaderParameter("has_roughness_tex", roughness is not null);
        if (roughness is not null)
        {
            material.SetShaderParameter("roughness_tex", roughness);
        }

        if (def.Grain is { } grain && LoadTexture(grain.Texture) is { } grainPicture)
        {
            material.SetShaderParameter("grain_tex", grainPicture);
            material.SetShaderParameter("grain_tile_m", grain.Tile_m);
            material.SetShaderParameter("grain_light", grain.Light);
            material.SetShaderParameter("grain_bumps", grain.Bumps);
            // How big a pixel is on a surface that far off: the shader measures nearness by it, so a sharper screen or a
            // scope's zoom shows the grain from further away.
            material.SetShaderParameter("grain_fade_px_m", grain.FadeOut_m * PixelPerMetre);
        }

        return material;
    }

    /// <summary>The width of a pixel on a surface a metre away (m), 1080 lines high at a 75° vertical field of view.</summary>
    private const float PixelPerMetre = 2f * 0.7673f / 1080f;

    private static Texture2D? LoadTexture(string? path) => ArtFiles.Load<Texture2D>(path);

    /// <summary>
    /// One square of netting: white cords (the material's colour tints them) on nothing, one along its top and one down
    /// its left, <paramref name="cord"/> of its width thick, knotted where they cross; so the squares meet seamlessly.
    /// </summary>
    private static ImageTexture NetTexture(float cord)
    {
        const int Size = 64;
        var image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        float half = System.MathF.Max(cord * Size * 0.5f, 0.5f);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                // How far this texel is from the cords along the square's edges (which the next square shares).
                float dy = System.MathF.Min(y + 0.5f, Size - y - 0.5f), dx = System.MathF.Min(x + 0.5f, Size - x - 0.5f);
                float cover = System.MathF.Max(System.MathF.Max(Cover(dx, half), Cover(dy, half)), Cover(System.MathF.Sqrt(dx * dx + dy * dy), half * 1.8f));
                image.SetPixel(x, y, new Color(1f, 1f, 1f, cover));
            }
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>How much of a texel <paramref name="distance"/> from a cord's middle the cord covers, <paramref name="half"/> its half thickness.</summary>
    private static float Cover(float distance, float half) => Mathf.Clamp(half + 0.5f - distance, 0f, 1f);
}
