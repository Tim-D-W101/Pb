#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pb.Game.Core;

/// <summary>
/// Your preferences: controls and key bindings, video, audio, gameplay and accessibility, saved to
/// user://settings.json (<c>GameSettings.Godot.cs</c> reads, writes and applies them). This part is plain C#, so
/// <c>dotnet test</c> checks that old files load, bad values are put right and bindings survive a reload. Defaults come
/// from presentation.jsonc, through <see cref="SettingsDefaults"/>.
/// </summary>
public sealed partial class GameSettings
{
    /// <summary>
    /// Bumped when a default changes for players who already saved settings (1: v-sync on; 2: the full settings menu,
    /// whose new choices start at their defaults).
    /// </summary>
    public const int CurrentVersion = 2;

    public static readonly string[] WindowModes = { "windowed", "borderless", "fullscreen" };

    /// <summary>Ticks and a dot (the usual), ticks only, a dot only, or a ring round a dot.</summary>
    public static readonly string[] CrosshairStyles = { "cross-dot", "cross", "dot", "circle" };

    public static readonly string[] ShadowQualities = { "off", "low", "medium", "high" };

    /// <summary>Frame caps on offer (0: none).</summary>
    public static readonly int[] FrameCaps = { 0, 30, 60, 90, 120, 144, 165, 240 };

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    // ---- Controls

    public float MouseSensitivityDegPerCount { get; set; }

    public bool InvertY { get; set; }

    /// <summary>How fast the right stick turns you at full tilt (°/s).</summary>
    public float StickSpeedDegps { get; set; }

    /// <summary>The stick's response curve: the tilt is raised to this power (1: straight; higher: finer near the middle).</summary>
    public float StickCurve { get; set; }

    /// <summary>Crouch on a press and stand on the next, instead of holding.</summary>
    public bool CrouchToggle { get; set; }

    /// <summary>Walk on a press and stop walking on the next, instead of holding.</summary>
    public bool WalkToggle { get; set; }

    /// <summary>Your changes to input.jsonc's bindings, by action.</summary>
    public Dictionary<string, BindingOverride> Bindings { get; set; } = new();

    // ---- Touch screens (Phase 6)

    /// <summary>How far dragging a finger turns you: degrees for each centimetre it goes on the screen.</summary>
    public float TouchLookDegPerCm { get; set; }

    /// <summary>The touch buttons' size, as a share of presentation.jsonc's (their places spread with them).</summary>
    public float TouchButtonScale { get; set; }

    /// <summary>How solid the touch controls are drawn (lower: more see-through).</summary>
    public float TouchOpacity { get; set; }

    /// <summary>The touch controls' sides swapped: the move stick on the right, the buttons and looking on the left.</summary>
    public bool TouchLeftHanded { get; set; }

    /// <summary>
    /// Which of presentation.jsonc's touch layouts (Phase 7): "minimal" keeps the round mostly the game, "classic" is
    /// Phase 6's. Settings saved before there were layouts take the one a new player starts on.
    /// </summary>
    public string TouchLayout { get; set; } = "";

    /// <summary>How many rounds have started with the touch layout's hint up (it's shown for the first few only).</summary>
    public int TouchHintsSeen { get; set; }

    /// <summary>A quick tap on the looking side fires a ball.</summary>
    public bool TouchTapFire { get; set; }

    /// <summary>The trigger's pulled for you while your crosshair's on an opponent in sight.</summary>
    public bool TouchAutoFire { get; set; }

    /// <summary>
    /// A held FIRE keeps firing (the trigger pulled again and again), where otherwise it's one pull: on unless it's
    /// turned off, and so for settings saved before there was the choice.
    /// </summary>
    public bool TouchHoldFire { get; set; } = true;

    /// <summary>
    /// A drag turns you slower while your crosshair's on or beside an opponent you can see: on unless it's turned off,
    /// and so for settings saved before there was the choice.
    /// </summary>
    public bool TouchAimHelp { get; set; } = true;

    /// <summary>
    /// A phone buzzes when you're hit and when your ball puts someone out: on unless it's turned off, and so for
    /// settings saved before there was the choice.
    /// </summary>
    public bool Vibration { get; set; } = true;

