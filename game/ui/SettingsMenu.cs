using System;
using System.Linq;
using Godot;
using Pb.Game.Core;

namespace Pb.Game.Ui;

/// <summary>
/// The settings, in tabs, the same in the main menu and the pause menu: <b>Controls</b> (sensitivity, the stick, crouch
/// and walk as hold or toggle, and every binding), <b>Video</b> (window, v-sync, frame cap, the graphics preset and its
/// parts, render scale, field of view), <b>Audio</b> (the volumes, subtitles), <b>Gameplay</b> (crosshair, hit
/// marker, head-bob, camera jolt, mask spray) and <b>Accessibility</b> (team colours, HUD size). Every change is saved
/// at once; the owner applies what's its to apply (graphics, the HUD).
/// </summary>
public partial class SettingsMenu : VBoxContainer
{
    private static readonly (string Name, string Hex)[] CrosshairColours =
    {
        ("As the game has it", ""), ("White", "#ffffff"), ("Yellow", "#ffe14d"), ("Green", "#5cff6e"), ("Cyan", "#4de8ff"),
        ("Magenta", "#ff5cf0"), ("Red", "#ff4d4d"),
    };

    private static readonly (string Name, float? Value)[] WeedChoices = { ("As the preset", null), ("None", 0f), ("Sparse", 0.5f), ("Thick", 1f) };

    private GameSettings _settings = null!;
    private PresentationDef _view = null!;
    private Action<GameSettings>? _graphicsChanged;
    private Action<GameSettings>? _hudChanged;
    private BindingsList? _bindings;
    private Action? _speedTest;

    /// <summary>The tabs, for tests and the menu tour.</summary>
    public TabContainer Tabs { get; private set; } = null!;

    /// <summary>Whether a binding is waiting for a key (Esc then cancels that, not the menu).</summary>
    public bool Capturing => _bindings?.Capturing == true;

    /// <param name="graphicsChanged">Applies a change of preset, its parts or the render scale.</param>
    /// <param name="hudChanged">Applies a change to the crosshair or the HUD's size.</param>
    /// <param name="speedTest">Opens the speed test, from the Video tab (the main menu's: it can't be run from inside a round).</param>
    public void Build(GameSettings settings, PresentationDef view, Action<GameSettings>? graphicsChanged = null, Action<GameSettings>? hudChanged = null,
        Action? speedTest = null)
    {
        _speedTest = speedTest;
        _settings = settings;
        _view = view;
        _graphicsChanged = graphicsChanged;
        _hudChanged = hudChanged;
        AddThemeConstantOverride("separation", 12);
        AddChild(UiKit.Title("Settings", 34));
        // On a phone the tabs are as big as the screen leaves them (each tab's page scrolls by dragging).
        Tabs = new TabContainer
        {
            Name = "Tabs",
            // Room() only knows the screen's edges. This panel is centred, so a notch on one side has to be given up on
            // both or the tabs run under it (the pause menu's card grows to fit these tabs).
            CustomMinimumSize = TouchUi.Phone
                ? new Vector2(Math.Max(240f, TouchUi.CardWidth(900f + TouchUi.PanelPadding) - TouchUi.PanelPadding), Math.Max(220f, TouchUi.Screen.Y - 210f))
                : new Vector2(900, 560),
        };
        AddChild(Tabs);
        Tabs.AddChild(Page("Controls", Controls));
        Tabs.AddChild(Page("Video", Video));
        Tabs.AddChild(Page("Audio", Audio));
        Tabs.AddChild(Page("Gameplay", Gameplay));
        Tabs.AddChild(Page("Accessibility", Accessibility));
    }

