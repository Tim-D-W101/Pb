using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pb.Sim.Data;

namespace Pb.Game.Core;

// Game-side data files (presentation.jsonc, input.jsonc). Same loader and rules as the sim's data:
// unit-suffixed keys, unknown keys rejected, every key required unless [Optional].
#pragma warning disable CA1707

public sealed class PresentationDef : IValidatable
{
    public const string File = "presentation.jsonc";

    public string[] TeamColors { get; set; } = System.Array.Empty<string>();

    /// <summary>Other team colour sets the settings offer (colourblind-safe ones); "standard" is <see cref="TeamColors"/>.</summary>
    public TeamColorSetDef[] TeamColorSets { get; set; } = System.Array.Empty<TeamColorSetDef>();

    private string[]? _standardColors;

    /// <summary>The usual team colours (teamColors), whichever set is in use.</summary>
    public string[] StandardTeamColors => _standardColors ?? TeamColors;

    /// <summary>Uses a team colour set from now on (anything built after takes its colours); "standard" or an unknown id is the usual set.</summary>
    public void UseTeamColors(string id)
    {
        _standardColors ??= TeamColors;
        TeamColors = TeamColorSets.FirstOrDefault(s => s.Id == id)?.Colors ?? _standardColors;
    }

    public BallViewDef Ball { get; set; } = new();

    public SplatDef Splat { get; set; } = new();

    public FxDef Fx { get; set; } = new();

    public InflatablesDef Inflatables { get; set; } = new();

    public CameraDef Camera { get; set; } = new();

    public ViewModelDef ViewModel { get; set; } = new();

    public MarkerModelDef MarkerModel { get; set; } = new();

    public LookDef Look { get; set; } = new();

    public TouchDef Touch { get; set; } = new();

    public ThirdPersonDef ThirdPerson { get; set; } = new();

    public CrosshairDef Crosshair { get; set; } = new();

    public ArcPreviewDef ArcPreview { get; set; } = new();

    public AudioDef Audio { get; set; } = new();

    public GraphicsDef Graphics { get; set; } = new();

    public LightingDef Lighting { get; set; } = new();

    /// <summary>
    /// What differs from <see cref="Lighting"/> at each place, by level id (<see cref="TrainingGroundPlace"/> for the
    /// training ground, <see cref="MenuPlace"/> for the picture behind the menus, over its level's own light): only the
    /// keys that change. Read it through <see cref="LightingAt"/>.
    /// </summary>
    public Dictionary<string, JsonElement> LightingByPlace { get; set; } = new();

    public const string TrainingGroundPlace = "training_ground";

    public const string MenuPlace = "menu";

    private readonly Dictionary<string, LightingDef> _lightingAt = new();

    /// <summary>
    /// The light at a place: <see cref="Lighting"/> with that place's changes laid over it, and those of the places named
    /// after it over those (the menu's over its level's). A place with none of its own has the base light. The one place
    /// this is worked out; the levels, the training ground and the menu all ask here.
    /// </summary>
    public LightingDef LightingAt(params string[] places)
    {
        string key = string.Join('+', places);
        if (!_lightingAt.TryGetValue(key, out LightingDef? light))
        {
            light = Lighting;
            foreach (string place in places)
            {
                light = LightingByPlace.TryGetValue(place, out JsonElement changes) ? light.With(changes) : light;
            }

            _lightingAt[key] = light;
        }

        return light;
    }

    public HorizonDef Horizon { get; set; } = new();

    public WeedsDef Weeds { get; set; } = new();

    /// <summary>The blades of grass underfoot.</summary>
    public TurfDef Turf { get; set; } = new();

    public CracksDef Cracks { get; set; } = new();

    public DampDef Damp { get; set; } = new();

    public GraffitiDef Graffiti { get; set; } = new();

    public WornPathsDef WornPaths { get; set; } = new();

    public SnaggedBagsDef SnaggedBags { get; set; } = new();

    public FootDustDef FootDust { get; set; } = new();

    public BlowingLitterDef BlowingLitter { get; set; } = new();

    public RipplesDef Ripples { get; set; } = new();

    public RoofTattersDef RoofTatters { get; set; } = new();

    public FootprintsDef Footprints { get; set; } = new();

    public PaintDripsDef PaintDrips { get; set; } = new();

    public RoofDripsDef RoofDrips { get; set; } = new();

    /// <summary>
    /// The wind near the ground ([x, z] m/s: +x east, +z south): the weeds sway, the bags on the wire
    /// stream and dust drifts with it. The clouds and the chimney smoke, higher up, have their own.
    /// </summary>
    public float[] GroundWind_mps { get; set; } = System.Array.Empty<float>();

    /// <summary><see cref="GroundWind_mps"/> as a plan vector (x, z).</summary>
    public Godot.Vector2 GroundWind => new(GroundWind_mps[0], GroundWind_mps[1]);

    public GroundDetailDef GroundDetail { get; set; } = new();

    public OldPaintDef OldPaint { get; set; } = new();

    public MarkingsViewDef Markings { get; set; } = new();

    public BirdsDef Birds { get; set; } = new();

    public CobwebsDef Cobwebs { get; set; } = new();

    public ContactShadowsDef ContactShadows { get; set; } = new();

    public RunOffDef RunOff { get; set; } = new();

    public FloorDebrisDef FloorDebris { get; set; } = new();

    public WoodsDef Woods { get; set; } = new();

    public VehicleViewDef VehicleView { get; set; } = new();

    /// <summary>What's drawn of the rolling ground beyond its own surfaces (M5.8): the water in its stream beds.</summary>
    public TerrainViewDef TerrainView { get; set; } = new();

    /// <summary>How patches of ground and tracks run into what's round them.</summary>
    public GroundEdgesDef GroundEdges { get; set; } = new();

    public YardFittingsDef YardFittings { get; set; } = new();

    public PlaceBoundaryDef PlaceBoundary { get; set; } = new();

    public WallHangingsDef WallHangings { get; set; } = new();

    public CreepersDef Creepers { get; set; } = new();

    public MenuBackdropDef MenuBackdrop { get; set; } = new();

    public TrainingGroundDef TrainingGround { get; set; } = new();

    public ShaftsDef Shafts { get; set; } = new();

    public DustDef Dust { get; set; } = new();

    public WindowLightDef WindowLight { get; set; } = new();

    public CharactersDef Characters { get; set; } = new();

    public MaskSprayViewDef MaskSpray { get; set; } = new();

    public SpectatorDef Spectator { get; set; } = new();

    public HudDef Hud { get; set; } = new();

    /// <summary>Hit feedback (Phase 5): near misses, the incoming-fire arcs, hit markers, the moment you're hit, paint on your marker.</summary>
    public FeedbackDef Feedback { get; set; } = new();

    public ObjectivesViewDef Objectives { get; set; } = new();

    public void Validate(Validator v)
    {
        Objectives.Validate(v.Scope(nameof(Objectives)));
        Feedback.Validate(v.Scope(nameof(Feedback)));
        if (TeamColors.Length < 2)
        {
            v.Error(nameof(TeamColors), "needs at least two colours");
        }

        for (int i = 0; i < TeamColorSets.Length; i++)
        {
            TeamColorSets[i].Validate(v.Item(nameof(TeamColorSets), i));
            if (TeamColorSets[i].Colors.Length != TeamColors.Length)
            {
                v.Item(nameof(TeamColorSets), i).Error(nameof(TeamColorSetDef.Colors), $"needs as many colours as teamColors ({TeamColors.Length})");
            }
        }

        if (TeamColorSets.Select(t => t.Id).Append("standard").Distinct().Count() != TeamColorSets.Length + 1)
        {
            v.Error(nameof(TeamColorSets), "each set needs its own id (and not \"standard\", which is teamColors)");
        }

        foreach (string c in TeamColors)
        {
            if (!Godot.Color.HtmlIsValid(c))
            {
                v.Error(nameof(TeamColors), $"'{c}' is not a valid colour");
            }
        }

        Ball.Validate(v.Scope(nameof(Ball)));
        Splat.Validate(v.Scope(nameof(Splat)));
        Fx.Validate(v.Scope(nameof(Fx)));
        Inflatables.Validate(v.Scope(nameof(Inflatables)));
        Camera.Validate(v.Scope(nameof(Camera)));
        ViewModel.Validate(v.Scope(nameof(ViewModel)));
        MarkerModel.Validate(v.Scope(nameof(MarkerModel)));
        Look.Validate(v.Scope(nameof(Look)));
        Touch.Validate(v.Scope(nameof(Touch)));
        ThirdPerson.Validate(v.Scope(nameof(ThirdPerson)));
        Crosshair.Validate(v.Scope(nameof(Crosshair)));
        ArcPreview.Validate(v.Scope(nameof(ArcPreview)));
        Audio.Validate(v.Scope(nameof(Audio)));
        Graphics.Validate(v.Scope(nameof(Graphics)));
        Lighting.Validate(v.Scope(nameof(Lighting)));
        foreach (string place in LightingByPlace.Keys)
        {
            Validator scope = v.Scope($"{nameof(LightingByPlace)}.{place}");
            try
            {
                LightingAt(place).Validate(scope);
            }
            catch (JsonException ex)
            {
                scope.Error("", ex.Message);
            }
        }

        Horizon.Validate(v.Scope(nameof(Horizon)));
        Weeds.Validate(v.Scope(nameof(Weeds)));
        Turf.Validate(v.Scope(nameof(Turf)), Weeds.Tallest_m);
        Cracks.Validate(v.Scope(nameof(Cracks)));
        Damp.Validate(v.Scope(nameof(Damp)));
        Graffiti.Validate(v.Scope(nameof(Graffiti)));
        WornPaths.Validate(v.Scope(nameof(WornPaths)));
        SnaggedBags.Validate(v.Scope(nameof(SnaggedBags)));
        FootDust.Validate(v.Scope(nameof(FootDust)));
        BlowingLitter.Validate(v.Scope(nameof(BlowingLitter)));
        Ripples.Validate(v.Scope(nameof(Ripples)));
        RoofTatters.Validate(v.Scope(nameof(RoofTatters)));
        Footprints.Validate(v.Scope(nameof(Footprints)));
        PaintDrips.Validate(v.Scope(nameof(PaintDrips)));
        RoofDrips.Validate(v.Scope(nameof(RoofDrips)));
        if (GroundWind_mps.Length != 2 || System.MathF.Abs(GroundWind_mps[0]) > 30f || System.MathF.Abs(GroundWind_mps[1]) > 30f ||
            GroundWind_mps[0] * GroundWind_mps[0] + GroundWind_mps[1] * GroundWind_mps[1] < 0.01f)
        {
            v.Error(nameof(GroundWind_mps), "takes [x, z], each within ±30 m/s and not both zero");
        }
        GroundDetail.Validate(v.Scope(nameof(GroundDetail)));
        OldPaint.Validate(v.Scope(nameof(OldPaint)));
        Markings.Validate(v.Scope(nameof(Markings)));
        Birds.Validate(v.Scope(nameof(Birds)));
        Cobwebs.Validate(v.Scope(nameof(Cobwebs)));
        ContactShadows.Validate(v.Scope(nameof(ContactShadows)));
        RunOff.Validate(v.Scope(nameof(RunOff)));
        FloorDebris.Validate(v.Scope(nameof(FloorDebris)));
        Woods.Validate(v.Scope(nameof(Woods)));
        VehicleView.Validate(v.Scope(nameof(VehicleView)));
        TerrainView.Validate(v.Scope(nameof(TerrainView)));
        GroundEdges.Validate(v.Scope(nameof(GroundEdges)));
        YardFittings.Validate(v.Scope(nameof(YardFittings)));
        PlaceBoundary.Validate(v.Scope(nameof(PlaceBoundary)));
        WallHangings.Validate(v.Scope(nameof(WallHangings)));
        Creepers.Validate(v.Scope(nameof(Creepers)));
        MenuBackdrop.Validate(v.Scope(nameof(MenuBackdrop)));
        TrainingGround.Validate(v.Scope(nameof(TrainingGround)));
        Shafts.Validate(v.Scope(nameof(Shafts)));
        Dust.Validate(v.Scope(nameof(Dust)));
        WindowLight.Validate(v.Scope(nameof(WindowLight)));
        Characters.Validate(v.Scope(nameof(Characters)));
        MaskSpray.Validate(v.Scope(nameof(MaskSpray)));
        Spectator.Validate(v.Scope(nameof(Spectator)));
        Hud.Validate(v.Scope(nameof(Hud)));
        for (int i = 0; i < Audio.Cast.Length; i++)
        {
            if (Audio.Cast[i].Model >= Characters.Models.Length)
            {
                v.Scope(nameof(Audio)).Item(nameof(AudioDef.Cast), i).Error(nameof(CastVoiceDef.Model), $"there are only {Characters.Models.Length} character models");
            }
        }
    }
}

/// <summary>A set of team colours for the settings to offer: its id, its name in the menu and its colours, by team.</summary>
public sealed class TeamColorSetDef : IValidatable
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string[] Colors { get; set; } = System.Array.Empty<string>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(Name), Name);
        foreach (string c in Colors)
        {
            if (!Godot.Color.HtmlIsValid(c))
            {
                v.Error(nameof(Colors), $"'{c}' is not a valid colour");
            }
        }
    }
}

public sealed class BallViewDef : IValidatable
{
    public float MinPixels { get; set; }

    public float Streak_s { get; set; }

    public float VisualBlend_s { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(MinPixels), MinPixels, 0, 20);
        v.InRange(nameof(Streak_s), Streak_s, 0, 0.05);
        v.InRange(nameof(VisualBlend_s), VisualBlend_s, 0, 1);
    }
}

public sealed class SplatDef : IValidatable
{
    public int Cap { get; set; }

    public int FadeWindow { get; set; }

    public float SizeMin_m { get; set; }

    public float SizeMax_m { get; set; }

    public float Depth_m { get; set; }

    public float NormalFade { get; set; }

    public float DistanceFadeBegin_m { get; set; }

    public float DistanceFadeLength_m { get; set; }

    /// <summary>A glancing hit stretches its splat along the ball's travel, up to this many times as long as it's wide.</summary>
    public float StretchMax { get; set; }

    /// <summary>Stretched this much or more, a splat uses the streaked shapes (a head with a tail and spatter thrown on ahead).</summary>
    public float StreakFrom { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(StretchMax), StretchMax, 1, 6);
        v.InRange(nameof(StreakFrom), StreakFrom, 1, 6);
        v.InRange(nameof(Cap), Cap, 0, 20000);
        v.InRange(nameof(FadeWindow), FadeWindow, 1, 5000);
        v.InRange(nameof(SizeMin_m), SizeMin_m, 0.01, 2);
        v.InRange(nameof(SizeMax_m), SizeMax_m, SizeMin_m, 2);
        v.InRange(nameof(Depth_m), Depth_m, 0.01, 2);
        v.InRange(nameof(NormalFade), NormalFade, 0, 1);
        v.InRange(nameof(DistanceFadeBegin_m), DistanceFadeBegin_m, 1, 1000);
        v.InRange(nameof(DistanceFadeLength_m), DistanceFadeLength_m, 0.1, 1000);
    }
}

/// <summary>How an inflatable's fabric dents in and shivers where a ball strikes it (game/world/InflatableWobble.cs).</summary>
public sealed class InflatablesDef : IValidatable
{
    /// <summary>How far the fabric dents in at the hit (m).</summary>
    public float WobbleDepth_m { get; set; }

    /// <summary>How far round the hit the fabric moves (m).</summary>
    public float WobbleReach_m { get; set; }

    /// <summary>How long it takes to settle (s), and how fast it shivers meanwhile (Hz).</summary>
    public float WobbleFade_s { get; set; }

    public float WobbleHz { get; set; }

    /// <summary>How much of its own colour the fabric gives off, for the light let through it.</summary>
    public float Glow { get; set; }

    /// <summary>How much darker it is in the seams (0 to 1), and how deep the puckers along them are (m).</summary>
    public float SeamShade { get; set; }

    public float Pucker_m { get; set; }

    /// <summary>How thick earlier games' paint marks are on it (0: none, 1: most panels), and their two colours.</summary>
    public float Marks { get; set; }

    public string[] MarkColors { get; set; } = Array.Empty<string>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Glow), Glow, 0, 1);
        v.InRange(nameof(SeamShade), SeamShade, 0, 1);
        v.InRange(nameof(Pucker_m), Pucker_m, 0, 0.02);
        v.InRange(nameof(Marks), Marks, 0, 1);
        if (MarkColors.Length != 2)
        {
            v.Error(nameof(MarkColors), "needs two colours");
        }

        foreach (string color in MarkColors)
        {
            TrainingGroundDef.Colour(v, nameof(MarkColors), color);
        }

        v.InRange(nameof(WobbleDepth_m), WobbleDepth_m, 0, 0.2);
        v.InRange(nameof(WobbleReach_m), WobbleReach_m, 0.05, 3);
        v.InRange(nameof(WobbleFade_s), WobbleFade_s, 0.05, 5);
        v.InRange(nameof(WobbleHz), WobbleHz, 0, 60);
    }
}

public sealed class FxDef : IValidatable
{
    public int MaxBurstsPerFrame { get; set; }

    public int BreakParticles { get; set; }

    public int BounceParticles { get; set; }

    public float MinCameraDistance_m { get; set; }

    /// <summary>Water splashing up where a ball or a foot comes down in a puddle: how many drops, and their colour (sRGB with alpha).</summary>
    public int SplashParticles { get; set; }

    public string SplashColor { get; set; } = "";

    public void Validate(Validator v)
    {
        v.InRange(nameof(SplashParticles), SplashParticles, 1, 200);
        TrainingGroundDef.Colour(v, nameof(SplashColor), SplashColor);
        v.InRange(nameof(MaxBurstsPerFrame), MaxBurstsPerFrame, 0, 200);
        v.InRange(nameof(MinCameraDistance_m), MinCameraDistance_m, 0, 10);
        v.InRange(nameof(BreakParticles), BreakParticles, 1, 200);
        v.InRange(nameof(BounceParticles), BounceParticles, 1, 200);
    }
}

public sealed class CameraDef : IValidatable
{
    /// <summary>Horizontal field of view at 16:9 (wider screens see more).</summary>
    public float Fov_deg { get; set; }

    public float FovMin_deg { get; set; }

    public float FovMax_deg { get; set; }

    public float FovStep_deg { get; set; }

    public float NearClip_m { get; set; }

    public float FarClip_m { get; set; }

    public bool HeadBob { get; set; }

    /// <summary>Share of the body's lean roll the camera follows (0 = stays level).</summary>
    public float LeanRoll { get; set; }

    public float HeadBobAmplitude_m { get; set; }

    public float HeadBobStride_m { get; set; }

    /// <summary>A ball hitting you jolts the view: a roll this far (it never moves where you aim) and a nudge this far, for a ball at 90 m/s (slower ones less).</summary>
    public float HitJolt_deg { get; set; }

    public float HitJolt_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(HitJolt_deg), HitJolt_deg, 0, 15);
        v.InRange(nameof(HitJolt_m), HitJolt_m, 0, 0.1);
        v.InRange(nameof(FovMin_deg), FovMin_deg, 30, 150);
        v.InRange(nameof(FovMax_deg), FovMax_deg, FovMin_deg, 150);
        v.InRange(nameof(Fov_deg), Fov_deg, FovMin_deg, FovMax_deg);
        v.InRange(nameof(FovStep_deg), FovStep_deg, 0.5, 20);
        v.InRange(nameof(NearClip_m), NearClip_m, 0.005, 0.5);
        v.InRange(nameof(FarClip_m), FarClip_m, 50, 10000);
        v.InRange(nameof(LeanRoll), LeanRoll, 0, 1);
        v.InRange(nameof(HeadBobAmplitude_m), HeadBobAmplitude_m, 0, 0.1);
        v.InRange(nameof(HeadBobStride_m), HeadBobStride_m, 0.2, 5);
    }
}

/// <summary>
/// The generated marker, loader and tank as one model, in first person and in opponents' hands, with
/// the marker built in code (<c>MarkerShape</c>) as the fallback. Points on it are given as imported
/// (metres, its barrel along −X).
/// </summary>
public sealed class MarkerModelDef : IValidatable
{
    public string Model { get; set; } = "";

    /// <summary>The barrel's tip.</summary>
    public float[] Muzzle_m { get; set; } = System.Array.Empty<float>();

    /// <summary>The middle of the pistol grip's top and the foregrip's top, just under the frame: first-person hands hold these.</summary>
    public float[] PistolGrip_m { get; set; } = System.Array.Empty<float>();

    public float[] Foregrip_m { get; set; } = System.Array.Empty<float>();

    /// <summary>What an opponent's hands are closed round: the middle of the pistol grip and of the foregrip where they hold them...</summary>
    public float[] TriggerHold_m { get; set; } = System.Array.Empty<float>();

    public float[] SupportHold_m { get; set; } = System.Array.Empty<float>();

    /// <summary>... and which way each runs, towards the thumb.</summary>
    public float[] TriggerHoldUp { get; set; } = System.Array.Empty<float>();

    public float[] SupportHoldUp { get; set; } = System.Array.Empty<float>();

    /// <summary>Everything on the model higher than this is the loader (m); its shell takes this much of the side's colour (0-1).</summary>
    public float LoaderFrom_m { get; set; }

    public float LoaderColor { get; set; }

    /// <summary>In first person only a band round it is, from and to this far above its bottom (m).</summary>
    public float[] ViewBand_m { get; set; } = System.Array.Empty<float>();

    /// <summary>On opponents the barrel runs this far above the middle of the marker's hitbox, out to its front.</summary>
    public float MuzzleAbove_m { get; set; }

    /// <summary>Size in first person, against its real size (1): the coded marker is a little bigger.</summary>
    public float ViewScale { get; set; }

    public void Validate(Validator v)
    {
        v.Vector(nameof(Muzzle_m), Muzzle_m);
        v.Vector(nameof(PistolGrip_m), PistolGrip_m);
        v.Vector(nameof(Foregrip_m), Foregrip_m);
        v.Vector(nameof(TriggerHold_m), TriggerHold_m);
        v.Vector(nameof(SupportHold_m), SupportHold_m);
        v.Vector(nameof(TriggerHoldUp), TriggerHoldUp);
        v.Vector(nameof(SupportHoldUp), SupportHoldUp);
        v.InRange(nameof(LoaderFrom_m), LoaderFrom_m, -1, 1);
        v.InRange(nameof(LoaderColor), LoaderColor, 0, 1);
        if (ViewBand_m.Length != 2 || ViewBand_m[0] > ViewBand_m[1])
        {
            v.Error(nameof(ViewBand_m), "two heights above the loader's bottom, the lower first");
        }

        v.InRange(nameof(MuzzleAbove_m), MuzzleAbove_m, -0.3, 0.3);
        v.InRange(nameof(ViewScale), ViewScale, 0.2, 3);
    }
}

public sealed class ViewModelDef : IValidatable
{
    /// <summary>Vertical FOV the marker is drawn with, independent of the camera FOV.</summary>
    public float Fov_deg { get; set; }

    /// <summary>Marker position in camera space: [right, up, forward] (m).</summary>
    public float[] Offset_m { get; set; } = System.Array.Empty<float>();

    /// <summary>Marker tilt: [pitch up, yaw left, roll] (degrees), e.g. to angle the barrel toward the crosshair.</summary>
    public float[] Rotation_deg { get; set; } = System.Array.Empty<float>();

    /// <summary>Barrel tip relative to the marker root: [right, up, forward] (m).</summary>
    public float[] MuzzleTip_m { get; set; } = System.Array.Empty<float>();

    /// <summary>How it moves in your hands (<see cref="Player.MarkerMotion"/>), and how a refill goes.</summary>
    public ViewModelMotionDef Motion { get; set; } = new();

    public ViewModelRefillDef Refill { get; set; } = new();

    /// <summary>Your arms: a model with a "trigger" and a "support" arm, each closed round what it holds.</summary>
    public string Arms { get; set; } = "";

    /// <summary>Which way each hand runs from its wrist: [right, up, forward].</summary>
    public float[] TriggerAlong { get; set; } = System.Array.Empty<float>();

    public float[] SupportAlong { get; set; } = System.Array.Empty<float>();

    /// <summary>The colours of the coded gloves and sleeves, for when the arms' art is missing.</summary>
    public string GloveColor { get; set; } = "";

    public string SleeveColor { get; set; } = "";

    public void Validate(Validator v)
    {
        foreach ((string name, string color) in new[] { (nameof(GloveColor), GloveColor), (nameof(SleeveColor), SleeveColor) })
        {
            if (!Godot.Color.HtmlIsValid(color))
            {
                v.Error(name, $"'{color}' is not a valid colour");
            }
        }

        v.InRange(nameof(Fov_deg), Fov_deg, 20, 120);
        v.Vector(nameof(Offset_m), Offset_m);
        v.Vector(nameof(Rotation_deg), Rotation_deg);
        v.Vector(nameof(MuzzleTip_m), MuzzleTip_m);
        v.Vector(nameof(TriggerAlong), TriggerAlong);
        v.Vector(nameof(SupportAlong), SupportAlong);
        Motion.Validate(v.Scope(nameof(Motion)));
        Refill.Validate(v.Scope(nameof(Refill)));
    }
}

/// <summary>How your marker moves in your hands in first person; <see cref="Player.MarkerMotion.Rules"/> says what each does.</summary>
public sealed class ViewModelMotionDef : IValidatable
{
    public float Trail_s { get; set; }

    public float TrailMost_deg { get; set; }

    public float TrailSettle_s { get; set; }

    public float TrailShift_mpdeg { get; set; }

    public float Step_m { get; set; }

    public float StepFull_mps { get; set; }

    public float BobSide_m { get; set; }

    public float BobUp_m { get; set; }

    public float BobRoll_deg { get; set; }

    public float Float_mpmps { get; set; }

    public float FloatMost_m { get; set; }

    public float Dip_m { get; set; }

    public float DipFull_mps { get; set; }

    public float Settle_s { get; set; }

    public float KickBack_m { get; set; }

    public float KickUp_deg { get; set; }

    public float KickRoll_deg { get; set; }

    public float KickRecover_s { get; set; }

    public Player.MarkerMotion.Rules Rules => new(Trail_s, TrailMost_deg, TrailSettle_s, TrailShift_mpdeg, Step_m, StepFull_mps, BobSide_m, BobUp_m,
        BobRoll_deg, Float_mpmps, FloatMost_m, Dip_m, DipFull_mps, Settle_s, KickBack_m, KickUp_deg, KickRoll_deg, KickRecover_s);

    public void Validate(Validator v)
    {
        // Small on purpose: it's a marker held in both hands, and it mustn't draw the eye off the crosshair.
        v.InRange(nameof(Trail_s), Trail_s, 0, 0.2);
        v.InRange(nameof(TrailMost_deg), TrailMost_deg, 0, 10);
        v.InRange(nameof(TrailSettle_s), TrailSettle_s, 0.01, 1);
        v.InRange(nameof(TrailShift_mpdeg), TrailShift_mpdeg, 0, 0.02);
        v.InRange(nameof(Step_m), Step_m, 0.2, 5);
        v.InRange(nameof(StepFull_mps), StepFull_mps, 0.5, 20);
        v.InRange(nameof(BobSide_m), BobSide_m, 0, 0.05);
        v.InRange(nameof(BobUp_m), BobUp_m, 0, 0.05);
        v.InRange(nameof(BobRoll_deg), BobRoll_deg, 0, 10);
        v.InRange(nameof(Float_mpmps), Float_mpmps, 0, 0.05);
        v.InRange(nameof(FloatMost_m), FloatMost_m, 0, 0.1);
        v.InRange(nameof(Dip_m), Dip_m, 0, 0.15);
        v.InRange(nameof(DipFull_mps), DipFull_mps, 0.5, 20);
        v.InRange(nameof(Settle_s), Settle_s, 0.01, 1);
        v.InRange(nameof(KickBack_m), KickBack_m, 0, 0.2);
        v.InRange(nameof(KickUp_deg), KickUp_deg, 0, 10);
        v.InRange(nameof(KickRoll_deg), KickRoll_deg, 0, 10);
        v.InRange(nameof(KickRecover_s), KickRecover_s, 0.01, 2);
    }
}

/// <summary>A refill in first person: the marker comes down and rolls the loader towards you, and your support hand fetches a pod and tips it in.</summary>
public sealed class ViewModelRefillDef : IValidatable
{
    /// <summary>How far the marker is turned [nose up, nose left, rolled left] (deg) and moved [right, up, forward] (m) meanwhile.</summary>
    public float[] Cant_deg { get; set; } = System.Array.Empty<float>();

    public float[] Shift_m { get; set; } = System.Array.Empty<float>();

    /// <summary>Where the pod's mouth is as it pours (on the marker's model, as imported), and which way the pod points [right, up, forward].</summary>
    public float[] Mouth_m { get; set; } = System.Array.Empty<float>();

    public float[] Pour { get; set; } = System.Array.Empty<float>();

    /// <summary>Which way the hand runs from its wrist as it pours [right, up, forward].</summary>
    public float[] Along { get; set; } = System.Array.Empty<float>();

    /// <summary>How far the pod's mouth is past the middle of the hand (m).</summary>
    public float PodAbove_m { get; set; }

    /// <summary>Where the hand goes for a pod, from the foregrip and from the loader alike [right, up, forward] (m), turning this far on the way (deg).</summary>
    public float[] Away_m { get; set; } = System.Array.Empty<float>();

    public float AwayTurn_deg { get; set; }

    /// <summary>Of the whole refill (0-1): the hand's out of view by <see cref="Gone"/>, pouring from <see cref="Pouring"/> to <see cref="Poured"/>.</summary>
    public float Gone { get; set; }

    public float Pouring { get; set; }

    public float Poured { get; set; }

    /// <summary>How far the pod's shaken as it pours (m).</summary>
    public float Shake_m { get; set; }

    public void Validate(Validator v)
    {
        v.Vector(nameof(Cant_deg), Cant_deg);
        v.Vector(nameof(Shift_m), Shift_m);
        v.Vector(nameof(Mouth_m), Mouth_m);
        v.Vector(nameof(Pour), Pour);
        v.Vector(nameof(Along), Along);
        v.Vector(nameof(Away_m), Away_m);
        v.InRange(nameof(AwayTurn_deg), AwayTurn_deg, -90, 90);
        v.InRange(nameof(PodAbove_m), PodAbove_m, 0, 0.3);
        v.InRange(nameof(Gone), Gone, 0.02, 0.3);
        v.InRange(nameof(Pouring), Pouring, Gone + 0.02, 0.6);
        v.InRange(nameof(Poured), Poured, Pouring + 0.02, 0.98 - Gone);
        v.InRange(nameof(Shake_m), Shake_m, 0, 0.05);
    }
}

public sealed class LookDef : IValidatable
{
    public float MouseSensitivity_degPerCount { get; set; }

    public float SensitivityStep { get; set; }

    public float StickSpeed_degps { get; set; }

    public float StickExponent { get; set; }

    public bool InvertY { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(MouseSensitivity_degPerCount), MouseSensitivity_degPerCount, 0.001, 2);
        v.InRange(nameof(SensitivityStep), SensitivityStep, 0.0005, 0.5);
        v.InRange(nameof(StickSpeed_degps), StickSpeed_degps, 10, 2000);
        v.InRange(nameof(StickExponent), StickExponent, 0.5, 5);
    }
}

/// <summary>
/// The third-person view (Phase 7, <see cref="Pb.Game.Player.PlayerController"/>): where the camera sits from your eyes
/// on foot, aiming and in a vehicle, how it's kept out of the level, and when the shot's own mark shows.
/// </summary>
public sealed class ThirdPersonDef : IValidatable
{
    public float Back_m { get; set; }

    public float Side_m { get; set; }

    public float Up_m { get; set; }

    public float AimBack_m { get; set; }

    public float AimSide_m { get; set; }

    public float AimUp_m { get; set; }

    public float VehicleBack_m { get; set; }

    public float VehicleUp_m { get; set; }

    public float VehicleAimBack_m { get; set; }

    public float VehicleLook_deg { get; set; }

    public float Blend_s { get; set; }

    public float Radius_m { get; set; }

    public float Release_mps { get; set; }

    public float Follow_s { get; set; }

    public float HideWithin_m { get; set; }

    public float AimMost_deg { get; set; }

