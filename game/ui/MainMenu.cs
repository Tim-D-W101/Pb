using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Core;
using Pb.Game.Platform;
using Pb.Net.Platform;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;

namespace Pb.Game.Ui;

/// <summary>
/// The main scene: title, where to play (an area, the place in it, the mode, size, objective and difficulty: every
/// area and place open), the circuit (a second way in; free play stays open), the training ground (the Phase 1 range),
/// settings and quit. Start stores the choices in
/// <see cref="GameSession"/> and loads the level, where the briefing card takes over. <c>-- --smoke-test</c> builds
/// every screen, checks every area offers all its places and the round choices (and that picking a mode offers its
/// sizes, and a place its objectives), counts the circuit's stops and checks Start sits in the safe area, and quits.
/// <c>--circuit-smoke</c> is that circuit check on its own, for a phone's safe area.
/// <c>--circuit-tour</c> plays both runs from the first stop to the last (a loss, then a win, of each first stop,
/// then Next through to the farm) and prints <c>CIRCUIT TOUR SMOKE PASS</c>.
/// <c>-- --menu-tour</c> shows each screen in turn (for screenshots
/// with <c>--write-movie</c>) and quits. <c>--menu-shots=DIR</c> with that saves the title at the window's own size.
/// <c>--circuit-shots=DIR</c> saves the circuit list the same way. <c>--circuit-finish</c> with that saves the summary
/// that a win of the last stop shows. <c>-- --level=ID</c> (with <c>--place</c>, <c>--mode</c>, <c>--size</c>,
/// <c>--tier</c> and the level's other options) skips the menu once and goes straight to the level: exported builds
/// can't be told which scene to run, so that's how a build starts a round, or a scripted run, from the command line.
/// <c>-- --menu-play</c> (with the level's options, say <c>--bot-match</c>) starts the round the level list offers by
/// its Start button, as a click would: the way a person gets into a round, for CI.
/// <c>-- --speed-test</c> runs the speed test from its Start button and checks its result and that the frame cap and
/// v-sync are as they were (<c>SMOKE PASS</c> or <c>FAIL</c>).
/// </summary>
public partial class MainMenu : Control
{
    private GameData _data = null!;
    private PresentationDef _view = null!;
    private GameSettings _settings = null!;
    private RecordBook _records = null!;
    private Control _title = null!;
    private Control _levels = null!;
    private Control _settingsScreen = null!;
    private Control _others = null!;
    private Control _circuit = null!;
    private Control _speed = null!;
    private int _tourFrame = -1;
    private int _circuitFrame = -1;
    private TextureRect _backdrop = null!;
    private TextureRect? _wash;
    private static bool _skippedToLevel;
    private static bool _runtimeLogged;

    public override void _Ready()
    {
        if (!_runtimeLogged)
        {
            // In the log a player sends: the runtime, whether the export kept game/Pb.csproj's JIT switches, and how the
            // game's drawn (the renderer, its driver and the GPU: a phone's log shows what it ran on).
            _runtimeLogged = true;
            GD.Print($".NET {System.Environment.Version} ({System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}): " +
                     $"TieredPGO={AppContext.GetData("System.Runtime.TieredPGO") ?? "default"}, " +
                     $"QuickJitForLoops={AppContext.GetData("System.Runtime.TieredCompilation.QuickJitForLoops") ?? "default"}");
            GD.Print(RenderInfo.Line(GetViewport()));
        }

        if (Args.Has("--server") && !_skippedToLevel)
        {
            // The dedicated server: no menu at all.
            _skippedToLevel = true;
            Callable.From(() => GetTree().ChangeSceneToFile(GameSession.ServerScene)).CallDeferred();
            return;
        }

        SetAnchorsPreset(LayoutPreset.FullRect);
        Theme = UiKit.Theme;
        // On a phone the menus are drawn again only when something on them changes.
        IdleDrawing.Idle = true;
        _backdrop = UiKit.Backdrop();
        AddChild(_backdrop);

        try
        {
            var source = new GodotDataSource();
            _data = GameData.Load(source);
            _view = Jsonc.Load<PresentationDef>(source, PresentationDef.File);
            InputSetup.Apply(Jsonc.Load<InputDef>(source, InputDef.File));
        }
        catch (DataException ex)
        {
            GD.PushError(ex.Message);
            AddChild(UiKit.Overlay(UiKit.Panel(UiKit.Body(ex.Message, 20, UiKit.Bad, wrap: true), 900f)));
            if (Args.Has("--smoke-test"))
            {
                GetTree().QuitCleanly(1);
            }

            return;
        }

        _settings = GameSettings.Load(_view);
        InputSetup.Apply(_settings.Bindings);
        // On a phone the interface is drawn bigger (by the screen's density) before any screen is laid out.
        TouchUi.ScaleInterface(GetTree().Root, _view.Touch);
        Platforms.Attach(GetTree());
        _settings.ApplyWindow();
        Pb.Game.Audio.UiSounds.Volume_db = _view.Audio.Volume_db + _view.Audio.Mix.Menu;
        Pb.Game.Audio.UiSounds.Variations = _view.Audio.Variations;
        Pb.Game.Audio.SoundBank.Warm(_view.Audio.Variations);
        _settings.ApplyVolume();
        _records = Profile.Load(_data.Areas);
        bool skipping = Args.Has("--level") && !_skippedToLevel;
        if (GameSession.LevelId is null && !skipping && _records.Data.Last is { } last && _data.Levels.ContainsKey(last.Level))
        {
            // The choices you made last time the game ran (not when skipping to the level the command line names).
            GameSession.LevelId = last.Level;
            GameSession.PlaceId = last.Place.Length > 0 ? last.Place : null;
            GameSession.ModeId = last.Mode;
            GameSession.Size = last.Size;
            GameSession.TierId = last.Tier;
            GameSession.ObjectiveId = last.Objective.Length > 0 ? last.Objective : null;
            GameSession.Balls = last.Balls > 0 ? last.Balls : null;
        }

        Input.MouseMode = Input.MouseModeEnum.Visible;

        // The compound behind the menu, where there's a screen to show it on (not in CI's headless runs, nor where the
        // graphics preset leaves it out: a phone's, which would keep the GPU busy in the menus): built a piece a frame
        // behind the plain backdrop, which then fades to a shade over it.
        if (DisplayServer.GetName() != "headless" && !Args.Has("--smoke-test") && !Args.Has("--menu-shots") && !Args.Has("--circuit-shots") &&
            !(Args.Has("--level") && !_skippedToLevel) &&
            _view.Graphics.Effective(_settings.GraphicsPreset, _settings.Graphics).MenuBackdrop)
        {
            _wash = new TextureRect
            {
                Name = "Shade", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
            };
            _wash.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(_wash);
            MoveChild(_wash, _backdrop.GetIndex() + 1);
            var scene = new MenuBackdrop { Name = "Backdrop3D" };
            AddChild(scene);
            scene.Shown += () => CreateTween().TweenProperty(_backdrop, "modulate:a", 0f, 1.2);
            // The area you played last (else the first) behind the menu.
            scene.Build(_data, _view, _settings, ShownArea().Id);
        }

        _title = TitleScreen();
        _levels = LevelSelect();
        _settingsScreen = SettingsScreen();
        _others = OthersScreen();
        _circuit = MakeCircuit(GameSession.StopId is null || GameSession.JourneySolo);
        _speed = SpeedScreen();
        foreach (Control screen in new[] { _title, _levels, _settingsScreen, _others, _circuit, _speed })
        {
            AddChild(screen);
        }

        bool backToCircuit = GameSession.ReturnTo == "circuit";
        if (GameSession.ReturnTo == "levels")
        {
            ShowLevels();
        }
        else if (backToCircuit)
        {
            Open(_circuit);
        }
        else if (GameSession.ReturnTo == "speed")
        {
            Open(_speed);
        }
        else
        {
            Open(_title);
        }

        GameSession.ReturnTo = null;

        if (Args.Has("--smoke-test"))
        {
            SmokeTest();
        }
        else if (Args.Has("--speed-test"))
        {
            CheckSpeedTest();
        }
        else if (Args.Has("--circuit-smoke"))
        {
            // The three phones: the same circuit check as the menu smoke, without the desktop cards' height check
            // (a phone stacks those cards, and that check is the 1600 × 900 layout).
            CircuitSmoke();
        }
        else if (Args.Has("--menu-tour"))
        {
            _tourFrame = 0;
        }
        else if (Args.Has("--circuit-tour"))
        {
            var tour = new CircuitTour { Name = "CircuitTour" };
            AddChild(tour);
            tour.StartMenu(backToCircuit);
        }
        else if (Args.Has("--circuit-shots"))
        {
            ShowCircuit();
            // A picture of one run, optionally with the first N stops already won, so a later stop is the open one.
            PoseCircuitShot();
            if (Args.Has("--circuit-finish"))
            {
                // The summary a win of the last stop shows, over the list. Nothing is written to the save.
                AddChild(FinishOverlay(Args.Value("--circuit-run") != "teams"));
            }

            _circuitFrame = 0;
        }
        else if (Args.Has("--menu-touch-demo"))
        {
            var demo = new MenuTouchDemo { Name = "MenuTouchDemo" };
            AddChild(demo);
            demo.Start(_title, () => _levels, _settingsScreen, _others, () => _circuit, _speed);
        }
        else if ((Args.Has("--host") || Args.Has("--join")) && !_skippedToLevel)
        {
            // Playing with others from the command line (once): hosting, or joining the address given, then the lobby.
            _skippedToLevel = true;
            Callable.From(StartWithOthers).CallDeferred();
        }
        else if (Args.Has("--level") && !_skippedToLevel)
        {
            // The level reads --level, --mode, --size and --tier itself. Only once, so the menu works after the round.
            _skippedToLevel = true;
            Callable.From(() => GetTree().ChangeSceneToFile(GameSession.LevelScene)).CallDeferred();
        }
        else if (Args.Has("--menu-play") && !_skippedToLevel)
        {
            // --menu-play (CI, with the level's own options, say --bot-match): the round the level list offers, started
            // by its Start button as a click would, so the way a person gets into a round is run from end to end (the
            // menu's choice, its loading card, the level's taking over from it). Once.
            _skippedToLevel = true;
            ShowLevels();
            Callable.From(() =>
            {
                if (_levels.FindChild($"Start_{ShownArea().Id}", recursive: true, owned: false) is Button start)
                {
                    start.EmitSignal(BaseButton.SignalName.Pressed);
                }
                else
                {
                    GD.PushError("--menu-play: the level list has no Start button");
                    GetTree().QuitCleanly(1);
                }
            }).CallDeferred();
        }
    }

