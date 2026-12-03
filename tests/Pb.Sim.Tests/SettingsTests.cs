using Pb.Game.Core;

namespace Pb.Sim.Tests;

/// <summary>
/// The settings file and the binding overrides (M3.9): old files load with the new settings at their defaults, bad
/// values are put right, and your bindings apply over the defaults, clash and swap, and survive a reload.
/// </summary>
public class SettingsTests
{
    private static readonly SettingsDefaults Defaults = new()
    {
        MouseSensitivity = 0.07f,
        InvertY = false,
        StickSpeed = 220f,
        StickCurve = 2f,
        TouchLook = 30f,
        TouchLookRange = new[] { 8f, 90f },
        TouchButtonScale = 1f,
        TouchButtonScaleRange = new[] { 0.7f, 1.4f },
        TouchOpacity = 0.55f,
        TouchOpacityRange = new[] { 0.2f, 1f },
        TouchLayouts = new[] { "minimal", "classic" },
        Vsync = true,
        FrameCap = 0,
        AutoRenderScale = false,
        GraphicsPresets = new[] { "medium", "low", "high", "ultra" },
        RenderScales = new[] { 1f, 0.85f, 0.75f, 0.67f, 0.5f },
        Fov = 90f,
        FovMin = 70f,
        FovMax = 110f,
        Master = 0.8f,
        Effects = 1f,
        Voices = 1f,
        Ambience = 0.8f,
        Menus = 0.7f,
        Crosshair = true,
        HeadBob = true,
        TeamColorSets = new[] { "standard", "redGreen", "blueYellow" },
        Actions = new[] { "move_forward", "jump", "crouch", "interact", "refill", "lean_left", "fire" },
    };

    /// <summary>A trimmed copy of input.jsonc's defaults: two keyboard-and-mouse slots and a pad slot each.</summary>
    private static readonly (string, IReadOnlyList<string>)[] Input =
    {
        ("move_forward", new[] { "key:W", "key:Up", "axis:LeftY-" }),
        ("jump", new[] { "key:Space", "pad:A" }),
        ("crouch", new[] { "key:Ctrl", "key:C", "pad:B" }),
        ("interact", new[] { "key:F", "pad:X" }),
        ("refill", new[] { "key:R", "pad:X" }),
        ("lean_left", new[] { "key:Q", "pad:LeftShoulder" }),
        ("fire", new[] { "mouse:Left", "axis:TriggerRight+" }),
    };

    [Fact]
    public void A_settings_file_from_before_the_settings_menu_loads_with_the_new_settings_at_their_defaults()
    {
        // What Phase 2's game saved (version 1): no bindings, window, crosshair style, subtitles, team colours...
        const string old = """
            {
              "fovDeg": 100,
              "mouseSensitivityDegPerCount": 0.12,
              "invertY": true,
              "crosshair": false,
              "headBob": false,
              "vsync": false,
              "graphicsPreset": "high",
              "renderScale": 0.75,
              "volume": 0.5,
              "openAllLevels": true,
              "version": 1
            }
            """;
        GameSettings s = GameSettings.FromJson(old, Defaults, out string? problem);
        Assert.Null(problem);
        // What was saved is kept...
        Assert.Equal(100f, s.FovDeg);
        Assert.Equal(0.12f, s.MouseSensitivityDegPerCount);
        Assert.True(s.InvertY);
        Assert.False(s.Crosshair);
        Assert.False(s.Vsync);
        Assert.Equal("high", s.GraphicsPreset);
        Assert.Equal(0.75f, s.RenderScale);
        Assert.Equal(0.5f, s.Volume);
        // ...a setting since dropped ("openAllLevels": every area is open now) is ignored...
        // ...and what wasn't saved starts at its default.
        Assert.Equal(220f, s.StickSpeedDegps);
        Assert.Equal(2f, s.StickCurve);
        Assert.Empty(s.Bindings);
        Assert.Equal("windowed", s.WindowMode);
        Assert.Equal(0, s.FrameCap);
        Assert.Equal("cross-dot", s.CrosshairStyle);
        Assert.True(s.Subtitles);
        Assert.True(s.HitMarker);
        Assert.True(s.IncomingFire);
        Assert.Equal(1f, s.HitEffect);
        Assert.Equal(1f, s.EffectsVolume);
        Assert.Equal("standard", s.TeamColors);
        Assert.Equal(1f, s.HudScale);
        Assert.Equal(30f, s.TouchLookDegPerCm);
        Assert.Equal(1f, s.TouchButtonScale);
        Assert.Equal(0.55f, s.TouchOpacity);
        Assert.False(s.TouchLeftHanded);
        Assert.Equal(GameSettings.CurrentVersion, s.Version);
    }