    private void Controls(VBoxContainer page)
    {
        // A phone has no mouse and no keys to bind: its touch controls come first instead.
        bool phone = TouchUi.Phone;
        if (phone)
        {
            TouchRows(page);
        }
        else
        {
            page.AddChild(UiKit.SliderRow("Mouse sensitivity", 0.01, 0.4, 0.005, _settings.MouseSensitivityDegPerCount,
                v => Set(() => _settings.MouseSensitivityDegPerCount = (float)v), v => $"{v:0.000}°"));
        }

        page.AddChild(UiKit.CheckRow("Invert Y", _settings.InvertY, on => Set(() => _settings.InvertY = on)));
        page.AddChild(UiKit.SliderRow("Stick speed", 60, 600, 10, _settings.StickSpeedDegps, v => Set(() => _settings.StickSpeedDegps = (float)v), v => $"{v:0}°/s"));
        page.AddChild(UiKit.SliderRow("Stick response", 1, 4, 0.1, _settings.StickCurve, v => Set(() => _settings.StickCurve = (float)v),
            v => v < 1.3 ? "straight" : v < 2.4 ? "curved" : "fine"));
        page.AddChild(UiKit.CheckRow("Crouch toggles", _settings.CrouchToggle, on => Set(() => _settings.CrouchToggle = on)));
        page.AddChild(UiKit.CheckRow("Walk toggles", _settings.WalkToggle, on => Set(() => _settings.WalkToggle = on)));
        if (!phone && DisplayServer.IsTouchscreenAvailable())
        {
            TouchRows(page);
        }

        if (!phone && InputSetup.Current is { } input)
        {
            page.AddChild(UiKit.Body("BINDINGS", 18, UiKit.Accent));
            _bindings = new BindingsList { Name = "Bindings" };
            page.AddChild(_bindings);
            _bindings.Build(_settings, input);
        }
    }

    /// <summary>The touch controls (Phase 6): how fast a drag turns you, the buttons' size and how solid they are, and which hand.</summary>
    private void TouchRows(VBoxContainer page)
    {
        TouchDef touch = _view.Touch;
        page.AddChild(UiKit.Body("TOUCH SCREEN", 18, UiKit.Accent));
        // The layout (Phase 7): Minimal keeps the round mostly the game; Classic has every button always up.
        TouchLayoutDef[] layouts = touch.Layouts;
        page.AddChild(UiKit.OptionRow("Layout", layouts.Select(l => l.Name).ToArray(), Math.Max(0, Array.FindIndex(layouts, l => l.Id == _settings.TouchLayout)),
            i => Set(() => _settings.TouchLayout = layouts[i].Id)));
        page.AddChild(UiKit.Body("Minimal: FIRE, AIM and JUMP, with the rest coming up when it's wanted (draw a finger down from JUMP to crouch, " +
                                 "tap the ammo to reload, the three dots for more). Classic: every button always up.", 16, UiKit.Dim, wrap: true));
        page.AddChild(UiKit.SliderRow("Look speed", touch.LookSpeedRange_degPerCm[0], touch.LookSpeedRange_degPerCm[1], 1, _settings.TouchLookDegPerCm,
            v => Set(() => _settings.TouchLookDegPerCm = (float)v), v => $"{v:0}°/cm"));
        page.AddChild(UiKit.SliderRow("Button size", touch.ButtonScaleRange[0], touch.ButtonScaleRange[1], 0.05, _settings.TouchButtonScale,
            v => Set(() => _settings.TouchButtonScale = (float)v), v => $"{v * 100:0}%"));
        page.AddChild(UiKit.SliderRow("Button opacity", touch.OpacityRange[0], touch.OpacityRange[1], 0.05, _settings.TouchOpacity,
            v => Set(() => _settings.TouchOpacity = (float)v), v => $"{v * 100:0}%"));
        page.AddChild(UiKit.CheckRow("Left-handed", _settings.TouchLeftHanded, on => Set(() => _settings.TouchLeftHanded = on)));
        page.AddChild(UiKit.CheckRow("Vibration", _settings.Vibration, on => Set(() => _settings.Vibration = on)));
        page.AddChild(UiKit.CheckRow("Aim help", _settings.TouchAimHelp, on => Set(() => _settings.TouchAimHelp = on)));
        page.AddChild(UiKit.CheckRow("Hold FIRE to keep firing", _settings.TouchHoldFire, on => Set(() => _settings.TouchHoldFire = on)));
        page.AddChild(UiKit.CheckRow("Tap to fire", _settings.TouchTapFire, on => Set(() => _settings.TouchTapFire = on)));
        page.AddChild(UiKit.CheckRow("Auto-fire", _settings.TouchAutoFire, on => Set(() => _settings.TouchAutoFire = on)));
        page.AddChild(UiKit.Body($"Vibration: a buzz when you're hit, and a short one when your ball puts someone out. " +
                                 $"Aim help: dragging turns you slower while your crosshair is on or beside an opponent you can see, so it's easier to stay on them. " +
                                 $"Hold FIRE: keeps pulling the trigger while you hold it (off: one ball a touch). Tap to fire: a quick tap on the looking side fires a ball. " +
                                 $"Auto-fire: fires for you while your crosshair is on an opponent within {touch.AutoFire.Range_m:0} m.",
            16, UiKit.Dim, wrap: true));
    }

