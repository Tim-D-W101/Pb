using Godot;
using Pb.Game.Core;
using Pb.Game.Player;

namespace Pb.Game.World;

/// <summary>
/// Applies the lighting data (sun, sky, clouds, shade, haze, tone) and a graphics preset to the scene's
/// environment, sun and viewport. Kept separate from the level builder so presets can be switched
/// at runtime from the settings menu.
/// </summary>
public static class Atmosphere
{
    private static ImageTexture? _highLayer;
    private static (float Cover, float From, float To, int Seed) _highLayerKey;

    /// <summary>Whether this is drawn as a phone draws it (Godot's Compatibility renderer).</summary>
    private static bool OnPhone => RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";

    public static void ApplyLighting(WorldEnvironment world, DirectionalLight3D sun, LightingDef l)
    {
        Environment env = world.Environment ??= new Environment();

        bool phone = OnPhone;
        sun.Basis = Basis.LookingAt(-ToSun(l), Vector3.Up);
        sun.LightColor = Color.FromHtml(l.SunColor);
        sun.LightEnergy = l.SunEnergy * (phone ? l.OnPhone.Sun : 1f);
        sun.ShadowEnabled = true;
        sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
        sun.ShadowBlur = l.SunShadowBlur;

        Color haze = Color.FromHtml(l.Haze.Color);
        env.BackgroundMode = Environment.BGMode.Sky;
        env.Sky = new Sky { SkyMaterial = SkyMaterial(l, haze) };
        if (world.GetNodeOrNull<CloudDeck>("CloudDeck") is not { } deck)
        {
            deck = new CloudDeck { Name = "CloudDeck" };
            world.AddChild(deck);
        }

        deck.Configure(l);
        // The shade: some of the sky's own light, so a thing's sides differ, the rest one colour from everywhere, so
        // shade under a blue sky isn't blue.
        env.AmbientLightSource = Environment.AmbientSource.Sky;
        env.AmbientLightColor = Color.FromHtml(l.AmbientColor);
        env.AmbientLightSkyContribution = l.AmbientSkyShare;
        env.AmbientLightEnergy = l.AmbientEnergy * (phone ? l.OnPhone.Shade : 1f);
        env.ReflectedLightSource = Environment.ReflectionSource.Sky;
        env.TonemapMode = l.Tone.Mapper;
        env.TonemapExposure = l.Tone.Exposure;
        env.TonemapWhite = l.Tone.White;
        env.TonemapAgxWhite = l.Tone.White;
        // By distance, not by thickness: none at all across a yard, and the edge of the world still gone into it.
        env.FogEnabled = l.Haze.Most > 0f;
        env.FogMode = Environment.FogModeEnum.Depth;
        env.FogLightColor = haze;
        env.FogDensity = l.Haze.Most;
        env.FogDepthBegin = l.Haze.From_m;
        env.FogDepthEnd = l.Haze.To_m;
        env.FogDepthCurve = l.Haze.Curve;
        env.FogSkyAffect = 0f;
        env.FogAerialPerspective = l.Haze.SkyShare;
        // How the volumetric fog looks where a preset turns it on (ApplyPreset).
        env.VolumetricFogDensity = l.VolumetricFog.Density;
        env.VolumetricFogLength = l.VolumetricFog.Length_m;
        env.VolumetricFogAlbedo = Color.FromHtml(l.VolumetricFog.Albedo);
        env.VolumetricFogSkyAffect = l.VolumetricFog.SkyAffect;
        env.GlowIntensity = l.Glow.Intensity;
        env.GlowBloom = l.Glow.Bloom;
        env.GlowHdrThreshold = l.Glow.Threshold;
        env.AdjustmentEnabled = l.Tone.Saturation != 1f || l.Tone.Contrast != 1f;
        env.AdjustmentSaturation = l.Tone.Saturation;
        env.AdjustmentContrast = l.Tone.Contrast;
    }