    [Fact]
    public void A_phone_starts_on_the_mobile_preset_at_full_resolution_and_a_30_fps_cap()
    {
        // As GameSettings.DefaultsFrom gives them on a phone: the mobile preset and its render scale (the screen's own,
        // since a smaller view scaled up has left some phones grey) first, a frame cap.
        var phone = new SettingsDefaults
        {
            MouseSensitivity = Defaults.MouseSensitivity, InvertY = Defaults.InvertY, StickSpeed = Defaults.StickSpeed, StickCurve = Defaults.StickCurve,
            TouchLook = Defaults.TouchLook, TouchLookRange = Defaults.TouchLookRange, TouchButtonScale = Defaults.TouchButtonScale,
            TouchButtonScaleRange = Defaults.TouchButtonScaleRange, TouchOpacity = Defaults.TouchOpacity, TouchOpacityRange = Defaults.TouchOpacityRange,
            TouchLayouts = Defaults.TouchLayouts, Vsync = Defaults.Vsync, FrameCap = 30, AutoRenderScale = true,
            GraphicsPresets = new[] { "mobile", "medium", "low", "high", "ultra" },
            RenderScales = new[] { 1f, 0.85f, 0.75f, 0.67f, 0.5f }, Fov = Defaults.Fov, FovMin = Defaults.FovMin, FovMax = Defaults.FovMax,
            Master = Defaults.Master, Effects = Defaults.Effects, Voices = Defaults.Voices, Ambience = Defaults.Ambience, Menus = Defaults.Menus,
            Crosshair = Defaults.Crosshair, HeadBob = Defaults.HeadBob, TeamColorSets = Defaults.TeamColorSets, Actions = Defaults.Actions,
        };
        GameSettings fresh = GameSettings.FromJson(null, phone, out _);
        Assert.Equal("mobile", fresh.GraphicsPreset);
        Assert.Equal(1f, fresh.RenderScale);
        Assert.Equal(30, fresh.FrameCap);
        // What a player chose stays theirs.
        GameSettings chosen = GameSettings.FromJson("""{ "graphicsPreset": "low", "renderScale": 0.85, "frameCap": 60, "version": 2 }""", phone, out _);
        Assert.Equal("low", chosen.GraphicsPreset);
        Assert.Equal(0.85f, chosen.RenderScale);
        Assert.Equal(60, chosen.FrameCap);
        // The automatic render scale (Phase 7) starts on, on a phone, and for settings saved there before it; off on a
        // computer; and either way a choice is kept.
        Assert.True(fresh.AutoRenderScale);
        Assert.True(chosen.AutoRenderScale);
        Assert.False(GameSettings.FromJson("""{ "autoRenderScale": false }""", phone, out _).AutoRenderScale);
        Assert.False(GameSettings.FromJson(null, Defaults, out _).AutoRenderScale);
        Assert.True(GameSettings.FromJson("""{ "autoRenderScale": true }""", Defaults, out _).AutoRenderScale);
        Assert.Equal(fresh.ToJson(), GameSettings.FromJson(fresh.ToJson(), phone, out _).ToJson());
    }

    [Fact]
    public void The_touch_settings_are_kept_in_their_ranges()
    {
        const string touch = """
            { "touchLookDegPerCm": 500, "touchButtonScale": 0.1, "touchOpacity": -2, "touchLeftHanded": true, "version": 2 }
            """;
        GameSettings s = GameSettings.FromJson(touch, Defaults, out string? problem);
        Assert.Null(problem);
        Assert.Equal(90f, s.TouchLookDegPerCm);
        Assert.Equal(0.7f, s.TouchButtonScale);
        Assert.Equal(0.55f, s.TouchOpacity); // nonsense (below nothing) goes back to the default
        Assert.True(s.TouchLeftHanded);
        GameSettings back = GameSettings.FromJson(s.ToJson(), Defaults, out problem);
        Assert.Null(problem);
        Assert.Equal(s.ToJson(), back.ToJson());
    }