    // ---- Video

    public string WindowMode { get; set; } = "windowed";

    public bool Vsync { get; set; }

    /// <summary>The most frames a second (0: no cap).</summary>
    public int FrameCap { get; set; }

    /// <summary>
    /// The 3D view drawn a little smaller while the frame rate can't be held, and bigger again when it can (Phase 7).
    /// Null until it's chosen: then what a new player on this kind of device starts with (on, on a phone), so settings
    /// saved before there was the choice get it too.
    /// </summary>
    public bool? AutoRenderScale { get; set; }

    /// <summary>Graphics preset name (see presentation.jsonc "graphics").</summary>
    public string GraphicsPreset { get; set; } = "";

    /// <summary>The preset's parts you've changed (each null: as the preset has it).</summary>
    public GraphicsParts Graphics { get; set; } = new();

    /// <summary>Share of the screen's resolution the 3D view is drawn at (upscaled with FSR below 1).</summary>
    public float RenderScale { get; set; }

    public float FovDeg { get; set; }

    /// <summary>The frame rate, drawn small in the top corner (a phone has no F4 for the whole read-out).</summary>
    public bool ShowFps { get; set; }

    // ---- Audio

    /// <summary>Master volume, 0..1.</summary>
    public float Volume { get; set; } = 0.8f;

    /// <summary>The effects bus (shots, breaks, footsteps, doors), 0..1.</summary>
    public float EffectsVolume { get; set; } = 1f;

    /// <summary>The voices bus (callouts and the referee), 0..1.</summary>
    public float VoicesVolume { get; set; } = 1f;

    /// <summary>The ambience bus (wind, traffic, the rooms' tones, crows), 0..1.</summary>
    public float AmbienceVolume { get; set; } = 0.8f;

    /// <summary>The menus' clicks, 0..1.</summary>
    public float MenusVolume { get; set; } = 0.7f;

    /// <summary>Whether callouts and the referee are shown as subtitles.</summary>
    public bool Subtitles { get; set; } = true;

    /// <summary>The subtitles' size, as a share of the usual.</summary>
    public float SubtitleSize { get; set; } = 1f;

    // ---- Gameplay

    public bool Crosshair { get; set; }

    /// <summary>One of <see cref="CrosshairStyles"/>.</summary>
    public string CrosshairStyle { get; set; } = "cross-dot";

    /// <summary>The crosshair's colour, #rrggbb ("" for presentation.jsonc's).</summary>
    public string CrosshairColor { get; set; } = "";

    /// <summary>The crosshair's size, as a share of presentation.jsonc's.</summary>
    public float CrosshairSize { get; set; } = 1f;

    /// <summary>Whether hit markers show round the crosshair (your ball put someone out, bounced off them, hit a teammate).</summary>
    public bool HitMarker { get; set; } = true;

    public bool HeadBob { get; set; }

    /// <summary>
    /// The view you play in (Phase 7): third person (the camera behind you and over your shoulder) or, as a new player
    /// starts, first. The view key and the touch button change it, so the game comes back as you left it.
    /// </summary>
    public bool ThirdPerson { get; set; }

    /// <summary>How hard a ball hitting you jolts the view, as a share of presentation.jsonc's (0: not at all).</summary>
    public float CameraJolt { get; set; } = 1f;

    /// <summary>How much paint on your mask covers the view, as a share of presentation.jsonc's.</summary>
    public float MaskSpray { get; set; } = 1f;

    /// <summary>Whether arcs round the crosshair show where paint is coming from (balls breaking or whizzing past close by, hitting you).</summary>
    public bool IncomingFire { get; set; } = true;

    /// <summary>
    /// How strongly being hit takes over the screen (the colour draining, the paint's colour flooding in from the side it
    /// came from), as a share of presentation.jsonc's (0: not at all; HIT! and the sound stay).
    /// </summary>
    public float HitEffect { get; set; } = 1f;

    // ---- Accessibility

    /// <summary>Which team colour set (presentation.jsonc "teamColorSets"; "standard" is "teamColors").</summary>
    public string TeamColors { get; set; } = "standard";

    /// <summary>The HUD's size, as a share of the usual.</summary>
    public float HudScale { get; set; } = 1f;