    /// <summary>
    /// The sky behind the drifting clouds (sky.gdshader): its colours, the sun with its glow, and a faint, still, high
    /// layer of cloud. Below the horizon it's the haze's colour, which the edge of the scrubland goes into.
    /// </summary>
    private static ShaderMaterial SkyMaterial(LightingDef l, Color haze)
    {
        var sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
        sky.SetShaderParameter("top_color", Color.FromHtml(l.SkyTopColor));
        sky.SetShaderParameter("horizon_color", Color.FromHtml(l.SkyHorizonColor));
        sky.SetShaderParameter("haze_color", haze);
        sky.SetShaderParameter("ground_color", Color.FromHtml(l.GroundColor));
        sky.SetShaderParameter("curve", l.SkyCurve);
        sky.SetShaderParameter("energy", l.SkyEnergy);
        sky.SetShaderParameter("sun_dir", ToSun(l));
        sky.SetShaderParameter("sun_color", Color.FromHtml(l.SunColor));
        sky.SetShaderParameter("sun_energy", l.SunEnergy);
        sky.SetShaderParameter("disc", Mathf.Cos(Mathf.DegToRad(l.SunGlow.Disc_deg * 0.5f)));
        sky.SetShaderParameter("glow_reach", Mathf.DegToRad(l.SunGlow.Reach_deg));
        sky.SetShaderParameter("glow_strength", l.SunGlow.Strength);
        sky.SetShaderParameter("high_cloud", HighLayer(l));
        sky.SetShaderParameter("high_strength", l.Clouds.HighLayer);
        return sky;
    }

