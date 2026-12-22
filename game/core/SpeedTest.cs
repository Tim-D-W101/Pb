#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Net;
using Pb.Game.Player;
using Pb.Game.Ui;
using Pb.Sim;
using Pb.Sim.Data;
using Pb.Sim.Events;
using Pb.Sim.Level;
using Pb.Sim.Match;

namespace Pb.Game.Core;

/// <summary>
/// The speed test (Phase 8; speedtest.jsonc): a fight on Thornwick Woods through your own eyes, then a flight round it,
/// with every frame's real length written down, drawn at your own settings. It's the same on every machine: the same
/// round, the same marks and the same way round, by the sim's ticks. The frame cap and v-sync are lifted while it runs
/// (they'd hide what the machine can do) and put back as it leaves, however it leaves. The result goes to the menu
/// (<see cref="Last"/>), which shows it and says what would suit; nothing's sent anywhere, and nothing in it says whose
/// it is. Esc, a phone's back button, its Stop button, or leaving a phone's app stops it.
/// </summary>
public partial class SpeedTest : Node, ISimEventListener
{
    /// <summary>What the level hands over for it.</summary>
    public readonly record struct Stage(SpeedTestDef Def, SimWorld Sim, LevelLayout Level, PlayerController Player, IReadOnlyList<OpponentPawn> Pawns,
        Hud Hud, CanvasLayer MaskSpray, PresentationDef View, GameSettings Settings, string Preset, float RenderScale);

    private enum Part
    {
        Fight,
        Fly,
        Over,
    }

    private readonly List<float> _fight = new(1 << 15);
    private readonly List<float> _flown = new(1 << 15);
    private readonly List<SpeedPilot> _pilots = new();
    private Stage _stage;
    private FlyPath _path = null!;
    private Camera3D _camera = null!;
    private Label _left = null!;
    private Part _part = Part.Fight;
    private double _at;
    private ulong _last;
    private int _shownLeft = -1;
    private int _outInFight;
    private int _shot;
    private Vector3 _heading = Vector3.Forward;

    /// <summary>The last test's result this time the game's been open, or null.</summary>
    public static SpeedReport? Last { get; private set; }

    /// <summary>Whether the last test was stopped before its end: the menu says nothing was measured.</summary>
    public static bool Stopped { get; set; }

    /// <summary>Balls fired and people put out in the last test's fight, for <c>--speed-test</c>'s check.</summary>
    public static (int Balls, int Out) LastFight { get; private set; }

    /// <summary>The round it's run on.</summary>
    public static (AreaEntryDef Entry, TierDef Tier, GameMode Mode, int Size, ObjectiveChoice Objective, int Balls) Round(GameData data, SpeedTestDef def)
    {
        AreaEntryDef entry = data.Areas.Areas.FirstOrDefault(a => a.Id == def.Level)
            ?? throw new InvalidOperationException($"{SpeedTestDef.File}: no area '{def.Level}'");
        GameMode mode = data.Config.Rules.FindMode(def.Mode) ?? throw new InvalidOperationException($"{SpeedTestDef.File}: no mode '{def.Mode}'");
        TierDef tier = entry.Tiers.FirstOrDefault(t => t.Id == def.Tier) ?? entry.Tiers[0];
        return (entry, tier, mode, def.Size, data.Config.Rules.Objectives.Find(ObjectiveKind.Eliminate)!, 0);
    }

    /// <summary>What its loading card says.</summary>
    public static LoadingCard.What Loading(AreaEntryDef entry) =>
        new("Speed test", $"{entry.DisplayName}, at your own settings", PlaceStills.For(entry.Id, RecordBook.WholeArea));

    public void Start(in Stage stage)
    {
        _stage = stage;
        SpeedTestDef def = stage.Def;
        Last = null;
        Stopped = false;
        LastFight = default;
        _path = new FlyPath(def.Fly.Path_m, stage.Level.GroundAt);
        LiftLimits();
        if (Args.Has("--fast"))
        {
            Engine.MaxPhysicsStepsPerFrame = 1024; // filmed at a low --fixed-fps, as the bot match is
        }

        PlaceEveryone();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        BuildCard();
        _last = Time.GetTicksUsec();
    }

    /// <summary>
    /// The frame cap and v-sync off. (Where the system holds the game to the screen's rate all the same, as many phones do,
    /// the result says so.)
    /// </summary>
    private static void LiftLimits()
    {
        Engine.MaxFps = 0;
        if (DisplayServer.GetName() != "headless")
        {
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        }
    }

    /// <summary>The cap and v-sync as Settings has them, however the test ends.</summary>
    public override void _ExitTree() => _stage.Settings?.ApplyWindow();