    /// <summary>
    /// A phone's back button (Godot's go-back request): a screen's Back, and on the title screen out of the game, as
    /// phones do.
    /// </summary>
    public override void _Notification(int what)
    {
        if (what != NotificationWMGoBackRequest || _title is null)
        {
            return;
        }

        if (_title.Visible)
        {
            GetTree().QuitCleanly();
            return;
        }

        foreach (Control screen in new[] { _levels, _settingsScreen, _others, _circuit, _speed })
        {
            if (screen.Visible && screen.FindChild("Back", recursive: true, owned: false) is Button { Visible: true } back)
            {
                back.EmitSignal(BaseButton.SignalName.Pressed);
                return;
            }
        }

        Open(_title);
    }

    public override void _Process(double delta)
    {
        if (_circuitFrame >= 0)
        {
            // The list, at the window's own size. Movie Maker films at 1600×900.
            // Laid out by now, so a named stop can be scrolled up. Start stays pinned.
            // Twice: the list's height settles after the first scroll, and the second lands on the stop.
            if (_circuitFrame is 8 or 14 && _circuit is CircuitScreen posed && Args.Value("--circuit-at") is { Length: > 0 } at)
            {
                posed.Reveal(at);
            }

            if (_circuitFrame == 16)
            {
                StepShots.Take(this, "--circuit-shots", 1, Args.Has("--circuit-finish") ? "finish" : "list");
                if (!Args.Has("--write-movie"))
                {
                    GetTree().QuitCleanly();
                    return;
                }
            }

            _circuitFrame++;
            return;
        }

        if (_tourFrame < 0)
        {
            return;
        }

        // Frames, not seconds, so captures come out the same at any rendering speed.
        // The title, before the tour leaves it. Movie Maker films at 1600×900; this is the window's own size.
        if (_tourFrame == 12)
        {
            StepShots.Take(this, "--menu-shots", 1, "title");
        }

        // A title picture doesn't need the rest of the tour.
        if (_tourFrame == 16 && Args.Has("--menu-shots") && !Args.Has("--write-movie"))
        {
            GetTree().QuitCleanly();
            return;
        }

        switch (_tourFrame++)
        {
            case 45:
                ShowLevels();
                break;
            case 55:
                // A part of the first area, then teams there (with its objectives).
                Press("Place_*_1");
                break;
            case 65:
                Press("Mode_*_2");
                break;
            case 75:
            case 85:
            case 95:
                // Each of the other areas in turn, every one open.
                Press($"Area_{(_tourFrame - 66) / 10}");
                break;
            case 100:
                Open(_others);
                break;
            case 105:
                Open(_settingsScreen);
                break;
            case 125:
            case 145:
            case 165:
            case 185:
                // Each of the settings' tabs in turn.
                if (_settingsScreen.FindChild("SettingsMenu", recursive: true, owned: false) is SettingsMenu menu)
                {
                    menu.Tabs.CurrentTab = (_tourFrame - 106) / 20;
                }

                break;
            case 210:
                GetTree().QuitCleanly();
                break;
        }
    }

    /// <summary>
    /// <c>--host</c> (on <c>--port=N</c>) or <c>--join=ADDRESS</c>, as <c>--name=NAME</c> playing character <c>--look=N</c>,
    /// with <c>--password=WORD</c> if the game has one: starts the game with others and goes to its lobby. Hosting, the round
    /// is the one the menus last chose, or <c>--level</c>, <c>--mode</c> and the rest.
    /// </summary>
    private void StartWithOthers()
    {
        GameSession.StopId = null;
        IIdentity you = Platforms.Current.Identity;
        string name = Args.Value("--name") is { Length: > 0 } given ? given : you.Name;
        byte look = byte.TryParse(Args.Value("--look"), out byte l) ? l : (byte)_settings.PlayerLook;
        string password = Args.Value("--password") ?? "";
        try
        {
            if (Args.Value("--join") is { Length: > 0 } address)
            {
                Pb.Game.Net.NetStart.Join(GetTree(), address, name, look, password, key: you.Id);
            }
            else
            {
                Pb.Game.Net.NetStart.Host(GetTree(), _data, name, look, int.TryParse(Args.Value("--port"), out int port) ? port : null, password);
            }
        }
        catch (InvalidOperationException ex)
        {
            GD.PushError(ex.Message);
            if (DisplayServer.GetName() == "headless")
            {
                GetTree().QuitCleanly(1);
                return;
            }

            AddChild(UiKit.Overlay(UiKit.Panel(UiKit.Body(ex.Message, 20, UiKit.Bad, wrap: true), 700f)));
            return;
        }

        GetTree().ChangeSceneToFile(GameSession.LobbyScene);
    }

    /// <summary>Presses the first button on the place picker named like <paramref name="pattern"/> (the tour).</summary>
    private void Press(string pattern)
    {
        if (_levels.FindChild(pattern, recursive: true, owned: false) is Button button)
        {
            button.ButtonPressed = true;
        }
    }

    private void Open(Control screen, Button? focus = null)
    {
        foreach (Control s in new[] { _title, _levels, _settingsScreen, _others, _circuit, _speed })
        {
            s.Visible = s == screen;
        }

        // The title leaves the place behind it in full light on the right; the others have words all the way across.
        if (_wash is not null)
        {
            _wash.Texture = Wash(_view.MenuBackdrop.Shade, screen == _title ? _view.MenuBackdrop.ShadeRight : _view.MenuBackdrop.ShadeScreens);
        }

        // Keyboard and pad navigation start on the first button, not a Back up in the corner (or the one asked for).
        // Deferred, and only if it's still on screen: a rebuild (the posed circuit) frees the button first.
        Button[] buttons = screen.FindChildren("*", nameof(Button), owned: false).OfType<Button>().Where(b => !b.Disabled).ToArray();
        focus ??= buttons.FirstOrDefault(b => b.Name != "Back") ?? buttons.FirstOrDefault();
        if (focus is not null)
        {
            Button button = focus;
            Callable.From(() =>
            {
                if (IsInstanceValid(button) && button.IsInsideTree())
                {
                    button.GrabFocus();
                }
            }).CallDeferred();
        }
    }

    /// <summary>Where to play, built afresh (your records may have changed), on the area you played last.</summary>
    private void ShowLevels()
    {
        int index = _levels.GetIndex();
        RemoveChild(_levels);
        _levels.QueueFree();
        _levels = LevelSelect();
        AddChild(_levels);
        MoveChild(_levels, index);
        Open(_levels, _levels.FindChild($"Start_{ShownArea().Id}", recursive: true, owned: false) as Button);
    }

    /// <summary>The area last chosen (this session or the last), else the first.</summary>
    private AreaEntryDef ShownArea() =>
        _data.Areas.Areas.FirstOrDefault(a => a.Id == GameSession.LevelId && _data.Levels.ContainsKey(a.Id)) ?? _data.Areas.Areas[0];