    [Fact]
    public void Settings_from_before_the_touch_layouts_take_the_minimal_one_and_a_chosen_one_is_kept()
    {
        // Phase 6's file had no layout: a phone that saved its settings then gets the layout a new player starts on.
        const string phase6 = """
            { "touchLookDegPerCm": 40, "touchButtonScale": 1.1, "touchOpacity": 0.6, "touchLeftHanded": true, "version": 2 }
            """;
        GameSettings s = GameSettings.FromJson(phase6, Defaults, out string? problem);
        Assert.Null(problem);
        Assert.Equal("minimal", s.TouchLayout);
        // Tap to fire, auto-fire and the frame rate's read-out are off until they're asked for.
        Assert.False(s.TouchTapFire);
        Assert.False(s.TouchAutoFire);
        Assert.False(s.ShowFps);
        // A held FIRE keeps firing unless that's turned off (which is then kept).
        Assert.True(s.TouchHoldFire);
        Assert.False(GameSettings.FromJson("""{ "touchHoldFire": false }""", Defaults, out _).TouchHoldFire);
        // And aim help is on unless it's turned off.
        Assert.True(s.TouchAimHelp);
        Assert.False(GameSettings.FromJson("""{ "touchAimHelp": false }""", Defaults, out _).TouchAimHelp);
        // And so is a phone's vibration.
        Assert.True(s.Vibration);
        Assert.False(GameSettings.FromJson("""{ "vibration": false }""", Defaults, out _).Vibration);
        // And the view is first person until third's chosen (which is then kept).
        Assert.False(s.ThirdPerson);
        Assert.True(GameSettings.FromJson("""{ "thirdPerson": true }""", Defaults, out _).ThirdPerson);
        // What was saved is kept.
        Assert.Equal(40f, s.TouchLookDegPerCm);
        Assert.Equal(1.1f, s.TouchButtonScale);
        Assert.True(s.TouchLeftHanded);

        GameSettings fresh = GameSettings.FromJson(null, Defaults, out _);
        Assert.Equal("minimal", fresh.TouchLayout);

        // Classic, once chosen, stays; a layout that's gone goes back to the first.
        GameSettings classic = GameSettings.FromJson("""{ "touchLayout": "classic", "touchTapFire": true, "touchAutoFire": true, "showFps": true }""", Defaults, out _);
        Assert.Equal("classic", classic.TouchLayout);
        Assert.True(classic.TouchTapFire);
        Assert.True(classic.TouchAutoFire);
        Assert.True(classic.ShowFps);
        Assert.Equal(classic.ToJson(), GameSettings.FromJson(classic.ToJson(), Defaults, out _).ToJson());
        Assert.Equal("minimal", GameSettings.FromJson("""{ "touchLayout": "sideways" }""", Defaults, out _).TouchLayout);
    }

    [Fact]
    public void Bad_values_are_put_right()
    {
        const string bad = """
            {
              "fovDeg": 500, "mouseSensitivityDegPerCount": -3, "stickSpeedDegps": 99999, "stickCurve": 0,
              "windowMode": "huge", "frameCap": 59, "graphicsPreset": "cinematic", "renderScale": 0.8,
              "graphics": { "shadows": "extreme", "weeds": 7 },
              "volume": 1.5, "effectsVolume": -1, "subtitleSize": 9, "crosshairStyle": "skull", "crosshairColor": "#12345",
              "crosshairSize": 0.1, "cameraJolt": 3, "maskSpray": "NaN", "hitEffect": 4, "teamColors": "rainbow", "hudScale": 0,
              "bindings": { "jump": { "first": "key:J" }, "teleport": { "first": "key:T" } },
              "version": 2
            }
            """;
        GameSettings s = GameSettings.FromJson(bad.Replace("\"NaN\"", "-1"), Defaults, out string? problem);
        Assert.Null(problem);
        Assert.Equal(110f, s.FovDeg);
        Assert.Equal(0.07f, s.MouseSensitivityDegPerCount);
        Assert.Equal(1000f, s.StickSpeedDegps);
        Assert.Equal(2f, s.StickCurve);
        Assert.Equal("windowed", s.WindowMode);
        Assert.Equal(60, s.FrameCap);
        Assert.Equal("medium", s.GraphicsPreset);
        Assert.Equal(0.85f, s.RenderScale);
        Assert.Null(s.Graphics.Shadows);
        Assert.Equal(1f, s.Graphics.Weeds);
        Assert.Equal(1f, s.Volume);
        Assert.Equal(0f, s.EffectsVolume);
        Assert.Equal(2f, s.SubtitleSize);
        Assert.Equal("cross-dot", s.CrosshairStyle);
        Assert.Equal("", s.CrosshairColor);
        Assert.Equal(0.5f, s.CrosshairSize);
        Assert.Equal(1f, s.CameraJolt);
        Assert.Equal(0f, s.MaskSpray);
        Assert.Equal(1f, s.HitEffect);
        Assert.Equal("standard", s.TeamColors);
        Assert.Equal(1f, s.HudScale);
        // Bindings for an action that's gone are dropped; the rest stay.
        Assert.Equal(new[] { "jump" }, s.Bindings.Keys);
    }

