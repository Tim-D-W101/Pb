#nullable enable
using System;
using System.Globalization;
using Godot;
using Pb.Game.Core;

namespace Pb.Game.Ui;

/// <summary>
/// The menu's speed test (Phase 8): what it does and Start, or, back from one, its result: what it means in a line, one
/// thing to change if something would suit better (a button does it), the figures, and Copy, which puts it all on the
/// clipboard as text. <see cref="SpeedTest"/> does the measuring, and <see cref="SpeedReport"/> has the words.
/// </summary>
public partial class SpeedTestScreen : VBoxContainer
{
    private SpeedTestDef _def = null!;
    private GameSettings _settings = null!;
    private Action _changed = null!;

    /// <param name="start">Runs the test.</param>
    /// <param name="back">Back to the title.</param>
    /// <param name="changed">A setting was changed by the result's button.</param>
    public void Build(SpeedTestDef def, GameSettings settings, Action start, Action back, Action changed)
    {
        _def = def;
        _settings = settings;
        _changed = changed;
        bool phone = TouchUi.Phone;
        AddThemeConstantOverride("separation", phone ? 10 : 14);
        AddChild(UiKit.Title("Speed test", phone ? 26 : 34));
        SpeedReport? report = SpeedTest.Last;
        if (report is null)
        {
            Intro();
        }
        else
        {
            Result(report);
        }

        var buttons = new HFlowContainer { Name = "Buttons" };
        buttons.AddThemeConstantOverride("h_separation", 12);
        buttons.AddThemeConstantOverride("v_separation", 10);
        int width = phone ? 150 : 175;
        if (report?.Change is { } change)
        {
            Button apply = UiKit.Button(change.Words, () => { }, width);
            apply.Name = "Apply";
            apply.Pressed += () =>
            {
                Apply(change);
                apply.Text = "Done";
                apply.Disabled = true;
            };
            buttons.AddChild(apply);
        }

        if (report is not null)
        {
            Button copy = UiKit.Button("Copy", () => { }, width);
            copy.Name = "Copy";
            copy.Pressed += () =>
            {
                DisplayServer.ClipboardSet(report.Text());
                copy.Text = "Copied";
            };
            buttons.AddChild(copy);
        }

        Button run = UiKit.Button(report is null ? "Start" : "Run it again", start, width);
        run.Name = "Start";
        buttons.AddChild(run);
        Button leave = UiKit.Button("Back", back, width);
        leave.Name = "Back";
        buttons.AddChild(leave);
        AddChild(buttons);
    }

    private void Intro()
    {
        if (SpeedTest.Stopped)
        {
            SpeedTest.Stopped = false;
            AddChild(UiKit.Body("Stopped before its end, so there's no result.", 18, UiKit.Bad, wrap: true));
        }

        AddChild(Words($"About {Math.Round(_def.Length_s / 5f) * 5f:0} seconds on Thornwick Woods, once it has loaded: a fight, then a flight round the place, " +
                       "drawn at your own settings.", 20, UiKit.Text));
        AddChild(Words("At the end it says how fast the game ran here and which graphics suit. There's nothing to do meanwhile. The frame cap" +
                       (TouchUi.Phone ? " is" : " and v-sync are") + " lifted while it runs, to see what the game can really do here, and put back after.", 18, UiKit.Dim));
    }

    private void Result(SpeedReport report)
    {
        Label verdict = Words(report.Verdict, TouchUi.Phone ? 24 : 30, UiKit.Accent);
        verdict.Name = "Verdict";
        AddChild(verdict);
        AddChild(Words(report.Detail, 18, UiKit.Text));
        // On a phone, two figures to a row: it's wide and short, and the buttons should be there without scrolling.
        var grid = new GridContainer { Name = "Figures", Columns = TouchUi.Phone ? 4 : 2 };
        grid.AddThemeConstantOverride("h_separation", 26);
        grid.AddThemeConstantOverride("v_separation", TouchUi.Phone ? 4 : 6);
        int size = TouchUi.Phone ? 16 : 18;
        foreach ((string name, string value) in report.Rows())
        {
            grid.AddChild(UiKit.Body(name, size, UiKit.Dim));
            Label shown = UiKit.Body(value, size, wrap: true);
            shown.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(shown);
        }

        AddChild(grid);
    }

    private static Label Words(string text, int size, Color colour)
    {
        Label label = UiKit.Body(text, size, colour, wrap: true);
        label.CustomMinimumSize = new Vector2(TouchUi.Room(820f, TouchUi.PanelPadding), 0);
        return label;
    }

    /// <summary>The one thing the result suggests, set and kept as Settings would.</summary>
    private void Apply(SpeedChange change)
    {
        switch (change.Setting)
        {
            case SpeedSetting.Preset:
                _settings.GraphicsPreset = change.Value;
                break;
            case SpeedSetting.RenderScale:
                _settings.RenderScale = float.Parse(change.Value, CultureInfo.InvariantCulture);
                break;
            case SpeedSetting.FrameCap:
                _settings.FrameCap = int.Parse(change.Value, CultureInfo.InvariantCulture);
                break;
            case SpeedSetting.AutoScale:
                _settings.AutoRenderScale = true;
                break;
        }

        _settings.Save();
        _settings.ApplyWindow();
        _changed();
    }
}