    public float BlockedBeyond_m { get; set; }

    public float BlockedWithin_m { get; set; }

    public string BlockedColor { get; set; } = "";

    public void Validate(Validator v)
    {
        v.InRange(nameof(Back_m), Back_m, 0.5, 10);
        v.InRange(nameof(Side_m), Side_m, 0, 2);
        v.InRange(nameof(Up_m), Up_m, -0.5, 2);
        v.InRange(nameof(AimBack_m), AimBack_m, 0.3, Back_m);
        v.InRange(nameof(AimSide_m), AimSide_m, 0, 2);
        v.InRange(nameof(AimUp_m), AimUp_m, -0.5, 2);
        v.InRange(nameof(VehicleBack_m), VehicleBack_m, 1, 20);
        v.InRange(nameof(VehicleUp_m), VehicleUp_m, 0, 6);
        v.InRange(nameof(VehicleAimBack_m), VehicleAimBack_m, 1, VehicleBack_m);
        v.InRange(nameof(VehicleLook_deg), VehicleLook_deg, -60, 30);
        v.InRange(nameof(Blend_s), Blend_s, 0, 2);
        v.InRange(nameof(Radius_m), Radius_m, 0.02, 0.6);
        v.InRange(nameof(Release_mps), Release_mps, 0.2, 60);
        v.InRange(nameof(Follow_s), Follow_s, 0, 0.5);
        v.InRange(nameof(HideWithin_m), HideWithin_m, 0, 2);
        v.InRange(nameof(AimMost_deg), AimMost_deg, 5, 89);
        v.InRange(nameof(BlockedBeyond_m), BlockedBeyond_m, 0.05, 5);
        v.InRange(nameof(BlockedWithin_m), BlockedWithin_m, 0.5, 150);
        if (!Godot.Color.HtmlIsValid(BlockedColor))
        {
            v.Error(nameof(BlockedColor), $"'{BlockedColor}' is not a valid colour");
        }
    }
}

/// <summary>
/// The touch screen's controls (Phase 6): sizes and places in millimetres on the screen, inside its safe area
/// (<see cref="Pb.Game.Ui.TouchControls"/>), and how much bigger the interface is drawn on a phone. Since Phase 7 the
/// buttons come in layouts (<see cref="TouchLayoutDef"/>): Minimal, a phone's first, and Classic, Phase 6's.
/// </summary>
public sealed class TouchDef : IValidatable
{
    /// <summary>The ids a button can have, and what each does.</summary>
    public static readonly string[] ButtonIds = { "fire", "aim", "jump", "crouch", "reload", "use", "throttle", "brake", "handbrake", "mode" };

    public static readonly string[] TopIds = { "pause", "scores", "chat", "more", "view", "mode" };

    /// <summary>What the cluster MORE opens can hold.</summary>
    public static readonly string[] MoreIds = { "scores", "chat", "crouch", "reload", "view", "swap", "mode" };

    public float UiUnit_mm { get; set; }

    public float MinUiHeight { get; set; }

    public TouchStickDef Stick { get; set; } = new();

    public float LookSpeed_degPerCm { get; set; }

    public float[] LookSpeedRange_degPerCm { get; set; } = System.Array.Empty<float>();

    public float MaxStep_deg { get; set; }

    public TouchAimDef Aim { get; set; } = new();

    public TouchTapFireDef TapFire { get; set; } = new();

    public TouchAutoFireDef AutoFire { get; set; } = new();

    public TouchHoldFireDef HoldFire { get; set; } = new();

    public TouchAimHelpDef AimHelp { get; set; } = new();

    public TouchHapticsDef Haptics { get; set; } = new();

    /// <summary>A layout's hint (how its gestures work) is shown as a round starts, for this many of your first rounds, this long.</summary>
    public int HintRounds { get; set; }

    public float Hint_s { get; set; }

    /// <summary>The layout a new player starts on (one of <see cref="Layouts"/>' ids).</summary>
    public string Layout { get; set; } = "";

    public TouchLayoutDef[] Layouts { get; set; } = System.Array.Empty<TouchLayoutDef>();

    public float ButtonScale { get; set; }

    public float[] ButtonScaleRange { get; set; } = System.Array.Empty<float>();

    public float Opacity { get; set; }

    public float[] OpacityRange { get; set; } = System.Array.Empty<float>();

    /// <summary>The layout called <paramref name="id"/>, or the one a new player starts on (asked every frame: no garbage).</summary>
    public TouchLayoutDef LayoutOf(string? id)
    {
        TouchLayoutDef? first = null;
        foreach (TouchLayoutDef layout in Layouts)
        {
            if (layout.Id == id)
            {
                return layout;
            }

            if (layout.Id == Layout)
            {
                first = layout;
            }
        }

        return first ?? Layouts[0];
    }

    public void Validate(Validator v)
    {
        v.InRange(nameof(UiUnit_mm), UiUnit_mm, 0.03, 0.5);
        v.InRange(nameof(MinUiHeight), MinUiHeight, 240, 1080);
        Stick.Validate(v.Scope(nameof(Stick)));
        Range(v, nameof(LookSpeedRange_degPerCm), LookSpeedRange_degPerCm, 0.5, 400, LookSpeed_degPerCm, nameof(LookSpeed_degPerCm));
        v.InRange(nameof(MaxStep_deg), MaxStep_deg, 1, 180);
        Aim.Validate(v.Scope(nameof(Aim)));
        TapFire.Validate(v.Scope(nameof(TapFire)));
        AutoFire.Validate(v.Scope(nameof(AutoFire)));
        HoldFire.Validate(v.Scope(nameof(HoldFire)));
        AimHelp.Validate(v.Scope(nameof(AimHelp)));
        Haptics.Validate(v.Scope(nameof(Haptics)));
        v.InRange(nameof(HintRounds), HintRounds, 0, 100);
        v.InRange(nameof(Hint_s), Hint_s, 1, 60);
        for (int i = 0; i < Layouts.Length; i++)
        {
            Layouts[i].Validate(v.Item(nameof(Layouts), i));
        }

        if (Layouts.Select(l => l.Id).Distinct().Count() != Layouts.Length)
        {
            v.Error(nameof(Layouts), "each layout needs an id of its own");
        }

        if (Layouts.All(l => l.Id != Layout))
        {
            v.Error(nameof(Layout), $"'{Layout}' isn't one of the layouts ({string.Join(", ", Layouts.Select(l => l.Id))})");
        }

        Range(v, nameof(ButtonScaleRange), ButtonScaleRange, 0.3, 3, ButtonScale, nameof(ButtonScale));
        Range(v, nameof(OpacityRange), OpacityRange, 0.05, 1, Opacity, nameof(Opacity));
    }

    /// <summary>A [min, max] within the limits, with its default inside it.</summary>
    private static void Range(Validator v, string property, float[] range, double min, double max, float value, string valueProperty)
    {
        if (range.Length != 2 || range[0] < min || range[1] > max || range[0] >= range[1])
        {
            v.Error(property, $"needs [min, max] with {min} <= min < max <= {max}");
        }
        else if (value < range[0] || value > range[1])
        {
            v.Error(valueProperty, $"needs to be inside {property} [{range[0]}, {range[1]}]");
        }
    }
}

/// <summary>
/// One way of laying the touch controls out (Phase 7; Settings, Controls picks one). <b>Minimal</b> keeps the round
/// mostly the game: the stick shows only under your thumb, FIRE, AIM and JUMP are all that's always up, the rest shows
/// when it's wanted (USE with something in reach, RELOAD once the loader's low) or sits behind MORE, the buttons are
/// smaller and fade while they're left alone, and the HUD is drawn small along the top. <b>Classic</b> is Phase 6's.
/// </summary>
public sealed class TouchLayoutDef : IValidatable
{
    public string Id { get; set; } = "";

    /// <summary>As Settings names it.</summary>
    public string Name { get; set; } = "";

    /// <summary>What a new player is told as their first rounds start: the gestures no button spells out ("": nothing).</summary>
    public string Hint { get; set; } = "";

    /// <summary>Whether a faint ring shows where the stick waits (else it shows only under your thumb).</summary>
    public bool StickRing { get; set; }

    /// <summary>At the wheel the stick is the pedals too (forward to go, back to brake and reverse), so no GAS or BRAKE.</summary>
    public bool StickDrives { get; set; }

    /// <summary>The buttons are drawn at this share of the settings' opacity.</summary>
    public float OpacityScale { get; set; }

    public TouchFadeDef Fade { get; set; } = new();

    /// <summary>RELOAD shows only while the loader's low (hud.lowPaint) and a pod has paint; a tap on the ammo readout refills any time.</summary>
    public bool ReloadWhenLow { get; set; }

    /// <summary>The HUD drawn small: the gear readout a strip beside the top row, a thinner top bar, shorter prompts.</summary>
    public bool CompactHud { get; set; }

    /// <summary>
    /// A finger put on JUMP and drawn down this far crouches you (up, or a tap, stands you again; a tap standing jumps,
    /// as the finger lifts). 0: JUMP jumps at the touch and there's no swipe.
    /// </summary>
    public float CrouchSwipe_mm { get; set; }

    public TouchButtonDef[] Buttons { get; set; } = System.Array.Empty<TouchButtonDef>();

    public TouchButtonDef[] Driving { get; set; } = System.Array.Empty<TouchButtonDef>();

    public TouchButtonDef[] Top { get; set; } = System.Array.Empty<TouchButtonDef>();

    /// <summary>What MORE (in the top row) opens, placed from the top left like the top row; it closes after <see cref="MoreClose_s"/> left alone.</summary>
    public TouchButtonDef[] More { get; set; } = System.Array.Empty<TouchButtonDef>();

    public float MoreClose_s { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(Name), Name);
        v.InRange(nameof(OpacityScale), OpacityScale, 0.2, 1);
        Fade.Validate(v.Scope(nameof(Fade)));
        v.InRange(nameof(CrouchSwipe_mm), CrouchSwipe_mm, 0, 20);
        v.InRange(nameof(MoreClose_s), MoreClose_s, 0.5, 60);
        bool crouchElsewhere = CrouchSwipe_mm > 0f || More.Any(b => b.Id == "crouch");
        Group(v, nameof(Buttons), Buttons, TouchDef.ButtonIds, crouchElsewhere ? new[] { "fire", "aim", "jump", "reload", "use" } : new[] { "fire", "aim", "jump", "crouch", "reload", "use" });
        Group(v, nameof(Driving), Driving, TouchDef.ButtonIds, StickDrives ? new[] { "handbrake", "fire", "use" } : new[] { "throttle", "brake", "handbrake", "fire", "use" });
        Group(v, nameof(Top), Top, TouchDef.TopIds, More.Length > 0 ? new[] { "pause", "more" } : new[] { "pause" });
        Group(v, nameof(More), More, TouchDef.MoreIds);
        foreach (string id in new[] { "scores", "chat" })
        {
            if (Top.Count(b => b.Id == id) + More.Count(b => b.Id == id) != 1)
            {
                v.Error(nameof(Top), $"needs one button '{id}', here or behind MORE");
            }
        }

        if (More.Length == 0 && Top.Any(b => b.Id == "more"))
        {
            v.Error(nameof(More), "MORE is in the top row, with nothing for it to open");
        }

        // The view's button (first or third person, Phase 7): somewhere, once.
        if (Top.Count(b => b.Id == "view") + More.Count(b => b.Id == "view") != 1)
        {
            v.Error(nameof(Top), "needs one button 'view', here or behind MORE");
        }

        // The fire mode's button (semi or ramping, as B does on a computer): somewhere on foot, once.
        if (Buttons.Count(b => b.Id == "mode") + Top.Count(b => b.Id == "mode") + More.Count(b => b.Id == "mode") != 1)
        {
            v.Error(nameof(Buttons), "needs one button 'mode': among the buttons on foot, in the top row or behind MORE");
        }

        if (Driving.Any(b => b.Id == "mode"))
        {
            v.Error(nameof(Driving), "'mode' isn't a button for the wheel (the top row or MORE has it there too)");
        }
    }

    /// <summary>Each button valid, with an id from <paramref name="ids"/>, at most once each, and the ones needed all there.</summary>
    private static void Group(Validator v, string property, TouchButtonDef[] buttons, string[] ids, params string[] needed)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].Validate(v.Item(property, i));
            if (!ids.Contains(buttons[i].Id))
            {
                v.Item(property, i).Error(nameof(TouchButtonDef.Id), $"'{buttons[i].Id}' isn't one of {string.Join(", ", ids)}");
            }
            else if (buttons.Count(b => b.Id == buttons[i].Id) != 1)
            {
                v.Item(property, i).Error(nameof(TouchButtonDef.Id), $"'{buttons[i].Id}' is there more than once");
            }
        }

        foreach (string id in needed)
        {
            if (buttons.All(b => b.Id != id))
            {
                v.Error(property, $"needs a button '{id}'");
            }
        }
    }
}

/// <summary>How a layout's buttons fade while they're left alone: after <see cref="After_s"/> untouched, over <see cref="Over_s"/>, to <see cref="To"/> of their opacity.</summary>
public sealed class TouchFadeDef : IValidatable
{
    public float After_s { get; set; }

    public float Over_s { get; set; }

    /// <summary>1: they don't fade.</summary>
    public float To { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(After_s), After_s, 0, 120);
        v.InRange(nameof(Over_s), Over_s, 0, 30);
        v.InRange(nameof(To), To, 0.1, 1);
    }
}

/// <summary>Tap to fire (Settings, off at first): a finger put down on the looking side and lifted this soon, having moved this little, fires a ball.</summary>
public sealed class TouchTapFireDef : IValidatable
{
    public float Within_s { get; set; }

    public float Slop_mm { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Within_s), Within_s, 0.05, 1);
        v.InRange(nameof(Slop_mm), Slop_mm, 0.2, 10);
    }
}

/// <summary>
/// Auto-fire (Settings, off at first): while the crosshair's on an opponent you can see within <see cref="Range_m"/>, the
/// trigger's pulled for you <see cref="Pulls_hz"/> times a second. The pulls are commands like a finger's: the marker's
/// rate cap, its loader and its air rule them as ever.
/// </summary>
public sealed class TouchAutoFireDef : IValidatable
{
    public float Range_m { get; set; }

    public float Pulls_hz { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Range_m), Range_m, 2, 150);
        v.InRange(nameof(Pulls_hz), Pulls_hz, 1, 30);
    }
}

/// <summary>
/// Holding FIRE by touch (Phase 7; Settings, Controls, on at first): the trigger pulled <see cref="Pulls_hz"/> times a
/// second for as long as the button's held. Pulls like a finger's, so the marker's own rules hold.
/// </summary>
public sealed class TouchHoldFireDef : IValidatable
{
    public float Pulls_hz { get; set; }

    public void Validate(Validator v) => v.InRange(nameof(Pulls_hz), Pulls_hz, 1, 30);
}

/// <summary>
/// Aim help by touch (Phase 7; Settings, Controls, on at first): while the crosshair's on an opponent in sight, or within
/// <see cref="Radius_m"/> of one, out to <see cref="Range_m"/>, a drag turns the look at <see cref="LookScale"/> of its
/// speed. It slows your own drag and nothing more: no pull toward the target, nothing done to the ball.
/// </summary>
public sealed class TouchAimHelpDef : IValidatable
{
    public float Radius_m { get; set; }

    public float Range_m { get; set; }

    public float LookScale { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Radius_m), Radius_m, 0, 2);
        v.InRange(nameof(Range_m), Range_m, 2, 150);
        v.InRange(nameof(LookScale), LookScale, 0.1, 1);
    }
}

/// <summary>
/// A phone's vibration (Phase 7; Settings, Controls, on at first): a buzz when a ball puts you out (<see cref="Hit"/>)
/// and a shorter, lighter one when yours puts someone out (<see cref="Landed"/>). See <see cref="Haptics"/>.
/// </summary>
public sealed class TouchHapticsDef : IValidatable
{
    public TouchBuzzDef Hit { get; set; } = new();

    public TouchBuzzDef Landed { get; set; } = new();

    public void Validate(Validator v)
    {
        Hit.Validate(v.Scope(nameof(Hit)));
        Landed.Validate(v.Scope(nameof(Landed)));
    }
}

/// <summary>One buzz: how long (0: none) and how strong (0 … 1 of what the phone can do).</summary>
public sealed class TouchBuzzDef : IValidatable
{
    public int Length_ms { get; set; }

    public float Strength { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Length_ms), Length_ms, 0, 1000);
        v.InRange(nameof(Strength), Strength, 0, 1);
    }
}

public sealed class TouchStickDef : IValidatable
{
    public float Zone { get; set; }

    public float Radius_mm { get; set; }

    public float Deadzone { get; set; }

    public float SprintBeyond { get; set; }

    public float[] RestAt_mm { get; set; } = System.Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Zone), Zone, 0.2, 0.7);
        v.InRange(nameof(Radius_mm), Radius_mm, 4, 30);
        v.InRange(nameof(Deadzone), Deadzone, 0, 0.5);
        v.InRange(nameof(SprintBeyond), SprintBeyond, 1.05, 3);
        if (RestAt_mm.Length != 2 || RestAt_mm.Any(x => x < 0 || x > 120))
        {
            v.Error(nameof(RestAt_mm), "needs [x, y] in mm from the bottom left, each 0 to 120");
        }
    }
}

public sealed class TouchAimDef : IValidatable
{
    public float FovScale { get; set; }

    public float LookScale { get; set; }

    public float Ease_s { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(FovScale), FovScale, 0.3, 1);
        v.InRange(nameof(LookScale), LookScale, 0.1, 1);
        v.InRange(nameof(Ease_s), Ease_s, 0, 1);
    }
}

public sealed class TouchButtonDef : IValidatable
{
    public string Id { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>From the corner (bottom right for the buttons, top left for the top row) to the middle, in mm: x in, y in.</summary>
    public float[] At_mm { get; set; } = System.Array.Empty<float>();

    public float Size_mm { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(Label), Label);
        if (At_mm.Length != 2 || At_mm.Any(x => x < 0 || x > 150))
        {
            v.Error(nameof(At_mm), "needs [x, y] in mm from its corner, each 0 to 150");
        }

        v.InRange(nameof(Size_mm), Size_mm, 4, 30);
    }
}

public sealed class CrosshairDef : IValidatable
{
    public bool Enabled { get; set; }

    public float Size_px { get; set; }

    public float Gap_px { get; set; }

    public float Thickness_px { get; set; }

    public string Color { get; set; } = "";

    public void Validate(Validator v)
    {
        v.InRange(nameof(Size_px), Size_px, 1, 100);
        v.InRange(nameof(Gap_px), Gap_px, 0, 100);
        v.InRange(nameof(Thickness_px), Thickness_px, 0.5, 20);
        if (!Godot.Color.HtmlIsValid(Color))
        {
            v.Error(nameof(Color), $"'{Color}' is not a valid colour");
        }
    }
}

public sealed class ArcPreviewDef : IValidatable
{
    public bool EnabledOnStart { get; set; }

    public float MaxTime_s { get; set; }

    public float[] Probes_m { get; set; } = System.Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(MaxTime_s), MaxTime_s, 0.1, 20);
        if (Probes_m.Length > 8)
        {
            v.Error(nameof(Probes_m), "at most 8 probe distances");
        }
    }
}

public sealed class AudioDef : IValidatable
{
    /// <summary>The sound families a surface can sound like (under a ball and under foot).</summary>
    public static readonly string[] Families = { "stone", "metal", "wood", "glass", "ground", "gravel", "grass", "tarp", "inflatable", "rubber", "player" };

    /// <summary>How many pooled 3D players play world sounds.</summary>
    public int Voices { get; set; }

    public int MaxSoundsPerFrame { get; set; }

    /// <summary>How many variations of each one-shot effect are synthesised.</summary>
    public int Variations { get; set; }

    /// <summary>A round cue (the start cue, the horn, a whistle) asked for before the sounds were ready plays once they are, up to this late; later than that it's dropped (and counted).</summary>
    public float LateRoundCue_s { get; set; } = 3f;

    public float Volume_db { get; set; }

    /// <summary>Shot pitch scale at an empty and a full tank (the sound tracks tank pressure).</summary>
    public float ShotPitchEmpty { get; set; }

    public float ShotPitchFull { get; set; }

    public float MaxDistance_m { get; set; }

    /// <summary>A sound is at full volume this close; beyond, it falls off with distance.</summary>
    public float UnitSize_m { get; set; }

    public FilterDef AirAbsorption { get; set; } = new();

    public OcclusionDef Occlusion { get; set; } = new();

    public BusVolumesDef Buses { get; set; } = new();

    public MixDef Mix { get; set; } = new();

    /// <summary>A footstep heard out to this radius plays at the mix's footstep level; 20 dB more for each tenfold.</summary>
    public float StepReferenceRadius_m { get; set; }

    /// <summary>What each surface (break_model.jsonc) sounds like: one of <see cref="Families"/>.</summary>
    public Dictionary<string, string> Surfaces { get; set; } = new();

    public ReverbDef Reverb { get; set; } = new();

    public AmbienceDef Ambience { get; set; } = new();

    /// <summary>The voices bots speak in, by character model.</summary>
    public CastVoiceDef[] Cast { get; set; } = System.Array.Empty<CastVoiceDef>();

    public VehicleSoundDef Vehicles { get; set; } = new();

    public string RefereeVoice { get; set; } = "";

    /// <summary>A callout is at full volume this close.</summary>
    public float CalloutUnitSize_m { get; set; }

    /// <summary>How far a callout carries.</summary>
    public float CalloutRange_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Voices), Voices, 1, 128);
        v.InRange(nameof(MaxSoundsPerFrame), MaxSoundsPerFrame, 1, 128);
        v.InRange(nameof(Variations), Variations, 1, 16);
        v.InRange(nameof(LateRoundCue_s), LateRoundCue_s, 0, 30);
        v.InRange(nameof(Volume_db), Volume_db, -60, 12);
        v.InRange(nameof(ShotPitchEmpty), ShotPitchEmpty, 0.25, 4);
        v.InRange(nameof(ShotPitchFull), ShotPitchFull, 0.25, 4);
        v.InRange(nameof(MaxDistance_m), MaxDistance_m, 1, 1000);
        v.InRange(nameof(UnitSize_m), UnitSize_m, 0.1, 100);
        AirAbsorption.Validate(v.Scope(nameof(AirAbsorption)));
        Occlusion.Validate(v.Scope(nameof(Occlusion)));
        Buses.Validate(v.Scope(nameof(Buses)));
        Mix.Validate(v.Scope(nameof(Mix)));
        v.InRange(nameof(StepReferenceRadius_m), StepReferenceRadius_m, 0.5, 100);
        foreach ((string surface, string family) in Surfaces)
        {
            if (!Families.Contains(family))
            {
                v.Error(nameof(Surfaces), $"{surface}: '{family}' is not one of {string.Join(", ", Families)}");
            }
        }

        Reverb.Validate(v.Scope(nameof(Reverb)));
        Ambience.Validate(v.Scope(nameof(Ambience)));
        Vehicles.Validate(v.Scope(nameof(Vehicles)));
        for (int i = 0; i < Cast.Length; i++)
        {
            Cast[i].Validate(v.Item(nameof(Cast), i));
        }

        if (Cast.Select(c => c.Id).Append(RefereeVoice).Distinct().Count() != Cast.Length + 1)
        {
            v.Error(nameof(Cast), "every voice (and the referee's) needs its own id");
        }

        VoiceId(v, nameof(RefereeVoice), RefereeVoice);
        v.InRange(nameof(CalloutUnitSize_m), CalloutUnitSize_m, 0.1, 100);
        v.InRange(nameof(CalloutRange_m), CalloutRange_m, 1, 1000);
    }

    /// <summary>A voice id names a folder under art/voices: lower-case letters, digits and underscores.</summary>
    public static void VoiceId(Validator v, string property, string id)
    {
        if (id.Length == 0 || !id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_'))
        {
            v.Error(property, $"'{id}' isn't a voice id (lower-case letters, digits and underscores)");
        }
    }
}

/// <summary>A low-pass on distant or muffled sound: above <see cref="Cutoff_hz"/>, down by up to <see cref="Db"/>.</summary>
public sealed class FilterDef : IValidatable
{
    public float Cutoff_hz { get; set; }

    public float Db { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Cutoff_hz), Cutoff_hz, 100, 20500);
        v.InRange(nameof(Db), Db, -80, 0);
    }
}

/// <summary>A wall between you and a sound: this much quieter, and duller above <see cref="Cutoff_hz"/>.</summary>
public sealed class OcclusionDef : IValidatable
{
    public float Volume_db { get; set; }

    public float Cutoff_hz { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Volume_db), Volume_db, -60, 0);
        v.InRange(nameof(Cutoff_hz), Cutoff_hz, 100, 20500);
    }
}

/// <summary>The buses' default volumes, 0..1 (the settings start from these).</summary>
public sealed class BusVolumesDef : IValidatable
{
    public float Master { get; set; }

    public float Effects { get; set; }

    public float Voices { get; set; }

    public float Ambience { get; set; }

    public float Menus { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Master), Master, 0, 1);
        v.InRange(nameof(Effects), Effects, 0, 1);
        v.InRange(nameof(Voices), Voices, 0, 1);
        v.InRange(nameof(Ambience), Ambience, 0, 1);
        v.InRange(nameof(Menus), Menus, 0, 1);
    }
}

/// <summary>How a buggy sounds (M5.7): its engine by the revs and the throttle, its tyres by the ground and how they slide.</summary>
public sealed class VehicleSoundDef : IValidatable
{
    /// <summary>The engine loop (32 firings a second) plays at its own pitch at these revs: a firing each turn.</summary>
    public float RpmAtPitch1 { get; set; }

    /// <summary>The engine's pitch never below or above these.</summary>
    public float PitchLow { get; set; }

    public float PitchHigh { get; set; }

    /// <summary>The engine louder by this at the red line than at idle (dB), and the load layer fully in at this much throttle.</summary>
    public float RevsLouder_db { get; set; }

    public float LoadFull { get; set; }

    /// <summary>The tyres' loops play at their own pitch at this speed (slower lower), and at full volume from this speed.</summary>
    public float TyrePitchSpeed_mps { get; set; }

    public float TyreFull_mps { get; set; }

    /// <summary>A tyre scrubbing over the ground faster than this starts the skid (or the scrub, on loose ground), full at the next.</summary>
    public float SkidFrom_mps { get; set; }

    public float SkidFull_mps { get; set; }

    /// <summary>A knock this hard (m/s into it) is heard, full at the next.</summary>
    public float KnockFrom_mps { get; set; }

    public float KnockFull_mps { get; set; }

    /// <summary>How each surface (break_model.jsonc) sounds under a tyre: gravel, grass, mud or hard; others are hard.</summary>
    public Dictionary<string, string> Tyres { get; set; } = new();

    public void Validate(Validator v)
    {
        v.InRange(nameof(RpmAtPitch1), RpmAtPitch1, 100, 20000);
        v.InRange(nameof(PitchLow), PitchLow, 0.05, 4);
        v.InRange(nameof(PitchHigh), PitchHigh, PitchLow, 4);
        v.InRange(nameof(RevsLouder_db), RevsLouder_db, 0, 30);
        v.InRange(nameof(LoadFull), LoadFull, 0.05, 1);
        v.InRange(nameof(TyrePitchSpeed_mps), TyrePitchSpeed_mps, 0.5, 50);
        v.InRange(nameof(TyreFull_mps), TyreFull_mps, 0.5, 50);
        v.InRange(nameof(SkidFrom_mps), SkidFrom_mps, 0, 20);
        v.InRange(nameof(SkidFull_mps), SkidFull_mps, SkidFrom_mps + 0.1, 40);
        v.InRange(nameof(KnockFrom_mps), KnockFrom_mps, 0, 20);
        v.InRange(nameof(KnockFull_mps), KnockFull_mps, KnockFrom_mps + 0.1, 40);
        foreach ((string surface, string sound) in Tyres)
        {
            if (sound is not ("gravel" or "grass" or "mud" or "hard"))
            {
                v.Error(nameof(Tyres), $"{surface}: '{sound}' is not gravel, grass, mud or hard");
            }
        }
    }
}

/// <summary>How loud each kind of sound plays (dB, added to the audio's volume).</summary>
public sealed class MixDef : IValidatable
{
    public float Shot { get; set; }

    public float RemoteShot { get; set; }

    public float Loader { get; set; }

    public float Gear { get; set; }

    public float Break { get; set; }

    public float Bounce { get; set; }

    public float Footstep { get; set; }

    public float OwnFootstep { get; set; }

    public float Slide { get; set; }

    public float Land { get; set; }

    public float Door { get; set; }

    public float Engine { get; set; }

    /// <summary>A buggy's engine under load (mixed in over its engine as the throttle opens), its tyres rolling, skidding and scrubbing, and its body knocking.</summary>
    public float EngineLoad { get; set; }

    public float Tyres { get; set; }

    public float Skid { get; set; }

    public float Knock { get; set; }

    public float Pickup { get; set; }

    public float HitTaken { get; set; }

    public float HitMarker { get; set; }

    /// <summary>Your ball put someone out.</summary>
    public float HitConfirm { get; set; }

    /// <summary>Your ball bounced off someone (it doesn't count).</summary>
    public float HitBounce { get; set; }

    /// <summary>Your ball put a teammate out.</summary>
    public float HitTeammate { get; set; }

    /// <summary>A ball bounced off you.</summary>
    public float BounceOffYou { get; set; }

    /// <summary>Your ears ringing after you're hit.</summary>
    public float EarRing { get; set; }

    /// <summary>A ball whizzing past your head, at the nearest it can come.</summary>
    public float Whizz { get; set; }

    /// <summary>Your loader's balls rattling as you run, jump and land.</summary>
    public float LoaderRattle { get; set; }

    /// <summary>Your loader's motor spinning with nothing in it (firing on an empty loader).</summary>
    public float LoaderEmpty { get; set; }

    public float Objective { get; set; }

    public float CaseBeep { get; set; }

    public float Horn { get; set; }

    public float Whistle { get; set; }

    /// <summary>The soft cue the round starts on (hud.refereePacing "startCue": "soft").</summary>
    public float RoundStart { get; set; }

    public float Callout { get; set; }

    public float Referee { get; set; }

    public float Menu { get; set; }

    public void Validate(Validator v)
    {
        foreach (System.Reflection.PropertyInfo p in typeof(MixDef).GetProperties())
        {
            v.InRange(p.Name, (float)p.GetValue(this)!, -60, 12);
        }
    }
}

/// <summary>Reverb by where you are (Godot's reverb): outdoors, and indoors from a small room to a large hall.</summary>
public sealed class ReverbDef : IValidatable
{
    public float Blend_s { get; set; }

    public ReverbSettingDef Outdoor { get; set; } = new();

    public float SmallRoom_m3 { get; set; }

    public ReverbSettingDef Small { get; set; } = new();

    public float LargeRoom_m3 { get; set; }

    public ReverbSettingDef Large { get; set; } = new();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Blend_s), Blend_s, 0.01, 10);
        Outdoor.Validate(v.Scope(nameof(Outdoor)));
        v.InRange(nameof(SmallRoom_m3), SmallRoom_m3, 1, 1e6);
        Small.Validate(v.Scope(nameof(Small)));
        v.InRange(nameof(LargeRoom_m3), LargeRoom_m3, SmallRoom_m3 + 1, 1e7);
        Large.Validate(v.Scope(nameof(Large)));
    }
}

public sealed class ReverbSettingDef : IValidatable
{
    public float RoomSize { get; set; }

    public float Damping { get; set; }

    public float Wet { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(RoomSize), RoomSize, 0, 1);
        v.InRange(nameof(Damping), Damping, 0, 1);
        v.InRange(nameof(Wet), Wet, 0, 1);
    }
}

/// <summary>The sound of the place: wind, traffic, each indoor area's tone, crows and trains (game/audio/Ambience.cs).</summary>
public sealed class AmbienceDef : IValidatable
{
    /// <summary>The tones an area can have (levels' areas "tone"), by name, and how loud each plays (dB).</summary>
    public static readonly string[] ToneNames = { "room", "hall", "drip", "pigeons", "draught", "cold", "hum" };

    public float WindLull_db { get; set; }

    public float WindGust_db { get; set; }

    public float WindIndoor_db { get; set; }