    // ---- Playing with others

    /// <summary>The longest name you can play under, and how many addresses you joined are remembered.</summary>
    public const int NameLength = 24;

    public const int Recent = 5;

    /// <summary>The name you play under with others (empty until you type one).</summary>
    public string PlayerName { get; set; } = "";

    /// <summary>Which of the characters you play.</summary>
    public int PlayerLook { get; set; }

    /// <summary>The addresses you joined last, the latest first.</summary>
    public List<string> RecentAddresses { get; set; } = new();

    /// <summary>A pretend round trip added to your connection when you host or join (ms), to feel what lag does.</summary>
    public float PretendLag_ms { get; set; }

    /// <summary>
    /// Who you are when you play with others, offline: made once and kept, so a host knows you again when you rejoin
    /// (32 hexadecimal digits; anything else is replaced).
    /// </summary>
    public string ProfileId { get; set; } = "";

    /// <summary>The id was made as these settings were read (the file had none), so they want saving to keep it.</summary>
    [JsonIgnore]
    public bool ProfileIdMade { get; private set; }

    /// <summary>Which defaults these settings have caught up with (<see cref="CurrentVersion"/>).</summary>
    public int Version { get; set; }

    /// <summary>An address you joined, remembered first (once).</summary>
    public void RememberAddress(string address)
    {
        string a = address.Trim();
        if (a.Length == 0)
        {
            return;
        }

        RecentAddresses.RemoveAll(r => string.Equals(r, a, StringComparison.OrdinalIgnoreCase));
        RecentAddresses.Insert(0, a);
        if (RecentAddresses.Count > Recent)
        {
            RecentAddresses.RemoveRange(Recent, RecentAddresses.Count - Recent);
        }
    }

    /// <summary>A name as typed, made fit to play under: no control characters, trimmed, at most <see cref="NameLength"/> long.</summary>
    public static string CleanName(string? name)
    {
        string clean = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return clean.Length > NameLength ? clean[..NameLength].Trim() : clean;
    }

    /// <summary>A new player's settings.</summary>
    public static GameSettings Defaults(SettingsDefaults d) => new()
    {
        MouseSensitivityDegPerCount = d.MouseSensitivity,
        InvertY = d.InvertY,
        StickSpeedDegps = d.StickSpeed,
        StickCurve = d.StickCurve,
        TouchLookDegPerCm = d.TouchLook,
        TouchButtonScale = d.TouchButtonScale,
        TouchOpacity = d.TouchOpacity,
        TouchLayout = d.TouchLayouts[0],
        Vsync = d.Vsync,
        FrameCap = d.FrameCap,
        AutoRenderScale = d.AutoRenderScale,
        GraphicsPreset = d.GraphicsPresets[0],
        RenderScale = d.RenderScales[0],
        FovDeg = d.Fov,
        Volume = d.Master,
        EffectsVolume = d.Effects,
        VoicesVolume = d.Voices,
        AmbienceVolume = d.Ambience,
        MenusVolume = d.Menus,
        Crosshair = d.Crosshair,
        HeadBob = d.HeadBob,
        Version = CurrentVersion,
        ProfileId = Guid.NewGuid().ToString("N"),
        ProfileIdMade = true,
    };