    /// <summary>Both sides to their marks, with the fight's pilots at their controls.</summary>
    private void PlaceEveryone()
    {
        SpeedFightDef fight = _stage.Def.Fight;
        var ours = new List<float[]> { fight.You_m };
        ours.AddRange(fight.Mates_m);
        int who = 0;
        SpeedPilot Pilot(PawnBody body, float[] mark, float yaw, IReadOnlyList<float[]> across, ICommandSource? own)
        {
            var at = new System.Numerics.Vector3(mark[0], _stage.Level.GroundAt(mark[0], mark[1]), mark[1]);
            System.Numerics.Vector2 gap = SpeedPilot.GapFor(mark[0], across);
            var aim = new System.Numerics.Vector3(gap.X, _stage.Level.GroundAt(gap.X, gap.Y) + fight.Aim_m, gap.Y);
            body.Teleport(at, yaw);
            var pilot = new SpeedPilot(_stage.Sim.Config, fight, own, at, aim, who++);
            _pilots.Add(pilot);
            return pilot;
        }

        _stage.Player.AutoPilot = Pilot(_stage.Player, fight.You_m, 0f, fight.Opponents_m, null);
        int team = _stage.Player.State.Team;
        OpponentPawn[] mates = _stage.Pawns.Where(p => p.State.Team == team).ToArray();
        OpponentPawn[] others = _stage.Pawns.Where(p => p.State.Team != team).ToArray();
        for (int i = 0; i < Math.Min(mates.Length, fight.Mates_m.Length); i++)
        {
            mates[i].Pilot = Pilot(mates[i], fight.Mates_m[i], 0f, fight.Opponents_m, mates[i].Pilot);
        }

        for (int i = 0; i < Math.Min(others.Length, fight.Opponents_m.Length); i++)
        {
            others[i].Pilot = Pilot(others[i], fight.Opponents_m[i], MathF.PI, ours, others[i].Pilot);
        }
    }

    public void OnSimEvent(in SimEvent e)
    {
        if (_part == Part.Fight)
        {
            LastFight = (LastFight.Balls + (e.Type == SimEventType.ShotFired ? 1 : 0), LastFight.Out + (e.Type == SimEventType.PlayerEliminated ? 1 : 0));
        }
    }

    public override void _Process(double delta)
    {
        if (_part == Part.Over)
        {
            return;
        }

        // The frame that has just been, in real time: a frame's work and its wait for the GPU both.
        ulong now = Time.GetTicksUsec();
        float frame = (now - _last) / 1_000_000f;
        _last = now;
        SpeedTestDef def = _stage.Def;
        double before = _at;
        _at += delta;
        if (_part == Part.Fight)
        {
            if (before >= def.Settle_s)
            {
                _fight.Add(frame);
            }

            Shot(def.Settle_s, "fight");
            Shot(def.Settle_s + def.Fight.Length_s * 0.6, "fight-later");
            if (_at >= def.Settle_s + def.Fight.Length_s)
            {
                TakeOff();
            }
        }
        else
        {
            if (before >= def.Cut_s)
            {
                _flown.Add(frame);
            }

            for (int i = 0; i < 6; i++)
            {
                Shot(def.Cut_s + def.Fly.Length_s * (i + 0.2) / 6, $"fly-{i + 1}", first: 2 + i);
            }

            if (_at >= def.Cut_s + def.Fly.Length_s)
            {
                Finish();
                return;
            }

            Fly();
        }

        double left = _part == Part.Fight ? def.Length_s - _at : def.Cut_s + def.Fly.Length_s - _at;
        if ((int)Math.Ceiling(left) is var seconds && seconds != _shownLeft)
        {
            _shownLeft = seconds;
            _left.Text = $"Speed test: {seconds} s left";
        }
    }

    /// <summary><c>--speed-shots=DIR</c>: the screen as the test passes <paramref name="at"/> seconds of this part, once each.</summary>
    private void Shot(double at, string name, int first = -1)
    {
        int index = first >= 0 ? first : name == "fight" ? 0 : 1;
        if (_shot == index && _at >= at)
        {
            _shot++;
            StepShots.Take(this, "--speed-shots", index, name);
        }
    }

    /// <summary>The fight's over: a camera of its own takes off, and the round goes on below as the bots like.</summary>
    private void TakeOff()
    {
        _part = Part.Fly;
        _at = 0;
        foreach (SpeedPilot pilot in _pilots)
        {
            pilot.Fighting = false;
        }

        _stage.Hud.Visible = false;
        _stage.MaskSpray.Visible = false;
        _stage.Player.ViewModel.Hidden = true;
        if (_stage.Player.Body is { } body)
        {
            body.ShadowOnly = false;
        }

        _camera = new Camera3D { Name = "SpeedCamera", Fov = _stage.Player.Camera.Fov, Near = 0.05f, Far = _stage.View.Camera.FarClip_m };
        AddChild(_camera);
        Fly();
        _camera.MakeCurrent();
    }