    public float IndoorCutoff_hz { get; set; }

    public float Traffic_db { get; set; }

    public Dictionary<string, float> Tones { get; set; } = new();

    public float HallFrom_m3 { get; set; }

    public float Fade_s { get; set; }

    public float[] CrowEvery_s { get; set; } = System.Array.Empty<float>();

    public float Crow_db { get; set; }

    public float[] TrainEvery_s { get; set; } = System.Array.Empty<float>();

    public float TrainDistance_m { get; set; }

    public float Train_db { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(WindLull_db), WindLull_db, -80, 12);
        v.InRange(nameof(WindGust_db), WindGust_db, WindLull_db, 12);
        v.InRange(nameof(WindIndoor_db), WindIndoor_db, -80, 0);
        v.InRange(nameof(IndoorCutoff_hz), IndoorCutoff_hz, 100, 20500);
        v.InRange(nameof(Traffic_db), Traffic_db, -80, 12);
        foreach ((string name, float db) in Tones)
        {
            if (!ToneNames.Contains(name))
            {
                v.Error(nameof(Tones), $"'{name}' is not one of {string.Join(", ", ToneNames)}");
            }

            v.InRange($"{nameof(Tones)}.{name}", db, -80, 12);
        }

        foreach (string name in ToneNames.Where(n => !Tones.ContainsKey(n)))
        {
            v.Error(nameof(Tones), $"needs a level for '{name}'");
        }

        v.InRange(nameof(HallFrom_m3), HallFrom_m3, 1, 1e6);
        v.InRange(nameof(Fade_s), Fade_s, 0.05, 10);
        Pair(v, nameof(CrowEvery_s), CrowEvery_s);
        v.InRange(nameof(Crow_db), Crow_db, -80, 12);
        Pair(v, nameof(TrainEvery_s), TrainEvery_s);
        v.InRange(nameof(TrainDistance_m), TrainDistance_m, 10, 5000);
        v.InRange(nameof(Train_db), Train_db, -80, 12);
    }

    private static void Pair(Validator v, string property, float[] value)
    {
        if (value.Length != 2 || value[0] <= 0 || value[1] < value[0])
        {
            v.Error(property, "needs [least, most] in seconds");
        }
    }
}

/// <summary>A voice bots can speak in: for which character model (presentation.jsonc characters.models, by index).</summary>
public sealed class CastVoiceDef : IValidatable
{
    public string Id { get; set; } = "";

    public int Model { get; set; }

    public void Validate(Validator v)
    {
        AudioDef.VoiceId(v, nameof(Id), Id);
        v.InRange(nameof(Model), Model, 0, 31);
    }
}

/// <summary>Graphics quality presets (Low / Medium / High). The player's choice is saved in settings.</summary>
public sealed class GraphicsDef : IValidatable
{
    public string DefaultPreset { get; set; } = "";

    /// <summary>On a phone or tablet (Phase 6): the preset it starts on.</summary>
    public string DefaultPresetMobile { get; set; } = "";

    /// <summary>On a phone or tablet: the render scale it starts on (one of <see cref="RenderScales"/>).</summary>
    public float RenderScaleMobile { get; set; }

    /// <summary>On a phone or tablet: the frame cap it starts with (one of <see cref="GameSettings.FrameCaps"/>; 0: none).</summary>
    public int FrameCapMobile { get; set; }

    /// <summary>The automatic render scale's numbers (Phase 7; <see cref="RenderScaleGovernor"/>).</summary>
    public AutoScaleDef AutoScale { get; set; } = new();

    /// <summary>On a phone or tablet: whether the automatic render scale starts on (a computer's starts off).</summary>
    public bool AutoScaleMobile { get; set; }

    /// <summary>What <c>--mobile-bench</c> holds the mobile preset to.</summary>
    public MobileBudgetDef MobileBudget { get; set; } = new();

    /// <summary>Whether v-sync starts on (players can turn it off).</summary>
    public bool Vsync { get; set; }

    /// <summary>Render scale choices; the first is the default.</summary>
    public float[] RenderScales { get; set; } = System.Array.Empty<float>();

    public float FsrSharpness { get; set; }

    /// <summary>The corner shading of the presets that turn it on.</summary>
    public CornerShadingDef CornerShading { get; set; } = new();

    public GraphicsPresetDef[] Presets { get; set; } = System.Array.Empty<GraphicsPresetDef>();

    public GraphicsPresetDef Find(string name)
    {
        foreach (GraphicsPresetDef p in Presets)
        {
            if (p.Name == name)
            {
                return p;
            }
        }

        foreach (GraphicsPresetDef p in Presets)
        {
            if (p.Name == DefaultPreset)
            {
                return p;
            }
        }

        return Presets[0];
    }

    /// <summary>
    /// The preset with the parts the settings change on their own laid over it: shadows (off, or another preset's
    /// size and distance), ambient occlusion, glow, how thick the weeds grow, the sunbeams and the ground detail.
    /// </summary>
    public GraphicsPresetDef Effective(string name, GraphicsParts parts)
    {
        GraphicsPresetDef p = Find(name).Copy();
        if (parts.Shadows is { } shadows)
        {
            p.Shadows = shadows != "off";
            if (shadows != "off" && Presets.FirstOrDefault(other => other.Name == shadows) is { } quality)
            {
                p.ShadowSize = quality.ShadowSize;
                p.ShadowDistance_m = quality.ShadowDistance_m;
                p.ShadowFilter = quality.ShadowFilter;
            }
        }

        if (parts.AmbientOcclusion is { } ao)
        {
            p.Ssao = ao;
        }

        if (parts.Glow is { } glow)
        {
            p.Glow = glow;
        }

        if (parts.Weeds is { } weeds)
        {
            p.WeedDensity = weeds;
        }

        if (parts.Sunbeams is { } beams)
        {
            // On: as strong as the strongest preset's (the preset itself may have none).
            p.LightShafts = beams ? Math.Max(p.LightShafts, Presets.Max(other => other.LightShafts)) : 0f;
            p.Dust &= beams;
        }

        if (parts.GroundDetail is { } ground)
        {
            p.GroundDetail = ground;
        }

        return p;
    }

    public void Validate(Validator v)
    {
        if (Presets.Length == 0)
        {
            v.Error(nameof(Presets), "must list at least one preset");
        }

        if (RenderScales.Length == 0)
        {
            v.Error(nameof(RenderScales), "must list at least one scale");
        }

        foreach (float scale in RenderScales)
        {
            if (scale is < 0.25f or > 1f)
            {
                v.Error(nameof(RenderScales), $"{scale} is outside 0.25–1");
            }
        }

        v.InRange(nameof(FsrSharpness), FsrSharpness, 0, 2);

        bool found = false;
        for (int i = 0; i < Presets.Length; i++)
        {
            Presets[i].Validate(v.Item(nameof(Presets), i));
            found |= Presets[i].Name == DefaultPreset;
        }

        if (!found)
        {
            v.Error(nameof(DefaultPreset), $"no preset named '{DefaultPreset}'");
        }

        if (Presets.All(p => p.Name != DefaultPresetMobile))
        {
            v.Error(nameof(DefaultPresetMobile), $"no preset named '{DefaultPresetMobile}'");
        }

        if (!RenderScales.Contains(RenderScaleMobile))
        {
            v.Error(nameof(RenderScaleMobile), $"{RenderScaleMobile} isn't one of renderScales");
        }

        if (!GameSettings.FrameCaps.Contains(FrameCapMobile))
        {
            v.Error(nameof(FrameCapMobile), $"{FrameCapMobile} isn't one of the frame caps offered ({string.Join(", ", GameSettings.FrameCaps)})");
        }

        CornerShading.Validate(v.Scope(nameof(CornerShading)));
        MobileBudget.Validate(v.Scope(nameof(MobileBudget)));
        AutoScale.Validate(v.Scope(nameof(AutoScale)));
    }
}

/// <summary>
/// The automatic render scale (Phase 7): how slow frames must be, and for how long, before the 3D view is drawn a step
/// smaller; how long they must be fine before a step bigger is tried; and how the tries thin out when they don't hold.
/// See <see cref="RenderScaleGovernor"/>.
/// </summary>
public sealed class AutoScaleDef : IValidatable
{
    /// <summary>The smallest share of the screen's resolution it goes down to.</summary>
    public float Least { get; set; }

    public float Step { get; set; }

    /// <summary>Frames are slow over this many times the target frame length, fine at <see cref="Fine"/> times it or under.</summary>
    public float Slow { get; set; }

    public float Fine { get; set; }

    public float DropAfter_s { get; set; }

    public float RaiseAfter_s { get; set; }

    public float RaiseBackoff { get; set; }

    public float RaiseAfterMost_s { get; set; }

    public float Smooth_s { get; set; }

    /// <summary>Nothing is judged for this long after a place loads.</summary>
    public float Settle_s { get; set; }

    /// <summary>
    /// At its least, still slow, and frames less than this share shorter than they were at the player's scale: the size
    /// isn't what's slow, and the scale goes back up for <see cref="RaiseAfterMost_s"/>.
    /// </summary>
    public float Gain { get; set; }

    public RenderScaleGovernor.Rules Rules => new(Least, Step, Slow, Fine, DropAfter_s, RaiseAfter_s, RaiseBackoff, RaiseAfterMost_s, Smooth_s, Gain);

    public void Validate(Validator v)
    {
        v.InRange(nameof(Least), Least, 0.25, 1);
        v.InRange(nameof(Step), Step, 0.02, 0.5);
        v.InRange(nameof(Slow), Slow, 1.01, 3);
        v.InRange(nameof(Fine), Fine, 1, 2);
        if (Fine >= Slow)
        {
            v.Error(nameof(Fine), "must be under slow, or a frame could be fine and slow at once");
        }

        v.InRange(nameof(DropAfter_s), DropAfter_s, 0.2, 60);
        v.InRange(nameof(RaiseAfter_s), RaiseAfter_s, 1, 600);
        v.InRange(nameof(RaiseBackoff), RaiseBackoff, 1, 10);
        v.InRange(nameof(RaiseAfterMost_s), RaiseAfterMost_s, RaiseAfter_s, 3600);
        v.InRange(nameof(Smooth_s), Smooth_s, 0.05, 10);
        v.InRange(nameof(Settle_s), Settle_s, 0, 60);
        v.InRange(nameof(Gain), Gain, 0, 0.9);
    }
}

/// <summary>
/// The mobile preset's budget (Phase 6): what a mid-range phone draws at a steady 30 frames a second, which
/// <c>--mobile-bench</c> fails past. The counts are the same on any GPU; the CPU time is the game's own work a frame on
/// the machine the bench runs on, which a phone's slower cores take a few times longer over.
/// </summary>
public sealed class MobileBudgetDef : IValidatable
{
    /// <summary>Draw calls in a frame (the 95th percentile of the frames measured).</summary>
    public int DrawCalls { get; set; }

    /// <summary>Triangles drawn in a frame, shadows included (95th percentile).</summary>
    public int Triangles { get; set; }

    /// <summary>The game's own work a frame (scripts and the sim's ticks), ms on average.</summary>
    public float Cpu_ms { get; set; }

    /// <summary>Frames left out at the start, while the place settles (shaders, the first shadows).</summary>
    public int SkipFrames { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(DrawCalls), DrawCalls, 50, 20000);
        v.InRange(nameof(Triangles), Triangles, 10000, 50000000);
        v.InRange(nameof(Cpu_ms), Cpu_ms, 0.5, 100);
        v.InRange(nameof(SkipFrames), SkipFrames, 0, 1000);
    }
}

/// <summary>
/// The shading in corners and under things (screen-space ambient occlusion, a preset's <c>ssao</c>), and the light
/// bounced off what's near (<c>ssil</c>): how far they look round each point, how strong, and how much of the corner
/// shading shows in full sun too (0-1), which keeps things sitting on the ground at midday.
/// </summary>
public sealed class CornerShadingDef : IValidatable
{
    public float Radius_m { get; set; }

    public float Intensity { get; set; }

    public float Power { get; set; }

    public float InSun { get; set; }

    public float BounceRadius_m { get; set; }

    public float BounceIntensity { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Radius_m), Radius_m, 0.05, 16);
        v.InRange(nameof(Intensity), Intensity, 0, 16);
        v.InRange(nameof(Power), Power, 0.1, 8);
        v.InRange(nameof(InSun), InSun, 0, 1);
        v.InRange(nameof(BounceRadius_m), BounceRadius_m, 0.05, 16);
        v.InRange(nameof(BounceIntensity), BounceIntensity, 0, 16);
    }
}

public sealed class GraphicsPresetDef : IValidatable
{
    public string Name { get; set; } = "";

    /// <summary>Screen-space ambient occlusion.</summary>
    public bool Ssao { get; set; }

    /// <summary>Screen-space indirect light (light bouncing off nearby surfaces).</summary>
    public bool Ssil { get; set; }

    /// <summary>Signed-distance-field global illumination (dynamic bounced light; the costliest).</summary>
    public bool Sdfgi { get; set; }

    public bool VolumetricFog { get; set; }

    /// <summary>Screen-space reflections (puddles, glass, metal).</summary>
    public bool Ssr { get; set; }

    public bool Glow { get; set; }

    /// <summary>Interior reflection probes that dim indoor ambient light per room.</summary>
    public bool AmbientProbes { get; set; }

    public int ShadowSize { get; set; }

    public float ShadowDistance_m { get; set; }

    /// <summary>
    /// 0 = off, 1 = 2×, 2 = 4×. With MSAA on, Godot doesn't give shaders the depth buffer the sunbeams
    /// need to stop at walls, so the beams turn off; the shipped presets use <see cref="ScreenAa"/> instead.
    /// </summary>
    public int Msaa { get; set; }

    /// <summary>Screen-space antialiasing: "none", "fxaa" (cheapest, softest) or "smaa" (sharper).</summary>
    public string ScreenAa { get; set; } = "";

    /// <summary>Share of the weeds drawn (0 = none, 1 = all).</summary>
    public float WeedDensity { get; set; }

    /// <summary>Weeds shrink into the ground over the last few metres before this distance.</summary>
    public float WeedDistance_m { get; set; }

    /// <summary>Strength of the sunbeams through windows and roof holes (0 = off).</summary>
    public float LightShafts { get; set; }

    /// <summary>Whether things lying on the ground (oil, puddles, litter…) are drawn.</summary>
    public bool GroundDetail { get; set; }

    /// <summary>Whether old paint from past games is drawn on walls, cover and the ground.</summary>
    public bool OldPaint { get; set; }

    /// <summary>Dust motes drifting in the sunbeams.</summary>
    public bool Dust { get; set; }

    /// <summary>Unshadowed fill lights inside windows and doors, and warm bounce light where sun patches hit the floor.</summary>
    public bool WindowLights { get; set; }

    /// <summary>Whether the sun casts shadows (on unless the settings turn them off).</summary>
    [Optional]
    public bool Shadows { get; set; } = true;

    /// <summary>How many splits (cascades) the sun's shadows are drawn in: 1, 2 or 4. Fewer is cheaper, coarser near by.</summary>
    [Optional]
    public int ShadowSplits { get; set; } = 4;

    /// <summary>
    /// How finely the sun's shadow edges are smoothed: 0 (hard) to 5, as Godot's soft shadow filter quality. Each step
    /// takes more samples of the shadow map a pixel.
    /// </summary>
    [Optional]
    public int ShadowFilter { get; set; } = 2;

    /// <summary>Whether one shadow split fades into the next, instead of a line on the ground where the shadows coarsen.</summary>
    [Optional]
    public bool ShadowBlend { get; set; }

    /// <summary>How finely the corner shading is worked out: 0 to 4 (Godot's SSAO quality), and at half the picture's size or all of it.</summary>
    [Optional]
    public int SsaoQuality { get; set; } = 2;

    [Optional]
    public bool SsaoHalf { get; set; } = true;

    /// <summary>
    /// How sharp the surfaces' textures stay where they're seen at a glance (the ground ahead of you): up to this many
    /// samples, as a power of two (0 = off, 2 = 4, 4 = 16).
    /// </summary>
    [Optional]
    public int Anisotropy { get; set; } = 2;

    /// <summary>
    /// The clouds' steps: the drifting clouds are marched through this many times a pixel of sky, which gives them
    /// height; 0 draws them flat (phones and Low).
    /// </summary>
    [Optional]
    public int CloudSteps { get; set; }

    /// <summary>Temporal antialiasing (each frame blended with the last ones): the smoothest edges, a little softer in motion.</summary>
    [Optional]
    public bool Taa { get; set; }

    /// <summary>How far the level's trees are drawn, as a share of presentation.jsonc <c>woods</c>'s ranges.</summary>
    [Optional]
    public float ViewScale { get; set; } = 1f;

    /// <summary>The share of the trees' and hedges' leafy boughs drawn (the ones left are drawn bigger).</summary>
    [Optional]
    public float LeafDensity { get; set; } = 1f;

    /// <summary>Whether the crowns of a level's own trees cast dappled shadows (their trunks and branches always do).</summary>
    [Optional]
    public bool LeafShadows { get; set; }

    /// <summary>
    /// How small a mesh's detail may get on the screen before a simpler version of it is drawn (Godot's mesh LOD
    /// threshold, in pixels): higher drops detail nearer.
    /// </summary>
    [Optional]
    public float LodThreshold_px { get; set; } = 1f;

    /// <summary>
    /// The size of cube (m) a player's shape is simplified to for casting their shadow (<c>ShadowShape</c>): no finer than the
    /// shadow map's own dots; 0 has the players cast their own.
    /// </summary>
    [Optional]
    public float PlayerShadowCell_m { get; set; }

    /// <summary>Whether the level is drawn in 3D behind the main menu (off on a phone: it'd keep the GPU busy in the menus).</summary>
    [Optional]
    public bool MenuBackdrop { get; set; } = true;

    public GraphicsPresetDef Copy() => (GraphicsPresetDef)MemberwiseClone();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.InRange(nameof(ShadowSize), ShadowSize, 512, 16384);
        v.InRange(nameof(ShadowDistance_m), ShadowDistance_m, 10, 1000);
        v.InRange(nameof(Msaa), Msaa, 0, 2);
        if (ScreenAa is not ("none" or "fxaa" or "smaa"))
        {
            v.Error(nameof(ScreenAa), $"'{ScreenAa}' is not one of none, fxaa, smaa");
        }

        v.InRange(nameof(WeedDensity), WeedDensity, 0, 1);
        v.InRange(nameof(WeedDistance_m), WeedDistance_m, 5, 300);
        v.InRange(nameof(LightShafts), LightShafts, 0, 4);
        if (ShadowSplits is not (1 or 2 or 4))
        {
            v.Error(nameof(ShadowSplits), $"{ShadowSplits} is not 1, 2 or 4");
        }

        v.InRange(nameof(ShadowFilter), ShadowFilter, 0, 5);
        v.InRange(nameof(SsaoQuality), SsaoQuality, 0, 4);
        v.InRange(nameof(Anisotropy), Anisotropy, 0, 4);
        v.InRange(nameof(CloudSteps), CloudSteps, 0, 64);
        v.InRange(nameof(ViewScale), ViewScale, 0.2, 2);
        v.InRange(nameof(LeafDensity), LeafDensity, 0.1, 1);
        v.InRange(nameof(LodThreshold_px), LodThreshold_px, 0, 32);
        v.InRange(nameof(PlayerShadowCell_m), PlayerShadowCell_m, 0, 0.2);
    }
}

/// <summary>
/// The plants standing on open ground (nothing overhead): meadow grass, flowers, ferns, nettles and the rest, each a card cut
/// from a picture of eight; in cracks in the asphalt, along the foot of walls and around props too. Placement is seeded by the
/// level id, so it's the same every run. Presentation only: paint and players pass through them, and so does the sim's sight,
/// so none stands taller than <see cref="Tallest_m"/> where people play. The turf under them is <see cref="TurfDef"/>'s.
/// </summary>
public sealed class WeedsDef : IValidatable
{
    /// <summary>The mixes that aren't a ground material's: what grows in cracks, along edges, and on ground without a mix of its own.</summary>
    public const string CrackMix = "cracks", EdgeMix = "edges", OtherMix = "other";

    /// <summary>The picture of the plants, four cells across and two down.</summary>
    public string Picture { get; set; } = "";

    /// <summary>Plants per square metre by ground material id. Materials not listed grow none.</summary>
    public Dictionary<string, float> Density_perM2 { get; set; } = new();

    /// <summary>The plants by name.</summary>
    public Dictionary<string, WeedPlantDef> Plants { get; set; } = new();

    /// <summary>What share of each plant grows on each ground material, and in cracks, along edges, and on any other ground.</summary>
    public Dictionary<string, Dictionary<string, float>> Mix { get; set; } = new();

    /// <summary>Plants of a kind drift together: how much where one stands decides what it is (0 not at all, 1 altogether), and how big the drifts are.</summary>
    public float Drift { get; set; }

    public float DriftSize_m { get; set; }

    /// <summary>On these materials weeds only grow in cracks.</summary>
    public string[] CrackMaterials { get; set; } = System.Array.Empty<string>();

    /// <summary>Spacing of the crack network, and how wide a crack is.</summary>
    public float CrackSpacing_m { get; set; }

    public float CrackWidth_m { get; set; }

    /// <summary>How tall plants in cracks stand, as a share of their usual height.</summary>
    public float CrackHeight { get; set; }

    /// <summary>Plants per metre along the foot of walls, columns and props on open ground, within this reach of them.</summary>
    public float EdgeDensity_perM { get; set; }

    public float EdgeReach_m { get; set; }

    /// <summary>Weeds grow in patches about this big, with this share of the ground left bare between them.</summary>
    public float ClumpSize_m { get; set; }

    public float Bare { get; set; }

    /// <summary>No plant (nor the turf) stands taller than this inside a place: the sim sees through them, so they must never hide anybody.</summary>
    public float Tallest_m { get; set; }

    /// <summary>How many times as tall they stand out past a place's bounds, where nobody can go.</summary>
    public float BeyondHeight { get; set; }

    /// <summary>Plants are tinted with one of these; the grasses on dry ground with one of the dry ones.</summary>
    public string[] Colors { get; set; } = System.Array.Empty<string>();

    public string[] DryMaterials { get; set; } = System.Array.Empty<string>();

    public string[] DryColors { get; set; } = System.Array.Empty<string>();

    /// <summary>How far tips sway, how fast, and the size of the gusts that roll across.</summary>
    public float WindSway_m { get; set; }

    public float WindSpeed { get; set; }

    public float GustSize_m { get; set; }

    /// <summary>No plants this close to a pickup, so grass never hides a pod.</summary>
    public float PickupClearance_m { get; set; }

    /// <summary>Plants are grouped in squares this big so whole groups can be culled.</summary>
    public float ChunkSize_m { get; set; }

    /// <summary>People push the weeds aside: within this reach of someone's feet, leaning this far at the tip, and springing back over this long after they've gone.</summary>
    public float PushReach_m { get; set; }

    public float PushLean_m { get; set; }

    public float PushLinger_s { get; set; }

    public void Validate(Validator v)
    {
        foreach ((string material, float density) in Density_perM2)
        {
            if (density < 0f || density > 20f)
            {
                v.Error(nameof(Density_perM2), $"'{material}': {density} is outside 0–20");
            }
        }

        v.InRange(nameof(Tallest_m), Tallest_m, 0.05, 0.35);
        foreach ((string name, WeedPlantDef plant) in Plants)
        {
            plant.Validate(v.Scope($"{nameof(Plants)}.{name}"), Tallest_m);
        }

        foreach ((string site, Dictionary<string, float> shares) in Mix)
        {
            float all = 0f;
            foreach ((string plant, float share) in shares)
            {
                all += share;
                if (share < 0f || !Plants.ContainsKey(plant))
                {
                    v.Error(nameof(Mix), $"'{site}': '{plant}' isn't one of the plants, or its share is below 0");
                }
            }

            if (all <= 0f)
            {
                v.Error(nameof(Mix), $"'{site}' has nothing in it");
            }
        }

        foreach (string site in new[] { CrackMix, EdgeMix, OtherMix })
        {
            if (!Mix.ContainsKey(site))
            {
                v.Error(nameof(Mix), $"needs a mix for '{site}'");
            }
        }

        v.InRange(nameof(Drift), Drift, 0, 1);
        v.InRange(nameof(DriftSize_m), DriftSize_m, 0.5, 100);
        v.InRange(nameof(CrackSpacing_m), CrackSpacing_m, 0.5, 50);
        v.InRange(nameof(CrackWidth_m), CrackWidth_m, 0.01, CrackSpacing_m);
        v.InRange(nameof(CrackHeight), CrackHeight, 0.1, 1);
        v.InRange(nameof(EdgeDensity_perM), EdgeDensity_perM, 0, 20);
        v.InRange(nameof(EdgeReach_m), EdgeReach_m, 0.05, 2);
        v.InRange(nameof(ClumpSize_m), ClumpSize_m, 0.5, 100);
        v.InRange(nameof(Bare), Bare, 0, 0.95);
        v.InRange(nameof(BeyondHeight), BeyondHeight, 1, 5);
        v.InRange(nameof(WindSway_m), WindSway_m, 0, 0.5);
        v.InRange(nameof(WindSpeed), WindSpeed, 0, 10);
        v.InRange(nameof(GustSize_m), GustSize_m, 1, 200);
        v.InRange(nameof(PushReach_m), PushReach_m, 0, 3);
        v.InRange(nameof(PushLean_m), PushLean_m, 0, 1);
        v.InRange(nameof(PushLinger_s), PushLinger_s, 0.05, 10);
        v.InRange(nameof(PickupClearance_m), PickupClearance_m, 0, 5);
        v.InRange(nameof(ChunkSize_m), ChunkSize_m, 4, 64);
        foreach ((string name, string[] colors) in new[] { (nameof(Colors), Colors), (nameof(DryColors), DryColors) })
        {
            if (colors.Length == 0)
            {
                v.Error(name, "needs at least one colour");
            }

            foreach (string c in colors)
            {
                TrainingGroundDef.Colour(v, name, c);
            }
        }
    }
}

/// <summary>One of the plants in <see cref="WeedsDef"/>'s picture.</summary>
public sealed class WeedPlantDef
{
    /// <summary>Its cell in the picture (0 to 7, across then down).</summary>
    public int Cell { get; set; }

    /// <summary>How tall its card stands, least and most (m; the plant fills most of it), and how wide it is as a multiple of that.</summary>
    public float[] Height_m { get; set; } = System.Array.Empty<float>();

    public float Width { get; set; }

    /// <summary>How far it takes the colour of the turf where it stands (1 a grass, 0 a flower or a fern in its own colours).</summary>
    public float Turf { get; set; }

    public void Validate(Validator v, float tallest)
    {
        v.InRange(nameof(Cell), Cell, 0, 7);
        FlockDef.Pair(v, nameof(Height_m), Height_m, 0.02f, tallest);
        v.InRange(nameof(Width), Width, 0.2, 4);
        v.InRange(nameof(Turf), Turf, 0, 1);
    }
}

/// <summary>
/// The blades of grass underfoot (game/world/Turf.cs): how thick, tall and dry they are by ground material, and how they look.
/// How many are drawn and how far off comes from the graphics preset ("weedDensity", "weedDistance_m").
/// </summary>
public sealed class TurfDef
{
    /// <summary>Tufts per square metre near the eye at a weed density of 1, and blades to a tuft.</summary>
    public float Tufts_perM2 { get; set; }

    public int Blades { get; set; }

    /// <summary>The weed density from which a blade near the eye curves over (three triangles, not one).</summary>
    public float CurvedFrom { get; set; }

    /// <summary>The square of tufts laid out over and over (m on a side).</summary>
    public float Tile_m { get; set; }

    /// <summary>How far it's drawn as a share of the preset's weed distance, at most how far, and the share of that where it's at its thickest.</summary>
    public float DistanceShare { get; set; }

    public float DistanceMax_m { get; set; }

    public float ThickShare { get; set; }

    /// <summary>How the ground's kinds grow it, by material id (none on the rest).</summary>
    public Dictionary<string, TurfGroundDef> Grounds { get; set; } = new();

    /// <summary>The plan of it is a point every so far.</summary>
    public float MapCell_m { get; set; }

    /// <summary>The shortest and tallest a tuft stands on ground of height 1, the size of its taller clumps, and how many times as tall it is past the bounds.</summary>
    public float HeightMin_m { get; set; }

    public float HeightMax_m { get; set; }

    public float ClumpSize_m { get; set; }

    public float BeyondHeight { get; set; }

    public float BladeWidth_m { get; set; }

    /// <summary>Its colour where it's lush and where it's dry (as the ground's photos are), and how dark a blade's root and how light its tip is against that.</summary>
    public string LushColor { get; set; } = "";

    public string StrawColor { get; set; } = "";

    public float RootShade { get; set; }

    public float TipLight { get; set; }

    public float WindSway_m { get; set; }

    public void Validate(Validator v, float tallest)
    {
        v.InRange(nameof(Tufts_perM2), Tufts_perM2, 1, 200);
        v.InRange(nameof(Blades), Blades, 1, 20);
        v.InRange(nameof(CurvedFrom), CurvedFrom, 0, 2);
        v.InRange(nameof(Tile_m), Tile_m, 2, 32);
        v.InRange(nameof(DistanceShare), DistanceShare, 0.1, 4);
        v.InRange(nameof(DistanceMax_m), DistanceMax_m, 5, 200);
        v.InRange(nameof(ThickShare), ThickShare, 0.05, 1);
        v.InRange(nameof(MapCell_m), MapCell_m, 0.1, 4);
        v.InRange(nameof(HeightMin_m), HeightMin_m, 0.01, tallest);
        v.InRange(nameof(HeightMax_m), HeightMax_m, HeightMin_m, tallest);
        v.InRange(nameof(ClumpSize_m), ClumpSize_m, 0.1, 50);
        v.InRange(nameof(BeyondHeight), BeyondHeight, 1, 5);
        v.InRange(nameof(BladeWidth_m), BladeWidth_m, 0.001, 0.05);
        v.InRange(nameof(RootShade), RootShade, 0, 2);
        v.InRange(nameof(TipLight), TipLight, 0, 3);
        v.InRange(nameof(WindSway_m), WindSway_m, 0, 0.5);
        TrainingGroundDef.Colour(v, nameof(LushColor), LushColor);
        TrainingGroundDef.Colour(v, nameof(StrawColor), StrawColor);
        foreach ((string material, TurfGroundDef ground) in Grounds)
        {
            Validator scope = v.Scope($"{nameof(Grounds)}.{material}");
            scope.InRange(nameof(TurfGroundDef.Cover), ground.Cover, 0, 1);
            // The sim sees through it: never tall enough to hide anybody.
            scope.InRange(nameof(TurfGroundDef.Height), ground.Height, 0, System.Math.Min(2, tallest / System.Math.Max(HeightMax_m, 0.01f)));
            scope.InRange(nameof(TurfGroundDef.Dry), ground.Dry, 0, 1);
        }
    }
}

/// <summary>How turf grows on one kind of ground.</summary>
public sealed class TurfGroundDef
{
    /// <summary>The share of the ground it covers.</summary>
    public float Cover { get; set; }

    /// <summary>How tall it stands, as a multiple of <see cref="TurfDef"/>'s heights.</summary>
    public float Height { get; set; }

    /// <summary>How dry it is: 0 the lush colour, 1 the straw.</summary>
    public float Dry { get; set; }
}

/// <summary>
/// Sunbeams through windows, doors and holes in the roof, wherever the sun reaches into a roofed space.
/// Each beam is a box of light drawn by ray-marching through it, cut off by whatever's in front.
/// </summary>
public sealed class ShaftsDef : IValidatable
{
    /// <summary>Glow per metre of beam you look through, before the preset's strength.</summary>
    public float Density_perM { get; set; }

    /// <summary>How fast a beam fades with distance from its opening (per metre).</summary>
    public float Falloff_perM { get; set; }

    /// <summary>Width of a beam's soft edge at the opening, and how much it widens per metre.</summary>
    public float EdgeSoftness_m { get; set; }

    public float EdgeSpread { get; set; }

    /// <summary>How much drifting dust breaks a beam up (0 = even glow, 1 = patchy).</summary>
    public float Patchiness { get; set; }

    /// <summary>Size of the dust swirls, and how fast they drift.</summary>
    public float SwirlSize_m { get; set; }