    private Control TitleScreen()
    {
        VBoxContainer column = UiKit.Column(14);
        var title = new TitleMark { Name = "Title" };
        title.Configure("PB", UiKit.Accent);
        column.AddChild(title);
        Label tagline = UiKit.Body("First-person paintball in an abandoned compound", 22, UiKit.Dim, wrap: TouchUi.Phone);
        if (TouchUi.Phone)
        {
            tagline.CustomMinimumSize = new Vector2(360, 0); // as wide as the mark, beside the buttons
        }

        column.AddChild(tagline);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 26) });
        VBoxContainer buttons = UiKit.Column(14);
        buttons.CustomMinimumSize = new Vector2(380, 0);
        buttons.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        buttons.AddChild(UiKit.Button("Play", ShowLevels));
        Button circuit = UiKit.Button("The circuit", ShowCircuit);
        circuit.Name = "TheCircuit";
        buttons.AddChild(circuit);
        Button others = UiKit.Button("Play with others", () => Open(_others));
        others.Name = "PlayWithOthers";
        buttons.AddChild(others);
        buttons.AddChild(UiKit.Button("Training ground", () => Load(GameSession.RangeScene, new LoadingCard.What("Training ground", "Setting out the targets…", null))));
        buttons.AddChild(UiKit.Button("Settings", () => Open(_settingsScreen)));
        Button speed = UiKit.Button("Speed test", () => Open(_speed));
        speed.Name = "SpeedTest";
        buttons.AddChild(speed);
        buttons.AddChild(UiKit.Button("Quit", () => GetTree().QuitCleanly()));
        // A phone's screen is wide and short: the buttons go beside the title, all of them in sight.
        HBoxContainer? side = null;
        if (TouchUi.Phone)
        {
            side = UiKit.Row(40);
            side.AddChild(column);
            buttons.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            side.AddChild(buttons);
        }
        else
        {
            column.AddChild(buttons);
        }

        if (GameSession.Notice is { } notice)
        {
            // Why the last game with others ended.
            Label said = UiKit.Body(notice, 18, UiKit.Bad, wrap: true);
            said.CustomMinimumSize = new Vector2(380, 0);
            column.AddChild(said);
            GameSession.Notice = null;
        }

        // Which build this is, small in the bottom corner, on a computer and a phone alike: the two can be seen to match.
        var whole = new Control { MouseFilter = MouseFilterEnum.Ignore };
        whole.SetAnchorsPreset(LayoutPreset.FullRect);
        whole.AddChild(Screen(side ?? (Control)column, left: true));
        Rect2 safe = TouchUi.SafeArea(GetTree().Root);
        Vector2 inset = GetTree().Root.GetVisibleRect().Size - safe.End;
        float corner = TouchUi.Phone ? 10f : 22f;
        Label build = UiKit.Body(Pb.Game.Net.BuildStamp.Line, TouchUi.Phone ? 13 : 15, UiKit.Dim);
        build.Name = "BuildLine";
        build.MouseFilter = MouseFilterEnum.Ignore;
        build.SetAnchorsPreset(LayoutPreset.BottomRight);
        build.GrowHorizontal = GrowDirection.Begin;
        build.GrowVertical = GrowDirection.Begin;
        build.OffsetLeft = build.OffsetRight = -inset.X - corner;
        build.OffsetTop = build.OffsetBottom = -inset.Y - corner * 0.7f;
        whole.AddChild(build);
        return whole;
    }

    /// <summary>
    /// Where to play: Back up by the title, the areas in a row (every one open), and the chosen area's card below,
    /// rebuilt when you pick another.
    /// </summary>
    private Control LevelSelect()
    {
        VBoxContainer column = UiKit.Column(16);
        HBoxContainer header = UiKit.Row(12);
        Label title = UiKit.Title("Where to play", 40);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        Button back = UiKit.Button("Back", () => Open(_title), 200);
        back.Name = "Back";
        back.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(back);
        column.AddChild(header);
        Label lead = UiKit.Body("Every area is open, and so is every place in it: pick one, then how you want to play. " +
                                "Difficulty sets how good the bots are, never how many there are.", 18, UiKit.Dim, wrap: true);
        lead.CustomMinimumSize = new Vector2(CardWidth, 0);
        column.AddChild(lead);

        AreaEntryDef[] areas = _data.Areas.Areas.Where(a => _data.Levels.ContainsKey(a.Id)).ToArray();
        var holder = new VBoxContainer();
        int shown = Math.Max(0, Array.IndexOf(areas, ShownArea()));
        // All in one line on a computer, so without a name before them (the title says it): a second line would push the card
        // below off the screen.
        column.AddChild(UiKit.ChoiceRow(TouchUi.Phone ? "Area" : "", areas.Select(a => a.DisplayName).ToArray(), shown, k =>
        {
            foreach (Node child in holder.GetChildren())
            {
                holder.RemoveChild(child);
                child.QueueFree();
            }

            holder.AddChild(AreaCard(areas[k]));
        }, "Area_", buttonWidth: TouchUi.Phone ? 200 : 170, wrap: true));
        holder.AddChild(AreaCard(areas[shown]));
        column.AddChild(holder);
        return Screen(column, left: true);
    }

    /// <summary>
    /// The card's width; its two columns are where in the area (left) and how to play it (right), one above the other on a
    /// phone, where the card's as wide as the screen allows.
    /// </summary>
    private static float CardWidth => TouchUi.Room(1300f);

    private Control AreaCard(AreaEntryDef entry)
    {
        VBoxContainer card = UiKit.Column(12);
        card.AddChild(UiKit.Title(entry.DisplayName, 28));
        AddRoundChoices(card, entry, _data.Levels[entry.Id]);
        return UiKit.Panel(card, CardWidth);
    }

    /// <summary>Your record in this place of the area, in this mode, objective and difficulty, and the difficulties you've won on there.</summary>
    private string RecordLine(AreaEntryDef entry, PlaceSpec place, GameMode mode, ObjectiveChoice objective, TierDef tier)
    {
        string[] won = entry.Tiers.Where(t => _records.WonOn(entry.Id, place.Id, t.Id)).Select(t => t.DisplayName).ToArray();
        string wins = won.Length > 0 ? $" Won here on {string.Join(", ", won)}." : "";
        ObjectiveKind kind = mode.Kind == MatchModeKind.FreeForAll ? ObjectiveKind.Eliminate : objective.Kind;
        LevelRecord? r = _records.Record(entry.Id, place.Id, mode.Id, tier.Id, RecordBook.IdOf(kind));
        string what = kind == ObjectiveKind.Eliminate ? $"{mode.DisplayName}, {tier.DisplayName}" : $"{mode.DisplayName}, {objective.DisplayName}, {tier.DisplayName}";
        if (r is null)
        {
            return $"Your record here ({what}): no rounds yet.{wins}";
        }

        var parts = new List<string> { $"won {r.Wins} of {r.Rounds}" };
        if (r.BestClear_s > 0f)
        {
            parts.Add($"fastest win {RoundScreens.Clock(r.BestClear_s)}");
        }

        if (r.BestAccuracy > 0f)
        {
            parts.Add($"best accuracy {r.BestAccuracy * 100:0}%");
        }

        parts.Add($"most eliminations {r.MostEliminations}");
        return $"Your record here ({what}): {string.Join(" · ", parts)}.{wins}";
    }

    /// <summary>
    /// Where in the area (left), then the mode, size, objective and difficulty (right), with what each means, your
    /// record and Start: last round's choices, else one of a big area's smaller places (levels/areas.jsonc "firstPlace"),
    /// the first mode at its default size, eliminate, on Normal. Picking a mode offers its sizes; picking a place offers the objectives it has room for (none in
    /// free-for-all, which is always last one standing).
    /// </summary>
    private void AddRoundChoices(VBoxContainer card, AreaEntryDef entry, LevelLayout level)
    {
        TierDef[] tiers = entry.Tiers;
        IReadOnlyList<GameMode> modes = ModesFor(level);
        FrontLineRules front = _data.Config.Rules.FrontLine;
        int balls = front.BallsFor(GameSession.Balls ?? 0);
        bool again = GameSession.LevelId == entry.Id;
        IReadOnlyList<PlaceSpec> places = level.Places;
        int placeIndex = Math.Max(0, places.ToList().FindIndex(p => p.Id == (again ? GameSession.PlaceId : _data.FirstPlace(entry).Id)));
        PlaceSpec place = places[placeIndex];
        int modeIndex = Math.Max(0, modes.ToList().FindIndex(m => m.Id == (again ? GameSession.ModeId : entry.FirstMode)));
        GameMode mode = modes[modeIndex];
        int size = again && GameSession.Size is { } last && mode.Sizes.Contains(last) ? last : mode.DefaultSize;
        // The objectives the place has room for and the mode plays (capture the flag and the VIP: two teams).
        ObjectiveChoice[] Offered(PlaceSpec p) =>
            mode.IsFrontLine ? new[] { _data.Config.Rules.Objectives.Find(ObjectiveKind.Eliminate)! }
                : _data.Config.Rules.Objectives.Kinds.Where(k => level.ForPlace(p).Objectives.Offers(k.Kind) && k.PlayableIn(mode.Kind)).ToArray();
        ObjectiveChoice[] objectives = Offered(place);
        ObjectiveChoice objective = objectives.FirstOrDefault(o => again && RecordBook.IdOf(o.Kind) == GameSession.ObjectiveId) ?? objectives[0];
        int tierIndex = Array.FindIndex(tiers, t => again && t.Id == GameSession.TierId);
        if (tierIndex < 0)
        {
            tierIndex = Math.Max(0, Array.FindIndex(tiers, t => t.Id == "normal"));
        }

        TierDef tier = tiers[tierIndex];

        BoxContainer columns = TouchUi.Phone ? UiKit.Column(16) : UiKit.Row(36);
        VBoxContainer where = UiKit.Column(12);
        where.CustomMinimumSize = new Vector2(360, 0);
        VBoxContainer how = UiKit.Column(10);
        how.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(where);
        columns.AddChild(how);
        card.AddChild(columns);

        // The place: a picture of it under the list (from one of its viewpoints; none until it's been taken), and what's
        // there at the head of the right-hand column, where it has the width.
        Label placeBlurb = UiKit.Body(place.Description, 16, UiKit.Dim, wrap: true);
        placeBlurb.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // The picture is a little shorter for an area with more places than five, so its card still fits the screen.
        var still = new TextureRect
        {
            Name = $"Still_{entry.Id}",
            CustomMinimumSize = new Vector2(360, Math.Max(100, 166 - 60 * Math.Max(0, places.Count - 5))),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Texture = PlaceStills.For(entry.Id, place.Id),
        };
        Label modeBlurb = UiKit.Body(mode.Description, 17, UiKit.Dim, wrap: true);
        var sizes = new VBoxContainer();
        var objectiveBox = new VBoxContainer();
        objectiveBox.AddThemeConstantOverride("separation", 8);
        Label details = UiKit.Body(TierDetails(tier), 17, UiKit.Dim, wrap: true);
        Label record = UiKit.Body("", 17, UiKit.Text, wrap: true);
        record.Name = $"Record_{entry.Id}";
        void ShowRecord() => record.Text = RecordLine(entry, place, mode, objective, tier);

        void ShowObjectives()
        {
            foreach (Node child in objectiveBox.GetChildren())
            {
                objectiveBox.RemoveChild(child);
                child.QueueFree();
            }

            objectives = Offered(place);
            objective = objectives.FirstOrDefault(o => o.Kind == objective.Kind) ?? objectives[0];
            if (mode.Kind == MatchModeKind.FreeForAll || objectives.Length < 2)
            {
                return;
            }

            Label blurb = UiKit.Body(objective.Description, 17, UiKit.Dim, wrap: true);
            objectiveBox.AddChild(UiKit.ChoiceRow("Objective", objectives.Select(o => o.DisplayName).ToArray(), Array.IndexOf(objectives, objective), k =>
            {
                objective = objectives[k];
                blurb.Text = objective.Description;
                ShowRecord();
            }, $"Objective_{entry.Id}_", buttonWidth: 160));
            objectiveBox.AddChild(blurb);
        }

        void ShowSizes()
        {
            foreach (Node child in sizes.GetChildren())
            {
                sizes.RemoveChild(child);
                child.QueueFree();
            }

            string[] labels = mode.Sizes.Select(n => ModeText.Size(mode, n)).ToArray();
            int selected = Math.Max(0, mode.Sizes.ToList().IndexOf(size));
            sizes.AddChild(UiKit.ChoiceRow(mode.Kind == MatchModeKind.Solo ? "Opponents" : "Players", labels, selected,
                k => size = mode.Sizes[k], $"Size_{entry.Id}_", buttonWidth: 140));
            if (mode.IsFrontLine)
            {
                sizes.AddChild(UiKit.ChoiceRow("Paintballs", front.Balls.Select(n => $"{n} each").ToArray(), Math.Max(0, front.Balls.ToList().IndexOf(balls)),
                    k => balls = front.Balls[k], $"Balls_{entry.Id}_", buttonWidth: 140));
            }
        }

        // A front line is played where the level has barriers for it: picking the mode goes there, and picking anywhere
        // else goes back to a plain round of teams.
        void Press(string button)
        {
            if (columns.FindChild(button, recursive: true, owned: false) is Button b)
            {
                b.ButtonPressed = true;
            }
        }

        where.AddChild(UiKit.ChoiceColumn("WHERE", places.Select(p => p.DisplayName).ToArray(), placeIndex, k =>
        {
            place = places[k];
            placeBlurb.Text = place.Description;
            still.Texture = PlaceStills.For(entry.Id, place.Id);
            if (mode.IsFrontLine && level.FrontLineIn(place.Id) is null)
            {
                Press($"Mode_{entry.Id}_{Math.Max(0, modes.ToList().FindIndex(m => m.Kind == MatchModeKind.Teams && !m.IsFrontLine))}");
            }

            ShowObjectives();
            ShowRecord();
        }, $"Place_{entry.Id}_", buttonWidth: 360));
        where.AddChild(still);
        how.AddChild(placeBlurb);

        how.AddChild(UiKit.ChoiceRow("Mode", modes.Select(m => m.DisplayName).ToArray(), modeIndex, k =>
        {
            mode = modes[k];
            size = mode.DefaultSize;
            modeBlurb.Text = mode.Description;
            if (mode.IsFrontLine && level.FrontLineIn(place.Id) is null)
            {
                Press($"Place_{entry.Id}_{places.ToList().FindIndex(p => p.Id == level.FrontLines[0].Place.Id)}");
            }

            ShowSizes();
            ShowObjectives();
            ShowRecord();
        }, $"Mode_{entry.Id}_", buttonWidth: 160));
        how.AddChild(modeBlurb);
        ShowSizes();
        how.AddChild(sizes);
        ShowObjectives();
        how.AddChild(objectiveBox);
        how.AddChild(UiKit.ChoiceRow("Difficulty", tiers.Select(t => t.DisplayName).ToArray(), tierIndex, k =>
        {
            tier = tiers[k];
            details.Text = TierDetails(tier);
            ShowRecord();
        }, $"Tier_{entry.Id}_", buttonWidth: 140));
        how.AddChild(details);
        ShowRecord();
        // Your record here, and Start beside it.
        HBoxContainer finish = UiKit.Row(24);
        record.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        record.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        finish.AddChild(record);
        Button start = UiKit.Button("Start", () => Play(entry, place, mode, size, mode.Kind == MatchModeKind.FreeForAll ? objectives[0] : objective, tier, balls), 260);
        start.Name = $"Start_{entry.Id}";
        start.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        finish.AddChild(start);
        how.AddChild(finish);
    }

    /// <summary>The modes an area offers: a front line only where it has one.</summary>
    private GameMode[] ModesFor(LevelLayout level) => _data.Config.Rules.Modes.Where(m => !m.IsFrontLine || level.OffersFrontLine).ToArray();

    private static string TierDetails(TierDef tier) =>
        $"{tier.DisplayName}: {RoundScreens.Clock(tier.TimeLimit_s)} on the clock · you start with {tier.StartPods} spare " +
        $"pod{(tier.StartPods == 1 ? "" : "s")}, every bot carries {tier.BotPods} · {(tier.Pickups ? "pickups out" : "no pickups")}.";

    /// <summary>Play with others: your name and character, hosting, and joining (games on your network, an address, the last few).</summary>
    private Control OthersScreen()
    {
        var screen = new PlayWithOthers { Name = "Others" };
        screen.Build(_data, _view, _settings);
        screen.Back = () => Open(_title);
        return Screen(UiKit.Panel(screen, TouchUi.Room(1260f)), left: true);
    }

    private Control SettingsScreen()
    {
        VBoxContainer column = UiKit.Column(16);
        var menu = new SettingsMenu { Name = "SettingsMenu" };
        // Graphics changes show from the next scene (the backdrop keeps the look it was built with).
        menu.Build(_settings, _view, speedTest: () => Open(_speed));
        column.AddChild(menu);
        Button back = UiKit.Button("Back", () => Open(_title), 200);
        back.Name = "Back";
        column.AddChild(back);
        return Screen(UiKit.Panel(column, TouchUi.Room(940f)), left: false);
    }

    /// <summary>The speed test: what it does and its Start, or the last one's result.</summary>
    private Control SpeedScreen()
    {
        SpeedTestDef def;
        try
        {
            def = Jsonc.Load<SpeedTestDef>(new GodotDataSource(), SpeedTestDef.File);
        }
        catch (DataException ex)
        {
            GD.PushError(ex.Message);
            return Screen(UiKit.Panel(UiKit.Body(ex.Message, 18, UiKit.Bad, wrap: true), TouchUi.Room(900f)), left: false);
        }

        var screen = new SpeedTestScreen { Name = "SpeedTestScreen" };
        screen.Build(def, _settings, start: () =>
        {
            GameSession.SpeedTest = true;
            Load(GameSession.LevelScene, SpeedTest.Loading(_data.Areas.Areas.First(a => a.Id == def.Level)));
        }, back: () => Open(_title), changed: RenewSettings);
        return Screen(UiKit.Panel(screen, TouchUi.Room(900f)), left: false);
    }

    /// <summary>The settings built afresh, showing what the speed test's result has changed.</summary>
    private void RenewSettings()
    {
        int index = _settingsScreen.GetIndex();
        RemoveChild(_settingsScreen);
        _settingsScreen.QueueFree();
        _settingsScreen = SettingsScreen();
        _settingsScreen.Visible = false;
        AddChild(_settingsScreen);
        MoveChild(_settingsScreen, index);
    }

    /// <summary><c>--speed-test</c>: from its Start button to its result, then what's on the card, what its buttons do, and the cap and v-sync.</summary>
    private async void CheckSpeedTest()
    {
        if (!_skippedToLevel)
        {
            _skippedToLevel = true;
            // (A few frames on the title first, for a film of the build's line; then the test's own screen.)
            for (int i = 0; i < 4; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            Open(_speed);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            StepShots.Take(this, "--speed-shots", 20, "before");
            if (_speed.FindChild("Start", recursive: true, owned: false) is Button start)
            {
                start.EmitSignal(BaseButton.SignalName.Pressed);
            }
            else
            {
                GD.Print("SMOKE FAIL speed test: no Start button");
                GetTree().QuitCleanly(1);
            }

            return;
        }

        for (int i = 0; i < 12; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        StepShots.Take(this, "--speed-shots", 21, "result");
        var problems = new List<string>();
        if (SpeedTest.Last is not { } report)
        {
            problems.Add("no result");
        }
        else
        {
            if (!_speed.Visible || _speed.FindChild("Verdict", recursive: true, owned: false) is not Label { Text.Length: > 0 })
            {
                problems.Add("its result isn't on the screen");
            }

            if (report.Numbers.Frames < 20 || report.Numbers.Average_fps <= 0f || report.Numbers.Fight_fps <= 0f || report.Numbers.Fly_fps <= 0f)
            {
                problems.Add($"too little measured ({report.Numbers})");
            }

            if (!report.Text().Contains(Pb.Game.Net.BuildStamp.Line, StringComparison.Ordinal))
            {
                problems.Add("the copied text doesn't say which build");
            }

            if (report.Change is not null && _speed.FindChild("Apply", recursive: true, owned: false) is not Button)
            {
                problems.Add("no button for what it suggests");
            }

            if (_speed.FindChild("Copy", recursive: true, owned: false) is not Button copy)
            {
                problems.Add("no Copy button");
            }
            else if (DisplayServer.GetName() != "headless")
            {
                copy.EmitSignal(BaseButton.SignalName.Pressed);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (DisplayServer.ClipboardGet().ReplaceLineEndings("\n") != report.Text())
                {
                    problems.Add("Copy didn't put the result on the clipboard");
                }
            }
        }

        (int balls, int outs) = SpeedTest.LastFight;
        if (balls < 100 || outs > 0)
        {
            problems.Add($"the fight had {balls} balls and {outs} people put out");
        }

        if (Engine.MaxFps != _settings.FrameCap)
        {
            problems.Add($"the frame cap was left at {Engine.MaxFps}, not {_settings.FrameCap}");
        }

        if (DisplayServer.GetName() != "headless" && (DisplayServer.WindowGetVsyncMode() == DisplayServer.VSyncMode.Disabled) == _settings.Vsync)
        {
            problems.Add($"v-sync was left {DisplayServer.WindowGetVsyncMode()}");
        }

        if (OffTheScreen(_speed) is { } off)
        {
            problems.Add(off);
        }

        if (_speed.FindChild("Back", recursive: true, owned: false) is not Button last || last.GetGlobalRect().End.Y > _speed.GetViewportRect().Size.Y)
        {
            problems.Add("its buttons are below the screen");
        }

        GD.Print(problems.Count == 0 ? $"SMOKE PASS speed test: {SpeedTest.Last!.Verdict} ({balls} balls)" : $"SMOKE FAIL speed test: {string.Join("; ", problems)}");
        GetTree().QuitCleanly(problems.Count == 0 ? 0 : 1);
    }

    /// <summary>A button of <paramref name="screen"/> past the screen's sides (a page scrolls up and down, never across), or null.</summary>
    private static string? OffTheScreen(Control screen)
    {
        float right = screen.GetViewportRect().Size.X + 1f;
        Button? off = screen.FindChildren("*", nameof(Button), owned: false).OfType<Button>()
            .FirstOrDefault(b => b.IsVisibleInTree() && (b.GetGlobalRect().Position.X < -1f || b.GetGlobalRect().End.X > right));
        return off is null ? null : $"{off.Text} is off the screen";
    }

    private Control MakeCircuit(bool solo)
    {
        JourneySave save = JourneyProgress.Load();
        _data.Journey.Clean(save);
        var screen = new CircuitScreen { Name = "Circuit" };
        screen.Build(_data, save, solo, StartCircuit, () => Open(_title));
        return screen;
    }

    /// <summary>The circuit, built afresh so a win since the menu opened is on the list.</summary>
    private void ShowCircuit()
    {
        bool solo = GameSession.StopId is null || GameSession.JourneySolo;
        int index = _circuit.GetIndex();
        RemoveChild(_circuit);
        _circuit.QueueFree();
        _circuit = MakeCircuit(solo);
        AddChild(_circuit);
        MoveChild(_circuit, index);
        Open(_circuit);
    }

    /// <summary>
    /// <c>--circuit-run=teams</c> shows the other run. <c>--circuit-cleared=N</c> wins the first N stops of that run
    /// in memory only, so the picture is of a later open stop. Nothing is written to the save.
    /// </summary>
    private void PoseCircuitShot()
    {
        if (_circuit is not CircuitScreen screen)
        {
            return;
        }

        bool solo = Args.Value("--circuit-run") != "teams";
        if (!int.TryParse(Args.Value("--circuit-cleared"), out int won) || won <= 0)
        {
            if (!solo)
            {
                screen.ShowRun(false);
            }

            return;
        }

        var save = new JourneySave();
        for (int i = 0; i < won && i < _data.Journey.Stops.Count; i++)
        {
            _data.Journey.Note(save, solo, _data.Journey.Stops[i].Id, true);
        }

        screen.Build(_data, save, solo, StartCircuit, () => Open(_title));
        // Start, when the run still has one; otherwise the run that's showing, not the other run's button.
        Button? start = screen.FindChild("Start", recursive: true, owned: false) as Button;
        Button? run = screen.FindChild(solo ? "RunSolo" : "RunTeams", recursive: true, owned: false) as Button;
        Open(_circuit, start ?? run);
    }

    private void StartCircuit(JourneyStop stop, bool solo)
    {
        CircuitLaunch.Round round = CircuitLaunch.Apply(_data, stop, solo);
        CircuitLaunch.Remember(_data, round);
        Load(GameSession.LevelScene, LoadingCard.What.Of(round.Entry, round.Place, CircuitLaunch.Line(round)));
    }

    private void Play(AreaEntryDef entry, PlaceSpec place, GameMode mode, int size, ObjectiveChoice objective, TierDef tier, int balls)
    {
        // Free play is not a circuit round, even if the last one was.
        GameSession.StopId = null;
        string objectiveId = RecordBook.IdOf(mode.Kind == MatchModeKind.FreeForAll ? ObjectiveKind.Eliminate : objective.Kind);
        GameSession.LevelId = entry.Id;
        GameSession.PlaceId = place.Id;
        GameSession.ModeId = mode.Id;
        GameSession.Size = size;
        GameSession.TierId = tier.Id;
        GameSession.ObjectiveId = objectiveId;
        GameSession.Balls = balls;
        _records.Remember(entry.Id, place.Id, mode.Id, size, tier.Id, objectiveId, balls);
        Profile.Save(_records);
        string what = mode.IsFrontLine ? $" · {balls} paintballs each"
            : objective.Kind == ObjectiveKind.Eliminate || mode.Kind == MatchModeKind.FreeForAll ? "" : $" · {objective.DisplayName}";
        Load(GameSession.LevelScene, LoadingCard.What.Of(entry, place, $"{mode.DisplayName} · {ModeText.Size(mode, size)}{what} · {tier.DisplayName}"));
    }

    /// <summary>
    /// A card saying what's loading over the menu, drawn for a frame or two before the scene changes, so
    /// the screen isn't left frozen on the menu while the scene is read. A level then puts its own up in this one's
    /// place, the same but for its bar moving as the place is built (<see cref="LoadingCard"/>); the training ground is
    /// built in one go behind this one.
    /// </summary>
    private async void Load(string scene, LoadingCard.What what)
    {
        // The card stands alone, and nothing under it takes a second click.
        foreach (Control s in new[] { _title, _levels, _settingsScreen, _circuit, _others, _speed })
        {
            s.Visible = false;
        }

        // (If the level behind the menu is still being built, a piece a frame, it stops here: the card hides it.)
        GetNodeOrNull<MenuBackdrop>("Backdrop3D")?.SetProcess(false);
        bool level = scene == GameSession.LevelScene;
        LoadingCard card = LoadingCard.Over(this, what, bar: level);
        if (level)
        {
            // The level's own card says the same from its first frame, so the one is taken for the other.
            card.Stage(0f, LevelMain.FirstLoadWords);
            LoadingCard.Next = what;
        }

        for (int i = 0; i < 2; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        GetTree().ChangeSceneToFile(scene);
    }

    /// <summary>
    /// How far a screen's laid-out content is taller than the room it has on the smallest screen the menus are laid out
    /// for (the project's 1600 × 900, less the screen's margins), px; 0 or less when it fits without scrolling. Headless
    /// runs have a taller window, so the room is worked out rather than read off the screen.
    /// </summary>
    private static float Overflow(Control screen)
    {
        if (screen.FindChildren("*", nameof(ScrollContainer), owned: false).FirstOrDefault() is not ScrollContainer scroll ||
            scroll.GetChildCount() == 0 || scroll.GetChild(0) is not Control content || scroll.GetParent() is not MarginContainer margins)
        {
            return 0f;
        }

        float room = ProjectSettings.GetSetting("display/window/size/viewport_height").AsInt32() -
                     margins.GetThemeConstant("margin_top") - margins.GetThemeConstant("margin_bottom");
        return content.GetCombinedMinimumSize().Y - room;
    }

    /// <summary>
    /// A screen laid out at the left third (title, lists) or centred (dialogs). On a phone the margins are narrow, and
    /// what's taller than the screen scrolls by dragging (as it does with the wheel).
    /// </summary>
    private static Control Screen(Control content, bool left)
    {
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        bool phone = TouchUi.Phone;
        int edge = (int)TouchUi.PhoneMargin;
        margin.AddThemeConstantOverride("margin_left", phone ? edge : left ? 120 : 0);
        margin.AddThemeConstantOverride("margin_right", phone ? edge : 0);
        margin.AddThemeConstantOverride("margin_top", phone ? edge * 3 / 4 : 80);
        margin.AddThemeConstantOverride("margin_bottom", phone ? edge / 2 : 60);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var holder = left ? (Container)new VBoxContainer() : new CenterContainer();
        holder.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // Left-aligned screens keep their own width instead of stretching to the right edge.
        content.SizeFlagsHorizontal = left ? SizeFlags.ShrinkBegin : SizeFlags.ShrinkCenter;
        holder.AddChild(content);
        scroll.AddChild(holder);
        margin.AddChild(scroll);
        return margin;
    }

    /// <summary>A wash over the level behind the menu: as dark as <paramref name="shade"/> on the left, where the panels sit.</summary>
    private static GradientTexture2D Wash(float shade, float right)
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(0.05f, 0.05f, 0.06f, shade));
        gradient.SetColor(1, new Color(0.05f, 0.05f, 0.06f, right));
        return new GradientTexture2D
        {
            Gradient = gradient, FillFrom = new Vector2(0.15f, 0f), FillTo = new Vector2(0.85f, 0f), Width = 256, Height = 16,
        };
    }

    private async void SmokeTest()
    {
        var problems = new List<string>();
        // (A phone's menus are drawn only when they change, IdleDrawing; a computer's every frame, as ever.)
        if (IdleDrawing.Idle != TouchUi.Phone)
        {
            problems.Add(TouchUi.Phone ? "a phone's menus are drawn every frame" : "a computer's menus are drawn only when they change");
        }

        await CheckCircuit(problems);

        AreaEntryDef[] areas = _data.Areas.Areas.Where(a => _data.Levels.ContainsKey(a.Id)).ToArray();
        if (areas.Length != _data.Areas.Areas.Length)
        {
            problems.Add($"{_data.Areas.Areas.Length - areas.Length} areas without a level");
        }

        int places = 0;
        for (int a = 0; a < areas.Length; a++)
        {
            // Every area is open: picking it shows its card, with all its places and the round choices.
            AreaEntryDef entry = areas[a];
            LevelLayout level = _data.Levels[entry.Id];
            IReadOnlyList<GameMode> modes = ModesFor(level);
            if (_levels.FindChild($"Area_{a}", recursive: true, owned: false) is not Button areaButton)
            {
                problems.Add($"{entry.Id}: no button to pick it");
                continue;
            }

            areaButton.ButtonPressed = true;
            Button[] buttons = _levels.FindChildren("*", nameof(Button), owned: false).OfType<Button>().Where(b => !b.IsQueuedForDeletion()).ToArray();
            int Count(string prefix) => buttons.Count(b => b.Name.ToString().StartsWith(prefix, StringComparison.Ordinal));
            places += Count($"Place_{entry.Id}_");
            if (Count($"Place_{entry.Id}_") != level.Places.Count || level.Places.Count < 2)
            {
                problems.Add($"{entry.Id}: {Count($"Place_{entry.Id}_")} places offered, not {level.Places.Count}");
            }

            if (Count($"Mode_{entry.Id}_") != modes.Count)
            {
                problems.Add($"{entry.Id}: {Count($"Mode_{entry.Id}_")} mode buttons, not {modes.Count}");
            }

            if (Count($"Tier_{entry.Id}_") != entry.Tiers.Length)
            {
                problems.Add($"{entry.Id}: {Count($"Tier_{entry.Id}_")} difficulty buttons");
            }

            if (Count($"Start_{entry.Id}") != 1)
            {
                problems.Add($"{entry.Id}: no Start button");
            }

            // In each place, picking each mode offers that mode's sizes, and the place's objectives the mode plays (none to
            // pick in free-for-all; capture the flag and the VIP in teams only).
            for (int p = 0; p < level.Places.Count; p++)
            {
                buttons.First(b => b.Name == $"Place_{entry.Id}_{p}").ButtonPressed = true;

                for (int m = 0; m < modes.Count; m++)
                {
                    int objectives = modes[m].IsFrontLine ? 0
                        : _data.Config.Rules.Objectives.Kinds.Count(k => level.ForPlace(level.Places[p]).Objectives.Offers(k.Kind) && k.PlayableIn(modes[m].Kind));
                    buttons.First(b => b.Name == $"Mode_{entry.Id}_{m}").ButtonPressed = true;
                    int offered = _levels.FindChildren($"Size_{entry.Id}_*", nameof(Button), owned: false).Count(b => !b.IsQueuedForDeletion());
                    if (offered != modes[m].Sizes.Count)
                    {
                        problems.Add($"{entry.Id}: {modes[m].Id} offers {offered} sizes, not {modes[m].Sizes.Count}");
                    }

                    int shown = _levels.FindChildren($"Objective_{entry.Id}_*", nameof(Button), owned: false).Count(b => !b.IsQueuedForDeletion());
                    int wanted = objectives > 1 ? objectives : 0;
                    if (shown != wanted)
                    {
                        problems.Add($"{entry.Id}, {level.Places[p].Id}: {modes[m].Id} offers {shown} objectives, not {wanted}");
                    }
                }
            }
        }

        // The settings: five tabs, and three slots to rebind for every action.
        string settingsNote = "no settings menu";
        if (_settingsScreen.FindChild("SettingsMenu", recursive: true, owned: false) is SettingsMenu menu)
        {
            int slots = menu.FindChildren("*", nameof(Button), owned: false)
                .Count(b => b.GetParent()?.GetParent() is BindingsList && b.Name.ToString() is var n &&
                            (n.EndsWith("_First", StringComparison.Ordinal) || n.EndsWith("_Second", StringComparison.Ordinal) || n.EndsWith("_Pad", StringComparison.Ordinal)));
            int expected = 3 * (InputSetup.Current?.Actions.Length ?? 0);
            if (menu.Tabs.GetTabCount() != 5)
            {
                problems.Add($"the settings have {menu.Tabs.GetTabCount()} tabs, not 5");
            }

            if (slots != expected)
            {
                problems.Add($"the settings offer {slots} binding slots, not {expected}");
            }

            settingsNote = $"settings in {menu.Tabs.GetTabCount()} tabs with {slots} binding slots";
        }
        else
        {
            problems.Add(settingsNote);
        }

        // Play with others: your name, Host and Join, and it fits on the screen.
        foreach (string part in new[] { "Name", "Host", "Join", "Address" })
        {
            if (_others.FindChild(part, recursive: true, owned: false) is null)
            {
                problems.Add($"Play with others has no {part}");
            }
        }

        Open(_others);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Overflow(_others) is > 0.5f and var tall)
        {
            problems.Add($"Play with others is {tall:0} px too tall for the screen");
        }

        // The title with all its buttons, which build this is, and the speed test.
        Open(_title);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Overflow(_title) is > 0.5f and var high)
        {
            problems.Add($"the title is {high:0} px too tall for the screen");
        }

        if (_title.FindChild("BuildLine", recursive: true, owned: false) is not Label { Text.Length: > 0 })
        {
            problems.Add("the title doesn't say which build this is");
        }

        if (_speed.FindChild("Start", recursive: true, owned: false) is not Button ||
            _settingsScreen.FindChild("SpeedTest", recursive: true, owned: false) is not Button)
        {
            problems.Add("no speed test, or no way to it from the settings");
        }

        // Each area's card fits on a 1600 × 900 screen, Start and all, whichever place is picked: measured once laid out.
        ShowLevels();
        for (int a = 0; a < areas.Length; a++)
        {
            if (_levels.FindChild($"Area_{a}", recursive: true, owned: false) is Button areaButton)
            {
                areaButton.ButtonPressed = true;
            }

            LevelLayout level = _data.Levels[areas[a].Id];
            for (int p = 0; p < level.Places.Count; p++)
            {
                if (_levels.FindChild($"Place_{areas[a].Id}_{p}", recursive: true, owned: false) is Button placeButton)
                {
                    placeButton.ButtonPressed = true;
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (Overflow(_levels) is > 0.5f and var over)
                {
                    problems.Add($"{areas[a].Id}, {level.Places[p].Id}: the card is {over:0} px too tall for the screen");
                }
            }
        }

        bool ok = areas.Length >= 1 && problems.Count == 0;
        GD.Print($"SMOKE {(ok ? "PASS" : "FAIL")}: menu shows {areas.Length} area{(areas.Length == 1 ? "" : "s")} with {places} places to play, all open, each card on one screen, " +
                 $"{_data.Config.Rules.Modes.Count} modes with their sizes, objectives and the difficulty tiers, {settingsNote}, Play with others, " +
                 $"and the circuit's {_data.Journey.Stops.Count} stops" +
                 $"{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}");
        GetTree().QuitCleanly(ok ? 0 : 1);
    }

    /// <summary>The circuit check on its own, for a phone's safe area (<c>--circuit-smoke</c>).</summary>
    private async void CircuitSmoke()
    {
        var problems = new List<string>();
        await CheckCircuit(problems);
        bool ok = problems.Count == 0 && _data.Journey.Stops.Count == 10;
        GD.Print($"SMOKE {(ok ? "PASS" : "FAIL")}: the circuit's {_data.Journey.Stops.Count} stops, Start in the safe area" +
                 $"{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}");
        GetTree().QuitCleanly(ok ? 0 : 1);
    }

    /// <summary>
    /// The circuit's ten stops, from a save this check builds (not the file on disk). Stop 1 starts. A loss and a win
    /// of a later stop leave it there. A win of stop 1 opens stop 2 and leaves stop 3 locked, and the other run stays
    /// at stop 1. Start sits in the safe area and does not scroll away with the list.
    /// </summary>
    private async System.Threading.Tasks.Task CheckCircuit(List<string> problems)
    {
        JourneyBook book = _data.Journey;
        if (book.Stops.Count != 10)
        {
            problems.Add($"the circuit has {book.Stops.Count} stops, not 10");
            return;
        }

        JourneyStop first = book.Stops[0];
        JourneyStop second = book.Stops[1];
        JourneyStop third = book.Stops[2];
        var screen = (CircuitScreen)_circuit;
        void Show(JourneySave save, bool solo)
        {
            screen.Build(_data, save, solo, (_, _) => { }, () => Open(_title));
            Open(_circuit);
        }

        Show(new JourneySave(), true);
        await Frames();
        Expect(screen, problems, first.Id, again: null, lockedId: second.Id);
        if (StartInSafeArea(screen) is { } fresh)
        {
            problems.Add(fresh);
        }

        var lost = new JourneySave();
        book.Note(lost, true, first.Id, false);
        Show(lost, true);
        await Frames();
        Expect(screen, problems, first.Id, again: null, lockedId: second.Id);

        var skipped = new JourneySave();
        book.Note(skipped, true, third.Id, true);
        Show(skipped, true);
        await Frames();
        Expect(screen, problems, first.Id, again: null, lockedId: third.Id);

        var won = new JourneySave();
        book.Note(won, true, first.Id, true);
        Show(won, true);
        await Frames();
        Expect(screen, problems, second.Id, again: first.Id, lockedId: third.Id);
        if (StartInSafeArea(screen) is { } opened)
        {
            problems.Add(opened);
        }

        // A solo win does not open the team run.
        screen.ShowRun(false);
        await Frames();
        Expect(screen, problems, first.Id, again: null, lockedId: second.Id);
        if (StartInSafeArea(screen) is { } teams)
        {
            problems.Add(teams);
        }

        // Stop 9: eliminate on your own, the flag with a side, on the whole rail yard. Clearing one run
        // does not clear the other. Free play's Start is still there.
        await CheckFlagStop(book, screen, problems);
        // Stop 10, the farm: hard, eliminate, both runs. Winning it finishes that run. The summary says so.
        await CheckFarmStop(book, screen, problems);
        if (Find(_levels, "Start_*") is null)
        {
            problems.Add("free play has no Start");
        }
    }

    /// <summary>Their flag, once the stops before it are won: the round each run would start, and the words on the list.</summary>
    private async System.Threading.Tasks.Task CheckFlagStop(JourneyBook book, CircuitScreen screen, List<string> problems)
    {
        int at = -1;
        for (int i = 0; i < book.Stops.Count; i++)
        {
            if (book.Stops[i].Id == "their_flag")
            {
                at = i;
                break;
            }
        }

        if (at < 1 || at + 1 >= book.Stops.Count)
        {
            problems.Add("their flag is not a stop with one before it and one after it");
            return;
        }

        JourneyStop flag = book.Stops[at];
        if (flag.SoloObjective != ObjectiveKind.Eliminate || flag.Objective != ObjectiveKind.Flag)
        {
            problems.Add($"their flag is {flag.SoloObjective} on your own and {flag.Objective} with a side");
            return;
        }

        string eliminate = _data.Config.Rules.Objectives.Find(ObjectiveKind.Eliminate)?.DisplayName ?? "Eliminate";
        string capture = _data.Config.Rules.Objectives.Find(ObjectiveKind.Flag)?.DisplayName ?? "Capture the flag";
        JourneySave Cleared(bool solo)
        {
            var save = new JourneySave();
            for (int i = 0; i < at; i++)
            {
                book.Note(save, solo, book.Stops[i].Id, true);
            }

            return save;
        }

        JourneySave soloCleared = Cleared(true);
        if (soloCleared.Runs.Teams.Cleared.Count != 0)
        {
            problems.Add("clearing the solo run wrote the team run");
        }

        void Show(JourneySave save, bool solo)
        {
            screen.Build(_data, save, solo, (_, _) => { }, () => Open(_title));
            Open(_circuit);
        }

        Show(soloCleared, true);
        await Frames();
        Expect(screen, problems, flag.Id, again: book.Stops[at - 1].Id, lockedId: book.Stops[at + 1].Id);
        string? soloLine = Find(screen, $"Open_{flag.Id}") is Label soloLabel ? soloLabel.Text : null;
        if (soloLine is null || !soloLine.Contains(eliminate, StringComparison.Ordinal) || soloLine.Contains(capture, StringComparison.Ordinal))
        {
            problems.Add($"on your own, their flag reads \"{soloLine}\"");
        }

        if (StartInSafeArea(screen) is { } soloOff)
        {
            problems.Add(soloOff);
        }

        (string? Level, string? Place, string? Mode, int? Size, string? Tier, string? Objective, string? Stop, bool Solo, string? Return) keep =
            (GameSession.LevelId, GameSession.PlaceId, GameSession.ModeId, GameSession.Size, GameSession.TierId,
                GameSession.ObjectiveId, GameSession.StopId, GameSession.JourneySolo, GameSession.ReturnTo);
        CircuitLaunch.Round soloRound = CircuitLaunch.Apply(_data, flag, true);
        if (soloRound.Entry.Id != flag.LevelId || soloRound.Place.Id != flag.PlaceId || soloRound.Mode.Id != JourneyBook.Solo ||
            soloRound.Size != flag.SoloSize || soloRound.Tier.Id != flag.TierId || soloRound.Objective.Kind != ObjectiveKind.Eliminate ||
            GameSession.StopId != flag.Id || !GameSession.JourneySolo)
        {
            problems.Add($"on your own, their flag starts as {soloRound.Mode.Id} {soloRound.Objective.Kind} {soloRound.Entry.Id}/{soloRound.Place.Id} size {soloRound.Size}");
        }

        JourneySave teamsCleared = Cleared(false);
        if (teamsCleared.Runs.Solo.Cleared.Count != 0)
        {
            problems.Add("clearing the team run wrote the solo run");
        }

        Show(teamsCleared, false);
        await Frames();
        Expect(screen, problems, flag.Id, again: book.Stops[at - 1].Id, lockedId: book.Stops[at + 1].Id);
        string? teamsLine = Find(screen, $"Open_{flag.Id}") is Label teamsLabel ? teamsLabel.Text : null;
        if (teamsLine is null || !teamsLine.Contains(capture, StringComparison.Ordinal))
        {
            problems.Add($"with a side, their flag reads \"{teamsLine}\"");
        }

        if (StartInSafeArea(screen) is { } teamsOff)
        {
            problems.Add(teamsOff);
        }

        CircuitLaunch.Round teamsRound = CircuitLaunch.Apply(_data, flag, false);
        if (teamsRound.Entry.Id != flag.LevelId || teamsRound.Place.Id != flag.PlaceId || teamsRound.Mode.Id != JourneyBook.Teams ||
            teamsRound.Size != flag.TeamSize || teamsRound.Tier.Id != flag.TierId || teamsRound.Objective.Kind != ObjectiveKind.Flag ||
            GameSession.StopId != flag.Id || GameSession.JourneySolo)
        {
            problems.Add($"with a side, their flag starts as {teamsRound.Mode.Id} {teamsRound.Objective.Kind} {teamsRound.Entry.Id}/{teamsRound.Place.Id} size {teamsRound.Size}");
        }

        GameSession.LevelId = keep.Level;
        GameSession.PlaceId = keep.Place;
        GameSession.ModeId = keep.Mode;
        GameSession.Size = keep.Size;
        GameSession.TierId = keep.Tier;
        GameSession.ObjectiveId = keep.Objective;
        GameSession.StopId = keep.Stop;
        GameSession.JourneySolo = keep.Solo;
        GameSession.ReturnTo = keep.Return;
    }

    private async System.Threading.Tasks.Task Frames()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>The farm, once the stops before it are won: hard, eliminate, on both runs, and the summary a win of it shows.</summary>
    private async System.Threading.Tasks.Task CheckFarmStop(JourneyBook book, CircuitScreen screen, List<string> problems)
    {
        JourneyStop farm = book.Stops[^1];
        if (farm.Id != "farm" || farm.LevelId != "thornwick_woods" || farm.PlaceId != "farm" || farm.TierId != "hard" ||
            farm.SoloObjective != ObjectiveKind.Eliminate || farm.Objective != ObjectiveKind.Eliminate ||
            farm.SoloSize != 6 || farm.TeamSize != 3)
        {
            problems.Add($"the last stop is {farm.Id} {farm.SoloObjective}/{farm.Objective} {farm.TierId} on {farm.LevelId}/{farm.PlaceId}");
            return;
        }

        string eliminate = _data.Config.Rules.Objectives.Find(ObjectiveKind.Eliminate)?.DisplayName ?? "Eliminate";
        string hard = "Hard";
        foreach (AreaEntryDef area in _data.Areas.Areas)
        {
            if (area.Id != farm.LevelId)
            {
                continue;
            }

            foreach (TierDef tier in area.Tiers)
            {
                if (tier.Id == farm.TierId)
                {
                    hard = tier.DisplayName;
                }
            }

            break;
        }

        JourneySave Cleared(bool solo, int count)
        {
            var save = new JourneySave();
            for (int i = 0; i < count && i < book.Stops.Count; i++)
            {
                book.Note(save, solo, book.Stops[i].Id, true);
            }

            return save;
        }

        void Show(JourneySave save, bool solo)
        {
            screen.Build(_data, save, solo, (_, _) => { }, () => Open(_title));
            Open(_circuit);
        }

        (string? Level, string? Place, string? Mode, int? Size, string? Tier, string? Objective, string? Stop, bool Solo, string? Return) keep =
            (GameSession.LevelId, GameSession.PlaceId, GameSession.ModeId, GameSession.Size, GameSession.TierId,
                GameSession.ObjectiveId, GameSession.StopId, GameSession.JourneySolo, GameSession.ReturnTo);

        foreach (bool solo in new[] { true, false })
        {
            string run = solo ? "on your own" : "with a side";
            JourneySave open = Cleared(solo, book.Stops.Count - 1);
            if ((solo ? open.Runs.Teams : open.Runs.Solo).Cleared.Count != 0)
            {
                problems.Add($"clearing the {(solo ? "solo" : "team")} run wrote the other");
            }

            Show(open, solo);
            await Frames();
            screen.Reveal(farm.Id);
            await Frames();
            Expect(screen, problems, farm.Id, again: book.Stops[^2].Id, lockedId: null);
            if (Find(screen, $"Stop_{farm.Id}") is Control farmRow && Find(screen, "Stops") is Control listView)
            {
                Rect2 rowAt = farmRow.GetGlobalRect();
                Rect2 view = listView.GetGlobalRect();
                if (rowAt.Size.Y < 2f || rowAt.Position.Y < view.Position.Y - 1f || rowAt.End.Y > view.End.Y + 1f)
                {
                    problems.Add($"{run}, the farm's row is cut ({rowAt} in {view})");
                }
            }
            string? line = Find(screen, $"Open_{farm.Id}") is Label label ? label.Text : null;
            if (line is null || !line.Contains(eliminate, StringComparison.Ordinal) || !line.Contains(hard, StringComparison.Ordinal) ||
                !line.Contains(solo ? "6 opponents" : "3 v 3", StringComparison.Ordinal))
            {
                problems.Add($"{run}, the farm reads \"{line}\"");
            }

            if (StartInSafeArea(screen) is { } off)
            {
                problems.Add(off);
            }

            CircuitLaunch.Round round = CircuitLaunch.Apply(_data, farm, solo);
            int size = solo ? farm.SoloSize : farm.TeamSize;
            string modeId = solo ? JourneyBook.Solo : JourneyBook.Teams;
            if (round.Entry.Id != farm.LevelId || round.Place.Id != farm.PlaceId || round.Mode.Id != modeId ||
                round.Size != size || round.Tier.Id != farm.TierId || round.Objective.Kind != ObjectiveKind.Eliminate ||
                GameSession.StopId != farm.Id || GameSession.JourneySolo != solo)
            {
                problems.Add($"{run}, the farm starts as {round.Mode.Id} {round.Objective.Kind} {round.Entry.Id}/{round.Place.Id} {round.Tier.Id} size {round.Size}");
            }

            // The other run is still on the yard.
            screen.ShowRun(!solo);
            await Frames();
            Expect(screen, problems, book.Stops[0].Id, again: null, lockedId: book.Stops[1].Id);

            Show(Cleared(solo, book.Stops.Count), solo);
            await Frames();
            if (Find(screen, "Start") is not null)
            {
                problems.Add($"{run}, a finished run still offers Start");
            }

            if (Find(screen, "Open_farm") is not null || Find(screen, "Cleared") is not Label done || done.Text != "Circuit complete")
            {
                problems.Add($"{run}, a finished run doesn't say the circuit is complete");
            }

            if (Find(screen, "Again_farm") is null)
            {
                problems.Add($"{run}, the farm offers no Again once the run is finished");
            }

            Rect2 safe = TouchUi.SafeArea(screen.GetWindow());
            if (Find(screen, "Cleared") is Control cleared && !Inside(cleared, safe))
            {
                problems.Add($"{run}, \"Circuit complete\" sits outside the safe area");
            }

            if (Find(screen, "ClearedLine") is Control clearedLine && !Inside(clearedLine, safe))
            {
                problems.Add($"{run}, the finished line sits outside the safe area");
            }

            Control finish = FinishOverlay(solo);
            AddChild(finish);
            await Frames();
            NoteFinish(finish, solo, hard, problems);
            RemoveChild(finish);
            finish.QueueFree();
        }

        GameSession.LevelId = keep.Level;
        GameSession.PlaceId = keep.Place;
        GameSession.ModeId = keep.Mode;
        GameSession.Size = keep.Size;
        GameSession.TierId = keep.Tier;
        GameSession.ObjectiveId = keep.Objective;
        GameSession.StopId = keep.Stop;
        GameSession.JourneySolo = keep.Solo;
        GameSession.ReturnTo = keep.Return;
    }

    /// <summary>The summary a win of the farm shows: the circuit is complete, Again and Back, and the card fits.</summary>
    private void NoteFinish(Control overlay, bool solo, string hard, List<string> problems)
    {
        string run = solo ? "on your own" : "with a side";
        if (overlay.FindChild("Verdict", true, false) is not Label verdict || verdict.Text != RoundScreens.CompleteTitle)
        {
            problems.Add($"{run}, the summary doesn't say {RoundScreens.CompleteTitle}");
        }

        if (overlay.FindChild("VerdictLine", true, false) is not Label said || !said.Text.Contains("last stop", StringComparison.Ordinal))
        {
            problems.Add($"{run}, the summary doesn't say it's the last stop");
        }

        Label? where = overlay.FindChild("Where", true, false) as Label;
        if (where is null || !where.Text.Contains("The farm", StringComparison.Ordinal) || !where.Text.Contains(hard, StringComparison.Ordinal) ||
            !where.Text.Contains(solo ? "6 opponents" : "3 v 3", StringComparison.Ordinal))
        {
            problems.Add($"{run}, the summary is for \"{where?.Text}\"");
        }

        if (overlay.FindChild("Next", true, false) is not null)
        {
            problems.Add($"{run}, the last stop offers Next");
        }

        if (overlay.FindChild("Again", true, false) is null || overlay.FindChild("Back", true, false) is null)
        {
            problems.Add($"{run}, the finish doesn't offer Again and Back");
        }

        if (overlay.FindChild("Summary", true, false) is not Control card)
        {
            problems.Add($"{run}, the finish has no summary card");
            return;
        }

        float width = TouchUi.CardWidth(10_000f);
        float height = TouchUi.CardHeight();
        Vector2 min = card.GetCombinedMinimumSize();
        Rect2 safe = TouchUi.SafeArea(overlay.GetWindow());
        Rect2 at = card.GetGlobalRect();
        GD.Print($"CIRCUIT finish {(solo ? "solo" : "teams")} {min.X:0}×{min.Y:0} at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0}; " +
                 $"room {width:0}×{height:0}");
        if (min.X > width + 1f || min.Y > height + 1f)
        {
            problems.Add($"{run}, the finish needs {min.X:0}×{min.Y:0}, the screen leaves {width:0}×{height:0}");
        }

        if (at.Size.X < 8f || !Inside(card, safe))
        {
            problems.Add($"{run}, the finish at {at} is outside the safe area {safe}");
        }
    }

    /// <summary>The summary card for a win of the farm, the way the level shows it once that run is finished.</summary>
    private Control FinishOverlay(bool solo)
    {
        JourneyStop farm = _data.Journey.Stops[^1];
        LevelLayout layout = _data.Levels[farm.LevelId];
        PlaceSpec place = layout.PlaceOf(farm.PlaceId);
        AreaEntryDef entry = _data.Areas.Areas.First(a => a.Id == farm.LevelId);
        TierDef tier = entry.Tiers.First(t => t.Id == farm.TierId);
        GameMode mode = _data.Config.Rules.FindMode(solo ? JourneyBook.Solo : JourneyBook.Teams)
            ?? throw new InvalidOperationException("The circuit's mode is missing from the rules.");
        ObjectiveChoice objective = _data.Config.Rules.Objectives.Find(solo ? farm.SoloObjective : farm.Objective)
            ?? throw new InvalidOperationException("Eliminate is missing from the rules.");
        int size = solo ? farm.SoloSize : farm.TeamSize;
        var facts = new SummaryFacts
        {
            Over = true,
            Outcome = RoundOutcome.Cleared,
            YouAreOut = false,
            Opponents = size,
            OursLeft = solo ? 1 : 2,
            OthersLeft = 0,
            CircuitComplete = true,
        };
        PlayerStats you = PlayerStats.Pose(solo ? 18 : 22, solo ? 7 : 9, size, 1);
        return RoundScreens.Summary(new RoundInfo(layout.ForPlace(place), tier, mode, size, objective), 214f, you, facts,
            () => { }, () => { }, () => { }, new (string, Action)[] { ("Again", () => { }), ("Back", () => { }) });
    }

    /// <summary>The open stop, Again on a cleared one, and a later stop with nothing that starts it.</summary>
    private static void Expect(Control screen, List<string> problems, string openId, string? again, string? lockedId)
    {
        if (Find(screen, $"Open_{openId}") is not Label pin || Find(screen, $"What_{openId}") is not Label row)
        {
            problems.Add($"the open stop is not {openId}");
        }
        else if (pin.Text != row.Text)
        {
            problems.Add($"{openId}'s line under Start doesn't match the row");
        }
        else if (Find(screen, $"Stop_{openId}") is Control stopRow && Find(screen, "Stops") is Control list)
        {
            // On screen, the row says it. Scrolled away, Start's line says it. Not both.
            Rect2 view = list.GetGlobalRect();
            Rect2 at = stopRow.GetGlobalRect();
            bool seen = at.Size.Y > 2f && at.Position.Y >= view.Position.Y - 1f && at.End.Y <= view.End.Y + 1f;
            if (pin.Visible == seen)
            {
                problems.Add(seen ? $"{openId} repeats its line under Start" : $"{openId}'s line is missing from Start");
            }
        }

        if (Find(screen, "Start") is not Button start)
        {
            problems.Add("the circuit has no Start");
        }
        else
        {
            for (Node? n = start.GetParent(); n is not null; n = n.GetParent())
            {
                if (n is ScrollContainer)
                {
                    problems.Add("Start scrolls away with the list");
                    break;
                }
            }
        }

        if (again is null)
        {
            if (Find(screen, $"Again_{openId}") is not null)
            {
                problems.Add($"{openId} offers Again before it is won");
            }
        }
        else if (Find(screen, $"Again_{again}") is null)
        {
            problems.Add($"{again} was won and offers no Again");
        }

        if (lockedId is not null && Find(screen, $"Stop_{lockedId}") is Control locked &&
            locked.FindChildren("*", nameof(Button), owned: false).Any(b => !b.IsQueuedForDeletion()))
        {
            problems.Add($"{lockedId} starts before it is open");
        }
    }

    /// <summary><paramref name="control"/>'s rectangle sits inside <paramref name="safe"/>.</summary>
    private static bool Inside(Control control, Rect2 safe)
    {
        Rect2 r = control.GetGlobalRect();
        const float slop = 1.5f;
        return r.Size.X >= 2f && r.Size.Y >= 2f && r.Position.X >= safe.Position.X - slop && r.Position.Y >= safe.Position.Y - slop &&
               r.End.X <= safe.End.X + slop && r.End.Y <= safe.End.Y + slop;
    }

    /// <summary>Start's rectangle outside the safe area, or null when it sits inside.</summary>
    private static string? StartInSafeArea(Control screen)
    {
        if (Find(screen, "Start") is not Control start)
        {
            return "the circuit has no Start";
        }

        Rect2 r = start.GetGlobalRect();
        if (r.Size.X < 2f || r.Size.Y < 2f)
        {
            return "Start has no size";
        }

        Rect2 safe = TouchUi.SafeArea(screen.GetWindow());
        const float slop = 1.5f;
        if (r.Position.X < safe.Position.X - slop || r.Position.Y < safe.Position.Y - slop ||
            r.End.X > safe.End.X + slop || r.End.Y > safe.End.Y + slop)
        {
            return $"Start at {r} is outside the safe area {safe}";
        }

        return null;
    }

    private static Node? Find(Node under, string pattern) =>
        under.FindChild(pattern, recursive: true, owned: false) is Node node && !node.IsQueuedForDeletion() ? node : null;
}