    private void Fly()
    {
        SpeedFlyDef fly = _stage.Def.Fly;
        float along = _path.Length * (float)Math.Clamp(_at / (_stage.Def.Cut_s + fly.Length_s), 0.0, 1.0);
        Vector3 at = _path.At(along).ToGodot();
        Vector3 to = _path.At(Math.Min(along + fly.LookAhead_m, _path.Length)).ToGodot() - at;
        if (to.Length() > fly.LookAhead_m * 0.4f)
        {
            _heading = to.Normalized(); // (near the end of the way it keeps looking as it was)
        }

        _camera.GlobalPosition = at;
        _camera.Rotation = new Vector3(Mathf.Asin(_heading.Y) - Mathf.DegToRad(fly.LookDown_deg), Mathf.Atan2(-_heading.X, -_heading.Z), 0f);
    }

    /// <summary>A line at the top of the screen with how long is left, and a button to stop.</summary>
    private void BuildCard()
    {
        var layer = new CanvasLayer { Name = "Card", Layer = 20 };
        AddChild(layer);
        Rect2 safe = TouchUi.SafeArea(GetTree().Root);
        var root = new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore, Theme = UiKit.Theme };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);
        HBoxContainer row = UiKit.Row(18);
        row.Name = "Row";
        _left = UiKit.Body("Speed test", 18);
        _left.CustomMinimumSize = new Vector2(190, 0);
        row.AddChild(_left);
        Button stop = UiKit.Button("Stop", Stop, 90);
        stop.Name = "Stop";
        row.AddChild(stop);
        PanelContainer panel = UiKit.Panel(row);
        panel.Name = "Panel";
        panel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.Position = new Vector2(panel.Position.X, safe.Position.Y + 14f);
        root.AddChild(panel);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_part != Part.Over && e.IsActionPressed("pause"))
        {
            GetViewport().SetInputAsHandled();
            Stop();
        }
    }

    public override void _Notification(int what)
    {
        // A phone's back button; and its app left (a call, the home button): frames it isn't drawing would be counted.
        if (_part != Part.Over && _stage.Def is not null &&
            (what == NotificationWMGoBackRequest || what == NotificationApplicationPaused || (what == NotificationApplicationFocusOut && OS.HasFeature("mobile"))))
        {
            Stop();
        }
    }

    private void Stop()
    {
        if (_part == Part.Over)
        {
            return;
        }

        GD.Print("SPEED TEST: stopped before its end");
        Stopped = true;
        Leave();
    }

    private void Finish()
    {
        SpeedTestDef def = _stage.Def;
        SpeedNumbers numbers = SpeedNumbers.Of(_fight, _flown, def.SpikeTimes, def.Spike_ms);
        Last = new SpeedReport(numbers, Facts(), def,
            new SpeedReport.Choices(_stage.View.Graphics.Presets.Select(p => p.Name).ToArray(), _stage.View.Graphics.RenderScales, GameSettings.FrameCaps));
        // In the log too, for a run with nobody at the screen.
        GD.Print("SPEED TEST: " + Last.Text().Replace("\n", "\nSPEED TEST: ", StringComparison.Ordinal));
        GD.Print($"SPEED TEST: {LastFight.Balls} balls fired and {LastFight.Out} people put out in the fight; the way round is {_path.Length:0} m");
        Leave();
    }

    private void Leave()
    {
        _part = Part.Over;
        GameSession.ReturnTo = "speed";
        GetTree().ChangeSceneToFile(GameSession.MainScene);
    }

    /// <summary>What it ran on. Only what bears on the speed: no names, no folders, nothing of whose machine it is.</summary>
    private SpeedFacts Facts()
    {
        GameSettings settings = _stage.Settings;
        GraphicsParts parts = settings.Graphics;
        bool drawn = DisplayServer.GetName() != "headless";
        Vector2I window = GetTree().Root.Size;
        string renderer = RenderingServer.GetCurrentRenderingMethod() switch
        {
            "forward_plus" => "Forward+",
            "mobile" => "Mobile",
            "gl_compatibility" => "Compatibility",
            var other => other,
        };
        return new SpeedFacts
        {
            Phone = TouchUi.Phone,
            Card = drawn ? RenderingServer.GetVideoAdapterName() : "none (nothing was drawn)",
            Renderer = drawn ? $"{renderer} ({RenderingServer.GetCurrentRenderingDriverName()})" : "none",
            Width = window.X,
            Height = window.Y,
            Refresh_hz = drawn ? Math.Max(0f, DisplayServer.ScreenGetRefreshRate()) : 0f,
            Preset = _stage.Preset,
            OwnParts = parts.Shadows is not null || parts.AmbientOcclusion is not null || parts.Glow is not null || parts.Weeds is not null ||
                       parts.Sunbeams is not null || parts.GroundDetail is not null,
            RenderScale = _stage.RenderScale,
            AutoScale = settings.AutoRenderScale == true,
            FrameCap = settings.FrameCap,
            Processor = $"{OS.GetProcessorName().Trim()}, {OS.GetProcessorCount()} threads",
            System = $"{OS.GetName()} {OS.GetVersion()}".Trim() + (TouchUi.Phone ? $", {OS.GetModelName()}" : ""),
            Build = BuildStamp.Line,
        };
    }
}