    public float SwirlSpeed_mps { get; set; }

    /// <summary>Roof holes are large and let in a broad sheet of light: their beams get this share of the glow.</summary>
    public float RoofHoleFactor { get; set; }

    /// <summary>No beam is longer than this.</summary>
    public float MaxLength_m { get; set; }

    /// <summary>Openings the sun strikes at less than this angle get no beam.</summary>
    public float MinSunAngle_deg { get; set; }

    /// <summary>Beam glow within this distance of the camera fades out, so standing in a beam doesn't wash out the view.</summary>
    public float NearFade_m { get; set; }

    /// <summary>Beams fade out between these distances from the camera (they're unaffected by fog).</summary>
    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    /// <summary>Samples per pixel along the view ray through a beam.</summary>
    public int Samples { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Density_perM), Density_perM, 0, 10);
        v.InRange(nameof(Falloff_perM), Falloff_perM, 0, 5);
        v.InRange(nameof(EdgeSoftness_m), EdgeSoftness_m, 0.001, 2);
        v.InRange(nameof(EdgeSpread), EdgeSpread, 0, 1);
        v.InRange(nameof(Patchiness), Patchiness, 0, 1);
        v.InRange(nameof(SwirlSize_m), SwirlSize_m, 0.05, 20);
        v.InRange(nameof(SwirlSpeed_mps), SwirlSpeed_mps, 0, 5);
        v.InRange(nameof(RoofHoleFactor), RoofHoleFactor, 0, 4);
        v.InRange(nameof(MaxLength_m), MaxLength_m, 1, 100);
        v.InRange(nameof(MinSunAngle_deg), MinSunAngle_deg, 0, 60);
        v.InRange(nameof(NearFade_m), NearFade_m, 0, 20);
        v.InRange(nameof(FadeStart_m), FadeStart_m, 0, 500);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m + 1, 1000);
        v.InRange(nameof(Samples), Samples, 1, 32);
    }
}

/// <summary>Dust motes drifting in the sunbeams: only lit dust shows, so they live inside the beams.</summary>
public sealed class DustDef : IValidatable
{
    public float PerCubicMetre { get; set; }

    public int MaxPerBeam { get; set; }

    public float Size_m { get; set; }

    public float Lifetime_s { get; set; }

    public float Drift_mps { get; set; }

    public float Brightness { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(PerCubicMetre), PerCubicMetre, 0, 200);
        v.InRange(nameof(MaxPerBeam), MaxPerBeam, 0, 5000);
        v.InRange(nameof(Size_m), Size_m, 0.001, 0.2);
        v.InRange(nameof(Lifetime_s), Lifetime_s, 0.5, 60);
        v.InRange(nameof(Drift_mps), Drift_mps, 0, 2);
        v.InRange(nameof(Brightness), Brightness, 0, 20);
    }
}

/// <summary>
/// Daylight spilling in: an unshadowed spotlight just inside each window or door (neighbours on one
/// wall share one), and a warm bounce light where a sun patch lands on the floor. Stands in for
/// bounced light on presets without global illumination.
/// </summary>
public sealed class WindowLightDef : IValidatable
{
    /// <summary>Spotlight energy per square metre of opening, its colour, cone and reach.</summary>
    public float Energy_perM2 { get; set; }

    public float MaxEnergy { get; set; }

    public string Color { get; set; } = "";

    public float Angle_deg { get; set; }

    public float Range_m { get; set; }

    /// <summary>Openings on the same wall within this distance share one light.</summary>
    public float MergeDistance_m { get; set; }

    /// <summary>Bounce light per square metre of sunlit opening, its tint (times the sun's colour) and reach.</summary>
    public float BounceEnergy_perM2 { get; set; }

    public float MaxBounceEnergy { get; set; }

    public string BounceTint { get; set; } = "";

    public float BounceRange_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Energy_perM2), Energy_perM2, 0, 10);
        v.InRange(nameof(MaxEnergy), MaxEnergy, 0, 32);
        v.InRange(nameof(Angle_deg), Angle_deg, 5, 89);
        v.InRange(nameof(Range_m), Range_m, 0.5, 50);
        v.InRange(nameof(MergeDistance_m), MergeDistance_m, 0, 20);
        v.InRange(nameof(BounceEnergy_perM2), BounceEnergy_perM2, 0, 10);
        v.InRange(nameof(MaxBounceEnergy), MaxBounceEnergy, 0, 32);
        v.InRange(nameof(BounceRange_m), BounceRange_m, 0.5, 50);
        foreach ((string key, string value) in new[] { (nameof(Color), Color), (nameof(BounceTint), BounceTint) })
        {
            if (!Godot.Color.HtmlIsValid(value))
            {
                v.Error(key, $"'{value}' is not a valid colour");
            }
        }
    }
}

/// <summary>
/// How opponents are drawn: rigged models from the art pipeline, posed to the sim's hitbox rig. A
/// missing model falls back to drawing the hitboxes themselves.
/// </summary>
public sealed class CharactersDef : IValidatable
{
    /// <summary>Models, dealt to opponents in turn.</summary>
    public string[] Models { get; set; } = System.Array.Empty<string>();

    /// <summary>Tints for the models' colours, dealt in turn, so copies of one model differ.</summary>
    public string[] Tints { get; set; } = System.Array.Empty<string>();

    /// <summary>The team-colour armband on each upper arm: its radius where a model's sleeve can't be measured, its width, and the room it leaves round the sleeve.</summary>
    public float ArmbandRadius_m { get; set; }

    public float ArmbandWidth_m { get; set; }

    public float ArmbandGap_m { get; set; }

    /// <summary>How much of the side's colour in the clothes is given off as light as well (0: none), so a side can be told in deep shade.</summary>
    public float TeamGlow { get; set; }

    /// <summary>How far a ball hitting a body at full speed turns its upper body away (degrees; slower balls less).</summary>
    public float Flinch_deg { get; set; }

    /// <summary>
    /// Breathing: the chest rises and falls this much (deg), this often at rest (Hz) and up to this often just after a
    /// sprint (Hz), easing back over this long (s).
    /// </summary>
    public float Breath_deg { get; set; }

    public float BreathRest_hz { get; set; }

    public float BreathHard_hz { get; set; }

    public float BreathRecover_s { get; set; }

    /// <summary>
    /// Out of the round, the marker comes up over the head over this long (s), and the support hand goes up, this far
    /// over the top of the head and this far out to its side (m).
    /// </summary>
    public float OutRaise_s { get; set; }

    public float OutHandAbove_m { get; set; }

    public float OutHandOut_m { get; set; }

    /// <summary>
    /// On a ladder: the hips this far in towards the rungs and down, each hand and foot moving up (or down) two rungs at
    /// a time over this long, swung this far out from the ladder on the way.
    /// </summary>
    public float LadderHipsIn_m { get; set; }

    public float LadderHipsDown_m { get; set; }

    public float LadderLimbMove_s { get; set; }

    public float LadderLimbSwing_m { get; set; }

    public float LadderTurn_s { get; set; }

    public float RefillEase_s { get; set; }

    /// <summary>How far the hips drop for each metre the eye drops (crouching).</summary>
    public float HipDropPerEyeDrop { get; set; }

    /// <summary>
    /// The drawn body follows the sim's eye height (crouching, standing) as fast as it can without speeding up or slowing
    /// down harder than this (m/s²); further behind than <see cref="CrouchResetBeyond_m"/> (no crouch: a respawn), it's put where the sim has it.
    /// </summary>
    public float CrouchAccel_mps2 { get; set; } = 20f;

    public float CrouchResetBeyond_m { get; set; } = 1f;

    /// <summary>... the sim's lean likewise (rad/s²) ...</summary>
    public float LeanAccel_radps2 { get; set; } = 20f;

    /// <summary>... and the shoulder swap (−1 to 1: the marker crossing the face, the hands trading grips on it), per s².</summary>
    public float ShoulderAccel_ps2 { get; set; } = 80f;

    /// <summary>
    /// The checks' allowance below 30 fps (the gait check, the bot match's pops): the hardest the drawn body's head and
    /// hands smoothly speed up or slow down (m/s²: the crouch and the hips' reach drop together). At a frame time of dt
    /// their pace can change by that × dt² from one frame to the next with no glitch in it, which at 30 fps is within the
    /// checks' own limits and at 15 fps is 4 × what it is at 30.
    /// </summary>
    public float CheckAccel_mps2 => CrouchAccel_mps2 + Steps.ReachDropAccel_mps2;

    /// <summary>A check's per-frame limit (m) at a frame time of <paramref name="dt"/>: as given at 30 fps and above, and below that the body's own smooth motion added.</summary>
    public float FrameLimit(float limit, float dt) => limit + CheckAccel_mps2 * Math.Max(0f, dt * dt - 1f / 900f);

    /// <summary>Shares of the aim pitch the chest and the head take.</summary>
    public float ChestPitch { get; set; }

    public float HeadPitch { get; set; }

    /// <summary>Where the wrists sit on the marker: along it from the back (0) to the front (1), and below it.</summary>
    public float TriggerGrip { get; set; }

    public float SupportGrip { get; set; }

    public float GripDrop_m { get; set; }

    /// <summary>Where what a closed hand holds lies, from the wrist: out of the palm, and along the hand (m).</summary>
    public float[] GripInHand_m { get; set; } = System.Array.Empty<float>();

    /// <summary>The furthest a shoulder comes forward for a hand that can't reach its grip (degrees).</summary>
    public float ReachOut_deg { get; set; }

    /// <summary>Where the crouch takes the hips lower than the clips do, it takes over from them over this much either side (m).</summary>
    public float CrouchEase_m { get; set; }

    /// <summary>
    /// How the body moves: "animated" plays the animation set (<see cref="AnimSet"/>, Phase 5), "steps" plants each foot in
    /// the world as it walks (<see cref="Steps"/>), "clips" plays the old movement clips.
    /// </summary>
    public string Legs { get; set; } = "animated";

    /// <summary>The animation set (one GLB of clips on the generator's rig: tools/anim/build_clips.py), for "animated".</summary>
    public string AnimSet { get; set; } = "";

    /// <summary>The ground speeds the set's step clips were made for, and how the blend between them follows the body.</summary>
    public AnimPacesDef AnimPaces { get; set; } = new();

    /// <summary>Animated legs: how the blend's weights follow what the body does.</summary>
    public AnimBlendDef AnimBlend { get; set; } = new();

    /// <summary>Animated legs: a foot that's down is held where it came down.</summary>
    public FootLockDef FootLock { get; set; } = new();

    /// <summary>The planted steps (<see cref="Pb.Game.Player.StepGait"/>).</summary>
    public StepsDef Steps { get; set; } = new();

    /// <summary>Movement clips shared by every model, for "clips" legs; without a walk clip, the steps stand in.</summary>
    public CharacterClipsDef Clips { get; set; } = new();

    /// <summary>How long clips take to blend in and out, and between walk, run and crouch.</summary>
    public float ClipBlend_s { get; set; }

    /// <summary>How far the legs turn from the facing towards where the body is going.</summary>
    public float MaxLegYaw_deg { get; set; }

    public void Validate(Validator v)
    {
        foreach (string tint in Tints)
        {
            if (!Godot.Color.HtmlIsValid(tint))
            {
                v.Error(nameof(Tints), $"'{tint}' is not a valid colour");
            }
        }

        v.InRange(nameof(ArmbandRadius_m), ArmbandRadius_m, 0.01, 0.3);
        v.InRange(nameof(ArmbandWidth_m), ArmbandWidth_m, 0.01, 0.5);
        v.InRange(nameof(ArmbandGap_m), ArmbandGap_m, 0, 0.05);
        v.InRange(nameof(TeamGlow), TeamGlow, 0, 1);
        v.InRange(nameof(Flinch_deg), Flinch_deg, 0, 30);
        v.InRange(nameof(Breath_deg), Breath_deg, 0, 5);
        v.InRange(nameof(BreathRest_hz), BreathRest_hz, 0.05, 2);
        v.InRange(nameof(BreathHard_hz), BreathHard_hz, BreathRest_hz, 3);
        v.InRange(nameof(BreathRecover_s), BreathRecover_s, 0.5, 120);
        v.InRange(nameof(OutRaise_s), OutRaise_s, 0.01, 3);
        v.InRange(nameof(OutHandAbove_m), OutHandAbove_m, -0.2, 0.6);
        v.InRange(nameof(OutHandOut_m), OutHandOut_m, 0, 0.6);
        v.InRange(nameof(LadderHipsIn_m), LadderHipsIn_m, -0.2, 0.4);
        v.InRange(nameof(LadderHipsDown_m), LadderHipsDown_m, 0, 0.4);
        v.InRange(nameof(LadderLimbMove_s), LadderLimbMove_s, 0.02, 1);
        v.InRange(nameof(LadderLimbSwing_m), LadderLimbSwing_m, 0, 0.3);
        v.InRange(nameof(LadderTurn_s), LadderTurn_s, 0.05, 1);
        v.InRange(nameof(RefillEase_s), RefillEase_s, 0.05, 1);
        if (Legs is not ("animated" or "steps" or "clips"))
        {
            v.Error(nameof(Legs), $"'{Legs}' is none of \"animated\", \"steps\" and \"clips\"");
        }

        if (Legs == "animated" && string.IsNullOrWhiteSpace(AnimSet))
        {
            v.Error(nameof(AnimSet), "\"animated\" legs need an animation set");
        }

        AnimPaces.Validate(v.Scope(nameof(AnimPaces)));
        AnimBlend.Validate(v.Scope(nameof(AnimBlend)));
        FootLock.Validate(v.Scope(nameof(FootLock)));

        Steps.Validate(v.Scope(nameof(Steps)));
        v.InRange(nameof(HipDropPerEyeDrop), HipDropPerEyeDrop, 0, 1.5);
        v.InRange(nameof(CrouchAccel_mps2), CrouchAccel_mps2, 1, 1000);
        v.InRange(nameof(CrouchResetBeyond_m), CrouchResetBeyond_m, 0.3, 5);
        v.InRange(nameof(LeanAccel_radps2), LeanAccel_radps2, 1, 1000);
        v.InRange(nameof(ShoulderAccel_ps2), ShoulderAccel_ps2, 1, 5000);
        v.InRange(nameof(ChestPitch), ChestPitch, 0, 1);
        v.InRange(nameof(HeadPitch), HeadPitch, 0, 1);
        v.InRange(nameof(TriggerGrip), TriggerGrip, 0, 1);
        v.InRange(nameof(SupportGrip), SupportGrip, 0, 1);
        v.InRange(nameof(GripDrop_m), GripDrop_m, -0.3, 0.3);
        if (GripInHand_m.Length != 2)
        {
            v.Error(nameof(GripInHand_m), "two distances: out of the palm, and along the hand");
        }

        v.InRange(nameof(ReachOut_deg), ReachOut_deg, 0, 45);
        v.InRange(nameof(CrouchEase_m), CrouchEase_m, 0.001, 0.2);
        v.InRange(nameof(ClipBlend_s), ClipBlend_s, 0.02, 2);
        v.InRange(nameof(MaxLegYaw_deg), MaxLegYaw_deg, 0, 90);
    }
}

/// <summary>
/// How characters step (<see cref="Pb.Game.Player.StepGait"/>): the gait by speed, the stance, turning on
/// the spot, the heel and toe, the hips, and the poses off the ground.
/// </summary>
/// <summary>
/// The paces the animation set's step clips were made for (tools/anim/build_clips.py reads them from here): the blend
/// picks its clips by these, so each speed the sim moves at plays the clip made for it, unblended.
/// </summary>
public sealed class AnimPacesDef : IValidatable
{
    public float Walk_mps { get; set; } = 1.65f;

    public float Jog_mps { get; set; } = 3f;

    public float Run_mps { get; set; } = 5.5f;

    public float Sprint_mps { get; set; } = 7f;

    public float Crouch_mps { get; set; } = 2f;

    /// <summary>How fast the speed the clips are picked by can change its own pace (m/s³): a stop eases through the gaits.</summary>
    public float Follow_mps3 { get; set; } = 200f;

    public void Validate(Validator v)
    {
        v.InRange(nameof(Walk_mps), Walk_mps, 0.5, 3);
        v.InRange(nameof(Crouch_mps), Crouch_mps, 0.5, 4);
        v.InRange(nameof(Follow_mps3), Follow_mps3, 10, 10000);
        if (!(Walk_mps < Jog_mps && Jog_mps < Run_mps && Run_mps < Sprint_mps))
        {
            v.Error(nameof(Jog_mps), "the paces must rise: walk, jog, run, sprint");
        }
    }
}

/// <summary>
/// Animated legs: how each of the blend's weights follows its target (<see cref="Pb.Game.Player.ClipBlender"/>), as the
/// most its rate may change a second (1/s²: <see cref="Pb.Game.Player.Follow"/>), so it eases in and out alike at any frame rate.
/// </summary>
public sealed class AnimBlendDef : IValidatable
{
    /// <summary>The step cycle starts coming in from this share of the walk's speed, and is all in by this.</summary>
    public float MovingFrom { get; set; } = 0.15f;

    public float MovingBy { get; set; } = 0.6f;

    /// <summary>After a stop the step cycle runs on at this share of the walk's speed while it blends out (the last step finishes).</summary>
    public float LastStep { get; set; } = 0.35f;

    public float Moving_ps2 { get; set; } = 60f;

    public float Direction_ps2 { get; set; } = 90f;

    public float Crouch_ps2 { get; set; } = 120f;

    public float Lean_ps2 { get; set; } = 120f;

    public float Sprint_ps2 { get; set; } = 60f;

    public float Refill_ps2 { get; set; } = 60f;

    public float Out_ps2 { get; set; } = 40f;

    /// <summary>The jump's legs coming in and going out.</summary>
    public float Air_ps2 { get; set; } = 110f;

    /// <summary>Off the ground for this long (s) is a jump or a drop, not a step down...</summary>
    public float AirAfter_s { get; set; } = 0.09f;

    /// <summary>... its start and its end are the body rising and falling this fast (m/s) ...</summary>
    public float AirFull_mps { get; set; } = 3.2f;

    /// <summary>... and landing this fast (m/s) the knees give all the landing clip's way.</summary>
    public float LandFull_mps { get; set; } = 4f;

    /// <summary>Going down into a slide and out of it.</summary>
    public float Slide_ps2 { get; set; } = 24f;

    public void Validate(Validator v)
    {
        v.InRange(nameof(AirAfter_s), AirAfter_s, 0, 1);
        v.InRange(nameof(AirFull_mps), AirFull_mps, 0.5, 20);
        v.InRange(nameof(LandFull_mps), LandFull_mps, 0.5, 20);
        v.InRange(nameof(MovingFrom), MovingFrom, 0, 1);
        v.InRange(nameof(MovingBy), MovingBy, 0.05, 2);
        v.InRange(nameof(LastStep), LastStep, 0, 1);
        if (MovingBy <= MovingFrom)
        {
            v.Error(nameof(MovingBy), "the step cycle has to be all in after it starts coming in: over movingFrom");
        }

        foreach ((string name, float value) in new[]
                 {
                     (nameof(Moving_ps2), Moving_ps2), (nameof(Direction_ps2), Direction_ps2), (nameof(Crouch_ps2), Crouch_ps2),
                     (nameof(Lean_ps2), Lean_ps2), (nameof(Sprint_ps2), Sprint_ps2), (nameof(Refill_ps2), Refill_ps2), (nameof(Out_ps2), Out_ps2),
                     (nameof(Air_ps2), Air_ps2), (nameof(Slide_ps2), Slide_ps2),
                 })
        {
            v.InRange(name, value, 1, 10000);
        }
    }
}

/// <summary>Animated legs: holding a foot that's down where it came down (<see cref="Pb.Game.Player.CharacterPoser"/>).</summary>
public sealed class FootLockDef : IValidatable
{
    /// <summary>How fast a foot's hold eases out once it lifts (m/s²).</summary>
    public float Release_mps2 { get; set; } = 40f;

    /// <summary>A held foot lets go when holding it would take it further than this from its clip's path (m).</summary>
    public float MaxOffset_m { get; set; } = 0.35f;

    /// <summary>Standing, a held foot the body has turned or moved this far from steps back under it (m)...</summary>
    public float StepFrom_m { get; set; } = 0.12f;

    /// <summary>... in this long (s) ...</summary>
    public float Step_s { get; set; } = 0.28f;

    /// <summary>... lifting this high (m).</summary>
    public float StepLift_m { get; set; } = 0.06f;

    public void Validate(Validator v)
    {
        v.InRange(nameof(Release_mps2), Release_mps2, 1, 1000);
        v.InRange(nameof(MaxOffset_m), MaxOffset_m, 0.05, 1);
        v.InRange(nameof(StepFrom_m), StepFrom_m, 0.02, 0.5);
        v.InRange(nameof(Step_s), Step_s, 0.05, 1);
        v.InRange(nameof(StepLift_m), StepLift_m, 0, 0.3);
        if (StepFrom_m >= MaxOffset_m)
        {
            v.Error(nameof(StepFrom_m), "a foot has to step before it's let go: under maxOffset_m");
        }
    }
}

public sealed class StepsDef : IValidatable
{
    /// <summary>The gait by speed, in rising order; between rows it blends.</summary>
    public GaitRowDef[] Gaits { get; set; } = System.Array.Empty<GaitRowDef>();

    /// <summary>Crouched, the cadence and the lift scale by these.</summary>
    public float CrouchCadence { get; set; }

    public float CrouchLift { get; set; }

    /// <summary>The feet's spacing across (m, ankle to ankle), standing and crouched.</summary>
    public float StanceWidth_m { get; set; }

    public float CrouchStanceWidth_m { get; set; }

    /// <summary>Standing still, how far the support-side foot is ahead of the other (m), standing and crouched.</summary>
    public float Stagger_m { get; set; }

    public float CrouchStagger_m { get; set; }

    /// <summary>Standing still, how far the hips turn off the aim towards the trigger side (a shooter's stance).</summary>
    public float Blade_deg { get; set; }

    /// <summary>Toes turned out from the legs' heading.</summary>
    public float ToeOut_deg { get; set; }

    /// <summary>The most the hips turn from the aim; moving, the share of the travel's angle they turn by.</summary>
    public float MaxTwist_deg { get; set; }

    public float TravelTwist { get; set; }

    /// <summary>Moving more than this far round from the aim is backing off: the legs face away from the travel.</summary>
    public float BackOff_deg { get; set; }

    /// <summary>How fast the legs' heading turns.</summary>
    public float LegTurnRate_degps { get; set; }

    /// <summary>Standing, the hips turn this far from the feet towards the aim before a foot has to move.</summary>
    public float HipGive_deg { get; set; }

    /// <summary>Standing, a foot steps back into the stance when it's this far from its place, or the aim this far round from the feet.</summary>
    public float SettleDistance_m { get; set; }

    public float SettleTwist_deg { get; set; }

    /// <summary>Such a step's time and lift.</summary>
    public float SettleStep_s { get; set; }

    public float SettleLift_m { get; set; }

    /// <summary>
    /// Pulling up from faster than this (m/s), for this long after (s), a foot this far out of the stance
    /// steps (m), each step this long (s) and lifting this much (m); the hips dip this far (m) and the upper
    /// body tips on this much (deg), in over this long (s) and settling over this long (s), in full from this
    /// speed (m/s).
    /// </summary>
    public float StopFrom_mps { get; set; }

    public float StopWindow_s { get; set; }

    public float StopTolerance_m { get; set; }

    public float StopStep_s { get; set; }

    public float StopLift_m { get; set; }

    public float StopDip_m { get; set; }

    public float StopLean_deg { get; set; }

    public float StopDipIn_s { get; set; }

    public float StopSettle_s { get; set; }

    public float StopFull_mps { get; set; }

    /// <summary>
    /// Standing still, the weight goes onto one foot or back onto both every so often (between these, s), taking
    /// this long (s); the hips move this far over the foot (m) and roll this much (deg).
    /// </summary>
    public float WeightEveryMin_s { get; set; }

    public float WeightEveryMax_s { get; set; }

    public float WeightShift_s { get; set; }

    public float WeightSway_m { get; set; }

    public float WeightRoll_deg { get; set; }

    /// <summary>
    /// Crouched with something within this far ahead at knee height (m), the knees go out to the sides instead of
    /// into it, fully once it's this close (m), and standing still the feet come back from it by up to this much (m).
    /// </summary>
    public float KneeReach_m { get; set; }

    public float KneeClose_m { get; set; }

    public float KneeBack_m { get; set; }

    /// <summary>Likewise the elbows, for something ahead at elbow height (m): out to the sides, level, instead of into it.</summary>
    public float ElbowReach_m { get; set; }

    public float ElbowClose_m { get; set; }

    /// <summary>The heel lifts by up to this much late in a foot's time down, starting this far behind the hip and fully up this much further; the toes come up this much to land.</summary>
    public float HeelOff_deg { get; set; }

    public float HeelOffFrom_m { get; set; }

    public float HeelOffOver_m { get; set; }

    public float ToeUp_deg { get; set; }

    /// <summary>The hips sit this far below their rest height, so the knees are never locked straight.</summary>
    public float SoftKnees_m { get; set; }

    public float RunSink_m { get; set; }

    /// <summary>The hips sway this far over the foot that's down, turn this much with the stride and roll this much over the foot in the air.</summary>
    public float Sway_m { get; set; }

    public float HipTurn_deg { get; set; }

    public float HipRoll_deg { get; set; }

    /// <summary>The upper body leans forward this much per m/s, at most this much.</summary>
    public float LeanPerSpeed_deg { get; set; }

    public float MaxLean_deg { get; set; }

    /// <summary>Legs reach this share of their length at full stretch; a step lands at most this many leg lengths from its hip; the hips drop at most this far to let the legs reach.</summary>
    public float MaxStretch { get; set; }

    public float MaxStep { get; set; }

    public float MaxReachDrop_m { get; set; }

    /// <summary>The hips' drop further than the crouch's, for the legs' reach, speeds up and slows down no harder than this (m/s²).</summary>
    public float ReachDropAccel_mps2 { get; set; } = 20f;

    /// <summary>... back up no harder than this where it's the legs' reach that held them down (m/s²).</summary>
    public float ReachDropUpAccel_mps2 { get; set; } = 12f;

    /// <summary>The steps think at this rate (Hz), whatever the frame rate: a slow frame is several of their ticks.</summary>
    public float Tick_hz { get; set; } = 120f;

    /// <summary>The stride's bob and sway follow the steps' cycle on a spring this slow (s): it jumps when a dragged foot steps at once.</summary>
    public float BobFollow_s { get; set; } = 0.12f;

    /// <summary>A planted foot the body pulls along faster than this (out of reach: a reversal, a sharp change of pace) steps at once instead of skating.</summary>
    public float StepWhenDragged_mps { get; set; } = 0.4f;

    /// <summary>Meanwhile, with the other foot in the air, the gait cycle runs this many times as fast (that foot lands sooner).</summary>
    public float DraggedHurry { get; set; } = 2.5f;

    /// <summary>A foot lands on ground at most this far above or below the body's own floor (a stair tread, a kerb), else on the body's floor.</summary>
    public float StepUp_m { get; set; }

    public float StepDown_m { get; set; }

    /// <summary>In the air the feet tuck up this far; sliding, the lead foot reaches this far ahead.</summary>
    public float TuckLift_m { get; set; }

    public float SlideReach_m { get; set; }

    /// <summary>How quickly the body's measured velocity follows its movement (s).</summary>
    public float VelocitySmoothing_s { get; set; }

    public void Validate(Validator v)
    {
        if (Gaits.Length < 2)
        {
            v.Error(nameof(Gaits), "needs at least two rows");
        }

        for (int i = 0; i < Gaits.Length; i++)
        {
            Gaits[i].Validate(v.Item(nameof(Gaits), i));
            if (i > 0 && Gaits[i].Speed_mps <= Gaits[i - 1].Speed_mps)
            {
                v.Item(nameof(Gaits), i).Error(nameof(GaitRowDef.Speed_mps), "speeds must rise down the table");
            }
        }

        v.InRange(nameof(CrouchCadence), CrouchCadence, 0.2, 2);
        v.InRange(nameof(CrouchLift), CrouchLift, 0, 2);
        v.InRange(nameof(StanceWidth_m), StanceWidth_m, 0, 0.8);
        v.InRange(nameof(CrouchStanceWidth_m), CrouchStanceWidth_m, 0, 0.8);
        v.InRange(nameof(Stagger_m), Stagger_m, 0, 0.8);
        v.InRange(nameof(CrouchStagger_m), CrouchStagger_m, 0, 0.8);
        v.InRange(nameof(Blade_deg), Blade_deg, 0, 60);
        v.InRange(nameof(ToeOut_deg), ToeOut_deg, 0, 30);
        v.InRange(nameof(MaxTwist_deg), MaxTwist_deg, 0, 90);
        v.InRange(nameof(TravelTwist), TravelTwist, 0, 1);
        v.InRange(nameof(BackOff_deg), BackOff_deg, 90, 180);
        v.InRange(nameof(LegTurnRate_degps), LegTurnRate_degps, 10, 3600);
        v.InRange(nameof(HipGive_deg), HipGive_deg, 0, 60);
        v.InRange(nameof(SettleDistance_m), SettleDistance_m, 0.02, 1);
        v.InRange(nameof(SettleTwist_deg), SettleTwist_deg, 5, 90);
        v.InRange(nameof(SettleStep_s), SettleStep_s, 0.05, 2);
        v.InRange(nameof(SettleLift_m), SettleLift_m, 0, 0.3);
        v.InRange(nameof(StopFrom_mps), StopFrom_mps, 0.3, 10);
        v.InRange(nameof(StopWindow_s), StopWindow_s, 0, 3);
        v.InRange(nameof(StopTolerance_m), StopTolerance_m, 0.01, 1);
        v.InRange(nameof(StopStep_s), StopStep_s, 0.05, 1);
        v.InRange(nameof(StopLift_m), StopLift_m, 0, 0.3);
        v.InRange(nameof(StopDip_m), StopDip_m, 0, 0.15);
        v.InRange(nameof(StopLean_deg), StopLean_deg, 0, 20);
        v.InRange(nameof(StopDipIn_s), StopDipIn_s, 0.01, 1);
        v.InRange(nameof(StopSettle_s), StopSettle_s, 0.02, 2);
        v.InRange(nameof(KneeReach_m), KneeReach_m, 0.1, 1.5);
        v.InRange(nameof(KneeClose_m), KneeClose_m, 0, KneeReach_m - 0.01);
        v.InRange(nameof(KneeBack_m), KneeBack_m, 0, 0.4);
        v.InRange(nameof(ElbowReach_m), ElbowReach_m, 0.1, 1.5);
        v.InRange(nameof(ElbowClose_m), ElbowClose_m, 0, ElbowReach_m - 0.01);
        v.InRange(nameof(WeightEveryMin_s), WeightEveryMin_s, 0.2, 60);
        v.InRange(nameof(WeightEveryMax_s), WeightEveryMax_s, WeightEveryMin_s, 120);
        v.InRange(nameof(WeightShift_s), WeightShift_s, 0.05, 5);
        v.InRange(nameof(WeightSway_m), WeightSway_m, 0, 0.1);
        v.InRange(nameof(WeightRoll_deg), WeightRoll_deg, 0, 10);
        if (StopFull_mps <= StopFrom_mps)
        {
            v.Error(nameof(StopFull_mps), $"must be more than stopFrom_mps ({StopFrom_mps})");
        }
        v.InRange(nameof(HeelOff_deg), HeelOff_deg, 0, 70);
        v.InRange(nameof(HeelOffFrom_m), HeelOffFrom_m, -0.5, 1);
        v.InRange(nameof(HeelOffOver_m), HeelOffOver_m, 0.01, 1);
        v.InRange(nameof(ToeUp_deg), ToeUp_deg, 0, 40);
        v.InRange(nameof(SoftKnees_m), SoftKnees_m, 0, 0.2);
        v.InRange(nameof(RunSink_m), RunSink_m, 0, 0.2);
        v.InRange(nameof(Sway_m), Sway_m, 0, 0.1);
        v.InRange(nameof(HipTurn_deg), HipTurn_deg, 0, 30);
        v.InRange(nameof(HipRoll_deg), HipRoll_deg, 0, 20);
        v.InRange(nameof(LeanPerSpeed_deg), LeanPerSpeed_deg, 0, 10);
        v.InRange(nameof(MaxLean_deg), MaxLean_deg, 0, 40);
        v.InRange(nameof(MaxStretch), MaxStretch, 0.8, 1.0);
        v.InRange(nameof(MaxStep), MaxStep, 0.2, 2);
        v.InRange(nameof(MaxReachDrop_m), MaxReachDrop_m, 0, 0.6);
        v.InRange(nameof(ReachDropAccel_mps2), ReachDropAccel_mps2, 1, 1000);
        v.InRange(nameof(ReachDropUpAccel_mps2), ReachDropUpAccel_mps2, 1, 1000);
        v.InRange(nameof(Tick_hz), Tick_hz, 30, 480);
        v.InRange(nameof(BobFollow_s), BobFollow_s, 0.01, 0.5);
        v.InRange(nameof(StepWhenDragged_mps), StepWhenDragged_mps, 0.05, 5);
        v.InRange(nameof(DraggedHurry), DraggedHurry, 1, 6);
        v.InRange(nameof(StepUp_m), StepUp_m, 0, 0.6);
        v.InRange(nameof(StepDown_m), StepDown_m, 0, 0.8);
        v.InRange(nameof(TuckLift_m), TuckLift_m, 0, 0.6);
        v.InRange(nameof(SlideReach_m), SlideReach_m, 0, 1);
        v.InRange(nameof(VelocitySmoothing_s), VelocitySmoothing_s, 0.005, 1);
    }
}