    [Fact]
    public void A_file_that_isnt_settings_gives_the_defaults_and_says_why()
    {
        GameSettings s = GameSettings.FromJson("{ this is not json", Defaults, out string? problem);
        Assert.NotNull(problem);
        Assert.Equal(90f, s.FovDeg);
        Assert.True(s.Vsync);
        Assert.Equal("medium", s.GraphicsPreset);
        GameSettings none = GameSettings.FromJson(null, Defaults, out problem);
        Assert.Null(problem);
        Assert.Equal(0.8f, none.Volume);
    }

    [Fact]
    public void Settings_survive_a_save_and_a_reload()
    {
        GameSettings s = GameSettings.Defaults(Defaults);
        s.WindowMode = "borderless";
        s.FrameCap = 144;
        s.Graphics.Shadows = "off";
        s.Graphics.Glow = false;
        s.CrosshairStyle = "circle";
        s.CrosshairColor = "#4de8ff";
        s.TeamColors = "redGreen";
        s.CrouchToggle = true;
        s.Bindings["jump"] = new BindingOverride { First = "key:J", Pad = "" };
        GameSettings back = GameSettings.FromJson(s.ToJson(), Defaults, out string? problem);
        Assert.Null(problem);
        Assert.Equal(s.ToJson(), back.ToJson());
        Assert.Equal("off", back.Graphics.Shadows);
        Assert.Equal("key:J", back.Bindings["jump"].First);
        Assert.Equal("", back.Bindings["jump"].Pad);
        Assert.Null(back.Bindings["jump"].Second);
    }

    [Fact]
    public void Overrides_apply_over_the_defaults()
    {
        var overrides = new Dictionary<string, BindingOverride>
        {
            ["jump"] = new() { First = "key:J" },
            ["crouch"] = new() { Second = "" },
            ["fire"] = new() { Pad = "axis:TriggerLeft+" },
        };
        var set = new BindingSet(Input, overrides);
        Assert.Equal(new[] { "key:J", "pad:A" }, set.Effective("jump"));
        Assert.Equal(new[] { "key:Ctrl", "pad:B" }, set.Effective("crouch"));
        Assert.Equal(new[] { "mouse:Left", "axis:TriggerLeft+" }, set.Effective("fire"));
        Assert.Equal(new[] { "key:W", "key:Up", "axis:LeftY-" }, set.Effective("move_forward"));
        // Saved back, only the changes are kept.
        Dictionary<string, BindingOverride> saved = set.Overrides();
        Assert.Equal(new[] { "crouch", "fire", "jump" }, saved.Keys.Order());
        Assert.Equal("key:J", saved["jump"].First);
        Assert.Null(saved["jump"].Pad);
        Assert.Equal("", saved["crouch"].Second);
    }

    [Fact]
    public void Bindings_survive_a_reload()
    {
        var set = new BindingSet(Input);
        set.Assign("lean_left", BindingSet.Slot.First, "key:Z");
        set.Assign("jump", BindingSet.Slot.Pad, "pad:Y");
        GameSettings s = GameSettings.Defaults(Defaults);
        s.Bindings = set.Overrides();
        GameSettings back = GameSettings.FromJson(s.ToJson(), Defaults, out _);
        var reloaded = new BindingSet(Input, back.Bindings);
        foreach ((string action, _) in Input)
        {
            Assert.Equal(set.Effective(action), reloaded.Effective(action));
        }
    }

    [Fact]
    public void A_taken_binding_clashes_and_can_be_swapped()
    {
        var set = new BindingSet(Input);
        // The pad's X is shared by interact and refill in the defaults: that's no clash.
        Assert.Empty(set.Clashes());
        // Space for lean left: jump has it.
        (string Action, BindingSet.Slot Slot)? holder = set.Assign("lean_left", BindingSet.Slot.First, "key:Space");
        Assert.Equal(("jump", BindingSet.Slot.First), holder);
        Assert.Single(set.Clashes());
        // Swapped: jump gets lean left's old Q.
        set.Swap("lean_left", BindingSet.Slot.First, "jump", BindingSet.Slot.First, "key:Q");
        Assert.Equal("key:Space", set.Get("lean_left", BindingSet.Slot.First));
        Assert.Equal("key:Q", set.Get("jump", BindingSet.Slot.First));
        Assert.Empty(set.Clashes());
        // The pad's X for jump, though, clashes with both the actions sharing it.
        Assert.NotNull(set.Assign("jump", BindingSet.Slot.Pad, "pad:X"));
        Assert.Equal(2, set.Clashes().Count);
    }