    /// <summary>
    /// Settings from a saved file's text, brought up to date and put right (null or unreadable text gives the defaults,
    /// with <paramref name="problem"/> saying why).
    /// </summary>
    public static GameSettings FromJson(string? json, SettingsDefaults d, out string? problem)
    {
        problem = null;
        GameSettings settings = Defaults(d);
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                GameSettings? saved = JsonSerializer.Deserialize<GameSettings>(json, Json);
                if (saved is not null)
                {
                    settings = saved;
                    settings.CatchUp(d);
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
            {
                problem = ex.Message;
            }
        }

        settings.Clamp(d);
        return settings;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Puts every value in its range and every choice among the choices; anything nonsensical goes back to its default.</summary>
    public void Clamp(SettingsDefaults d)
    {
        MouseSensitivityDegPerCount = Range(MouseSensitivityDegPerCount, 0.001f, 2f, d.MouseSensitivity);
        StickSpeedDegps = Range(StickSpeedDegps, 30f, 1000f, d.StickSpeed);
        StickCurve = Range(StickCurve, 1f, 4f, d.StickCurve);
        TouchLookDegPerCm = Range(TouchLookDegPerCm, d.TouchLookRange[0], d.TouchLookRange[1], d.TouchLook);
        TouchButtonScale = Range(TouchButtonScale, d.TouchButtonScaleRange[0], d.TouchButtonScaleRange[1], d.TouchButtonScale);
        TouchOpacity = Range(TouchOpacity, d.TouchOpacityRange[0], d.TouchOpacityRange[1], d.TouchOpacity);
        TouchLayout = OneOf(TouchLayout, d.TouchLayouts, d.TouchLayouts[0]);
        TouchHintsSeen = Math.Clamp(TouchHintsSeen, 0, 1000);
        Bindings = Bindings?.Where(b => d.Actions.Contains(b.Key) && b.Value is not null)
            .ToDictionary(b => b.Key, b => b.Value, StringComparer.Ordinal) ?? new Dictionary<string, BindingOverride>(StringComparer.Ordinal);

        WindowMode = OneOf(WindowMode, WindowModes, WindowModes[0]);
        FrameCap = FrameCaps.Contains(FrameCap) ? FrameCap : FrameCaps.OrderBy(c => Math.Abs(c - FrameCap)).First();
        AutoRenderScale ??= d.AutoRenderScale;
        GraphicsPreset = OneOf(GraphicsPreset, d.GraphicsPresets, d.GraphicsPresets[0]);
        Graphics ??= new GraphicsParts();
        Graphics.Clamp();
        RenderScale = d.RenderScales.Contains(RenderScale) ? RenderScale : d.RenderScales.OrderBy(s => Math.Abs(s - RenderScale)).First();
        FovDeg = Range(FovDeg, d.FovMin, d.FovMax, d.Fov);

        Volume = Range(Volume, 0f, 1f, d.Master);
        EffectsVolume = Range(EffectsVolume, 0f, 1f, d.Effects);
        VoicesVolume = Range(VoicesVolume, 0f, 1f, d.Voices);
        AmbienceVolume = Range(AmbienceVolume, 0f, 1f, d.Ambience);
        MenusVolume = Range(MenusVolume, 0f, 1f, d.Menus);
        SubtitleSize = Range(SubtitleSize, 0.75f, 2f, 1f);

        CrosshairStyle = OneOf(CrosshairStyle, CrosshairStyles, CrosshairStyles[0]);
        CrosshairColor = IsColour(CrosshairColor) ? CrosshairColor.ToLowerInvariant() : "";
        CrosshairSize = Range(CrosshairSize, 0.5f, 2.5f, 1f);
        CameraJolt = Range(CameraJolt, 0f, 1f, 1f);
        MaskSpray = Range(MaskSpray, 0f, 1f, 1f);
        HitEffect = Range(HitEffect, 0f, 1f, 1f);

        TeamColors = OneOf(TeamColors, d.TeamColorSets, "standard");
        HudScale = Range(HudScale, 0.75f, 1.5f, 1f);

        PlayerName = CleanName(PlayerName);
        PlayerLook = Math.Clamp(PlayerLook, 0, 15);
        RecentAddresses = (RecentAddresses ?? new List<string>()).Where(a => !string.IsNullOrWhiteSpace(a) && a.Length <= 80).Select(a => a.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(Recent).ToList();
        PretendLag_ms = float.IsFinite(PretendLag_ms) ? Math.Clamp(PretendLag_ms, 0f, 500f) : 0f;
        if (!IsProfileId(ProfileId))
        {
            ProfileId = Guid.NewGuid().ToString("N");
            ProfileIdMade = true;
        }
    }

    private static bool IsProfileId(string? id) => id is { Length: 32 } && id.All(Uri.IsHexDigit);

    /// <summary>Settings saved before a default changed take the new default.</summary>
    private void CatchUp(SettingsDefaults d)
    {
        // Saved before v-sync defaulted on: it was off without anyone choosing that.
        if (Version < 1)
        {
            Vsync = d.Vsync;
        }

        // Saved before the full settings menu: the stick's settings weren't saved at all.
        if (Version < 2)
        {
            StickSpeedDegps = d.StickSpeed;
            StickCurve = d.StickCurve;
        }

        Version = CurrentVersion;
    }

    /// <summary>
    /// Clamped into [min, max]; not a number, or nothing where something is needed (0 below a positive minimum, as an
    /// old file leaves a setting it didn't have), gives the fallback.
    /// </summary>
    private static float Range(float value, float min, float max, float fallback)
    {
        if (!float.IsFinite(value) || (value <= 0f && min > 0f))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }

    private static string OneOf(string? value, IReadOnlyCollection<string> choices, string fallback) =>
        value is not null && choices.Contains(value) ? value : fallback;

    private static bool IsColour(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);
}

/// <summary>The graphics preset's parts you can change on their own: each null keeps the preset's choice.</summary>
public sealed class GraphicsParts
{
    /// <summary>Off, low, medium or high (see <see cref="GameSettings.ShadowQualities"/>).</summary>
    public string? Shadows { get; set; }

    public bool? AmbientOcclusion { get; set; }

    public bool? Glow { get; set; }

    /// <summary>How thick the weeds grow, 0..1 of the preset's.</summary>
    public float? Weeds { get; set; }

    /// <summary>Shafts of light through the windows and holes in the roofs.</summary>
    public bool? Sunbeams { get; set; }

    /// <summary>Puddles, litter, drips and things lying on the floors.</summary>
    public bool? GroundDetail { get; set; }

    public void Clamp()
    {
        if (Shadows is not null && !GameSettings.ShadowQualities.Contains(Shadows))
        {
            Shadows = null;
        }

        if (Weeds is { } weeds)
        {
            Weeds = float.IsFinite(weeds) ? Math.Clamp(weeds, 0f, 1f) : null;
        }
    }
}

/// <summary>The settings' defaults and choices, from presentation.jsonc and input.jsonc.</summary>
public sealed class SettingsDefaults
{
    public required float MouseSensitivity { get; init; }

    public required bool InvertY { get; init; }

    public required float StickSpeed { get; init; }

    public required float StickCurve { get; init; }

    /// <summary>The touch look speed (°/cm) and its [min, max].</summary>
    public required float TouchLook { get; init; }

    public required IReadOnlyList<float> TouchLookRange { get; init; }

    /// <summary>The touch buttons' size (a share) and its [min, max].</summary>
    public required float TouchButtonScale { get; init; }

    public required IReadOnlyList<float> TouchButtonScaleRange { get; init; }

    /// <summary>How solid the touch controls are, and its [min, max].</summary>
    public required float TouchOpacity { get; init; }

    public required IReadOnlyList<float> TouchOpacityRange { get; init; }

    /// <summary>The touch layouts' ids, the one a new player starts on first.</summary>
    public required IReadOnlyList<string> TouchLayouts { get; init; }

    public required bool Vsync { get; init; }

    /// <summary>The frame cap a new player starts with (0: none; a phone's is 30).</summary>
    public required int FrameCap { get; init; }

    /// <summary>Whether the automatic render scale starts on (on a phone it does).</summary>
    public required bool AutoRenderScale { get; init; }

    /// <summary>The graphics presets' names, the default first.</summary>
    public required IReadOnlyList<string> GraphicsPresets { get; init; }

    /// <summary>The render scales on offer, the default first.</summary>
    public required IReadOnlyList<float> RenderScales { get; init; }

    public required float Fov { get; init; }

    public required float FovMin { get; init; }

    public required float FovMax { get; init; }

    public required float Master { get; init; }

    public required float Effects { get; init; }

    public required float Voices { get; init; }

    public required float Ambience { get; init; }

    public required float Menus { get; init; }

    public required bool Crosshair { get; init; }

    public required bool HeadBob { get; init; }

    /// <summary>The team colour sets' ids ("standard" and those in presentation.jsonc "teamColorSets").</summary>
    public required IReadOnlyList<string> TeamColorSets { get; init; }

    /// <summary>The input actions (input.jsonc), so bindings for actions that are gone can be dropped.</summary>
    public required IReadOnlyCollection<string> Actions { get; init; }
}