/// <summary>
/// The gait at one speed: cycles a second (a cycle is two steps), the share of the cycle each foot is
/// in the air (under half is a walk, both feet down between steps; over half a run, both off the
/// ground between them), how high a foot lifts, where it lands (as a share of the ground the body
/// covers while the foot is down: 0.5 puts it under the hip halfway through), and the hips' bob.
/// </summary>
public sealed class GaitRowDef : IValidatable
{
    public float Speed_mps { get; set; }

    public float Cadence_hz { get; set; }

    public float Swing { get; set; }

    public float Lift_m { get; set; }

    public float LandAhead { get; set; }

    public float Bob_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Speed_mps), Speed_mps, 0, 15);
        v.InRange(nameof(Cadence_hz), Cadence_hz, 0.2, 4);
        v.InRange(nameof(Swing), Swing, 0.2, 0.85);
        v.InRange(nameof(Lift_m), Lift_m, 0, 0.6);
        v.InRange(nameof(LandAhead), LandAhead, 0, 1);
        v.InRange(nameof(Bob_m), Bob_m, 0, 0.15);
    }
}

/// <summary>
/// Movement clips (GLBs from the art pipeline, each one in-place clip on the generator's rig), fitted
/// to every model by bone name. Any can be left out.
/// </summary>
public sealed class CharacterClipsDef
{
    [Optional]
    public string? Walk { get; set; }

    [Optional]
    public string? Run { get; set; }

    [Optional]
    public string? CrouchWalk { get; set; }
}

/// <summary>
/// The light at a place: the sun, the sky, the shade, the haze far off, how rooms are lit and how the picture is toned.
/// presentation.jsonc <c>lighting</c> is the base, and <c>lightingByPlace</c> what each place changes
/// (<see cref="PresentationDef.LightingAt"/>).
/// </summary>
public sealed class LightingDef : IValidatable
{
    /// <summary>Sun height above the horizon.</summary>
    public float SunElevation_deg { get; set; }

    /// <summary>Compass bearing of the sun: 0 = north, 90 = east, 180 = south, 270 = west.</summary>
    public float SunAzimuth_deg { get; set; }

    public string SunColor { get; set; } = "";

    public float SunEnergy { get; set; }

    public float SunShadowBlur { get; set; }

    public string SkyTopColor { get; set; } = "";

    public string SkyHorizonColor { get; set; } = "";

    /// <summary>How quickly the sky goes from its horizon colour to its top colour: lower keeps the pale band low.</summary>
    public float SkyCurve { get; set; }

    /// <summary>How bright the sky itself is drawn (and so how much light it sheds).</summary>
    public float SkyEnergy { get; set; }

    public SunGlowDef SunGlow { get; set; } = new();

    /// <summary>What the sky's light bounces up off (the underside of the sky, below the haze).</summary>
    public string GroundColor { get; set; } = "";

    /// <summary>0 = clear sky, 1 = fully overcast.</summary>
    public float CloudCover { get; set; }

    /// <summary>How bright the shade is: the light that comes from everywhere but the sun.</summary>
    public float AmbientEnergy { get; set; }

    /// <summary>
    /// The shade's own colour, and the share of its light that's the sky's instead (0-1): all sky turns the shade blue
    /// under a blue sky, none lights every side of a thing alike.
    /// </summary>
    public string AmbientColor { get; set; } = "";

    public float AmbientSkyShare { get; set; }

    public PhoneLightDef OnPhone { get; set; } = new();

    public HazeDef Haze { get; set; } = new();

    public ToneDef Tone { get; set; } = new();

    public GlowDef Glow { get; set; } = new();

    public RoomLightDef Rooms { get; set; } = new();

    public CloudsDef Clouds { get; set; } = new();

    public VolumetricFogDef VolumetricFog { get; set; } = new();

    /// <summary>
    /// This light with <paramref name="changes"/> laid over it: the same keys, only those that differ, and inside a block
    /// only that block's keys that differ. A key the light hasn't got is an error, as it is anywhere in the data.
    /// </summary>
    public LightingDef With(JsonElement changes)
    {
        JsonObject whole = JsonSerializer.SerializeToNode(this, Jsonc.Options)!.AsObject();
        Lay(changes, whole);
        return whole.Deserialize<LightingDef>(Jsonc.Options)!;
    }

    private static void Lay(JsonElement changes, JsonObject over)
    {
        if (changes.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("each place takes the lighting keys it changes, in { }");
        }

        foreach (JsonProperty change in changes.EnumerateObject())
        {
            if (change.Value.ValueKind == JsonValueKind.Object && over[change.Name] is JsonObject block)
            {
                Lay(change.Value, block);
            }
            else
            {
                over[change.Name] = JsonNode.Parse(change.Value.GetRawText());
            }
        }
    }

    public void Validate(Validator v)
    {
        SunGlow.Validate(v.Scope(nameof(SunGlow)));
        OnPhone.Validate(v.Scope(nameof(OnPhone)));
        Haze.Validate(v.Scope(nameof(Haze)));
        Tone.Validate(v.Scope(nameof(Tone)));
        Glow.Validate(v.Scope(nameof(Glow)));
        Rooms.Validate(v.Scope(nameof(Rooms)));
        Clouds.Validate(v.Scope(nameof(Clouds)));
        VolumetricFog.Validate(v.Scope(nameof(VolumetricFog)));
        v.InRange(nameof(SunElevation_deg), SunElevation_deg, 1, 89);
        v.InRange(nameof(SunAzimuth_deg), SunAzimuth_deg, 0, 360);
        v.InRange(nameof(SunEnergy), SunEnergy, 0, 16);
        v.InRange(nameof(SunShadowBlur), SunShadowBlur, 0, 8);
        v.InRange(nameof(SkyCurve), SkyCurve, 0.01, 1);
        v.InRange(nameof(SkyEnergy), SkyEnergy, 0, 8);
        v.InRange(nameof(CloudCover), CloudCover, 0, 1);
        v.InRange(nameof(AmbientEnergy), AmbientEnergy, 0, 16);
        v.InRange(nameof(AmbientSkyShare), AmbientSkyShare, 0, 1);
        foreach ((string key, string value) in new[]
                 {
                     (nameof(SunColor), SunColor), (nameof(SkyTopColor), SkyTopColor), (nameof(SkyHorizonColor), SkyHorizonColor),
                     (nameof(GroundColor), GroundColor), (nameof(AmbientColor), AmbientColor),
                 })
        {
            TrainingGroundDef.Colour(v, key, value);
        }
    }
}

/// <summary>The sun as the sky draws it: its disc's width, and the glow round it (how far it reaches, how strong).</summary>
public sealed class SunGlowDef : IValidatable
{
    public float Disc_deg { get; set; }

    public float Reach_deg { get; set; }

    public float Strength { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Disc_deg), Disc_deg, 0, 10);
        v.InRange(nameof(Reach_deg), Reach_deg, 1, 90);
        v.InRange(nameof(Strength), Strength, 0, 4);
    }
}

/// <summary>
/// The shares of the sun's light and the shade's that the Compatibility renderer (phones) draws with: it adds the sun to
/// the shade in the screen's colours, not in light, which would otherwise wash out everything in the sun.
/// </summary>
public sealed class PhoneLightDef : IValidatable
{
    public float Sun { get; set; }

    public float Shade { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Sun), Sun, 0, 2);
        v.InRange(nameof(Shade), Shade, 0, 2);
    }
}

/// <summary>
/// The haze far off: nothing nearer than <see cref="From_m"/>, thickening to <see cref="Most"/> (0-1) at
/// <see cref="To_m"/>, slower at first the higher <see cref="Curve"/> is. The edge of the world goes into it, so the sky
/// below the horizon is its colour too; <see cref="SkyShare"/> is how much of it is the sky's colour that way instead.
/// </summary>
public sealed class HazeDef : IValidatable
{
    public string Color { get; set; } = "";

    public float From_m { get; set; }

    public float To_m { get; set; }

    public float Curve { get; set; }

    public float Most { get; set; }

    public float SkyShare { get; set; }

    public void Validate(Validator v)
    {
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(From_m), From_m, 0, 5000);
        v.InRange(nameof(To_m), To_m, From_m + 1f, 10000);
        v.InRange(nameof(Curve), Curve, 0.1, 8);
        v.InRange(nameof(Most), Most, 0, 1);
        v.InRange(nameof(SkyShare), SkyShare, 0, 1);
    }
}

/// <summary>
/// How the light is turned into the picture's colours: the curve it's fitted to the screen with, the brightness that
/// reads as pure white, the exposure, and the colours' strength and contrast after it (1 = as they come).
/// </summary>
public sealed class ToneDef : IValidatable
{
    public string Curve { get; set; } = "";

    public float White { get; set; }

    public float Exposure { get; set; }

    public float Saturation { get; set; }

    public float Contrast { get; set; }

    public Godot.Environment.ToneMapper Mapper => Curve switch
    {
        "linear" => Godot.Environment.ToneMapper.Linear,
        "reinhard" => Godot.Environment.ToneMapper.Reinhardt,
        "filmic" => Godot.Environment.ToneMapper.Filmic,
        "agx" => Godot.Environment.ToneMapper.Agx,
        _ => Godot.Environment.ToneMapper.Aces,
    };

    public void Validate(Validator v)
    {
        if (Curve is not ("linear" or "reinhard" or "filmic" or "aces" or "agx"))
        {
            v.Error(nameof(Curve), $"'{Curve}' is not one of linear, reinhard, filmic, aces, agx");
        }

        v.InRange(nameof(White), White, 1, 32);
        v.InRange(nameof(Exposure), Exposure, 0.05, 16);
        v.InRange(nameof(Saturation), Saturation, 0, 3);
        v.InRange(nameof(Contrast), Contrast, 0.2, 3);
    }
}

/// <summary>
/// The glow round what's brighter than the screen can show, on the presets that turn it on: how strong, how much
/// everything glows a little (bloom), and how bright a thing has to be (1 = white in full light).
/// </summary>
public sealed class GlowDef : IValidatable
{
    public float Intensity { get; set; }

    public float Bloom { get; set; }

    public float Threshold { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Intensity), Intensity, 0, 4);
        v.InRange(nameof(Bloom), Bloom, 0, 1);
        v.InRange(nameof(Threshold), Threshold, 0, 8);
    }
}

/// <summary>
/// How rooms are lit where no light of their own reaches (LevelBuilder's probe for each indoor area): the colour, how
/// bright the darkest is and how much a fully lit one (a kit building's area "light" of 1) has on top, and how much a
/// room's surfaces mirror it. The rooms' "light" in the kit is gameplay (bots see worse in the dark), so brightening
/// the look is done here.
/// </summary>
public sealed class RoomLightDef : IValidatable
{
    public string Color { get; set; } = "";

    public float Least { get; set; }

    public float PerLight { get; set; }

    /// <summary>What some rooms have on top, by area name: those whose walls are too dark for the light the rest have.</summary>
    public Dictionary<string, float> Extra { get; set; } = new();

    public float Reflections { get; set; }

    /// <summary>
    /// How far outside a room its light fades out (through a doorway, into the next room's or the daylight). The engine
    /// fades a probe inside its box, so the box is this much bigger than the room all round: its walls, floor and ceiling
    /// have all of its light.
    /// </summary>
    public float Blend_m { get; set; }

    public float EnergyFor(string area, float light) => Least + PerLight * light + Extra.GetValueOrDefault(area);

    public void Validate(Validator v)
    {
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(Least), Least, 0, 8);
        v.InRange(nameof(PerLight), PerLight, 0, 8);
        foreach ((string area, float extra) in Extra)
        {
            v.InRange($"{nameof(Extra)}.{area}", extra, -4, 8);
        }

        v.InRange(nameof(Reflections), Reflections, 0, 2);
        v.InRange(nameof(Blend_m), Blend_m, 0, 10);
    }
}

/// <summary>
/// The volumetric fog of the presets that turn it on (Ultra): how thick it is per metre, how far from the
/// camera it reaches, its colour (sRGB), and how much it veils the sky (0: not at all, so the sky overhead
/// stays clear and the depth fog alone hazes the horizon; 1: as much as anything that far away).
/// </summary>
public sealed class VolumetricFogDef : IValidatable
{
    public float Density { get; set; }

    public float Length_m { get; set; }

    public string Albedo { get; set; } = "";

    public float SkyAffect { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Density), Density, 0, 0.1);
        v.InRange(nameof(Length_m), Length_m, 8, 1024);
        TrainingGroundDef.Colour(v, nameof(Albedo), Albedo);
        v.InRange(nameof(SkyAffect), SkyAffect, 0, 1);
    }
}

/// <summary>
/// The deck of cloud drifting over the sky (game/world/CloudDeck.cs): its height, the size of its noise's
/// tile on it (bigger makes bigger clouds), the wind moving it ([x, z] m/s: +x east, +z south), how
/// opaque the thickest cloud is, its lit and shaded colours (sRGB), how tall the clouds stand and how puffy their edges
/// are (0-1), the noise's seed, and the thin, still, high cloud painted on the sky behind them: how strongly it shows
/// (0-1), how much of the sky it covers, and the heights in the sky (degrees above the horizon) it fades out between,
/// before it pinches to a smear overhead. How much sky the deck covers is the lighting's cloudCover.
/// </summary>
public sealed class CloudsDef : IValidatable
{
    public float Height_m { get; set; }

    public float Tile_m { get; set; }

    public float[] Wind_mps { get; set; } = System.Array.Empty<float>();

    public float Opacity { get; set; }

    public string LitColor { get; set; } = "";

    public string ShadeColor { get; set; } = "";

    /// <summary>How much brighter than white the sunlit cloud is drawn, before the tone curve.</summary>
    public float Brightness { get; set; }

    public float Tall_m { get; set; }

    public float Puff { get; set; }

    public int Seed { get; set; }

    public float HighLayer { get; set; }

    public float HighLayerCover { get; set; }

    public float[] HighLayerFade_deg { get; set; } = System.Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Height_m), Height_m, 200, 5000);
        v.InRange(nameof(Tile_m), Tile_m, 200, 20000);
        if (Wind_mps.Length != 2 || System.MathF.Abs(Wind_mps[0]) > 60f || System.MathF.Abs(Wind_mps[1]) > 60f)
        {
            v.Error(nameof(Wind_mps), "takes [x, z], each within ±60 m/s");
        }

        v.InRange(nameof(Opacity), Opacity, 0, 1);
        TrainingGroundDef.Colour(v, nameof(LitColor), LitColor);
        TrainingGroundDef.Colour(v, nameof(ShadeColor), ShadeColor);
        v.InRange(nameof(Brightness), Brightness, 0.1, 8);
        v.InRange(nameof(Tall_m), Tall_m, 10, 3000);
        v.InRange(nameof(Puff), Puff, 0, 1);
        v.InRange(nameof(Seed), Seed, 0, 1000000);
        v.InRange(nameof(HighLayer), HighLayer, 0, 1);
        v.InRange(nameof(HighLayerCover), HighLayerCover, 0, 1);
        FlockDef.Pair(v, nameof(HighLayerFade_deg), HighLayerFade_deg, 0f, 90f);
    }
}

public sealed class InputDef : IValidatable
{
    public const string File = "input.jsonc";

    public float Deadzone { get; set; }

    public InputActionDef[] Actions { get; set; } = System.Array.Empty<InputActionDef>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Deadzone), Deadzone, 0, 0.95);
        for (int i = 0; i < Actions.Length; i++)
        {
            Actions[i].Validate(v.Item(nameof(Actions), i));
        }
    }
}

public sealed class InputActionDef : IValidatable
{
    public string Name { get; set; } = "";

    /// <summary>What the settings call it ("Move forward"); without one, its name with spaces.</summary>
    [Optional]
    public string Label { get; set; } = "";

    /// <summary>Which list the settings show it in: "movement", "combat" or "shortcuts".</summary>
    [Optional]
    public string Group { get; set; } = "shortcuts";

    public string Display => Label.Length > 0 ? Label : char.ToUpperInvariant(Name[0]) + Name[1..].Replace('_', ' ');

    /// <summary>Godot key names (physical, layout-independent), e.g. "W", "Shift", "F1".</summary>
    [Optional]
    public string[]? Keys { get; set; }

    /// <summary>Mouse buttons: "Left", "Right", "Middle", "WheelUp"…</summary>
    [Optional]
    public string[]? Mouse { get; set; }

    /// <summary>Gamepad buttons (SDL layout, so Xbox and PlayStation both work): "A", "Y", "LeftStick", "DpadUp"…</summary>
    [Optional]
    public string[]? Buttons { get; set; }

    /// <summary>Gamepad axes with direction: "LeftY-", "TriggerRight+"…</summary>
    [Optional]
    public string[]? Axes { get; set; }

    [Optional]
    public float Deadzone { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Name), Name);
        v.InRange(nameof(Deadzone), Deadzone, 0, 0.95);
        if (Group is not ("movement" or "combat" or "others" or "shortcuts"))
        {
            v.Error(nameof(Group), $"'{Group}' is not movement, combat, others or shortcuts");
        }

        // The settings show two keyboard-and-mouse bindings and one pad binding for each action.
        if ((Keys?.Length ?? 0) + (Mouse?.Length ?? 0) > 2)
        {
            v.Error(nameof(Keys), "more than two keyboard and mouse bindings (the settings have room for two)");
        }

        if ((Buttons?.Length ?? 0) + (Axes?.Length ?? 0) > 1)
        {
            v.Error(nameof(Buttons), "more than one pad binding (the settings have room for one)");
        }
    }

    /// <summary>Its bindings as text (<see cref="Binding"/>): keys, then mouse buttons, then the pad's button or axis.</summary>
    public IReadOnlyList<string> Bindings =>
        (Keys ?? System.Array.Empty<string>()).Select(k => "key:" + k)
        .Concat((Mouse ?? System.Array.Empty<string>()).Select(m => "mouse:" + m))
        .Concat((Buttons ?? System.Array.Empty<string>()).Select(b => "pad:" + b))
        .Concat((Axes ?? System.Array.Empty<string>()).Select(a => "axis:" + a))
        .ToArray();
}

#pragma warning restore CA1707

/// <summary>Distant tree lines around compound levels.</summary>
public sealed class HorizonDef : IValidatable
{
    public string Color { get; set; } = "";

    public HorizonRingDef[] Rings { get; set; } = System.Array.Empty<HorizonRingDef>();

    /// <summary>The picture of a wood's edge the rings are made of (silhouettes in <see cref="Color"/> without it).</summary>
    [Optional]
    public string? Picture { get; set; }

    /// <summary>The country rising round the place.</summary>
    [Optional]
    public HillsDef? Hills { get; set; }

    /// <summary>Buildings far off among the trees, and their colour (looks only).</summary>
    [Optional]
    public LandmarkDef[]? Landmarks { get; set; }

    [Optional]
    public string? LandmarkColor { get; set; }

    /// <summary>How the smoke off the chimneys marked "smoke" drifts and looks.</summary>
    [Optional]
    public SmokeDef? Smoke { get; set; }

    public void Validate(Validator v)
    {
        if (!Godot.Color.HtmlIsValid(Color))
        {
            v.Error(nameof(Color), $"'{Color}' is not a valid colour");
        }

        for (int i = 0; i < Rings.Length; i++)
        {
            Rings[i].Validate(v.Item(nameof(Rings), i));
        }

        for (int i = 0; Landmarks is not null && i < Landmarks.Length; i++)
        {
            Landmarks[i].Validate(v.Item(nameof(Landmarks), i));
        }

        Smoke?.Validate(v.Scope(nameof(Smoke)));
        Hills?.Validate(v.Scope(nameof(Hills)));
        if (LandmarkColor is not null && !Godot.Color.HtmlIsValid(LandmarkColor))
        {
            v.Error(nameof(LandmarkColor), $"'{LandmarkColor}' is not a valid colour");
        }
    }
}

/// <summary>
/// The country round a place on the horizon, fields and woods rising into low hills: from and to these distances from the
/// place's middle, as high as this (least and most) at the far edge, the hills and the fields about these sizes across, the
/// fields' three colours (two greens and a straw), and the share of it wooded and the woods' colour.
/// </summary>
public sealed class HillsDef : IValidatable
{
    public float From_m { get; set; }

    public float To_m { get; set; }

    public float[] Height_m { get; set; } = System.Array.Empty<float>();

    public float Size_m { get; set; }

    public float Fields_m { get; set; }

    public string[] FieldColors { get; set; } = System.Array.Empty<string>();

    public float Woods { get; set; }

    public string WoodColor { get; set; } = "";

    public void Validate(Validator v)
    {
        v.InRange(nameof(From_m), From_m, 100, 5000);
        v.InRange(nameof(To_m), To_m, From_m + 50, 5000);
        FlockDef.Pair(v, nameof(Height_m), Height_m, 0f, 400f);
        v.InRange(nameof(Size_m), Size_m, 1, 2000);
        v.InRange(nameof(Fields_m), Fields_m, 10, 1000);
        v.InRange(nameof(Woods), Woods, 0, 1);
        if (FieldColors.Length != 3)
        {
            v.Error(nameof(FieldColors), "takes three colours");
        }

        foreach (string c in FieldColors)
        {
            TrainingGroundDef.Colour(v, nameof(FieldColors), c);
        }

        TrainingGroundDef.Colour(v, nameof(WoodColor), WoodColor);
    }
}

/// <summary>
/// How the ground's patches and tracks run into the ground round them (game/world/GroundEdges.cs), instead of stopping at a
/// ruled line.
/// </summary>
public sealed class GroundEdgesDef : IValidatable
{
    /// <summary>The materials with ragged edges, by id; patches of any other keep straight ones.</summary>
    public string[] Ragged { get; set; } = System.Array.Empty<string>();

    /// <summary>A patch starts thinning this far inside its edge, and is gone this far outside.</summary>
    public float Inset_m { get; set; }

    public float Outset_m { get; set; }

    /// <summary>The same for a track's verges.</summary>
    public float RoadInset_m { get; set; }

    public float RoadOutset_m { get; set; }

    /// <summary>How solid a track is between its ruts, by its material's id (1 as solid as in them; whole for one not listed).</summary>
    public Dictionary<string, float> RoadMiddle { get; set; } = new();

    /// <summary>How far each rut is from a track's middle, how wide, and how dark against the rest of it.</summary>
    public float Rut_m { get; set; }

    public float RutWidth_m { get; set; }

    public float RutShade { get; set; }

    /// <summary>How far over the ground a track is drawn.</summary>
    public float Lift_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Inset_m), Inset_m, 0, 5);
        v.InRange(nameof(Outset_m), Outset_m, 0, 5);
        v.InRange(nameof(RoadInset_m), RoadInset_m, 0, 2);
        v.InRange(nameof(RoadOutset_m), RoadOutset_m, 0, 2);
        v.InRange(nameof(Rut_m), Rut_m, 0.2, 3);
        v.InRange(nameof(RutWidth_m), RutWidth_m, 0.05, 2);
        v.InRange(nameof(RutShade), RutShade, 0, 1);
        v.InRange(nameof(Lift_m), Lift_m, 0, 0.05);
        foreach ((string material, float middle) in RoadMiddle)
        {
            if (middle < 0f || middle > 1f)
            {
                v.Error(nameof(RoadMiddle), $"'{material}': {middle} is outside 0–1");
            }
        }
    }
}

/// <summary>
/// A building far off on the horizon, a silhouette in the fog: a chimney, a shed with a sawtooth roof,
/// a gasholder's frame or a block of flats, at a compass bearing (0 north, 90 east) and distance from
/// the place's middle, this tall and this wide.
/// </summary>
public sealed class LandmarkDef : IValidatable
{
    public static readonly string[] Kinds = { "chimney", "shed", "gasholder", "flats" };

    public string Kind { get; set; } = "";

    public float Bearing_deg { get; set; }

    public float Distance_m { get; set; }

    public float Height_m { get; set; }

    public float Width_m { get; set; }

    /// <summary>A chimney with smoke drifting off it (the horizon's "smoke").</summary>
    [Optional]
    public bool Smoke { get; set; }

    public void Validate(Validator v)
    {
        if (System.Array.IndexOf(Kinds, Kind) < 0)
        {
            v.Error(nameof(Kind), $"'{Kind}' must be one of {string.Join(", ", Kinds)}");
        }

        v.InRange(nameof(Bearing_deg), Bearing_deg, -360, 360);
        v.InRange(nameof(Distance_m), Distance_m, 100, 5000);
        v.InRange(nameof(Height_m), Height_m, 2, 300);
        v.InRange(nameof(Width_m), Width_m, 1, 400);
    }
}

/// <summary>
/// Smoke drifting off far chimneys (game/world/Horizon.cs): how fast it rises, the wind carrying it off
/// ([x, z] m/s: +x east, +z south), how long a puff lasts, how many are in the air, a puff's size leaving
/// the chimney and fading out (m), its colour (sRGB, as seen through the haze; it isn't fogged again) and
/// how opaque it is at most.
/// </summary>
public sealed class SmokeDef : IValidatable
{
    public float Rise_mps { get; set; }

    public float[] Wind_mps { get; set; } = System.Array.Empty<float>();

    public float Lifetime_s { get; set; }

    public int Puffs { get; set; }

    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    public string Color { get; set; } = "";

    public float Opacity { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Rise_mps), Rise_mps, 0, 20);
        if (Wind_mps.Length != 2 || !float.IsFinite(Wind_mps[0]) || !float.IsFinite(Wind_mps[1]) || System.MathF.Abs(Wind_mps[0]) > 30f || System.MathF.Abs(Wind_mps[1]) > 30f)
        {
            v.Error(nameof(Wind_mps), "must be [x, z] within ±30 m/s");
        }

        v.InRange(nameof(Lifetime_s), Lifetime_s, 1, 300);
        v.InRange(nameof(Puffs), Puffs, 1, 400);
        FlockDef.Pair(v, nameof(Size_m), Size_m, 0.5f, 200f);
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(Opacity), Opacity, 0, 1);
    }
}

public sealed class HorizonRingDef : IValidatable
{
    /// <summary>Distance from the level's centre.</summary>
    public float Radius_m { get; set; }

    public float MinHeight_m { get; set; }

    public float MaxHeight_m { get; set; }

    /// <summary>Share of the ring left as open country, 0..1.</summary>
    public float Gaps { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Radius_m), Radius_m, 100, 5000);
        v.InRange(nameof(MinHeight_m), MinHeight_m, 0.5, 200);
        v.InRange(nameof(MaxHeight_m), MaxHeight_m, MinHeight_m, 200);
        v.InRange(nameof(Gaps), Gaps, 0, 0.95);
    }
}

/// <summary>Paint on your mask after a break near your face (spec §1.3).</summary>
public sealed class MaskSprayViewDef : IValidatable
{
    /// <summary>How long the spray takes to clear.</summary>
    public float Duration_s { get; set; }

    /// <summary>Opacity of a full-strength spray (0..1).</summary>
    public float MaxOpacity { get; set; }

    /// <summary>Drops per spray at full strength.</summary>
    public int Drops { get; set; }

    /// <summary>Drop size as a share of the screen height.</summary>
    public float MinSize { get; set; }

    public float MaxSize { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Duration_s), Duration_s, 0.1, 20);
        v.InRange(nameof(MaxOpacity), MaxOpacity, 0, 1);
        v.InRange(nameof(Drops), Drops, 1, 32);
        v.InRange(nameof(MinSize), MinSize, 0.01, 2);
        v.InRange(nameof(MaxSize), MaxSize, MinSize, 2);
    }
}

/// <summary>The match HUD: top bar, kill feed, subtitles, pickup prompts, hit marker, callsigns and callouts.</summary>
/// <summary>How the objectives look (presentation.jsonc "objectives"): the marker colour, the case, the ways out and the room.</summary>
public sealed class ObjectivesViewDef : IValidatable
{
    public string Color { get; set; } = "";

    public float[] CaseSize_m { get; set; } = System.Array.Empty<float>();

    public string CaseColor { get; set; } = "";

    public string CaseLightColor { get; set; } = "";

    public float CaseLightRange_m { get; set; }

    public float CaseLightBlink_s { get; set; }

    public float BeamHeight_m { get; set; }

    public float BeamRadius_m { get; set; }

    public float BeamAlpha { get; set; }

    public float RoomOutlineWidth_m { get; set; }

    /// <summary>The HUD marks the case itself once you've seen it from within this; until then, its building.</summary>
    public float SeenWithin_m { get; set; }

    public float MarkerSize_px { get; set; }

    /// <summary>Capture the flag: the pole's height, the cloth (width, height), the base ring's radius (m).</summary>
    public float FlagPoleHeight_m { get; set; } = 2.2f;

    public float[] FlagSize_m { get; set; } = { 0.8f, 0.5f };

    public float FlagBaseRadius_m { get; set; } = 1.5f;

    /// <summary>VIP escort: the VIP's marker, its size and how far over their eyes (m).</summary>
    public float VipMarkerSize_m { get; set; } = 0.14f;

    public float VipMarkerAbove_m { get; set; } = 0.55f;

    public void Validate(Validator v)
    {
        foreach ((string key, string value) in new[] { (nameof(Color), Color), (nameof(CaseColor), CaseColor), (nameof(CaseLightColor), CaseLightColor) })
        {
            if (!Godot.Color.HtmlIsValid(value))
            {
                v.Error(key, $"'{value}' is not a valid colour");
            }
        }

        v.Vector(nameof(CaseSize_m), CaseSize_m);
        v.InRange(nameof(CaseLightRange_m), CaseLightRange_m, 0, 20);
        v.InRange(nameof(CaseLightBlink_s), CaseLightBlink_s, 0.1, 10);
        v.InRange(nameof(BeamHeight_m), BeamHeight_m, 1, 100);
        v.InRange(nameof(BeamRadius_m), BeamRadius_m, 0.05, 5);
        v.InRange(nameof(BeamAlpha), BeamAlpha, 0, 1);
        v.InRange(nameof(RoomOutlineWidth_m), RoomOutlineWidth_m, 0.01, 1);
        v.InRange(nameof(SeenWithin_m), SeenWithin_m, 1, 200);
        v.InRange(nameof(MarkerSize_px), MarkerSize_px, 4, 64);
        v.InRange(nameof(FlagPoleHeight_m), FlagPoleHeight_m, 0.5, 6);
        if (FlagSize_m.Length != 2 || FlagSize_m.Any(x => x <= 0f || x > 3f))
        {
            v.Error(nameof(FlagSize_m), "needs a width and a height, each over 0 and at most 3 m");
        }

        v.InRange(nameof(FlagBaseRadius_m), FlagBaseRadius_m, 0.3, 10);
        v.InRange(nameof(VipMarkerSize_m), VipMarkerSize_m, 0.02, 1);
        v.InRange(nameof(VipMarkerAbove_m), VipMarkerAbove_m, 0, 3);
    }
}

