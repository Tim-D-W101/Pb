using Godot;
using Pb.Game.Core;

namespace Pb.Game.World;

/// <summary>
/// The clouds drifting across the sky (presentation.jsonc lighting "clouds"): a dome that follows
/// the camera, drawn with clouds.gdshader, which casts each view ray up through a layer of cloud worked
/// out from two tiling noises moved by the wind: lit on the side towards the sun, grey underneath,
/// thinning into the pale sky at the horizon. The presets say how finely the layer is gone through (cloudSteps;
/// 0 draws it flat). The sky's own high cloud stays behind it, faint and still, so the sky's light and
/// reflections don't change as it moves. Presentation only.
/// </summary>
public partial class CloudDeck : MeshInstance3D
{
    /// <summary>The dome's radius: inside the camera's far clip, beyond everything in the level.</summary>
    private const float Radius = 1200f;

    private static NoiseTexture2D? _base, _puffs;
    private static int _seed = -1;

    public void Configure(LightingDef lighting)
    {
        CloudsDef def = lighting.Clouds;
        // A whole sphere, though only its upper half is drawn (the shader discards the rest): Godot closes
        // a hemisphere with a flat disc through its centre, the camera, and whenever the camera dipped after
        // the dome had followed it that frame, the disc lay just above the eye and drew the clouds in front
        // of everything: a band of haze just over your head.
        Mesh ??= new SphereMesh { Radius = Radius, Height = Radius * 2f, RadialSegments = 32, Rings = 24 };
        CastShadow = ShadowCastingSetting.Off;
        if (_seed != def.Seed)
        {
            _seed = def.Seed;
            _base = Noise(FastNoiseLite.NoiseTypeEnum.SimplexSmooth, 0.0075f, 5, def.Seed);
            // Cells, nearest the middle lowest: the round bites a puffy edge is made of.
            _puffs = Noise(FastNoiseLite.NoiseTypeEnum.Cellular, 0.024f, 3, def.Seed + 1);
        }

        var material = MaterialOverride as ShaderMaterial ?? new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/clouds.gdshader") };
        material.SetShaderParameter("base_noise", _base!);
        material.SetShaderParameter("puff_noise", _puffs!);
        material.SetShaderParameter("height", def.Height_m);
        material.SetShaderParameter("tall", def.Tall_m);
        material.SetShaderParameter("puff", def.Puff);
        material.SetShaderParameter("brightness", def.Brightness);
        material.SetShaderParameter("energy", lighting.SkyEnergy);
        material.SetShaderParameter("tile", def.Tile_m);
        material.SetShaderParameter("wind", new Vector2(def.Wind_mps[0], def.Wind_mps[1]));
        material.SetShaderParameter("cover", lighting.CloudCover);
        material.SetShaderParameter("opacity", def.Opacity);
        material.SetShaderParameter("sun_dir", Atmosphere.ToSun(lighting));
        material.SetShaderParameter("lit_color", Color.FromHtml(def.LitColor));
        material.SetShaderParameter("shade_color", Color.FromHtml(def.ShadeColor));
        material.SetShaderParameter("haze_color", Color.FromHtml(lighting.SkyHorizonColor));
        MaterialOverride = material;
        // Drawn before anything else that's see-through.
        SortingOffset = -Radius;
    }

    /// <summary>How finely the clouds are gone through, by the graphics preset.</summary>
    public void ApplyPreset(GraphicsPresetDef preset) => (MaterialOverride as ShaderMaterial)?.SetShaderParameter("steps", preset.CloudSteps);

    public override void _Process(double delta)
    {
        if (GetViewport().GetCamera3D() is { } camera)
        {
            GlobalPosition = camera.GlobalPosition;
        }
    }

    /// <summary>A seamless tile of fractal noise, generated on a worker thread the first time.</summary>
    private static NoiseTexture2D Noise(FastNoiseLite.NoiseTypeEnum kind, float frequency, int octaves, int seed) => new()
    {
        Width = 512,
        Height = 512,
        Seamless = true,
        GenerateMipmaps = true,
        Noise = new FastNoiseLite
        {
            NoiseType = kind,
            Frequency = frequency,
            FractalOctaves = octaves,
            FractalGain = 0.5f,
            Seed = seed,
        },
    };
}