    private void Video(VBoxContainer page)
    {
        if (_speedTest is { } speedTest)
        {
            HBoxContainer test = UiKit.Row(16);
            Button run = UiKit.Button("Speed test", speedTest, 220);
            run.Name = "SpeedTest";
            test.AddChild(run);
            Label about = UiKit.Body("About a minute: how fast the game runs here, and which graphics suit.", 16, UiKit.Dim, wrap: true);
            about.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            about.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            test.AddChild(about);
            page.AddChild(test);
        }

        // A phone's game is always full screen.
        if (!TouchUi.Phone)
        {
            string[] modes = { "Windowed", "Borderless full screen", "Full screen" };
            page.AddChild(UiKit.OptionRow("Window", modes, Math.Max(0, Array.IndexOf(GameSettings.WindowModes, _settings.WindowMode)), i => Set(() =>
            {
                _settings.WindowMode = GameSettings.WindowModes[i];
                _settings.ApplyWindow();
            })));
        }

        page.AddChild(UiKit.CheckRow("V-sync", _settings.Vsync, on => Set(() =>
        {
            _settings.Vsync = on;
            _settings.ApplyWindow();
        })));
        page.AddChild(UiKit.OptionRow("Frame cap", GameSettings.FrameCaps.Select(c => c == 0 ? "None" : $"{c} fps").ToArray(),
            Math.Max(0, Array.IndexOf(GameSettings.FrameCaps, _settings.FrameCap)), i => Set(() =>
            {
                _settings.FrameCap = GameSettings.FrameCaps[i];
                _settings.ApplyWindow();
            })));

        string[] presets = _view.Graphics.Presets.Select(p => p.Name).ToArray();
        page.AddChild(UiKit.OptionRow("Graphics", presets.Select(Capitalise).ToArray(), Math.Max(0, Array.IndexOf(presets, _settings.GraphicsPreset)),
            i => Graphics(() => _settings.GraphicsPreset = presets[i])));
        GraphicsParts parts = _settings.Graphics;
        string[] shadows = new[] { "As the preset" }.Concat(GameSettings.ShadowQualities.Select(Capitalise)).ToArray();
        page.AddChild(UiKit.OptionRow("  Shadows", shadows, parts.Shadows is null ? 0 : Array.IndexOf(GameSettings.ShadowQualities, parts.Shadows) + 1,
            i => Graphics(() => parts.Shadows = i == 0 ? null : GameSettings.ShadowQualities[i - 1])));
        page.AddChild(Tristate("  Ambient occlusion", parts.AmbientOcclusion, v => Graphics(() => parts.AmbientOcclusion = v)));
        page.AddChild(Tristate("  Glow", parts.Glow, v => Graphics(() => parts.Glow = v)));
        page.AddChild(Tristate("  Sunbeams", parts.Sunbeams, v => Graphics(() => parts.Sunbeams = v)));
        page.AddChild(Tristate("  Ground detail", parts.GroundDetail, v => Graphics(() => parts.GroundDetail = v)));
        page.AddChild(UiKit.OptionRow("  Grass and weeds", WeedChoices.Select(w => w.Name).ToArray(), Math.Max(0, Array.FindIndex(WeedChoices, w => w.Value == parts.Weeds)),
            i => Graphics(() => parts.Weeds = WeedChoices[i].Value)));

        float[] scales = _view.Graphics.RenderScales;
        int scale = Math.Max(0, Array.FindIndex(scales, s => Math.Abs(s - _settings.RenderScale) < 0.001f));
        page.AddChild(UiKit.OptionRow("Render scale", scales.Select(s => s >= 0.999f ? "100% (sharpest)" : $"{s * 100:0}% (faster)").ToArray(), scale,
            i => Graphics(() => _settings.RenderScale = scales[i])));
        // The automatic render scale (Phase 7): on at first on a phone.
        page.AddChild(UiKit.CheckRow("  Lower it when frames drop", _settings.AutoRenderScale == true, on => Graphics(() => _settings.AutoRenderScale = on)));
        page.AddChild(UiKit.Body($"Draws the 3D view a little smaller while the frame rate can't be held (down to {_view.Graphics.AutoScale.Least * 100:0}%), and at your render scale again when it can.",
            16, UiKit.Dim, wrap: true));
        page.AddChild(UiKit.SliderRow("Field of view", _view.Camera.FovMin_deg, _view.Camera.FovMax_deg, _view.Camera.FovStep_deg, _settings.FovDeg,
            v => Set(() => _settings.FovDeg = (float)v), v => $"{v:0}°"));
        page.AddChild(UiKit.CheckRow("Show frame rate", _settings.ShowFps, on => Set(() => _settings.ShowFps = on)));
    }