/// <summary>
/// Hit feedback (Phase 5, M5.1; presentation only): which balls whizz past (and show an arc), which breaks near you show
/// one, the arcs themselves, the hit markers, the moment you're hit, and paint on your own marker.
/// </summary>
public sealed class FeedbackDef : IValidatable
{
    /// <summary>A ball passing within this distance of your head whizzes past and shows an arc (m)...</summary>
    public float FlybyRadius_m { get; set; }

    /// <summary>...if it's going at least this fast (m/s): bounced and spent balls don't.</summary>
    public float FlybyMinSpeed_mps { get; set; }

    /// <summary>A ball breaking or bouncing on something within this distance of you shows an arc (m).</summary>
    public float NearBreak_m { get; set; }

    public IncomingArcsDef Arcs { get; set; } = new();

    public HitMarkersDef HitMarkers { get; set; } = new();

    public HitMomentDef HitMoment { get; set; } = new();

    public ViewModelPaintDef ViewModelPaint { get; set; } = new();

    public void Validate(Validator v)
    {
        v.InRange(nameof(FlybyRadius_m), FlybyRadius_m, 0.1, 10);
        v.InRange(nameof(FlybyMinSpeed_mps), FlybyMinSpeed_mps, 0, 200);
        v.InRange(nameof(NearBreak_m), NearBreak_m, 0, 20);
        Arcs.Validate(v.Scope(nameof(Arcs)));
        HitMarkers.Validate(v.Scope(nameof(HitMarkers)));
        HitMoment.Validate(v.Scope(nameof(HitMoment)));
        ViewModelPaint.Validate(v.Scope(nameof(ViewModelPaint)));
    }

    internal static void Colour(Validator v, string key, string colour)
    {
        if (!Godot.Color.HtmlIsValid(colour))
        {
            v.Error(key, $"'{colour}' is not a valid colour");
        }
    }
}

/// <summary>
/// The incoming-fire arcs round the crosshair: at most <see cref="Max"/>, paint from within <see cref="Merge_deg"/> of one
/// refreshing it; per kind (whizz, near break, bounce off you, the hit) how long it shows, how wide and thick it's drawn
/// and its colour; the ring's radius as a share of the screen's height.
/// </summary>
public sealed class IncomingArcsDef : IValidatable
{
    public int Max { get; set; }

    public float Merge_deg { get; set; }

    public float Radius { get; set; }

    public float[] Life_s { get; set; } = System.Array.Empty<float>();

    public float[] Width_deg { get; set; } = System.Array.Empty<float>();

    public float[] Thickness_px { get; set; } = System.Array.Empty<float>();

    public string[] Colors { get; set; } = System.Array.Empty<string>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Max), Max, 1, 32);
        v.InRange(nameof(Merge_deg), Merge_deg, 0, 90);
        v.InRange(nameof(Radius), Radius, 0.03, 0.45);
        Four(v, nameof(Life_s), Life_s, 0.1, 10);
        Four(v, nameof(Width_deg), Width_deg, 2, 120);
        Four(v, nameof(Thickness_px), Thickness_px, 1, 40);
        if (Colors.Length != 4)
        {
            v.Error(nameof(Colors), "needs four colours: whizz, near break, bounce off you, the hit");
        }

        foreach (string c in Colors)
        {
            FeedbackDef.Colour(v, nameof(Colors), c);
        }
    }

    private static void Four(Validator v, string key, float[] values, double min, double max)
    {
        if (values.Length != 4)
        {
            v.Error(key, "needs four values: whizz, near break, bounce off you, the hit");
            return;
        }

        foreach (float x in values)
        {
            v.InRange(key, x, min, max);
        }
    }
}

/// <summary>
/// The hit markers round the crosshair: how long one shows, its size, how big it starts (it settles to its size), its
/// stroke; the line under the crosshair after a put-out (how long, and how far below the middle); and the colours for a put-out, a ball that bounced off
/// (it doesn't count), a teammate put out and a target on the training ground.
/// </summary>
public sealed class HitMarkersDef : IValidatable
{
    public float Time_s { get; set; }

    public float Size_px { get; set; }

    public float Pop { get; set; }

    public float Thickness_px { get; set; }

    public float LineTime_s { get; set; }

    /// <summary>How far under the crosshair the put-out's line starts (px). Clear of where the subtitles sit.</summary>
    public float LineBelow_px { get; set; }

    public string OutColor { get; set; } = "";

    public string BounceColor { get; set; } = "";

    public string TeammateColor { get; set; } = "";

    public string TargetColor { get; set; } = "";

    public void Validate(Validator v)
    {
        v.InRange(nameof(Time_s), Time_s, 0.05, 5);
        v.InRange(nameof(Size_px), Size_px, 2, 80);
        v.InRange(nameof(Pop), Pop, 1, 4);
        v.InRange(nameof(Thickness_px), Thickness_px, 0.5, 12);
        v.InRange(nameof(LineTime_s), LineTime_s, 0.2, 10);
        v.InRange(nameof(LineBelow_px), LineBelow_px, 8, 80);
        FeedbackDef.Colour(v, nameof(OutColor), OutColor);
        FeedbackDef.Colour(v, nameof(BounceColor), BounceColor);
        FeedbackDef.Colour(v, nameof(TeammateColor), TeammateColor);
        FeedbackDef.Colour(v, nameof(TargetColor), TargetColor);
    }
}

/// <summary>
/// The moment you're hit: the view holds in your eyes for <see cref="Hold_s"/> (the flash, the colour draining, the
/// paint's colour flooding in from where it came), then eases out to the spectator's camera over <see cref="Ease_s"/>
/// while you walk off. Strengths are at the settings' full hit effect: how much colour drains, how strongly the paint's
/// colour tints the edge it came from, how dark the vignette goes, and what's left while you watch. HIT! is drawn this
/// big. The world's sound is muffled to <see cref="MuffleCutoff_hz"/> and opens up again over <see cref="MuffleRecover_s"/>.
/// </summary>
public sealed class HitMomentDef : IValidatable
{
    public float Hold_s { get; set; }

    public float Ease_s { get; set; }

    public float Flash_s { get; set; }

    public float Desaturate { get; set; }

    public float Tint { get; set; }

    public float Vignette { get; set; }

    public float Residual { get; set; }

    public float TextSize_px { get; set; }

    /// <summary>How far down the screen HIT! sits (its middle, a share of the screen's height).</summary>
    public float TextAt { get; set; } = 0.2f;

    public float MuffleCutoff_hz { get; set; }

    public float MuffleRecover_s { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Hold_s), Hold_s, 0, 3);
        v.InRange(nameof(Ease_s), Ease_s, 0.05, 5);
        v.InRange(nameof(Flash_s), Flash_s, 0, 1);
        v.InRange(nameof(Desaturate), Desaturate, 0, 1);
        v.InRange(nameof(Tint), Tint, 0, 1);
        v.InRange(nameof(Vignette), Vignette, 0, 1);
        v.InRange(nameof(Residual), Residual, 0, 1);
        v.InRange(nameof(TextSize_px), TextSize_px, 20, 400);
        v.InRange(nameof(TextAt), TextAt, 0.05, 0.95);
        v.InRange(nameof(MuffleCutoff_hz), MuffleCutoff_hz, 100, 20000);
        v.InRange(nameof(MuffleRecover_s), MuffleRecover_s, 0.05, 10);
    }
}

/// <summary>A spot on the first-person marker where paint can land: which part, and where ([right, up, forward] m, as viewModel's muzzleTip_m).</summary>
public sealed class PaintSpotDef : IValidatable
{
    public static readonly string[] Parts = { "barrel", "body", "loader", "tank" };

    public string Part { get; set; } = "";

    public float[] At_m { get; set; } = System.Array.Empty<float>();

    public void Validate(Validator v)
    {
        if (System.Array.IndexOf(Parts, Part) < 0)
        {
            v.Error(nameof(Part), $"'{Part}' isn't one of {string.Join(", ", Parts)}");
        }

        v.Vector(nameof(At_m), At_m);
    }
}

/// <summary>
/// Paint on your own marker: at most <see cref="Max"/> splats at once (the oldest goes); a ball breaking on cover within
/// <see cref="Reach_m"/> in front of you spatters it (each drop between the two sizes, m), a ball that puts you out by your
/// marker, loader or tank leaves a splat <see cref="LethalSize_m"/> across, and the paint runs down over <see cref="Run_s"/>.
/// </summary>
public sealed class ViewModelPaintDef : IValidatable
{
    public int Max { get; set; }

    public float Reach_m { get; set; }

    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    public float LethalSize_m { get; set; }

    public float Run_s { get; set; }

    /// <summary>Where paint can land on the marker: spots on its barrel, body, loader and tank.</summary>
    public PaintSpotDef[] Spots { get; set; } = System.Array.Empty<PaintSpotDef>();

    public void Validate(Validator v)
    {
        if (Spots.Length == 0)
        {
            v.Error(nameof(Spots), "needs at least one spot on the marker");
        }

        for (int i = 0; i < Spots.Length; i++)
        {
            Spots[i].Validate(v.Item(nameof(Spots), i));
        }

        v.InRange(nameof(Max), Max, 0, 16);
        v.InRange(nameof(Reach_m), Reach_m, 0, 5);
        if (Size_m.Length != 2)
        {
            v.Error(nameof(Size_m), "needs two sizes: the smallest drop and the largest");
        }
        else
        {
            v.InRange(nameof(Size_m), Size_m[0], 0.002, 0.2);
            v.InRange(nameof(Size_m), Size_m[1], Size_m[0], 0.2);
        }

        v.InRange(nameof(LethalSize_m), LethalSize_m, 0.01, 0.3);
        v.InRange(nameof(Run_s), Run_s, 0.1, 30);
    }
}

public sealed class HudDef : IValidatable
{
    public float IconSize_px { get; set; }

    public int KillFeedLines { get; set; }

    public float KillFeedTime_s { get; set; }

    public float SubtitleTime_s { get; set; }

    public float SubtitleRange_m { get; set; }

    public float PickupPromptRange_m { get; set; }

    /// <summary>Below this share of the loader (0-1), the gear panel's paint count turns amber and says LOW.</summary>
    public float LowPaint { get; set; }

    /// <summary>Playing with others: teammates' names this far over their heads (m), out to this distance (m).</summary>
    public float NameAbove_m { get; set; }

    public float NameRange_m { get; set; }

    /// <summary>A teammate's callout marks the spot this long (s).</summary>
    public float CalloutMark_s { get; set; }

    /// <summary>The chat in a round: its last lines, shown this long after they come (s).</summary>
    public int ChatLines { get; set; }

    public float ChatShow_s { get; set; }

    /// <summary>A round played again starts without its briefing: a line says what's being played, this long (s).</summary>
    public float RulesLine_s { get; set; }

    public string[] Callsigns { get; set; } = System.Array.Empty<string>();

    public CalloutsDef Callouts { get; set; } = new();

    public RefereeDef Referee { get; set; } = new();

    public RefereePacingDef RefereePacing { get; set; } = new();

    public void Validate(Validator v)
    {
        RefereePacing.Validate(v.Scope(nameof(RefereePacing)));
        v.InRange(nameof(IconSize_px), IconSize_px, 6, 64);
        v.InRange(nameof(KillFeedLines), KillFeedLines, 1, 20);
        v.InRange(nameof(KillFeedTime_s), KillFeedTime_s, 0.5, 60);
        v.InRange(nameof(SubtitleTime_s), SubtitleTime_s, 0.5, 30);
        v.InRange(nameof(SubtitleRange_m), SubtitleRange_m, 0, 500);
        v.InRange(nameof(PickupPromptRange_m), PickupPromptRange_m, 0, 50);
        v.InRange(nameof(LowPaint), LowPaint, 0, 1);
        v.InRange(nameof(NameAbove_m), NameAbove_m, 0, 3);
        v.InRange(nameof(NameRange_m), NameRange_m, 5, 500);
        v.InRange(nameof(CalloutMark_s), CalloutMark_s, 0.5, 30);
        v.InRange(nameof(ChatLines), ChatLines, 1, 20);
        v.InRange(nameof(ChatShow_s), ChatShow_s, 1, 120);
        v.InRange(nameof(RulesLine_s), RulesLine_s, 0, 30);
        if (Callsigns.Length < 9 || Callsigns.Distinct().Count() != Callsigns.Length)
        {
            v.Error(nameof(Callsigns), "needs at least nine different callsigns (one per opponent)");
        }

        Callouts.Validate(v.Scope(nameof(Callouts)));
        Referee.Validate(v.Scope(nameof(Referee)));
        string[] lines = Callouts.All.Concat(Referee.All).ToArray();
        foreach (IGrouping<string, string> clash in lines.GroupBy(Pb.Game.Audio.VoiceBank.Slug).Where(g => g.Distinct().Count() > 1))
        {
            v.Error(nameof(Callouts), $"lines {string.Join(" and ", clash.Distinct().Select(l => $"'{l}'"))} would share a voice file ({clash.Key})");
        }

        foreach (string line in lines.Where(l => Pb.Game.Audio.VoiceBank.Slug(l).Length == 0))
        {
            v.Error(nameof(Callouts), $"'{line}' has no words to name its voice file by");
        }
    }
}

/// <summary>
/// How much the referee says (hud.refereePacing): the cue the round starts on, which calls it makes, and how far apart.
/// After the play-test the referee says less: one line to start on, a minute's warning, and the room only once it's
/// settled.
/// </summary>
public sealed class RefereePacingDef : IValidatable
{
    private static readonly string[] Cues = { "soft", "horn", "none" };

    /// <summary>The sound the round starts on: "soft" (a quiet two-note knock), "horn" (the old breakout horn) or "none".</summary>
    public string StartCue { get; set; } = "soft";

    /// <summary>Say a start line ("Game on!") when the round goes live.</summary>
    public bool SayStart { get; set; } = true;

    /// <summary>Call "one minute left" (rounds over a minute and a half long).</summary>
    public bool OneMinute { get; set; } = true;

    /// <summary>Call "thirty seconds" (with two pips of the whistle).</summary>
    public bool ThirtySeconds { get; set; }

    /// <summary>The whistle when the round ends.</summary>
    public bool EndWhistle { get; set; } = true;

    /// <summary>Lines other than "you're out" and how the round went come at least this far apart (s); one that would come sooner isn't said.</summary>
    public float Gap_s { get; set; }

    /// <summary>A hold's room changing hands is called only once it has stayed so this long (s).</summary>
    public float RoomSettle_s { get; set; }

    /// <summary>... and the same call about the room not again within this (s).</summary>
    public float RoomRepeat_s { get; set; }

    public void Validate(Validator v)
    {
        if (!Cues.Contains(StartCue))
        {
            v.Error(nameof(StartCue), $"'{StartCue}' is not one of {string.Join(", ", Cues)}");
        }

        v.InRange(nameof(Gap_s), Gap_s, 0, 120);
        v.InRange(nameof(RoomSettle_s), RoomSettle_s, 0, 30);
        v.InRange(nameof(RoomRepeat_s), RoomRepeat_s, 0, 600);
    }
}

/// <summary>What the referee calls, by occasion (one line is picked per call): subtitles, and the referee's voice.</summary>
public sealed class RefereeDef : IValidatable
{
    public string[] Start { get; set; } = System.Array.Empty<string>();

    public string[] OneMinute { get; set; } = System.Array.Empty<string>();

    public string[] ThirtySeconds { get; set; } = System.Array.Empty<string>();

    public string[] TimeUp { get; set; } = System.Array.Empty<string>();

    public string[] YoureOut { get; set; } = System.Array.Empty<string>();

    public string[] Won { get; set; } = System.Array.Empty<string>();

    public string[] Lost { get; set; } = System.Array.Empty<string>();

    public string[] LastStanding { get; set; } = System.Array.Empty<string>();

    public string[] CaseOut { get; set; } = System.Array.Empty<string>();

    public string[] RoomHeld { get; set; } = System.Array.Empty<string>();

    public string[] RoomTaken { get; set; } = System.Array.Empty<string>();

    public string[] RoomContested { get; set; } = System.Array.Empty<string>();

    /// <summary>Every line, in order (the referee's script).</summary>
    public IEnumerable<string> All => Start.Concat(OneMinute).Concat(ThirtySeconds).Concat(TimeUp).Concat(YoureOut).Concat(Won).Concat(Lost)
        .Concat(LastStanding).Concat(CaseOut).Concat(RoomHeld).Concat(RoomTaken).Concat(RoomContested);

    public void Validate(Validator v)
    {
        foreach (System.Reflection.PropertyInfo p in typeof(RefereeDef).GetProperties().Where(p => p.PropertyType == typeof(string[])))
        {
            if (((string[])p.GetValue(this)!).Length == 0)
            {
                v.Error(p.Name, "needs at least one line");
            }
        }
    }
}

/// <summary>Lines bots shout, by occasion (one is picked per call).</summary>
public sealed class CalloutsDef : IValidatable
{
    public string[] Spotted { get; set; } = System.Array.Empty<string>();

    public string[] Lost { get; set; } = System.Array.Empty<string>();

    public string[] UnderFire { get; set; } = System.Array.Empty<string>();

    public string[] Refill { get; set; } = System.Array.Empty<string>();

    public string[] Hit { get; set; } = System.Array.Empty<string>();

    public string[] Flanking { get; set; } = System.Array.Empty<string>();

    public string[] Pushing { get; set; } = System.Array.Empty<string>();

    public string[] Moving { get; set; } = System.Array.Empty<string>();

    public string[] ManDown { get; set; } = System.Array.Empty<string>();

    public string[] CaseTaken { get; set; } = System.Array.Empty<string>();

    public string[] CaseDown { get; set; } = System.Array.Empty<string>();

    public string[] CaseAlarm { get; set; } = System.Array.Empty<string>();

    public string[] RoomAlarm { get; set; } = System.Array.Empty<string>();

    /// <summary>
    /// Capture the flag (your flag taken) and VIP escort (their VIP seen): lines from the ones above, already recorded
    /// (found by their words), so they're not in <see cref="All"/>.
    /// </summary>
    public string[] FlagAlarm { get; set; } = System.Array.Empty<string>();

    public string[] VipAlarm { get; set; } = System.Array.Empty<string>();

    /// <summary>Every line, in order (the bots' script).</summary>
    public IEnumerable<string> All => Spotted.Concat(Lost).Concat(UnderFire).Concat(Refill).Concat(Hit).Concat(Flanking).Concat(Pushing)
        .Concat(Moving).Concat(ManDown).Concat(CaseTaken).Concat(CaseDown).Concat(CaseAlarm).Concat(RoomAlarm);

    public string[] For(Pb.Sim.AI.CalloutKind kind) => kind switch
    {
        Pb.Sim.AI.CalloutKind.Spotted => Spotted,
        Pb.Sim.AI.CalloutKind.Lost => Lost,
        Pb.Sim.AI.CalloutKind.UnderFire => UnderFire,
        Pb.Sim.AI.CalloutKind.Refill => Refill,
        Pb.Sim.AI.CalloutKind.Hit => Hit,
        Pb.Sim.AI.CalloutKind.Flanking => Flanking,
        Pb.Sim.AI.CalloutKind.Pushing => Pushing,
        Pb.Sim.AI.CalloutKind.Moving => Moving,
        Pb.Sim.AI.CalloutKind.ManDown => ManDown,
        Pb.Sim.AI.CalloutKind.CaseTaken => CaseTaken,
        Pb.Sim.AI.CalloutKind.CaseDown => CaseDown,
        Pb.Sim.AI.CalloutKind.CaseAlarm => CaseAlarm,
        Pb.Sim.AI.CalloutKind.RoomAlarm => RoomAlarm,
        Pb.Sim.AI.CalloutKind.FlagAlarm => FlagAlarm,
        Pb.Sim.AI.CalloutKind.VipAlarm => VipAlarm,
        _ => System.Array.Empty<string>(),
    };

    public void Validate(Validator v)
    {
        foreach ((string name, string[] lines) in new[] { (nameof(Spotted), Spotted), (nameof(Lost), Lost), (nameof(UnderFire), UnderFire), (nameof(Refill), Refill), (nameof(Hit), Hit),
                     (nameof(Flanking), Flanking), (nameof(Pushing), Pushing), (nameof(Moving), Moving), (nameof(ManDown), ManDown),
                     (nameof(CaseTaken), CaseTaken), (nameof(CaseDown), CaseDown), (nameof(CaseAlarm), CaseAlarm), (nameof(RoomAlarm), RoomAlarm),
                     (nameof(FlagAlarm), FlagAlarm), (nameof(VipAlarm), VipAlarm) })
        {
            if (lines.Length == 0)
            {
                v.Error(name, "needs at least one line");
            }
        }

        // The flag's and the VIP's alarms only borrow lines that are recorded.
        var recorded = All.ToHashSet(System.StringComparer.Ordinal);
        foreach ((string name, string[] lines) in new[] { (nameof(FlagAlarm), FlagAlarm), (nameof(VipAlarm), VipAlarm) })
        {
            foreach (string line in lines.Where(l => !recorded.Contains(l)))
            {
                v.Error(name, $"'{line}' isn't one of the recorded lines");
            }
        }
    }
}

/// <summary>The view after you're eliminated: who got you.</summary>
public sealed class SpectatorDef : IValidatable
{
    public float Duration_s { get; set; }

    /// <summary>Any key, click or tap skips the rest from this long after the hit (s): the presses of the fight you were in don't.</summary>
    public float SkipAfter_s { get; set; }

    /// <summary>Camera position: this far above your eye and this far back from the shooter's line.</summary>
    public float Height_m { get; set; }

    public float Back_m { get; set; }

    /// <summary>Following someone after you're out: this far behind and above their eyes.</summary>
    public float FollowBack_m { get; set; }

    public float FollowHeight_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Duration_s), Duration_s, 0.5, 30);
        v.InRange(nameof(SkipAfter_s), SkipAfter_s, 0, 30);
        v.InRange(nameof(Height_m), Height_m, 0, 10);
        v.InRange(nameof(Back_m), Back_m, 0, 20);
        v.InRange(nameof(FollowBack_m), FollowBack_m, 0.5, 20);
        v.InRange(nameof(FollowHeight_m), FollowHeight_m, -1, 10);
    }
}

/// <summary>
/// Things lying on the ground (game/world/GroundDetail.cs): oil stains, puddles, damp patches, rust
/// run-off, tyre tracks, drifts of leaves, litter and broken chips, painted at load into one atlas and
/// drawn as flat cards in one draw call. Placed at load, seeded by the level id, so the same every run.
/// Presentation only.
/// </summary>
public sealed class GroundDetailDef : IValidatable
{
    /// <summary>Cards fade out between these camera distances.</summary>
    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public GroundDetailKindDef[] Kinds { get; set; } = System.Array.Empty<GroundDetailKindDef>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(FadeStart_m), FadeStart_m, 5, 500);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 600);
        for (int i = 0; i < Kinds.Length; i++)
        {
            Kinds[i].Validate(v.Item(nameof(Kinds), i));
        }
    }
}

/// <summary>
/// Old paint from games played here before (game/world/OldPaint.cs): faded splats where people
/// shooting from one cover spot at another would have hit, on the cover and walls and the ground
/// short of them. Shots are cast at load from the bots' cover points at others facing them across
/// their cover, with a spread; seeded by the level id. Presentation only.
/// </summary>
public sealed class OldPaintDef : IValidatable
{
    /// <summary>How many splats to place (fewer if shots run out).</summary>
    public int Count { get; set; }

    /// <summary>Farthest a shot is taken from (m).</summary>
    public float Range_m { get; set; }

    /// <summary>How far a shot strays round its target, about (m).</summary>
    public float Spread_m { get; set; }

    /// <summary>Smallest and largest card (m); most are small.</summary>
    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    /// <summary>The paint colours, before fading.</summary>
    public string[] Colors { get; set; } = System.Array.Empty<string>();

    /// <summary>How far each splat has faded towards a weathered grey (0 fresh, 1 gone), least and most.</summary>
    public float[] Fade { get; set; } = System.Array.Empty<float>();

    /// <summary>Least and most opacity.</summary>
    public float[] Opacity { get; set; } = System.Array.Empty<float>();

    /// <summary>
    /// Props paint shows on (kit/props.jsonc ids), each with how far its shape's faces sit inside its
    /// colliders (m), so the paint lies on the shape. Walls, columns and the ground always take paint.
    /// </summary>
    public System.Collections.Generic.Dictionary<string, float> Props { get; set; } = new();

    /// <summary>Cards fade out between these camera distances.</summary>
    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Count), Count, 0, 20000);
        v.InRange(nameof(Range_m), Range_m, 5, 200);
        v.InRange(nameof(Spread_m), Spread_m, 0, 5);
        Pair(v, nameof(Size_m), Size_m, 0.02f, 3f);
        Pair(v, nameof(Fade), Fade, 0f, 1f);
        Pair(v, nameof(Opacity), Opacity, 0f, 1f);
        if (Colors.Length == 0)
        {
            v.Error(nameof(Colors), "needs at least one colour");
        }

        foreach (string c in Colors)
        {
            if (!Godot.Color.HtmlIsValid(c))
            {
                v.Error(nameof(Colors), $"'{c}' is not a valid colour");
            }
        }

        foreach ((string prop, float inset) in Props)
        {
            if (inset < 0f || inset > 0.3f)
            {
                v.Error(nameof(Props), $"{prop}: inset must be in [0, 0.3] m (got {inset})");
            }
        }

        v.InRange(nameof(FadeStart_m), FadeStart_m, 5, 500);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 600);
    }

    private static void Pair(Validator v, string name, float[] pair, float min, float max)
    {
        if (pair.Length != 2 || !(pair[0] >= min && pair[0] <= pair[1] && pair[1] <= max))
        {
            v.Error(name, $"must be [least, most] within [{min}, {max}]");
        }
    }
}

/// <summary>
/// Cracks in the asphalt and concrete (game/world/Cracks.cs), drawn along the network the weeds grow in
/// (weeds → crackMaterials and crackSpacing_m): the open crack's width (narrowest, widest), how far it
/// wanders either side of the network, how open the cracks are on each crack material (a multiple, 1 if
/// not listed), the grimy band either side (half-width, how dark, colour), the crack's own darkness and
/// colour, how much lighter its broken edge is, the spurs branching off (per metre of crack, length), the
/// size of the patches where cracks gape or close to hairlines, the share of the network drawn at all,
/// and the distances they fade out over.
/// </summary>
public sealed class CracksDef : IValidatable
{
    public float[] Width_m { get; set; } = System.Array.Empty<float>();

    public float Wander_m { get; set; }

    public Dictionary<string, float> Open { get; set; } = new();

    public float Halo_m { get; set; }

    public float HaloDarkness { get; set; }

    public string HaloColor { get; set; } = "";

    public float Darkness { get; set; }

    public string Color { get; set; } = "";

    public float Rim { get; set; }

    public float Spurs_perM { get; set; }

    public float[] SpurLength_m { get; set; } = System.Array.Empty<float>();

    public float PatchSize_m { get; set; }

    public float Drawn { get; set; }

    public AlligatorDef Alligator { get; set; } = new();

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        FlockDef.Pair(v, nameof(Width_m), Width_m, 0.001f, 0.2f);
        v.InRange(nameof(Wander_m), Wander_m, 0, 0.5);
        foreach ((string id, float k) in Open)
        {
            if (!(k >= 0f && k <= 4f))
            {
                v.Error(nameof(Open), $"'{id}' must be within [0, 4]");
            }
        }

        v.InRange(nameof(Halo_m), Halo_m, 0.01, 0.5);
        v.InRange(nameof(HaloDarkness), HaloDarkness, 0, 1);
        TrainingGroundDef.Colour(v, nameof(HaloColor), HaloColor);
        v.InRange(nameof(Darkness), Darkness, 0, 1);
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(Rim), Rim, 0, 1);
        v.InRange(nameof(Spurs_perM), Spurs_perM, 0, 5);
        FlockDef.Pair(v, nameof(SpurLength_m), SpurLength_m, 0.05f, 5f);
        v.InRange(nameof(PatchSize_m), PatchSize_m, 1, 200);
        v.InRange(nameof(Drawn), Drawn, 0, 1);
        Alligator.Validate(v.Scope(nameof(Alligator)));
        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 300);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 400);
    }
}

/// <summary>
/// Damp (game/world/Damp.cs): the chance a length of wall standing on the ground (its foot below
/// risingBelow_m) has rising damp indoors and how high its tide mark climbs (least, most); the chance an
/// outside one has grime splashed up its foot, how high (least, most), and the colour multiplied into it
/// on the shady faces looking north (algae); the chance each top
/// corner of a wall as tall as a room (mouldWalls_m: least, most) has mould, and its size; water stains
/// per square metre of ceiling, their size, and the highest ceiling above a floor that gets them; how
/// opaque they all are (least, most); and the distances they fade out over.
/// </summary>
public sealed class DampDef : IValidatable
{
    public float Rising { get; set; }

    public float RisingBelow_m { get; set; }

    public float[] RisingHeight_m { get; set; } = System.Array.Empty<float>();

    public float Splash { get; set; }

    public float[] SplashHeight_m { get; set; } = System.Array.Empty<float>();

    public string SplashAlgae { get; set; } = "";

    public float Mould { get; set; }

    public float[] MouldSize_m { get; set; } = System.Array.Empty<float>();

    public float[] MouldWalls_m { get; set; } = System.Array.Empty<float>();

    public float Stains_perM2 { get; set; }

    public float[] StainSize_m { get; set; } = System.Array.Empty<float>();

    public float CeilingMaxHeight_m { get; set; }

    public float[] Opacity { get; set; } = System.Array.Empty<float>();

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Rising), Rising, 0, 1);
        v.InRange(nameof(RisingBelow_m), RisingBelow_m, 0, 10);
        FlockDef.Pair(v, nameof(RisingHeight_m), RisingHeight_m, 0.1f, 3f);
        v.InRange(nameof(Splash), Splash, 0, 1);
        FlockDef.Pair(v, nameof(SplashHeight_m), SplashHeight_m, 0.05f, 2f);
        TrainingGroundDef.Colour(v, nameof(SplashAlgae), SplashAlgae);
        v.InRange(nameof(Mould), Mould, 0, 1);
        FlockDef.Pair(v, nameof(MouldSize_m), MouldSize_m, 0.1f, 4f);
        FlockDef.Pair(v, nameof(MouldWalls_m), MouldWalls_m, 0.5f, 20f);
        v.InRange(nameof(Stains_perM2), Stains_perM2, 0, 1);
        FlockDef.Pair(v, nameof(StainSize_m), StainSize_m, 0.1f, 6f);
        v.InRange(nameof(CeilingMaxHeight_m), CeilingMaxHeight_m, 1, 30);
        FlockDef.Pair(v, nameof(Opacity), Opacity, 0f, 1f);
        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 300);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 400);
    }
}

/// <summary>
/// Paths worn across the soft ground (game/world/WornPaths.cs): the ground materials they show on, the
/// trodden width, how far they wander from a straight line, the longest a path between two doorways or
/// gaps may run, the size of the squares the cover on soft ground is gathered in (each square's middle is
/// somewhere a path leads), the dusty colour (sRGB) and how strongly it shows, how far either side of the
/// middle no weeds grow, and the distances they fade out over.
/// </summary>
public sealed class WornPathsDef : IValidatable
{
    public string[] On { get; set; } = System.Array.Empty<string>();

    public float Width_m { get; set; }

    public float Wander_m { get; set; }

    public float Longest_m { get; set; }

    public float HubSpacing_m { get; set; }

    public string Color { get; set; } = "";

    public float Opacity { get; set; }

    public float WeedFree_m { get; set; }

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        if (On.Length == 0)
        {
            v.Error(nameof(On), "needs at least one ground material");
        }

        v.InRange(nameof(Width_m), Width_m, 0.2, 4);
        v.InRange(nameof(Wander_m), Wander_m, 0, 10);
        v.InRange(nameof(Longest_m), Longest_m, 2, 500);
        v.InRange(nameof(HubSpacing_m), HubSpacing_m, 2, 100);
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(Opacity), Opacity, 0, 1);
        v.InRange(nameof(WeedFree_m), WeedFree_m, 0, 2);
        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 300);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 400);
    }
}