    [Fact]
    public void Resetting_puts_the_defaults_back()
    {
        var set = new BindingSet(Input);
        set.Assign("jump", BindingSet.Slot.First, "key:J");
        set.Assign("fire", BindingSet.Slot.Pad, "");
        set.Reset("jump");
        Assert.Equal("key:Space", set.Get("jump", BindingSet.Slot.First));
        Assert.Equal("", set.Get("fire", BindingSet.Slot.Pad));
        set.ResetAll();
        Assert.Equal("axis:TriggerRight+", set.Get("fire", BindingSet.Slot.Pad));
        Assert.Empty(set.Overrides());
    }

    [Fact]
    public void A_binding_in_the_wrong_slot_or_badly_formed_is_refused_or_dropped()
    {
        var set = new BindingSet(Input);
        Assert.Throws<ArgumentException>(() => set.Assign("jump", BindingSet.Slot.First, "pad:A"));
        Assert.Throws<ArgumentException>(() => set.Assign("jump", BindingSet.Slot.Pad, "key:J"));
        Assert.Throws<ArgumentException>(() => set.Assign("jump", BindingSet.Slot.Pad, "axis:LeftX"));
        int dropped = set.Apply(new Dictionary<string, BindingOverride>
        {
            ["jump"] = new() { First = "pad:A", Pad = "wobble" },
            ["teleport"] = new() { First = "key:T" },
        });
        Assert.Equal(3, dropped);
        Assert.Equal(new[] { "key:Space", "pad:A" }, set.Effective("jump"));
    }

    [Fact]
    public void Playing_with_others_keeps_a_fit_name_your_character_the_last_few_addresses_and_the_pretend_lag()
    {
        GameSettings s = GameSettings.FromJson(
            "{ \"playerName\": \"  Ada\\u0007 the very long-named paintball player  \", \"playerLook\": 40, \"pretendLag_ms\": 9000, " +
            "\"recentAddresses\": [\"a\", \"A\", \" \", \"b\", \"c\", \"d\", \"e\", \"f\"] }", Defaults, out string? problem);
        Assert.Null(problem);
        Assert.Equal("Ada the very long-named", s.PlayerName);
        Assert.Equal(15, s.PlayerLook);
        Assert.Equal(500f, s.PretendLag_ms);
        Assert.Equal(new[] { "a", "b", "c", "d", "e" }, s.RecentAddresses);
        s.RememberAddress(" c ");
        s.RememberAddress("g:47820");
        Assert.Equal(new[] { "g:47820", "c", "a", "b", "d" }, s.RecentAddresses);
        GameSettings back = GameSettings.FromJson(s.ToJson(), Defaults, out _);
        Assert.Equal(s.RecentAddresses, back.RecentAddresses);
        Assert.Equal(s.PlayerName, back.PlayerName);
        Assert.Equal(new GameSettings().PlayerName, GameSettings.Defaults(Defaults).PlayerName);
    }

    [Fact]
    public void Your_profile_id_is_made_once_and_kept()
    {
        GameSettings first = GameSettings.FromJson(null, Defaults, out _);
        Assert.True(first.ProfileIdMade);
        Assert.Matches("^[0-9a-f]{32}$", first.ProfileId);
        Assert.DoesNotContain("profileIdMade", first.ToJson(), StringComparison.OrdinalIgnoreCase);
        GameSettings again = GameSettings.FromJson(first.ToJson(), Defaults, out _);
        Assert.False(again.ProfileIdMade);
        Assert.Equal(first.ProfileId, again.ProfileId);
        Assert.NotEqual(GameSettings.FromJson(null, Defaults, out _).ProfileId, first.ProfileId);

        // A file from before there were ids, or with a broken one, gets a new id.
        GameSettings old = GameSettings.FromJson("{ \"playerName\": \"Ada\" }", Defaults, out _);
        Assert.True(old.ProfileIdMade);
        Assert.Matches("^[0-9a-f]{32}$", old.ProfileId);
        GameSettings broken = GameSettings.FromJson("{ \"profileId\": \"../../not an id\" }", Defaults, out _);
        Assert.True(broken.ProfileIdMade);
        Assert.Matches("^[0-9a-f]{32}$", broken.ProfileId);
    }
}