    private void Audio(VBoxContainer page)
    {
        void Volume(string name, float value, Action<float> set) => page.AddChild(UiKit.SliderRow(name, 0, 1, 0.05, value, v => Set(() =>
        {
            set((float)v);
            _settings.ApplyVolume();
        }), v => $"{v * 100:0}%"));

        Volume("Volume", _settings.Volume, v => _settings.Volume = v);
        Volume("Effects", _settings.EffectsVolume, v => _settings.EffectsVolume = v);
        Volume("Voices", _settings.VoicesVolume, v => _settings.VoicesVolume = v);
        Volume("Ambience", _settings.AmbienceVolume, v => _settings.AmbienceVolume = v);
        Volume("Menus", _settings.MenusVolume, v => _settings.MenusVolume = v);
        page.AddChild(UiKit.CheckRow("Subtitles", _settings.Subtitles, on => Set(() => _settings.Subtitles = on)));
        page.AddChild(UiKit.SliderRow("Subtitle size", 0.75, 2, 0.05, _settings.SubtitleSize, v => Set(() => _settings.SubtitleSize = (float)v), v => $"{v * 100:0}%"));
    }

    private void Gameplay(VBoxContainer page)
    {
        // The view (Phase 7): through your own eyes, or from behind and over your shoulder.
        page.AddChild(UiKit.OptionRow("View", new[] { "First person", "Third person" }, _settings.ThirdPerson ? 1 : 0, i => Set(() => _settings.ThirdPerson = i == 1)));
        page.AddChild(UiKit.Body(TouchUi.Phone ? "In a round, VIEW (behind the three dots) changes it too."
            : $"In a round, {InputSetup.KeyName("camera_view")} changes it too.", 16, UiKit.Dim, wrap: true));
        // Who you are: seen in third person, and by the others in a game with them (Play with others has the same choice).
        int looks = Math.Max(1, _view.Characters.Models.Length);
        if (looks > 1)
        {
            page.AddChild(UiKit.OptionRow("Character", Enumerable.Range(1, looks).Select(i => $"{i}").ToArray(), _settings.PlayerLook % looks,
                i => Set(() => _settings.PlayerLook = i)));
        }

        page.AddChild(UiKit.CheckRow("Crosshair", _settings.Crosshair, on => Hud(() => _settings.Crosshair = on)));
        string[] styles = { "Ticks and a dot", "Ticks", "Dot", "Ring and dot" };
        page.AddChild(UiKit.OptionRow("  Style", styles, Math.Max(0, Array.IndexOf(GameSettings.CrosshairStyles, _settings.CrosshairStyle)),
            i => Hud(() => _settings.CrosshairStyle = GameSettings.CrosshairStyles[i])));
        page.AddChild(UiKit.OptionRow("  Colour", CrosshairColours.Select(c => c.Name).ToArray(),
            Math.Max(0, Array.FindIndex(CrosshairColours, c => c.Hex == _settings.CrosshairColor)), i => Hud(() => _settings.CrosshairColor = CrosshairColours[i].Hex)));
        page.AddChild(UiKit.SliderRow("  Size", 0.5, 2.5, 0.05, _settings.CrosshairSize, v => Hud(() => _settings.CrosshairSize = (float)v), v => $"{v * 100:0}%"));
        page.AddChild(UiKit.CheckRow("Hit markers", _settings.HitMarker, on => Set(() => _settings.HitMarker = on)));
        page.AddChild(UiKit.CheckRow("Incoming fire arcs", _settings.IncomingFire, on => Set(() => _settings.IncomingFire = on)));
        page.AddChild(UiKit.SliderRow("Hit effect", 0, 1, 0.05, _settings.HitEffect, v => Set(() => _settings.HitEffect = (float)v), v => $"{v * 100:0}%"));
        page.AddChild(UiKit.CheckRow("Head-bob", _settings.HeadBob, on => Set(() => _settings.HeadBob = on)));
        page.AddChild(UiKit.SliderRow("Camera jolt", 0, 1, 0.05, _settings.CameraJolt, v => Set(() => _settings.CameraJolt = (float)v), v => $"{v * 100:0}%"));
        page.AddChild(UiKit.SliderRow("Paint on your mask", 0, 1, 0.05, _settings.MaskSpray, v => Set(() => _settings.MaskSpray = (float)v), v => $"{v * 100:0}%"));

        page.AddChild(UiKit.Body("PLAYING WITH OTHERS", 18, UiKit.Accent));
        HBoxContainer name = UiKit.Row(16);
        Label label = UiKit.Body("Your name");
        label.CustomMinimumSize = new Vector2(220, 0);
        name.AddChild(label);
        var field = new LineEdit
        {
            Name = "PlayerName", Text = _settings.PlayerName, PlaceholderText = "Type your name", MaxLength = GameSettings.NameLength,
            CustomMinimumSize = new Vector2(280, 40),
        };
        field.TextChanged += t => Set(() => _settings.PlayerName = GameSettings.CleanName(t));
        name.AddChild(field);
        page.AddChild(name);
        float[] lags = { 0f, 50f, 100f, 150f, 200f, 300f };
        page.AddChild(UiKit.OptionRow("Pretend lag", lags.Select(l => l == 0f ? "Off" : $"{l:0} ms").ToArray(),
            Math.Max(0, Array.FindIndex(lags, l => Math.Abs(l - _settings.PretendLag_ms) < 1f)), i => Set(() => _settings.PretendLag_ms = lags[i])));
        page.AddChild(UiKit.Body("A slower connection on purpose, from the next game you host or join: to feel what a far-away friend plays with.", 16,
            UiKit.Dim, wrap: true));
    }