/// <summary>
/// Graffiti on the outside walls (game/world/Graffiti.cs): the words written (invented, capital letters A–Z,
/// 2–8 of them), the fill and outline colours (sRGB) the pieces are painted from, how many throw-ups and
/// how wide (least, most), how many tags and how wide, how opaque (least, most), how worn (0 none to 1
/// gone; least, most), how far the sun has bleached them towards grey, and the distances they fade over.
/// </summary>
public sealed class GraffitiDef : IValidatable
{
    public string[] Words { get; set; } = System.Array.Empty<string>();

    public string[] Fills { get; set; } = System.Array.Empty<string>();

    public string[] Outlines { get; set; } = System.Array.Empty<string>();

    public int ThrowUps { get; set; }

    public float[] ThrowUpWidth_m { get; set; } = System.Array.Empty<float>();

    public int Tags { get; set; }

    public float[] TagWidth_m { get; set; } = System.Array.Empty<float>();

    public float[] Opacity { get; set; } = System.Array.Empty<float>();

    public float[] Wear { get; set; } = System.Array.Empty<float>();

    public float Bleach { get; set; }

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        if (Words.Length == 0)
        {
            v.Error(nameof(Words), "needs at least one word");
        }

        foreach (string word in Words)
        {
            if (word.Length is < 2 or > 8 || !word.All(c => c is >= 'A' and <= 'Z'))
            {
                v.Error(nameof(Words), $"'{word}' must be 2–8 capital letters A–Z");
            }
        }

        foreach ((string key, string[] colours) in new[] { (nameof(Fills), Fills), (nameof(Outlines), Outlines) })
        {
            if (colours.Length == 0)
            {
                v.Error(key, "needs at least one colour");
            }

            foreach (string c in colours)
            {
                TrainingGroundDef.Colour(v, key, c);
            }
        }

        v.InRange(nameof(ThrowUps), ThrowUps, 0, 100);
        FlockDef.Pair(v, nameof(ThrowUpWidth_m), ThrowUpWidth_m, 0.5f, 8f);
        v.InRange(nameof(Tags), Tags, 0, 200);
        FlockDef.Pair(v, nameof(TagWidth_m), TagWidth_m, 0.3f, 4f);
        FlockDef.Pair(v, nameof(Opacity), Opacity, 0f, 1f);
        FlockDef.Pair(v, nameof(Wear), Wear, 0f, 1f);
        v.InRange(nameof(Bleach), Bleach, 0, 1);
        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 300);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 400);
    }
}

/// <summary>
/// Plastic bags caught on the walls' barbed wire (game/world/SnaggedBags.cs): how many (at most one on
/// each strand between two brackets), how long they hang (least, most; never below the top of the wall),
/// their colours (sRGB, darkened a little at random), the angles the ground wind holds them out at (rad,
/// in a lull and in a gust), how far ripples flap their free end, and how often.
/// </summary>
public sealed class SnaggedBagsDef : IValidatable
{
    public int Count { get; set; }

    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    public string[] Colors { get; set; } = System.Array.Empty<string>();

    public float[] Lean_rad { get; set; } = System.Array.Empty<float>();

    public float Flap_m { get; set; }

    public float Flutter_hz { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Count), Count, 0, 200);
        FlockDef.Pair(v, nameof(Size_m), Size_m, 0.1f, 1f);
        if (Colors.Length == 0)
        {
            v.Error(nameof(Colors), "needs at least one colour");
        }

        foreach (string c in Colors)
        {
            TrainingGroundDef.Colour(v, nameof(Colors), c);
        }

        FlockDef.Pair(v, nameof(Lean_rad), Lean_rad, 0f, 1.3f);
        v.InRange(nameof(Flap_m), Flap_m, 0, 0.3);
        v.InRange(nameof(Flutter_hz), Flutter_hz, 0, 5);
    }
}

/// <summary>
/// Fresh paint running down the walls (game/ballistics/PaintDrips.cs): the share of breaks on a steep face
/// of the world that run, how many runs (least, most), how far they run and how wide they are (least, most),
/// how long they take to run their length (least, most), the steepest a face may lean back for paint to run
/// on it (the up part of its normal, 0 for a vertical wall), and how many runs can be kept (the oldest go first).
/// </summary>
public sealed class PaintDripsDef : IValidatable
{
    public float Share { get; set; }

    public int[] Count { get; set; } = System.Array.Empty<int>();

    public float[] Length_m { get; set; } = System.Array.Empty<float>();

    public float[] Width_m { get; set; } = System.Array.Empty<float>();

    public float[] Run_s { get; set; } = System.Array.Empty<float>();

    public float Steepest { get; set; }

    public int Cap { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Share), Share, 0, 1);
        if (Count.Length != 2 || Count[0] < 0 || Count[0] > Count[1] || Count[1] > 8)
        {
            v.Error(nameof(Count), "must be [least, most] within [0, 8]");
        }

        FlockDef.Pair(v, nameof(Length_m), Length_m, 0.02f, 3f);
        FlockDef.Pair(v, nameof(Width_m), Width_m, 0.003f, 0.2f);
        FlockDef.Pair(v, nameof(Run_s), Run_s, 0.1f, 60f);
        v.InRange(nameof(Steepest), Steepest, 0, 1);
        v.InRange(nameof(Cap), Cap, 0, 4000);
    }
}

/// <summary>
/// Water dripping through the holes in the roofs (game/world/RoofDrips.cs): about how far apart the drips
/// are along an edge, the share of those places that drip, how long between drops at one place (least,
/// most), how wide the pool under it is (least, most), how far across a drop's ripple spreads, how long a
/// falling drop's streak looks, and how many drops can be falling at once.
/// </summary>
public sealed class RoofDripsDef : IValidatable
{
    public float Every_m { get; set; }

    public float Share { get; set; }

    public float[] Interval_s { get; set; } = System.Array.Empty<float>();

    public float[] PoolSize_m { get; set; } = System.Array.Empty<float>();

    public float RippleSize_m { get; set; }

    public float Streak_m { get; set; }

    public int Max { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Every_m), Every_m, 0.1, 20);
        v.InRange(nameof(Share), Share, 0, 1);
        FlockDef.Pair(v, nameof(Interval_s), Interval_s, 0.1f, 60f);
        FlockDef.Pair(v, nameof(PoolSize_m), PoolSize_m, 0.05f, 3f);
        v.InRange(nameof(RippleSize_m), RippleSize_m, 0.05, 3);
        v.InRange(nameof(Streak_m), Streak_m, 0.01, 1);
        v.InRange(nameof(Max), Max, 0, 512);
    }
}

/// <summary>
/// Footprints (game/world/Footprints.cs): the surfaces that take them pressed in (break_model.jsonc
/// names), a print's size (width, length), the colour it darkens the ground by (a multiply) and how far
/// (0-1), how long it lasts before it's gone, and how many can be on the ground at once of each kind (the
/// oldest go first); and paint trodden about: how many prints a boot leaves in paint after treading in
/// some on the ground (0: none), how near the paint the foot must come down, how long paint on the ground
/// stays wet enough, and how thick the first painted print is (0-1); and wet boots: the surfaces that show
/// wet prints, how many prints boots leave after stepping in water (0: none), the colour a wet print
/// darkens the ground by (a multiply) and how far (0-1), and how long it takes to dry.
/// </summary>
public sealed class FootprintsDef : IValidatable
{
    public string[] On { get; set; } = System.Array.Empty<string>();

    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    public string Color { get; set; } = "";

    public float Opacity { get; set; }

    public float Fade_s { get; set; }

    public int Max { get; set; }

    public int PaintSteps { get; set; }

    public float PaintReach_m { get; set; }

    public float PaintFresh_s { get; set; }

    public float PaintOpacity { get; set; }

    public string[] WetOn { get; set; } = System.Array.Empty<string>();

    public int WetSteps { get; set; }

    public string WetColor { get; set; } = "";

    public float WetOpacity { get; set; }

    public float WetDry_s { get; set; }

    public void Validate(Validator v)
    {
        if (Size_m.Length != 2 || Size_m[0] < 0.03f || Size_m[0] > 1f || Size_m[1] < 0.05f || Size_m[1] > 1f)
        {
            v.Error(nameof(Size_m), "takes [width, length], each within 0.03-1 m");
        }

        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(Opacity), Opacity, 0, 1);
        v.InRange(nameof(Fade_s), Fade_s, 1, 3600);
        v.InRange(nameof(Max), Max, 0, 8192);
        v.InRange(nameof(PaintSteps), PaintSteps, 0, 50);
        v.InRange(nameof(PaintReach_m), PaintReach_m, 0.05, 2);
        v.InRange(nameof(PaintFresh_s), PaintFresh_s, 1, 3600);
        v.InRange(nameof(PaintOpacity), PaintOpacity, 0, 1);
        v.InRange(nameof(WetSteps), WetSteps, 0, 50);
        TrainingGroundDef.Colour(v, nameof(WetColor), WetColor);
        v.InRange(nameof(WetOpacity), WetOpacity, 0, 1);
        v.InRange(nameof(WetDry_s), WetDry_s, 1, 3600);
    }
}

/// <summary>
/// Tatters hanging from the edges of holes in the roofs (game/world/RoofTatters.cs): about how far apart
/// along an edge, the share of those places that have one, how long they hang and how wide they are
/// (least, most), their colours (sRGB), the angles the draught holds them out at (rad, in a lull and in a
/// gust), how far their free ends flap, and how often.
/// </summary>
public sealed class RoofTattersDef : IValidatable
{
    public float Every_m { get; set; }

    public float Share { get; set; }

    public float[] Length_m { get; set; } = System.Array.Empty<float>();

    public float[] Width_m { get; set; } = System.Array.Empty<float>();

    public string[] Colors { get; set; } = System.Array.Empty<string>();

    public float[] Lean_rad { get; set; } = System.Array.Empty<float>();

    public float Flap_m { get; set; }

    public float Flutter_hz { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Every_m), Every_m, 0.1, 10);
        v.InRange(nameof(Share), Share, 0, 1);
        FlockDef.Pair(v, nameof(Length_m), Length_m, 0.05f, 4f);
        FlockDef.Pair(v, nameof(Width_m), Width_m, 0.02f, 2f);
        if (Colors.Length == 0)
        {
            v.Error(nameof(Colors), "needs at least one colour");
        }

        foreach (string c in Colors)
        {
            TrainingGroundDef.Colour(v, nameof(Colors), c);
        }

        FlockDef.Pair(v, nameof(Lean_rad), Lean_rad, 0f, 1.3f);
        v.InRange(nameof(Flap_m), Flap_m, 0, 0.5);
        v.InRange(nameof(Flutter_hz), Flutter_hz, 0, 5);
    }
}

/// <summary>
/// Ripples on the puddles (game/world/PuddleRipples.cs): how far across the rings spread from a step, a
/// landing and a ball breaking or bouncing in the water (never wider than the water there), how long they
/// last, how bright they start (0-1), and how many can be spreading at once.
/// </summary>
public sealed class RipplesDef : IValidatable
{
    public float StepSize_m { get; set; }

    public float LandSize_m { get; set; }

    public float BallSize_m { get; set; }

    public float Lifetime_s { get; set; }

    public float Opacity { get; set; }

    public int Max { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(StepSize_m), StepSize_m, 0.05, 5);
        v.InRange(nameof(LandSize_m), LandSize_m, 0.05, 5);
        v.InRange(nameof(BallSize_m), BallSize_m, 0.05, 5);
        v.InRange(nameof(Lifetime_s), Lifetime_s, 0.1, 10);
        v.InRange(nameof(Opacity), Opacity, 0, 1);
        v.InRange(nameof(Max), Max, 0, 1024);
    }
}

/// <summary>
/// Litter blowing about the yard (game/world/BlowingLitter.cs): how many pieces; how strong a gust (0-1)
/// it takes to lift one (least, most); the share of the ground wind it skitters off with (least, most);
/// how long one stays pinned against something before it can be put back out on open ground; how far
/// from the camera (or behind it) that can happen unseen; and the kinds of piece.
/// </summary>
public sealed class BlowingLitterDef : IValidatable
{
    public int Count { get; set; }

    public float[] Lift { get; set; } = System.Array.Empty<float>();

    public float[] Share { get; set; } = System.Array.Empty<float>();

    public float Recycle_s { get; set; }

    public float Hidden_m { get; set; }

    public LitterKindDef[] Kinds { get; set; } = System.Array.Empty<LitterKindDef>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Count), Count, 0, 500);
        FlockDef.Pair(v, nameof(Lift), Lift, 0f, 1f);
        FlockDef.Pair(v, nameof(Share), Share, 0f, 2f);
        v.InRange(nameof(Recycle_s), Recycle_s, 0, 600);
        v.InRange(nameof(Hidden_m), Hidden_m, 1, 200);
        if (Kinds.Length == 0)
        {
            v.Error(nameof(Kinds), "needs at least one kind");
        }

        for (int i = 0; i < Kinds.Length; i++)
        {
            Kinds[i].Validate(v.Item(nameof(Kinds), i));
        }
    }
}

/// <summary>
/// One kind of blowing litter: which (leaf, paper or wrapper, for its shape), how often it's picked
/// against the others, its size (least, most), its colours (sRGB), how high it hops as it goes, and how
/// fast it tumbles over and spins round per metre blown (rad; paper that doesn't tumble slides, lifting
/// at its edges).
/// </summary>
public sealed class LitterKindDef : IValidatable
{
    public string Kind { get; set; } = "";

    public float Weight { get; set; }

    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    public string[] Colors { get; set; } = System.Array.Empty<string>();

    public float Hop_m { get; set; }

    public float Tumble_radPerM { get; set; }

    public float Spin_radPerM { get; set; }

    public void Validate(Validator v)
    {
        if (Kind is not ("leaf" or "paper" or "wrapper"))
        {
            v.Error(nameof(Kind), $"'{Kind}' isn't one of leaf, paper, wrapper");
        }

        v.InRange(nameof(Weight), Weight, 0.001, 100);
        FlockDef.Pair(v, nameof(Size_m), Size_m, 0.02f, 1f);
        if (Colors.Length == 0)
        {
            v.Error(nameof(Colors), "needs at least one colour");
        }

        foreach (string c in Colors)
        {
            TrainingGroundDef.Colour(v, nameof(Colors), c);
        }

        v.InRange(nameof(Hop_m), Hop_m, 0, 1);
        v.InRange(nameof(Tumble_radPerM), Tumble_radPerM, 0, 30);
        v.InRange(nameof(Spin_radPerM), Spin_radPerM, 0, 30);
    }
}

/// <summary>
/// Dust kicked up underfoot (game/world/FootDust.cs): its colour (sRGB, an alpha thinning it) on each
/// surface that has any (break_model.jsonc names; elsewhere feet raise none); a step's puff size from a walk's to a sprint's
/// (crouched steps raise none), a landing's (a ring of five), a jump's and a slide's, laid every so many
/// metres along it, and a ball's breaking or bouncing on the ground; how long a puff lasts, how many times
/// its size it grows to, how fast it rises, the share of the ground wind it drifts with, how thick it
/// starts (0-1), how many can be up at once, how many are raised in a frame at most, and how far from the
/// camera any are raised.
/// </summary>
public sealed class FootDustDef : IValidatable
{
    public Dictionary<string, string> Colors { get; set; } = new();

    public float[] StepSize_m { get; set; } = System.Array.Empty<float>();

    public float LandSize_m { get; set; }

    public float JumpSize_m { get; set; }

    public float SlideSize_m { get; set; }

    public float SlideEvery_m { get; set; }

    public float BreakSize_m { get; set; }

    public float BounceSize_m { get; set; }

    public float Lifetime_s { get; set; }

    public float Grow { get; set; }

    public float Rise_mps { get; set; }

    public float WindShare { get; set; }

    public float Opacity { get; set; }

    public int Max { get; set; }

    public int PerFrame { get; set; }

    public float Reach_m { get; set; }

    public void Validate(Validator v)
    {
        foreach ((string surface, string colour) in Colors)
        {
            TrainingGroundDef.Colour(v, $"{nameof(Colors)}.{surface}", colour);
        }

        FlockDef.Pair(v, nameof(StepSize_m), StepSize_m, 0.02f, 3f);
        v.InRange(nameof(LandSize_m), LandSize_m, 0.02, 3);
        v.InRange(nameof(JumpSize_m), JumpSize_m, 0.02, 3);
        v.InRange(nameof(SlideSize_m), SlideSize_m, 0.02, 3);
        v.InRange(nameof(SlideEvery_m), SlideEvery_m, 0.05, 5);
        v.InRange(nameof(BreakSize_m), BreakSize_m, 0, 3);
        v.InRange(nameof(BounceSize_m), BounceSize_m, 0, 3);
        v.InRange(nameof(Lifetime_s), Lifetime_s, 0.1, 10);
        v.InRange(nameof(Grow), Grow, 0.5, 6);
        v.InRange(nameof(Rise_mps), Rise_mps, 0, 3);
        v.InRange(nameof(WindShare), WindShare, 0, 1);
        v.InRange(nameof(Opacity), Opacity, 0, 1);
        v.InRange(nameof(Max), Max, 1, 4096);
        v.InRange(nameof(PerFrame), PerFrame, 1, 4096);
        v.InRange(nameof(Reach_m), Reach_m, 1, 500);
    }
}

/// <summary>
/// Patches of alligator cracking, where asphalt has broken up into small pieces: how many, how far each
/// reaches (least, most), and how big the pieces are.
/// </summary>
public sealed class AlligatorDef : IValidatable
{
    public int Patches { get; set; }

    public float[] Radius_m { get; set; } = System.Array.Empty<float>();

    public float Spacing_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Patches), Patches, 0, 100);
        FlockDef.Pair(v, nameof(Radius_m), Radius_m, 0.3f, 10f);
        v.InRange(nameof(Spacing_m), Spacing_m, 0.1, 2);
    }
}

/// <summary>
/// Soft contact shadows round the foot of walls and columns and of props (game/world/ContactShadows.cs), on
/// presets without SSAO: how dark they are against the footprint and how far they reach out from it, for
/// each; pieces shorter than minHeight_m get none; they fade out between the two distances.
/// </summary>
public sealed class ContactShadowsDef : IValidatable
{
    public float WallStrength { get; set; }

    public float WallReach_m { get; set; }

    public float PropStrength { get; set; }

    public float PropReach_m { get; set; }

    public float MinHeight_m { get; set; }

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(WallStrength), WallStrength, 0, 1);
        v.InRange(nameof(WallReach_m), WallReach_m, 0.05, 3);
        v.InRange(nameof(PropStrength), PropStrength, 0, 1);
        v.InRange(nameof(PropReach_m), PropReach_m, 0.05, 3);
        v.InRange(nameof(MinHeight_m), MinHeight_m, 0, 3);
        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 300);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 400);
    }
}

/// <summary>
/// Things hanging on the inside walls of the buildings with finished interiors (game/world/WallHangings.cs):
/// the chance a length of wall gets one, the kinds (noticeboard, whiteboard, clock, planner, exitSign,
/// picture, hazardSign, sitePlan) with how often each comes up, where their middles hang above the floor
/// (most at eye level, clocks and exit signs high), how tall a piece of wall must be to take one, how far
/// they keep from its ends, how far they stand off it, and the share that hang crooked.
/// </summary>
public sealed class WallHangingsDef : IValidatable
{
    public float Chance { get; set; }

    public System.Collections.Generic.Dictionary<string, float> Kinds { get; set; } = new();

    public float EyeCentre_m { get; set; }

    public float HighCentre_m { get; set; }

    public float MinWallHeight_m { get; set; }

    public float EndClearance_m { get; set; }

    public float StandOff_m { get; set; }

    public float Crooked { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Chance), Chance, 0, 1);
        foreach ((string kind, float weight) in Kinds)
        {
            if (!System.Enum.TryParse<Pb.Game.World.HangingKind>(kind, true, out _))
            {
                v.Error(nameof(Kinds), $"'{kind}' is not one of {string.Join(", ", System.Enum.GetNames<Pb.Game.World.HangingKind>()).ToLowerInvariant()}");
            }

            if (weight < 0f)
            {
                v.Error(nameof(Kinds), $"{kind}: weight can't be negative (got {weight})");
            }
        }

        v.InRange(nameof(EyeCentre_m), EyeCentre_m, 0.5, 3);
        v.InRange(nameof(HighCentre_m), HighCentre_m, 0.5, 4);
        v.InRange(nameof(MinWallHeight_m), MinWallHeight_m, 0.5, 10);
        v.InRange(nameof(EndClearance_m), EndClearance_m, 0, 2);
        v.InRange(nameof(StandOff_m), StandOff_m, 0.001, 0.1);
        v.InRange(nameof(Crooked), Crooked, 0, 1);
    }
}

/// <summary>
/// Cast-iron fittings set into the yard (game/world/YardFittings.cs): how many manhole covers and their
/// radius (least, most), how many drain gratings and their length (least, most) and the share of them
/// at the foot of the buildings' outside walls, the ground materials they're set in, and the kit
/// material they're cast in.
/// </summary>
public sealed class YardFittingsDef : IValidatable
{
    public int Manholes { get; set; }

    public float[] ManholeRadius_m { get; set; } = System.Array.Empty<float>();

    public int Drains { get; set; }

    public float[] DrainSize_m { get; set; } = System.Array.Empty<float>();

    public float AlongWalls { get; set; }

    public string[] On { get; set; } = System.Array.Empty<string>();

    public string Material { get; set; } = "";

    public void Validate(Validator v)
    {
        v.InRange(nameof(Manholes), Manholes, 0, 200);
        FlockDef.Pair(v, nameof(ManholeRadius_m), ManholeRadius_m, 0.15f, 1f);
        v.InRange(nameof(Drains), Drains, 0, 200);
        FlockDef.Pair(v, nameof(DrainSize_m), DrainSize_m, 0.2f, 1.5f);
        v.InRange(nameof(AlongWalls), AlongWalls, 0, 1);
        if (On.Length == 0)
        {
            v.Error(nameof(On), "needs at least one ground material");
        }

        if (string.IsNullOrWhiteSpace(Material))
        {
            v.Error(nameof(Material), "needs a kit material id");
        }
    }
}

/// <summary>
/// The tape round a place smaller than its whole area (game/world/PlaceBoundary.cs): how finely the edge
/// is surveyed; what counts as a gap to tape (clear of the walking geometry by clearRadius_m at each of
/// clearHeights_m above a floor, and at least minGap_m wide); the strands' heights above the floor, the
/// tape's width, sag per 2.5 m and stripes (two colours, each stripe_m long), how far it flutters; and
/// the posts: most spacing on a long run, height, width and the length of their painted bands.
/// </summary>
public sealed class PlaceBoundaryDef : IValidatable
{
    public float Sample_m { get; set; }

    public float ClearRadius_m { get; set; }

    public float[] ClearHeights_m { get; set; } = System.Array.Empty<float>();

    public float MinGap_m { get; set; }

    public float[] Strands_m { get; set; } = System.Array.Empty<float>();

    public float TapeWidth_m { get; set; }

    public float Sag_m { get; set; }

    public float Stripe_m { get; set; }

    public string[] Colors { get; set; } = System.Array.Empty<string>();

    public float Flutter_m { get; set; }

    public float PostSpacing_m { get; set; }

    public float PostHeight_m { get; set; }

    public float PostWidth_m { get; set; }

    public float PostBand_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Sample_m), Sample_m, 0.05, 1);
        v.InRange(nameof(ClearRadius_m), ClearRadius_m, 0.02, 0.5);
        if (ClearHeights_m.Length == 0)
        {
            v.Error(nameof(ClearHeights_m), "needs at least one height");
        }

        foreach (float h in ClearHeights_m)
        {
            v.InRange(nameof(ClearHeights_m), h, 0.1, 2.5);
        }

        v.InRange(nameof(MinGap_m), MinGap_m, 0, 3);
        if (Strands_m.Length == 0)
        {
            v.Error(nameof(Strands_m), "needs at least one strand");
        }

        foreach (float h in Strands_m)
        {
            v.InRange(nameof(Strands_m), h, 0.1, PostHeight_m);
        }

        v.InRange(nameof(TapeWidth_m), TapeWidth_m, 0.01, 0.2);
        v.InRange(nameof(Sag_m), Sag_m, 0, 0.3);
        v.InRange(nameof(Stripe_m), Stripe_m, 0.02, 1);
        if (Colors.Length != 2)
        {
            v.Error(nameof(Colors), "needs two colours, the stripes'");
        }

        foreach (string c in Colors)
        {
            TrainingGroundDef.Colour(v, nameof(Colors), c);
        }

        v.InRange(nameof(Flutter_m), Flutter_m, 0, 0.2);
        v.InRange(nameof(PostSpacing_m), PostSpacing_m, 0.5, 10);
        v.InRange(nameof(PostHeight_m), PostHeight_m, 0.3, 2);
        v.InRange(nameof(PostWidth_m), PostWidth_m, 0.01, 0.2);
        v.InRange(nameof(PostBand_m), PostBand_m, 0.02, 1);
    }
}

/// <summary>
/// Trees out beyond the levels and the training ground (game/world/Woods.cs): how many copses, how many
/// trees in each (least, most) and how far they spread from its middle, how far the nearest stand from
/// the place and the farthest reach beyond that, how far they keep from power and pole lines, how tall
/// the trees grow (least, most), the leaves' colours (a copse takes one, a few trees another), the bark's,
/// and how far the leaves sway.
/// </summary>
public sealed class WoodsDef : IValidatable
{
    public int Copses { get; set; }

    public int[] TreesPerCopse { get; set; } = System.Array.Empty<int>();

    public float[] Spread_m { get; set; } = System.Array.Empty<float>();

    public float Clearance_m { get; set; }

    public float Reach_m { get; set; }

    public float LineClearance_m { get; set; }

    public float[] Height_m { get; set; } = System.Array.Empty<float>();

    public string[] LeafColors { get; set; } = System.Array.Empty<string>();

    /// <summary>The picture of four boughs the leaves are cut from (one is painted at load without it).</summary>
    public string LeafPicture { get; set; } = "";

    /// <summary>The bark's photo and its relief, how big a piece of trunk it shows, and a tint; a plain colour without it.</summary>
    public string BarkAlbedo { get; set; } = "";

    public string BarkNormal { get; set; } = "";

    public float BarkTile_m { get; set; }

    public string BarkTint { get; set; } = "";

    public string BarkColor { get; set; } = "";

    /// <summary>How much moss grows on the trunks' shady sides (0 none, 1 all over them), and its colour.</summary>
    public float Moss { get; set; }

    public string MossColor { get; set; } = "";

    /// <summary>Boughs on a tree 12 m tall at a leaf density of 1.</summary>
    public float Boughs { get; set; }

    /// <summary>The crowns' shadows: cards to a tree, and the share of each left open for the sun to come through.</summary>
    public int ShadowCards { get; set; }

    public float Dapple { get; set; }

    /// <summary>Leaves on the hedges: sprigs per square metre, their size, how far out of the hedge they may stand, how far off they're drawn, and their tints.</summary>
    public float Hedge_perM2 { get; set; }

    public float[] HedgeSprig_m { get; set; } = System.Array.Empty<float>();

    public float HedgeOut_m { get; set; }

    public float HedgeRange_m { get; set; }

    public string[] HedgeColors { get; set; } = System.Array.Empty<string>();

    public float Sway_m { get; set; }

    public float StandChunk_m { get; set; }

    public float StandWoodRange_m { get; set; }

    public float StandLeafRange_m { get; set; }

    public float StandFade_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Copses), Copses, 0, 100);
        v.InRange(nameof(StandChunk_m), StandChunk_m, 10, 200);
        v.InRange(nameof(StandWoodRange_m), StandWoodRange_m, 20, 2000);
        v.InRange(nameof(StandLeafRange_m), StandLeafRange_m, StandWoodRange_m, 3000);
        v.InRange(nameof(StandFade_m), StandFade_m, 0, 200);
        if (TreesPerCopse.Length != 2 || TreesPerCopse[0] < 1 || TreesPerCopse[1] < TreesPerCopse[0] || TreesPerCopse[1] > 40)
        {
            v.Error(nameof(TreesPerCopse), "takes [least, most], 1-40");
        }

        FlockDef.Pair(v, nameof(Spread_m), Spread_m, 1f, 100f);
        v.InRange(nameof(Clearance_m), Clearance_m, 0, 500);
        v.InRange(nameof(Reach_m), Reach_m, 10, 1000);
        v.InRange(nameof(LineClearance_m), LineClearance_m, 0, 100);
        FlockDef.Pair(v, nameof(Height_m), Height_m, 2f, 40f);
        if (LeafColors.Length == 0)
        {
            v.Error(nameof(LeafColors), "needs at least one colour");
        }

        foreach (string c in LeafColors)
        {
            TrainingGroundDef.Colour(v, nameof(LeafColors), c);
        }

        TrainingGroundDef.Colour(v, nameof(BarkColor), BarkColor);
        TrainingGroundDef.Colour(v, nameof(BarkTint), BarkTint);
        TrainingGroundDef.Colour(v, nameof(MossColor), MossColor);
        v.InRange(nameof(BarkTile_m), BarkTile_m, 0.1, 10);
        v.InRange(nameof(Moss), Moss, 0, 1);
        v.InRange(nameof(Boughs), Boughs, 0, 400);
        v.InRange(nameof(ShadowCards), ShadowCards, 0, 40);
        v.InRange(nameof(Dapple), Dapple, 0, 0.9);
        v.InRange(nameof(Hedge_perM2), Hedge_perM2, 0, 20);
        FlockDef.Pair(v, nameof(HedgeSprig_m), HedgeSprig_m, 0.05f, 3f);
        // Paint breaks on the hedge's own faces: its leaves mustn't stand far out of them.
        v.InRange(nameof(HedgeOut_m), HedgeOut_m, 0, 0.12);
        v.InRange(nameof(HedgeRange_m), HedgeRange_m, 10, 1000);
        if (HedgeColors.Length == 0)
        {
            v.Error(nameof(HedgeColors), "needs at least one colour");
        }

        foreach (string c in HedgeColors)
        {
            TrainingGroundDef.Colour(v, nameof(HedgeColors), c);
        }

        v.InRange(nameof(Sway_m), Sway_m, 0, 2);
    }
}

/// <summary>
/// Debris on the floors indoors (game/world/FloorDebris.cs): its kinds, and where they all fade out.
/// </summary>
public sealed class FloorDebrisDef : IValidatable
{
    public FloorDebrisKindDef[] Kinds { get; set; } = System.Array.Empty<FloorDebrisKindDef>();

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        for (int i = 0; i < Kinds.Length; i++)
        {
            Kinds[i].Validate(v.Scope($"{nameof(Kinds)}[{i}]"));
        }

        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 200);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 300);
    }
}

/// <summary>
/// One kind of floor debris: papers, plaster, glass, dust or leaves; how many per square metre of
/// indoor floor and the share of those along the foot of the walls, and how many under each window
/// on each side (inside on the floor, outside on the ground); its size (least, most; m), colour (sRGB),
/// opacity and gloss (0 matte, 1 like glass).
/// </summary>
public sealed class FloorDebrisKindDef : IValidatable
{
    public string Kind { get; set; } = "";

    [Optional]
    public float PerSquareMetre { get; set; }

    [Optional]
    public float EdgeShare { get; set; }

    [Optional]
    public float PerWindow { get; set; }

    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    public string Color { get; set; } = "";

    [Optional]
    public float Opacity { get; set; } = 1f;

    [Optional]
    public float Gloss { get; set; }

    public void Validate(Validator v)
    {
        if (!System.Enum.TryParse<Pb.Game.World.DebrisKind>(Kind, true, out _))
        {
            v.Error(nameof(Kind), $"'{Kind}' is not one of {string.Join(", ", System.Enum.GetNames<Pb.Game.World.DebrisKind>()).ToLowerInvariant()}");
        }

        v.InRange(nameof(PerSquareMetre), PerSquareMetre, 0, 2);
        v.InRange(nameof(EdgeShare), EdgeShare, 0, 1);
        v.InRange(nameof(PerWindow), PerWindow, 0, 10);
        FlockDef.Pair(v, nameof(Size_m), Size_m, 0.05f, 3f);
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(Opacity), Opacity, 0, 1);
        v.InRange(nameof(Gloss), Gloss, 0, 1);
    }
}