    /// <summary>Unit vector towards the sun: compass bearing with north = −Z and east = +X.</summary>
    public static Vector3 ToSun(LightingDef l)
    {
        float az = Mathf.DegToRad(l.SunAzimuth_deg);
        float el = Mathf.DegToRad(l.SunElevation_deg);
        return new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), -Mathf.Cos(az) * Mathf.Cos(el));
    }

    public static void ApplyPreset(WorldEnvironment world, DirectionalLight3D sun, Viewport viewport, GraphicsPresetDef p, CornerShadingDef corners)
    {
        Environment env = world.Environment ??= new Environment();
        env.SsaoEnabled = p.Ssao;
        env.SsaoRadius = corners.Radius_m;
        env.SsaoIntensity = corners.Intensity;
        env.SsaoPower = corners.Power;
        env.SsaoLightAffect = corners.InSun;
        env.SsilEnabled = p.Ssil;
        env.SsilRadius = corners.BounceRadius_m;
        env.SsilIntensity = corners.BounceIntensity;
        env.SdfgiEnabled = p.Sdfgi;
        env.SdfgiUseOcclusion = true;
        env.VolumetricFogEnabled = p.VolumetricFog;
        env.SsrEnabled = p.Ssr;
        // Not under the Compatibility renderer (phones): there glow turned the ground's overlays (cracks, old paint, damp,
        // markings) black.
        env.GlowEnabled = p.Glow && !OnPhone;
        if (p.Ssao)
        {
            // The engine's own reach and blur (its project settings' defaults).
            RenderingServer.EnvironmentSetSsaoQuality((RenderingServer.EnvironmentSsaoQuality)p.SsaoQuality, p.SsaoHalf, 0.5f, 2, 50f, 300f);
        }

        world.GetNodeOrNull<CloudDeck>("CloudDeck")?.ApplyPreset(p);
        sun.ShadowEnabled = p.Shadows;
        sun.DirectionalShadowMaxDistance = p.ShadowDistance_m;
        sun.DirectionalShadowMode = p.ShadowSplits switch
        {
            1 => DirectionalLight3D.ShadowMode.Orthogonal,
            2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
            _ => DirectionalLight3D.ShadowMode.Parallel4Splits,
        };
        sun.DirectionalShadowBlendSplits = p.ShadowBlend;
        viewport.MeshLodThreshold = p.LodThreshold_px;
        ShadowShape.Use(p.PlayerShadowCell_m);
        RenderingServer.DirectionalShadowAtlasSetSize(p.ShadowSize, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)p.ShadowFilter);
        viewport.AnisotropicFilteringLevel = (Viewport.AnisotropicFiltering)p.Anisotropy;
        // A clear sky is one long, slow gradient, which shows as bands without it (costs next to nothing).
        viewport.UseDebanding = true;
        viewport.UseTaa = p.Taa;
        viewport.Msaa3D = p.Msaa switch
        {
            1 => Viewport.Msaa.Msaa2X,
            2 => Viewport.Msaa.Msaa4X,
            _ => Viewport.Msaa.Disabled,
        };
        viewport.ScreenSpaceAA = p.ScreenAa switch
        {
            "fxaa" => Viewport.ScreenSpaceAAEnum.Fxaa,
            "smaa" => Viewport.ScreenSpaceAAEnum.Smaa,
            _ => Viewport.ScreenSpaceAAEnum.Disabled,
        };
    }

    /// <summary>
    /// Draws the 3D view at <paramref name="scale"/> of the screen's resolution, upscaled below 1: with FSR 1.0 on a computer,
    /// plainly (bilinear) on a phone or under the Compatibility renderer.
    /// </summary>
    public static void ApplyRenderScale(Viewport viewport, float scale, GraphicsDef graphics)
    {
        bool scaled = scale < 0.999f;
        // FSR only on a computer's Forward+: the Compatibility renderer (OpenGL, which phones run) has none, and on a phone
        // a 3D view drawn smaller than the screen is scaled up plainly (FSR on Android has left the view a single grey on
        // some phones: godotengine/godot#86621).
        bool fsr = scaled && !OS.HasFeature("mobile") && RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
        viewport.Scaling3DMode = fsr ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        viewport.Scaling3DScale = scaled ? scale : 1f;
        viewport.FsrSharpness = graphics.FsrSharpness;
    }

    /// <summary>
    /// The sky's own still cloud (its cover, a panorama: the top row is the point overhead), white with
    /// the cloud in its alpha. It fades out between <c>clouds.highLayerFade_deg</c>: towards the top
    /// a panorama's rows squeeze into a point, which drew the noise out into streaks over the player's head.
    /// It wraps round by blending in a strip of noise past its right-hand end, keeping the noise's
    /// contrast: Godot's seamless noise averages two fields across the middle (due north and along the
    /// horizon), which thinned the cloud there into a hazy band.
    /// </summary>
    private static ImageTexture HighLayer(LightingDef l)
    {
        // Painting it takes a fifth of a second, so the menu, the levels and the range share one: how strongly it shows
        // is each place's own, how much of the sky it covers best left the same for all.
        var key = (l.Clouds.HighLayerCover, l.Clouds.HighLayerFade_deg[0], l.Clouds.HighLayerFade_deg[1], l.Clouds.Seed);
        if (_highLayer is { } cached && _highLayerKey == key)
        {
            return cached;
        }

        const int width = 1024, height = 512, skirt = 160;
        var noise = new FastNoiseLite
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = 0.004f,
            FractalOctaves = 5,
            FractalGain = 0.55f,
            Seed = l.Clouds.Seed,
        };
        Image grey = noise.GetImage(width + skirt, height);
        grey.Convert(Image.Format.L8);
        byte[] values = grey.GetData();
        float Value(int x, int y) => values[y * (width + skirt) + x] / 255f - 0.5f;
        // Higher cover pushes the clear-sky threshold down so more of the noise reads as cloud.
        float clear = Mathf.Lerp(0.62f, 0.3f, l.Clouds.HighLayerCover), full = Mathf.Min(1f, clear + 0.35f);
        float[] fade = l.Clouds.HighLayerFade_deg;
        var rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            float above = (0.5f - (y + 0.5f) / height) * 180f;
            float keep = 1f - Mathf.SmoothStep(fade[0], fade[1], above);
            for (int x = 0; x < width; x++)
            {
                float n = Value(x, y);
                if (x < skirt)
                {
                    // From the strip past the right-hand end (continuing it) into this column; scaled so
                    // the mix of two fields keeps one field's contrast.
                    float t = Mathf.SmoothStep(0f, 1f, (float)x / skirt);
                    n = (n * t + Value(x + width, y) * (1f - t)) / Mathf.Sqrt(t * t + (1f - t) * (1f - t));
                }

                int i = y * width + x;
                float cloud = Mathf.Clamp((n + 0.5f - clear) / (full - clear), 0f, 1f) * keep;
                rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = 255;
                rgba[i * 4 + 3] = (byte)(cloud * 255f + 0.5f);
            }
        }

        Image image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        _highLayerKey = key;
        return _highLayer = ImageTexture.CreateFromImage(image);
    }
}