    private void Accessibility(VBoxContainer page)
    {
        string[] ids = new[] { "standard" }.Concat(_view.TeamColorSets.Select(s => s.Id)).ToArray();
        string[] names = new[] { "Standard" }.Concat(_view.TeamColorSets.Select(s => s.Name)).ToArray();
        HBoxContainer swatches = UiKit.Row(6);
        void ShowSwatches(string id)
        {
            foreach (Node child in swatches.GetChildren())
            {
                child.QueueFree();
            }

            swatches.AddChild(UiKit.Body("You, them, then the rest:", 18, UiKit.Dim));
            string[] colours = _view.TeamColorSets.FirstOrDefault(s => s.Id == id)?.Colors ?? _view.StandardTeamColors;
            foreach (string c in colours.Take(6))
            {
                swatches.AddChild(new ColorRect { Color = Color.FromHtml(c), CustomMinimumSize = new Vector2(30, 22) });
            }
        }

        page.AddChild(UiKit.OptionRow("Team colours", names, Math.Max(0, Array.IndexOf(ids, _settings.TeamColors)), i => Set(() =>
        {
            _settings.TeamColors = ids[i];
            ShowSwatches(ids[i]);
        })));
        ShowSwatches(_settings.TeamColors);
        page.AddChild(swatches);
        page.AddChild(UiKit.Body("Team colours change from the next round.", 18, UiKit.Dim));
        page.AddChild(UiKit.SliderRow("HUD size", 0.75, 1.5, 0.05, _settings.HudScale, v => Hud(() => _settings.HudScale = (float)v), v => $"{v * 100:0}%"));
    }

    /// <summary>"As the preset", "On" or "Off" for one of the preset's parts.</summary>
    private static HBoxContainer Tristate(string name, bool? value, Action<bool?> changed) =>
        UiKit.OptionRow(name, new[] { "As the preset", "On", "Off" }, value is null ? 0 : value.Value ? 1 : 2, i => changed(i switch { 1 => true, 2 => false, _ => null }));

    private void Set(Action change)
    {
        change();
        _settings.Save();
    }

    private void Graphics(Action change)
    {
        Set(change);
        _graphicsChanged?.Invoke(_settings);
    }

    private void Hud(Action change)
    {
        Set(change);
        _hudChanged?.Invoke(_settings);
    }

    /// <summary>One tab: its rows in a scrolling column.</summary>
    private static ScrollContainer Page(string name, Action<VBoxContainer> fill)
    {
        var scroll = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        margin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        VBoxContainer page = UiKit.Column(12);
        margin.AddChild(page);
        scroll.AddChild(margin);
        fill(page);
        return scroll;
    }

    private static string Capitalise(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