/// <summary>
/// Run-off streaks down the outside walls (game/world/RunOff.cs), from under the windows' sills, the
/// fittings, the downpipes' collars and the wire's brackets, and along the gutters and copings: the
/// grime and rust colours (sRGB), how much rust each kit material sheds (0 grime only, 1 all rust;
/// materials not listed shed grime), the chance a source leaves a streak, how far streaks run from
/// sills, from fittings and from lines, how wide and how far apart they are along a line, least and
/// most opacity, and where they fade out.
/// </summary>
public sealed class RunOffDef : IValidatable
{
    public string Grime { get; set; } = "";

    public string Rust { get; set; } = "";

    public System.Collections.Generic.Dictionary<string, float> RustFrom { get; set; } = new();

    public float Chance { get; set; }

    public float[] SillLength_m { get; set; } = System.Array.Empty<float>();

    public float[] FittingLength_m { get; set; } = System.Array.Empty<float>();

    public float[] LineLength_m { get; set; } = System.Array.Empty<float>();

    public float[] LineWidth_m { get; set; } = System.Array.Empty<float>();

    public float[] LineSpacing_m { get; set; } = System.Array.Empty<float>();

    public float[] Opacity { get; set; } = System.Array.Empty<float>();

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        TrainingGroundDef.Colour(v, nameof(Grime), Grime);
        TrainingGroundDef.Colour(v, nameof(Rust), Rust);
        foreach ((string material, float share) in RustFrom)
        {
            if (share is < 0f or > 1f)
            {
                v.Error(nameof(RustFrom), $"{material}: share must be in [0, 1] (got {share})");
            }
        }

        v.InRange(nameof(Chance), Chance, 0, 1);
        FlockDef.Pair(v, nameof(SillLength_m), SillLength_m, 0.1f, 6f);
        FlockDef.Pair(v, nameof(FittingLength_m), FittingLength_m, 0.1f, 6f);
        FlockDef.Pair(v, nameof(LineLength_m), LineLength_m, 0.1f, 6f);
        FlockDef.Pair(v, nameof(LineWidth_m), LineWidth_m, 0.05f, 3f);
        FlockDef.Pair(v, nameof(LineSpacing_m), LineSpacing_m, 0.3f, 20f);
        FlockDef.Pair(v, nameof(Opacity), Opacity, 0f, 1f);
        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 200);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 300);
    }
}

/// <summary>
/// Cobwebs in the corners of the buildings' doorways (the top ones) and windows (game/world/Cobwebs.cs):
/// the chance a corner has one, their size, least and most opacity, colour, and where they fade out.
/// </summary>
public sealed class CobwebsDef : IValidatable
{
    public float Chance { get; set; }

    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    public float[] Opacity { get; set; } = System.Array.Empty<float>();

    public string Color { get; set; } = "";

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Chance), Chance, 0, 1);
        FlockDef.Pair(v, nameof(Size_m), Size_m, 0.05f, 2f);
        FlockDef.Pair(v, nameof(Opacity), Opacity, 0f, 1f);
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(FadeStart_m), FadeStart_m, 2, 200);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 300);
    }
}

/// <summary>
/// Crows wheeling over each level and the training ground (game/world/Birds.cs): flocks circling round
/// points [x, z] from the place's middle, at a speed, their wingspan and colour, gliding for a while
/// (flapEvery_s, least and most) between bursts of wingbeats (flapFor_s).
/// </summary>
public sealed class BirdsDef : IValidatable
{
    public FlockDef[] Flocks { get; set; } = System.Array.Empty<FlockDef>();

    public float Speed_mps { get; set; }

    public float Wingspan_m { get; set; }

    public string Color { get; set; } = "";

    public float[] FlapEvery_s { get; set; } = System.Array.Empty<float>();

    public float[] FlapFor_s { get; set; } = System.Array.Empty<float>();

    /// <summary>How many sit on the level's wall tops, and how close the camera comes before they take off.</summary>
    public int Perched { get; set; }

    public float FlushDistance_m { get; set; }

    /// <summary>
    /// Sitting birds also take off at a shot this close, a ball breaking this close, or footsteps within
    /// this share of the distance they're heard (a sprint's carries furthest, a crouched step's hardly at all).
    /// </summary>
    public float ShotStartle_m { get; set; }

    public float BreakStartle_m { get; set; }

    public float StepStartle { get; set; }

    /// <summary>How many feed on the level's open ground, pecking and hopping about, and the ground materials they feed on.</summary>
    public int Feeding { get; set; }

    public string[] FeedOn { get; set; } = System.Array.Empty<string>();

    public void Validate(Validator v)
    {
        v.InRange(nameof(Perched), Perched, 0, 100);
        v.InRange(nameof(Feeding), Feeding, 0, 100);
        if (Feeding > 0 && FeedOn.Length == 0)
        {
            v.Error(nameof(FeedOn), "needs at least one ground material when birds feed");
        }

        v.InRange(nameof(FlushDistance_m), FlushDistance_m, 1, 100);
        v.InRange(nameof(ShotStartle_m), ShotStartle_m, 0, 200);
        v.InRange(nameof(BreakStartle_m), BreakStartle_m, 0, 200);
        v.InRange(nameof(StepStartle), StepStartle, 0, 2);
        for (int i = 0; i < Flocks.Length; i++)
        {
            Flocks[i].Validate(v.Item(nameof(Flocks), i));
        }

        v.InRange(nameof(Speed_mps), Speed_mps, 1, 40);
        v.InRange(nameof(Wingspan_m), Wingspan_m, 0.1, 3);
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        FlockDef.Pair(v, nameof(FlapEvery_s), FlapEvery_s, 0.5f, 60f);
        FlockDef.Pair(v, nameof(FlapFor_s), FlapFor_s, 0.1f, 20f);
    }
}

/// <summary>A flock: this many birds round [x, z], each on a circle of a radius and at a height between the two given.</summary>
public sealed class FlockDef : IValidatable
{
    public float[] Center_m { get; set; } = System.Array.Empty<float>();

    public int Count { get; set; }

    public float[] Radius_m { get; set; } = System.Array.Empty<float>();

    public float[] Height_m { get; set; } = System.Array.Empty<float>();

    public void Validate(Validator v)
    {
        if (Center_m.Length != 2)
        {
            v.Error(nameof(Center_m), "must be [x, z]");
        }

        v.InRange(nameof(Count), Count, 0, 200);
        Pair(v, nameof(Radius_m), Radius_m, 2f, 500f);
        Pair(v, nameof(Height_m), Height_m, 3f, 300f);
    }

    internal static void Pair(Validator v, string name, float[] pair, float min, float max)
    {
        if (pair.Length != 2 || !(pair[0] >= min && pair[0] <= pair[1] && pair[1] <= max))
        {
            v.Error(name, $"must be [least, most] within [{min}, {max}]");
        }
    }
}

/// <summary>
/// How the buildings' paint markings are drawn (game/world/Markings.cs; where they are is each building
/// template's "markings"): least and most opacity of the worn paint, and the distances they fade out over.
/// </summary>
public sealed class MarkingsViewDef : IValidatable
{
    public float[] Opacity { get; set; } = System.Array.Empty<float>();

    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        if (Opacity.Length != 2 || !(Opacity[0] >= 0f && Opacity[0] <= Opacity[1] && Opacity[1] <= 1f))
        {
            v.Error(nameof(Opacity), "must be [least, most] within [0, 1]");
        }

        v.InRange(nameof(FadeStart_m), FadeStart_m, 5, 500);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 600);
    }
}

/// <summary>
/// Ivy and dead vines climbing the outside walls (game/world/Creepers.cs): cards standing on the
/// ground against walls of the listed materials, under the open sky, each with wall behind it all the
/// way. Seeded by the level id. Presentation only.
/// </summary>
public sealed class CreepersDef : IValidatable
{
    /// <summary>How many patches (fewer where there isn't room).</summary>
    public int Count { get; set; }

    /// <summary>Narrowest and widest, shortest and tallest patch (m).</summary>
    public float[] Width_m { get; set; } = System.Array.Empty<float>();

    public float[] Height_m { get; set; } = System.Array.Empty<float>();

    /// <summary>Wall materials they climb (kit/materials.jsonc ids).</summary>
    public string[] On { get; set; } = System.Array.Empty<string>();

    /// <summary>They thin out between these camera distances.</summary>
    public float FadeStart_m { get; set; }

    public float FadeEnd_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Count), Count, 0, 5000);
        if (Width_m.Length != 2 || !(Width_m[0] >= 0.1f && Width_m[0] <= Width_m[1] && Width_m[1] <= 10f))
        {
            v.Error(nameof(Width_m), "must be [narrowest, widest] within [0.1, 10]");
        }

        if (Height_m.Length != 2 || !(Height_m[0] >= 0.1f && Height_m[0] <= Height_m[1] && Height_m[1] <= 20f))
        {
            v.Error(nameof(Height_m), "must be [shortest, tallest] within [0.1, 20]");
        }

        v.InRange(nameof(FadeStart_m), FadeStart_m, 5, 500);
        v.InRange(nameof(FadeEnd_m), FadeEnd_m, FadeStart_m, 600);
    }
}

/// <summary>
/// The level behind the main menu (game/ui/MenuBackdrop.cs), seen from a camera drifting from one
/// point to the other and back over period_s, at fov_deg (vertical); shade is how dark the menu's
/// wash gets on its left, where the panels sit.
/// </summary>
public sealed class MenuBackdropDef : IValidatable
{
    /// <summary>A camera drift per area; the menu shows the area you played last, if it has one (else the first).</summary>
    public BackdropShotDef[] Shots { get; set; } = System.Array.Empty<BackdropShotDef>();

    public float Period_s { get; set; }

    public float Fov_deg { get; set; }

    public float Shade { get; set; }

    /// <summary>What's left of the title screen's wash on the right, away from its buttons.</summary>
    public float ShadeRight { get; set; }

    /// <summary>The wash on the right behind every other screen, whose words run all the way across.</summary>
    public float ShadeScreens { get; set; }

    /// <summary>The shot for <paramref name="level"/>, else the first.</summary>
    public BackdropShotDef ShotFor(string? level) => System.Array.Find(Shots, s => s.Level == level) ?? Shots[0];

    public void Validate(Validator v)
    {
        if (Shots.Length == 0)
        {
            v.Error(nameof(Shots), "needs at least one shot");
        }

        for (int i = 0; i < Shots.Length; i++)
        {
            Shots[i].Validate(v.Item(nameof(Shots), i));
        }

        v.InRange(nameof(Period_s), Period_s, 5, 600);
        v.InRange(nameof(Fov_deg), Fov_deg, 20, 120);
        v.InRange(nameof(Shade), Shade, 0, 1);
        v.InRange(nameof(ShadeRight), ShadeRight, 0, 1);
        v.InRange(nameof(ShadeScreens), ShadeScreens, 0, 1);
    }
}

/// <summary>Behind the menu: a level, and the camera drifting from one point to another and back.</summary>
public sealed class BackdropShotDef : IValidatable
{
    public string Level { get; set; } = "";

    public CameraPointDef From { get; set; } = new();

    public CameraPointDef To { get; set; } = new();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Level), Level);
        From.Validate(v.Scope(nameof(From)));
        To.Validate(v.Scope(nameof(To)));
    }
}

/// <summary>A camera's place: where, which way (yaw left of north) and how far up or down it looks.</summary>
public sealed class CameraPointDef : IValidatable
{
    public float[] Position_m { get; set; } = System.Array.Empty<float>();

    public float Yaw_deg { get; set; }

    public float Pitch_deg { get; set; }

    public void Validate(Validator v)
    {
        v.Vector(nameof(Position_m), Position_m);
        v.InRange(nameof(Pitch_deg), Pitch_deg, -89, 89);
    }
}

public sealed class GroundDetailKindDef : IValidatable
{
    /// <summary>oil, puddle, damp, rust, tracks, leaves, litter or chips.</summary>
    public string Kind { get; set; } = "";

    /// <summary>How many to place (fewer where there isn't room).</summary>
    public int Count { get; set; }

    /// <summary>Smallest and largest length of a card.</summary>
    public float[] Size_m { get; set; } = System.Array.Empty<float>();

    /// <summary>A card's width as a share of its length (tyre tracks are long and narrow).</summary>
    [Optional]
    public float Aspect { get; set; } = 1f;

    /// <summary>Ground materials it lies on (kit/materials.jsonc ids).</summary>
    public string[] On { get; set; } = System.Array.Empty<string>();

    /// <summary>"open" (under the sky only), "covered" (indoors only) or "any".</summary>
    [Optional]
    public string Sky { get; set; } = "any";

    /// <summary>Props (kit/props.jsonc ids) it gathers round, and the share placed round them; the rest go anywhere.</summary>
    [Optional]
    public string[]? Near { get; set; }

    [Optional]
    public float NearShare { get; set; }

    /// <summary>The share placed along the foot of walls, where wind leaves things.</summary>
    [Optional]
    public float EdgeShare { get; set; }

    /// <summary>How opaque, from faint to full (multiplied with the painted coverage).</summary>
    [Optional]
    public float Opacity { get; set; } = 1f;

    public void Validate(Validator v)
    {
        if (!System.Enum.TryParse<Pb.Game.World.GroundDetailKind>(Kind, true, out _))
        {
            v.Error(nameof(Kind), $"'{Kind}' is not one of {string.Join(", ", System.Enum.GetNames<Pb.Game.World.GroundDetailKind>()).ToLowerInvariant()}");
        }

        v.InRange(nameof(Count), Count, 0, 5000);
        if (Size_m.Length != 2 || Size_m[0] <= 0f || Size_m[1] < Size_m[0] || Size_m[1] > 30f)
        {
            v.Error(nameof(Size_m), "takes [smallest, largest], 0–30 m");
        }

        v.InRange(nameof(Aspect), Aspect, 0.1, 10);
        if (On.Length == 0)
        {
            v.Error(nameof(On), "needs at least one ground material");
        }

        if (Sky is not ("open" or "covered" or "any"))
        {
            v.Error(nameof(Sky), $"'{Sky}' is not one of open, covered, any");
        }

        v.InRange(nameof(NearShare), NearShare, 0, 1);
        v.InRange(nameof(EdgeShare), EdgeShare, 0, 1);
        v.InRange(nameof(Opacity), Opacity, 0, 1);
    }
}

/// <summary>
/// The training ground (scenes/Range.tscn, the Phase 1 range) dressed with the level kit's materials
/// (kit/materials.jsonc ids, checked when it's built) under the levels' lighting and tree lines
/// (game/world/RangeBuilder.cs). Presentation only: ranges/phase1.jsonc decides what paint hits.
/// </summary>
public sealed class TrainingGroundDef : IValidatable
{
    /// <summary>The lane from the firing line to the backstop, and a tint multiplied with its photo.</summary>
    public string Field { get; set; } = "";

    public string FieldTint { get; set; } = "";

    /// <summary>The strip behind the firing line where shooters stand.</summary>
    public string FiringPoint { get; set; } = "";

    /// <summary>Paint of the distance lines and of the firing line.</summary>
    public string LineColor { get; set; } = "";

    public string FiringLineColor { get; set; } = "";

    public RangeNetsDef Nets { get; set; } = new();

    public BackstopDef Backstop { get; set; } = new();

    public DistanceBoardsDef Boards { get; set; } = new();

    public RangeHutDef Hut { get; set; } = new();

    /// <summary>The inflatable bunkers' fabric, drawn in each prop's colour, with seams a shade darker.</summary>
    public string Inflatable { get; set; } = "";

    /// <summary>Their tethers and the pegs holding them down.</summary>
    public string Tethers { get; set; } = "";

    /// <summary>Thin board props (surface "panel"), drawn in the prop's colour, and the stakes behind them.</summary>
    public string Panel { get; set; } = "";

    public string Stakes { get; set; } = "";

    public DummyViewDef Dummy { get; set; } = new();

    /// <summary>The track a moving target runs on: rails and sleepers.</summary>
    public string Rails { get; set; } = "";

    public string Sleepers { get; set; } = "";

    /// <summary>
    /// Old paint from earlier practice: shots from the firing line at the targets, the bunkers and the
    /// backstop, laid where they'd land (game/world/OldPaint.cs). Its props list is unused here.
    /// </summary>
    public OldPaintDef OldPaint { get; set; } = new();

    /// <summary>Old paint on each dummy: shots from the firing line at it, in its own frame so a moving one carries its paint.</summary>
    public OldPaintDef DummyPaint { get; set; } = new();

    /// <summary>Power lines and telegraph poles out beyond it, as a level's "scenery" (plan [x, z] round the lane).</summary>
    [Optional]
    public Pb.Sim.Data.SceneryDef? Scenery { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Field), Field);
        Colour(v, nameof(FieldTint), FieldTint);
        v.NotEmpty(nameof(FiringPoint), FiringPoint);
        Colour(v, nameof(LineColor), LineColor);
        Colour(v, nameof(FiringLineColor), FiringLineColor);
        Nets.Validate(v.Scope(nameof(Nets)));
        Backstop.Validate(v.Scope(nameof(Backstop)));
        Boards.Validate(v.Scope(nameof(Boards)));
        Hut.Validate(v.Scope(nameof(Hut)));
        v.NotEmpty(nameof(Inflatable), Inflatable);
        v.NotEmpty(nameof(Tethers), Tethers);
        v.NotEmpty(nameof(Panel), Panel);
        v.NotEmpty(nameof(Stakes), Stakes);
        Dummy.Validate(v.Scope(nameof(Dummy)));
        v.NotEmpty(nameof(Rails), Rails);
        v.NotEmpty(nameof(Sleepers), Sleepers);
        OldPaint.Validate(v.Scope(nameof(OldPaint)));
        DummyPaint.Validate(v.Scope(nameof(DummyPaint)));
        Scenery?.Validate(v.Scope(nameof(Scenery)));
    }

    internal static void Colour(Validator v, string name, string value)
    {
        if (!Godot.Color.HtmlIsValid(value))
        {
            v.Error(name, $"'{value}' is not a valid colour");
        }
    }
}

/// <summary>Netting down both sides of the lane, on posts with a cable along the top.</summary>
public sealed class RangeNetsDef : IValidatable
{
    public float Height_m { get; set; }

    public float PostSpacing_m { get; set; }

    public float PostRadius_m { get; set; }

    public string Posts { get; set; } = "";

    /// <summary>The twine's colour, the size of the netting's square mesh, and how much of each square's side the twine covers.</summary>
    public string Color { get; set; } = "";

    public float Mesh_m { get; set; }

    public float Twine { get; set; }

    /// <summary>How far the top cable sags between posts.</summary>
    public float Sag_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Height_m), Height_m, 1, 30);
        v.InRange(nameof(PostSpacing_m), PostSpacing_m, 1, 30);
        v.InRange(nameof(PostRadius_m), PostRadius_m, 0.01, 0.5);
        v.NotEmpty(nameof(Posts), Posts);
        TrainingGroundDef.Colour(v, nameof(Color), Color);
        v.InRange(nameof(Mesh_m), Mesh_m, 0.01, 0.5);
        v.InRange(nameof(Twine), Twine, 0.03, 0.5);
        v.InRange(nameof(Sag_m), Sag_m, 0, 2);
    }
}

/// <summary>
/// The far end: a wall of boards on posts reaching past each side of the lane, an earth bank behind it
/// rising a little above it, and netting on poles above that.
/// </summary>
public sealed class BackstopDef : IValidatable
{
    public string Boards { get; set; } = "";

    public string Posts { get; set; } = "";

    public string Bank { get; set; } = "";

    /// <summary>The grass on top of the bank.</summary>
    public string BankTop { get; set; } = "";

    public float Height_m { get; set; }

    /// <summary>How far the bank's crest rises above the wall, and how far back its far foot is.</summary>
    public float BankRise_m { get; set; }

    public float BankDepth_m { get; set; }

    /// <summary>The netting above reaches this high.</summary>
    public float NetHeight_m { get; set; }

    /// <summary>How far it reaches past each side of the lane.</summary>
    public float Overhang_m { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Boards), Boards);
        v.NotEmpty(nameof(Posts), Posts);
        v.NotEmpty(nameof(Bank), Bank);
        v.NotEmpty(nameof(BankTop), BankTop);
        v.InRange(nameof(Height_m), Height_m, 1, 10);
        v.InRange(nameof(BankRise_m), BankRise_m, 0, 10);
        v.InRange(nameof(BankDepth_m), BankDepth_m, 1, 40);
        v.InRange(nameof(NetHeight_m), NetHeight_m, Height_m, 40);
        v.InRange(nameof(Overhang_m), Overhang_m, 0, 50);
    }
}

/// <summary>
/// Boards on posts along the left of the lane at the labelled distances, bigger further out so they
/// read from the firing line: the nearest is width_m[0] across, the farthest width_m[1].
/// </summary>
public sealed class DistanceBoardsDef : IValidatable
{
    public string Board { get; set; } = "";

    public string Posts { get; set; } = "";

    public string TextColor { get; set; } = "";

    public float[] Width_m { get; set; } = System.Array.Empty<float>();

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Board), Board);
        v.NotEmpty(nameof(Posts), Posts);
        TrainingGroundDef.Colour(v, nameof(TextColor), TextColor);
        if (Width_m.Length != 2 || !(Width_m[0] >= 0.2f && Width_m[0] <= Width_m[1] && Width_m[1] <= 5f))
        {
            v.Error(nameof(Width_m), "must be [nearest, farthest] within [0.2, 5]");
        }
    }
}

/// <summary>
/// A lean-to shelter behind the firing point, its open front to the lane: a timber frame, a corrugated
/// roof sloping to the back, a boarded back wall with a bench along it, and a table with pods and a tank
/// on it. position_m is its middle [x, z]; it stops you walking through its walls, bench and table.
/// </summary>
public sealed class RangeHutDef : IValidatable
{
    public float[] Position_m { get; set; } = System.Array.Empty<float>();

    public float Width_m { get; set; }

    public float Depth_m { get; set; }

    /// <summary>Its front's height; the roof falls half a metre to the back.</summary>
    public float Height_m { get; set; }

    public string Frame { get; set; } = "";

    public string Roof { get; set; } = "";

    public string Boards { get; set; } = "";

    public void Validate(Validator v)
    {
        if (Position_m.Length != 2)
        {
            v.Error(nameof(Position_m), "must be [x, z]");
        }

        v.InRange(nameof(Width_m), Width_m, 3, 30);
        v.InRange(nameof(Depth_m), Depth_m, 1.5, 10);
        v.InRange(nameof(Height_m), Height_m, 2.2, 5);
        v.NotEmpty(nameof(Frame), Frame);
        v.NotEmpty(nameof(Roof), Roof);
        v.NotEmpty(nameof(Boards), Boards);
    }
}

/// <summary>
/// The target dummies: a padded body round their hitbox's capsule on a post in a weighted tyre, and a
/// head in a mask where their mask sphere is. They flash this colour when hit.
/// </summary>
public sealed class DummyViewDef : IValidatable
{
    public string Body { get; set; } = "";

    public string BodyColor { get; set; } = "";

    public string Straps { get; set; } = "";

    public string Head { get; set; } = "";

    public string HeadColor { get; set; } = "";

    public string Mask { get; set; } = "";

    public string Lens { get; set; } = "";

    public string Base { get; set; } = "";

    /// <summary>What the tyre is filled with.</summary>
    public string Fill { get; set; } = "";

    public string FlashColor { get; set; } = "";

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Body), Body);
        TrainingGroundDef.Colour(v, nameof(BodyColor), BodyColor);
        v.NotEmpty(nameof(Straps), Straps);
        v.NotEmpty(nameof(Head), Head);
        TrainingGroundDef.Colour(v, nameof(HeadColor), HeadColor);
        v.NotEmpty(nameof(Mask), Mask);
        v.NotEmpty(nameof(Lens), Lens);
        v.NotEmpty(nameof(Base), Base);
        v.NotEmpty(nameof(Fill), Fill);
        TrainingGroundDef.Colour(v, nameof(FlashColor), FlashColor);
    }
}

/// <summary>
/// How the buggies look and feel from the seat (M5.7): the seat camera leaning and pitching with the body, the head
/// swaying with the pulls of driving and shaken by the ground and the engine, the view widening at speed; the steering
/// wheel turning with the front wheels; and what the tyres throw up off each kind of ground.
/// </summary>
/// <summary>The water in the rolling ground's stream beds (M5.8): looks only; paint and people go through it.</summary>
public sealed class TerrainViewDef : IValidatable
{
    /// <summary>How far over the bed's bottom the water's surface lies (m).</summary>
    public float WaterDepth_m { get; set; } = 0.1f;

    /// <summary>How far in from the foot of each bank the water's edge is (m), so a strip of mud shows either side.</summary>
    public float WaterInset_m { get; set; } = 0.3f;

    /// <summary>The water's colour (sRGB), how rough its surface is, and how much it reflects.</summary>
    public string WaterColor { get; set; } = "#2b2e24";

    public float WaterRoughness { get; set; } = 0.06f;

    public float WaterSpecular { get; set; } = 0.6f;

    /// <summary>What it takes from the sky looking along it (sRGB), how steep its ripples are, and how fast it slides along (m/s).</summary>
    public string WaterSkyColor { get; set; } = "#a9b7c2";

    public float WaterRipple { get; set; } = 0.05f;

    public float WaterFlow_mps { get; set; } = 0.25f;

    public void Validate(Validator v)
    {
        v.InRange(nameof(WaterDepth_m), WaterDepth_m, 0, 2);
        v.InRange(nameof(WaterInset_m), WaterInset_m, 0, 5);
        v.InRange(nameof(WaterRoughness), WaterRoughness, 0, 1);
        v.InRange(nameof(WaterSpecular), WaterSpecular, 0, 1);
        v.InRange(nameof(WaterRipple), WaterRipple, 0, 0.5);
        v.InRange(nameof(WaterFlow_mps), WaterFlow_mps, 0, 5);
    }
}

public sealed class VehicleViewDef : IValidatable
{
    /// <summary>How much of the body's lean and pitch the seat view takes (0 the horizon stays level, 1 all of it).</summary>
    public float SeatTilt { get; set; }

    /// <summary>The head swaying against the pulls: so far per m/s² (m), at most so far, springing back at so many Hz, damped so.</summary>
    public float HeadLag_mpmps2 { get; set; }

    public float HeadLagMax_m { get; set; }

    public float HeadLag_hz { get; set; }

    public float HeadLagDamping { get; set; }

    /// <summary>The view this much wider at the top speed (deg).</summary>
    public float FovAtSpeed_deg { get; set; }

    /// <summary>Someone seated sways out of the vehicle's turns by this much per m/s² it pulls them sideways (deg).</summary>
    public float BodySway_degpmps2 { get; set; }

    /// <summary>The seat shaking: by the engine at the red line (m), and by rough ground at the top speed (m).</summary>
    public float EngineShake_m { get; set; }

    public float GroundShake_m { get; set; }

    /// <summary>The steering wheel turns this many times as far as the front wheels do.</summary>
    public float SteeringRatio { get; set; }

    /// <summary>The model built by tools/art/vehicles (the shape built in code without the art), and the colours it's painted, one vehicle after another.</summary>
    [Optional]
    public string Model { get; set; } = "";

    public List<string> PaintColors { get; set; } = new();

    /// <summary>How brightly its lamps glow (1 is white paper in the sun): the headlamps, the tail lamps, and the tail lamps braking.</summary>
    public float HeadLampGlow { get; set; }

    public float TailLampGlow { get; set; }

    public float BrakeLampGlow { get; set; }

    /// <summary>
    /// The model's suspension arms: where they pivot (right of its middle and up, and how far in from the wheel's middle
    /// they end), how far above and below that the upper and lower ones are, and how long the model's arm is.
    /// </summary>
    public float[] ArmPivot_m { get; set; } = { 0.3f, 0.39f, 0.125f };

    public float ArmSpread_m { get; set; }

    public float ArmLength_m { get; set; } = 0.36f;

    /// <summary>How far in from the box that stops the paint the model's surface may lie for a splat to reach it (as on a character's model).</summary>
    public float SplatReach_m { get; set; }

    /// <summary>The driver's elbows from their seat (out, up, behind): the model's hands on the wheel have their forearms come from there.</summary>
    public float[] Elbow_m { get; set; } = { 0.3f, 0.3f, 0f };

    /// <summary>The tyres' spray: so many bits at most from each back wheel at once, each lasting so long (s).</summary>
    public int SprayAmount { get; set; }

    public float SprayLifetime_s { get; set; }

    /// <summary>A tyre throws dust off dry loose ground from this speed (m/s), full at the next; scrubbing (sliding, spinning) at this, full at the next.</summary>
    public float DustFrom_mps { get; set; }

    public float DustFull_mps { get; set; }

    public float ScrubFrom_mps { get; set; }

    public float ScrubFull_mps { get; set; }

    /// <summary>What each surface throws up: "dust", "grass", "mud" or "smoke" (rubber off hard ground); others nothing.</summary>
    public Dictionary<string, string> Spray { get; set; } = new();

    /// <summary>The colours of each spray (dust, grass bits, mud, tyre smoke).</summary>
    public string DustColor { get; set; } = "#b8a68a";

    public string GrassColor { get; set; } = "#5d7a2e";

    public string MudColor { get; set; } = "#4a3a28";

    public string SmokeColor { get; set; } = "#d8d6d0";

    public void Validate(Validator v)
    {
        v.InRange(nameof(SeatTilt), SeatTilt, 0, 1);
        v.InRange(nameof(HeadLag_mpmps2), HeadLag_mpmps2, 0, 0.05);
        v.InRange(nameof(HeadLagMax_m), HeadLagMax_m, 0, 0.3);
        v.InRange(nameof(HeadLag_hz), HeadLag_hz, 0.5, 20);
        v.InRange(nameof(HeadLagDamping), HeadLagDamping, 0.05, 2);
        v.InRange(nameof(FovAtSpeed_deg), FovAtSpeed_deg, 0, 30);
        v.InRange(nameof(BodySway_degpmps2), BodySway_degpmps2, 0, 10);
        v.InRange(nameof(EngineShake_m), EngineShake_m, 0, 0.02);
        v.InRange(nameof(GroundShake_m), GroundShake_m, 0, 0.05);
        v.InRange(nameof(SteeringRatio), SteeringRatio, 1, 20);
        v.InRange(nameof(HeadLampGlow), HeadLampGlow, 0, 20);
        v.InRange(nameof(TailLampGlow), TailLampGlow, 0, 20);
        v.InRange(nameof(BrakeLampGlow), BrakeLampGlow, 0, 20);
        v.InRange(nameof(ArmSpread_m), ArmSpread_m, 0, 0.3);
        v.InRange(nameof(ArmLength_m), ArmLength_m, 0.05, 2);
        v.InRange(nameof(SplatReach_m), SplatReach_m, 0, 0.5);
        if (ArmPivot_m.Length != 3)
        {
            v.Error(nameof(ArmPivot_m), "needs three numbers: right, up, and in from the wheel");
        }

        if (Elbow_m.Length != 3)
        {
            v.Error(nameof(Elbow_m), "needs three numbers: out, up and behind");
        }

        foreach (string color in PaintColors)
        {
            if (!Godot.Color.HtmlIsValid(color))
            {
                v.Error(nameof(PaintColors), $"'{color}' isn't a colour");
            }
        }

        v.InRange(nameof(SprayAmount), SprayAmount, 1, 512);
        v.InRange(nameof(SprayLifetime_s), SprayLifetime_s, 0.1, 10);
        v.InRange(nameof(DustFrom_mps), DustFrom_mps, 0, 50);
        v.InRange(nameof(DustFull_mps), DustFull_mps, DustFrom_mps + 0.1, 60);
        v.InRange(nameof(ScrubFrom_mps), ScrubFrom_mps, 0, 50);
        v.InRange(nameof(ScrubFull_mps), ScrubFull_mps, ScrubFrom_mps + 0.1, 60);
        foreach ((string surface, string spray) in Spray)
        {
            if (spray is not ("dust" or "grass" or "mud" or "smoke"))
            {
                v.Error(nameof(Spray), $"{surface}: '{spray}' is not dust, grass, mud or smoke");
            }
        }

        foreach ((string name, string color) in new[] { (nameof(DustColor), DustColor), (nameof(GrassColor), GrassColor), (nameof(MudColor), MudColor),
                     (nameof(SmokeColor), SmokeColor) })
        {
            if (!Godot.Color.HtmlIsValid(color))
            {
                v.Error(name, $"'{color}' isn't a colour");
            }
        }
    }
}
