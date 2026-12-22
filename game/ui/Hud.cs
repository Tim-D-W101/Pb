using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Pb.Game.Core;
using Pb.Sim;
using Pb.Sim.Core;
using Pb.Sim.Data;
using Pb.Sim.Events;
using Pb.Sim.Gear;
using Pb.Sim.Players;

namespace Pb.Game.Ui;

/// <summary>
/// The HUD: crosshair, gear panel (<see cref="GearPanel"/>: loader, pods, air in bar, fire mode, refill), perf overlay, help and
/// toasts; on the range the target hit tally, and in a round the match HUD (spec §6): the top bar with
/// the clock and everyone's in/out icon, the kill feed, subtitles for callouts, pickup prompts, the hit
/// markers (<see cref="HitMarkers"/>) and the incoming-fire arcs (<see cref="IncomingFireRing"/>). It reads sim
/// state for display only.
/// </summary>
public partial class Hud : CanvasLayer, ISimEventListener
{
    private const string HelpText =
        "CONTROLS\n" +
        "WASD move · Mouse look · LMB fire · RMB aim · Shift sprint · Ctrl/C crouch · Alt walk · Space jump\n" +
        "Q/E lean · X or MMB swap shoulder · V slide (or crouch while sprinting) · H first or third person\n" +
        "R refill from pod · F open/shut a door (hold to ease it open) · B semi/ramping · Esc pause menu (settings, restart, quit)\n" +
        "Gamepad: sticks · RT fire · L3 sprint · B crouch · A jump · LB/RB lean · R3 swap · X refill (a door, facing one) · Y fire mode\n\n" +
        "DEBUG\n" +
        "F1 help · F2 arc preview · F3 stress mode (range) / bot debug (compound) · F4 perf overlay\n" +
        "F5 head-bob · F6 reset gear (range) · F7 crosshair · F8 vsync\n" +
        "F9 reload data files · F10 invert Y · F11 fullscreen · F12 graphics preset\n" +
        "[ ] field of view · - = mouse sensitivity";

    private readonly StringBuilder _text = new();
    private SimWorld _sim = null!;
    private PlayerState _player = null!;
    private SimDriver _driver = null!;
    private Func<(int Count, int Capacity)> _splats = () => (0, 0);
    private Func<string> _arcSummary = () => string.Empty;
    private Label _arc = null!;
    private GameSettings _settings = null!;
    private CrosshairControl _crosshair = null!;
    private HitMarkers _markers = null!;
    private IncomingFireRing _ring = null!;
    private FeedbackDef? _feedback;
    private Label _perf = null!;
    private GearPanel _gear = null!;
    private Label _warning = null!;
    private Label _help = null!;
    private Label _toast = null!;
    private Label _hits = null!;
    private Label _error = null!;
    private TopBar? _topBar;
    private KillFeed? _feed;
    private Subtitles? _subtitles;
    private Label _prompt = null!;

    /// <summary>
    /// Playing by touch (Phase 6): the prompts name the touch buttons, the gear panel's moved out of the buttons' way,
    /// and in a layout with a compact HUD (Phase 7) it's all drawn small (null: as on a computer).
    /// </summary>
    private TouchControls.HudPlace? _touchPlace;
    private float _touchScale = -1f;

    /// <summary>The HUD's drawn small: a phone's Minimal layout.</summary>
    private bool Compact => _touchPlace is { Compact: true };

    /// <summary>The frame rate, small in the top corner (Settings, Video): a phone has no F4 for the whole read-out.</summary>
    private Label _fps = null!;
    private ObjectiveHud? _objective;

    /// <summary>
    /// Where the ammo readout is drawn (interface pixels; null while it's hidden): by touch, in the Minimal layout, a tap
    /// on it refills.
    /// </summary>
    public Rect2? AmmoRect => _gear is { } gear && gear.IsVisibleInTree() ? gear.GetGlobalRect() : null;

    /// <summary>What the prompt under the crosshair says now (empty when it's hidden).</summary>
    public string PromptText => _prompt.Visible ? _prompt.Text : "";
    private HudDef? _hudDef;
    private Color[] _teams = Array.Empty<Color>();
    private double _uiTimer;
    private double _toastTimer;
    private double _helpTimer = 12;

    private Label? _connection;

    /// <summary>
    /// The developer's read-out (frame time, the sim's tick, balls, splats, draw calls): off until F4 is pressed (it used to
    /// be up from the start on a computer, over the corner of every round). Settings, Video has the frame rate alone.
    /// </summary>
    public bool ShowPerf { get; set; }

    /// <summary>Where you're looking (the camera's yaw, which turns between ticks), for the incoming-fire arcs.</summary>
    public Func<float>? ViewYaw { get; set; }

    /// <summary>
    /// The third-person view (Phase 7): where on the screen the ball will break when that isn't under the crosshair
    /// (cover in the marker's way), or null; and the mark's colour.
    /// </summary>
    public Func<Vector2?>? ShotMark { get; set; }

    /// <summary>Your ball has put an opponent out (whether or not hit markers are shown): the phone's buzz, say.</summary>
    public Action? Landed { get; set; }

    public Color ShotMarkColor { get; set; } = new(1f, 0.35f, 0.3f);

    /// <summary>Whether the shot's mark is up now (for the third-person demo).</summary>
    public bool ShotMarked { get; private set; }

    /// <summary>The hit markers shown so far, by kind (<see cref="HitMarkKind"/>).</summary>
    public int[] HitMarkersShown => _markers.Shown;

    /// <summary>The incoming-fire arcs added so far, by kind (<see cref="IncomingKind"/>).</summary>
    public int[] IncomingArcsAdded => _ring.Added;

    /// <summary>The incoming-fire arcs as drawn (for the duel demo's check that they show).</summary>
    public IncomingFireRing IncomingArcs => _ring;

    /// <summary>The arcs' canvas layer: over the mask spray (5) and the hit moment (6), under the round's screens (8).</summary>
    private const int ArcLayer = 7;

    /// <summary>Paint passed close by your head (a <see cref="Ballistics.FlybyWatch"/> found it): an arc that way.</summary>
    public void Flyby(System.Numerics.Vector3 velocity, float distance)
    {
        if (_settings?.IncomingFire == true && _player?.Alive == true && _feedback is not null)
        {
            _ring.Add(velocity, IncomingKind.Flyby, 1f - Math.Clamp(distance / _feedback.FlybyRadius_m, 0f, 1f));
        }
    }

    /// <summary>
    /// You're out: the HUD goes, but for the arc pointing back at the ball that got you, which fades out by itself.
    /// </summary>
    public void OutOfTheRound()
    {
        _hidden.Clear();
        foreach (Node child in GetNode<Control>("Root").GetChildren())
        {
            if (child is CanvasItem { Visible: true } item)
            {
                item.Visible = false;
                _hidden.Add(item);
            }
        }
    }

    /// <summary>In again (a front line, back behind your barrier): what <see cref="OutOfTheRound"/> put away comes back.</summary>
    public void BackInTheRound()
    {
        foreach (CanvasItem item in _hidden)
        {
            item.Visible = true;
        }

        _hidden.Clear();
        _toast.Visible = _toastTimer > 0;
        Visible = true;
    }

    private readonly List<CanvasItem> _hidden = new();

    public bool ShowHelp
    {
        get => _help.Visible;
        set
        {
            _help.Visible = value;
            _helpTimer = 0;
        }
    }

    public override void _Ready()
    {
        var root = new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _crosshair = new CrosshairControl { MouseFilter = Control.MouseFilterEnum.Ignore };
        _crosshair.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_crosshair);
        // The incoming-fire arcs on a layer of their own, over the paint on your mask and the moment you're hit (layers 5
        // and 6): under them, the arc pointing back at the ball that got you was all but hidden. It shows and hides with the HUD.
        var arcs = new CanvasLayer { Name = "IncomingFireLayer", Layer = ArcLayer };
        AddChild(arcs);
        VisibilityChanged += () => arcs.Visible = Visible;
        _ring = new IncomingFireRing { Name = "IncomingFire" };
        _ring.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        arcs.AddChild(_ring);
        _markers = new HitMarkers { Name = "HitMarkers" };
        _markers.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_markers);

        _perf = MakeLabel(root, 18, Control.LayoutPreset.TopLeft, new Vector2(16, 12));
        _fps = MakeLabel(root, 14, Control.LayoutPreset.TopRight, new Vector2(-10, 4), HorizontalAlignment.Right);
        _fps.Modulate = new Color(1f, 1f, 1f, 0.8f);
        _fps.Visible = false;
        _hits = MakeLabel(root, 18, Control.LayoutPreset.TopRight, new Vector2(-16, 12), HorizontalAlignment.Right);
        _arc = MakeLabel(root, 20, Control.LayoutPreset.CenterTop, new Vector2(0, 12), HorizontalAlignment.Center);
        _arc.Modulate = new Color(1f, 0.95f, 0.55f);
        _help = MakeLabel(root, 18, Control.LayoutPreset.CenterLeft, new Vector2(24, -140));
        _help.Text = HelpText;
        // A phone has none of these keys (its controls are on the screen): no keyboard and mouse help there.
        if (TouchUi.Phone)
        {
            _help.Visible = false;
            _helpTimer = 0;
        }
        _toast = MakeLabel(root, 24, Control.LayoutPreset.CenterBottom, new Vector2(0, -170), HorizontalAlignment.Center);
        _warning = MakeLabel(root, 22, Control.LayoutPreset.CenterBottom, new Vector2(0, -210), HorizontalAlignment.Center);
        _warning.Modulate = new Color(1f, 0.55f, 0.35f);
        _gear = new GearPanel { Name = "Gear" };
        root.AddChild(_gear);
        Place(_gear, Control.LayoutPreset.BottomRight, new Vector2(-GearPanel.PanelSize.X - 20f, -GearPanel.PanelSize.Y - 20f), GearPanel.PanelSize);

        _prompt = MakeLabel(root, 20, Control.LayoutPreset.Center, new Vector2(0, 46), HorizontalAlignment.Center);
        _prompt.Modulate = new Color(0.95f, 0.92f, 0.8f);
        _prompt.Visible = false;

        _error = MakeLabel(root, 20, Control.LayoutPreset.Center, new Vector2(-560, -200));
        _error.Modulate = new Color(1f, 0.5f, 0.45f);
        _error.CustomMinimumSize = new Vector2(1120, 0);
        _error.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _error.Visible = false;
    }

    public void Initialize(SimWorld sim, PlayerState player, SimDriver driver, GameSettings settings, PresentationDef view,
        Func<(int Count, int Capacity)> splats, Func<string> arcSummary)
    {
        _arcSummary = arcSummary;
        _sim = sim;
        _player = player;
        _driver = driver;
        _settings = settings;
        _splats = splats;
        ApplyView(view);
        _feedback = view.Feedback;
        _markers.Configure(view.Feedback.HitMarkers);
        _ring.Configure(view.Feedback.Arcs, () => ViewYaw?.Invoke() ?? _player.Yaw);
        _gear.Initialize(player.Marker, Color.FromHtml(view.TeamColors[player.Team % view.TeamColors.Length]), view.Hud.LowPaint);
    }

    /// <summary>
    /// Playing by touch (Phase 6), or not (null): the prompts name the touch buttons, and the gear panel moves from the
    /// bottom right, where the buttons are, to <paramref name="place"/>: under the touch controls' top row, or, in a
    /// layout with a compact HUD (Phase 7), drawn small beside that row and level with it, with the top bar thinner and
    /// the lines of text nearer the edges.
    /// </summary>
    public void TouchLayout(TouchControls.HudPlace? place)
    {
        float scale = _settings?.HudScale ?? 1f;
        if (place == _touchPlace && Mathf.IsEqualApprox(scale, _touchScale))
        {
            return;
        }

        _touchPlace = place;
        _touchScale = scale;
        bool compact = Compact;
        _gear.Compact = compact;
        if (place is { } at)
        {
            // The place is in the screen's pixels; the HUD's laid out at its own scale.
            Vector2 corner = at.Corner / scale;
            Place(_gear, Control.LayoutPreset.TopLeft, compact ? corner - new Vector2(0f, GearPanel.CompactSize.Y * 0.5f) : corner, _gear.DrawnSize);
        }
        else
        {
            Place(_gear, Control.LayoutPreset.BottomRight, new Vector2(-GearPanel.PanelSize.X - 20f, -GearPanel.PanelSize.Y - 20f), GearPanel.PanelSize);
        }

        LayOutLines();
    }

    /// <summary>
    /// The top bar and the lines of text, as on a computer or (compact) for a phone's short screen: the top bar thinner,
    /// the kill feed and the objective's line up under it, and the toast, the warning and the subtitles lower and
    /// narrower, between the thumbs and clear of the crosshair.
    /// </summary>
    private void LayOutLines()
    {
        bool compact = Compact;
        if (_topBar is not null)
        {
            _topBar.Compact = compact;
        }

        float under = compact && _topBar is not null ? _topBar.Bottom : 0f;
        if (_feed is not null)
        {
            // Top right, growing left. On a phone the right-hand edge is the safe area's: a notch there used to cover
            // the end of "Magpie ▸ You · mask · 18 m".
            float fromRight = 24f;
            float fromTop = 64f;
            if (compact)
            {
                fromRight = 12f;
                fromTop = under + 14f;
                Rect2 safe = TouchUi.SafeArea(GetWindow());
                fromRight = Math.Max(fromRight, TouchUi.Screen.X - safe.End.X + 8f);
                fromTop = Math.Max(fromTop, safe.Position.Y + 4f);
            }

            Place(_feed, Control.LayoutPreset.TopRight, new Vector2(-fromRight, fromTop), Vector2.Zero);
        }

        if (_subtitles is not null)
        {
            Place(_subtitles, Control.LayoutPreset.CenterBottom, compact ? new Vector2(-280f, -220f) : new Vector2(-450, -330), compact ? new Vector2(560f, 76f) : new Vector2(900, 80));
        }

        // The objective's line is centred under the top bar; on a narrow phone the gear strip reaches in under it, so there
        // it goes below the strip.
        float line = 58f;
        if (compact)
        {
            Rect2 strip = _gear.GetRect();
            bool narrow = strip.End.X > (GetNode<Control>("Root").Size.X * 0.5f) - 230f;
            line = narrow ? Math.Max(under + 2f, strip.End.Y + 2f) : under + 2f;
        }

        _objective?.Under(line);
        LineTop = line;
        _linesEnd = _reserved > 0f ? line + _reserved : _objective is null ? under : line + 28f;
        Place(_toast, Control.LayoutPreset.CenterBottom, new Vector2(0, compact ? -104 : -170), Vector2.Zero);
        Place(_warning, Control.LayoutPreset.CenterBottom, new Vector2(0, compact ? -134 : -210), Vector2.Zero);
        _connection?.SetDeferred(Control.PropertyName.OffsetTop, compact ? under + 22f : 58f);
    }

    /// <summary>Switches to the match HUD: top bar (with <paramref name="clock"/>), kill feed, subtitles and pickup prompts.</summary>
    public void InitializeMatch(PresentationDef view, Func<string> clock)
    {
        _hudDef = view.Hud;
        _teams = view.TeamColors.Select(c => Color.FromHtml(c)).ToArray();
        _hits.Visible = false;
        Control root = GetNode<Control>("Root");
        _topBar = new TopBar { Name = "TopBar" };
        root.AddChild(_topBar);
        _topBar.Initialize(_sim, _player, _teams, _hudDef.IconSize_px, clock);

        _feed = new KillFeed { Name = "KillFeed" };
        root.AddChild(_feed);
        _feed.Configure(_hudDef.KillFeedLines, _hudDef.KillFeedTime_s);
        Place(_feed, Control.LayoutPreset.TopRight, new Vector2(-24, 64), Vector2.Zero);
        _feed.GrowHorizontal = Control.GrowDirection.Begin;

        _subtitles = new Subtitles { Name = "Subtitles" };
        root.AddChild(_subtitles);
        _subtitles.Configure(_hudDef.SubtitleTime_s);
        Place(_subtitles, Control.LayoutPreset.CenterBottom, new Vector2(-450, -330), new Vector2(900, 80));
        _subtitles.GrowVertical = Control.GrowDirection.Begin;
        LayOutLines();
    }

    /// <summary>The objective's marker and status line, once the round (with an objective) has started.</summary>
    public void InitializeObjective(ObjectivesViewDef view)
    {
        if (_sim.Match?.Objective is not { } objective)
        {
            return;
        }

        var hud = new ObjectiveHud { Name = "Objective" };
        GetNode<Control>("Root").AddChild(hud);
        hud.Initialize(_sim, _player, objective, view);
        _objective = hud;
        LayOutLines();
    }

    /// <summary>Playing with others: a warning that the connection's poor (null takes it away).</summary>
    public void Connection(string? warning)
    {
        if (_connection is null)
        {
            if (warning is null)
            {
                return;
            }

            _connection = MakeLabel(GetNode<Control>("Root"), 20, Control.LayoutPreset.CenterTop,
                new Vector2(0, Compact && _topBar is not null ? _topBar.Bottom + 22f : 58), HorizontalAlignment.Center);
            _connection.Modulate = new Color(1f, 0.62f, 0.3f);
        }

        _connection.Visible = warning is not null;
        if (warning is not null && _connection.Text != warning)
        {
            _connection.Text = warning;
        }
    }

    /// <summary>A subtitle for something a player shouted (unless subtitles are off).</summary>
    public void Subtitle(string speaker, int team, string line)
    {
        if (_settings?.Subtitles != false)
        {
            _subtitles?.Show(speaker, _teams.Length > 0 ? _teams[team % _teams.Length] : Colors.White, line, _settings?.SubtitleSize ?? 1f);
        }
    }

    /// <summary>A subtitle for what the referee called (unless subtitles are off).</summary>
    public void RefereeSubtitle(string line)
    {
        if (_settings?.Subtitles != false)
        {
            _subtitles?.Show("Referee", Colors.White, line, _settings?.SubtitleSize ?? 1f);
        }
    }

    public void ApplyView(PresentationDef view)
    {
        _crosshairDef = view.Crosshair;
        ApplySettings();
    }

    /// <summary>
    /// What the settings change in the HUD: the crosshair's style, colour and size, and the HUD's own size (it's laid
    /// out at that scale across the whole screen, so the corners stay in the corners).
    /// </summary>
    public void ApplySettings()
    {
        if (_crosshairDef is { } c && _settings is { } s)
        {
            Color colour = Color.FromHtml(s.CrosshairColor.Length > 0 ? s.CrosshairColor : c.Color);
            _crosshair.Configure(c.Size_px * s.CrosshairSize, c.Gap_px * s.CrosshairSize, c.Thickness_px * Mathf.Sqrt(s.CrosshairSize), colour, s.CrosshairStyle);
        }

        _scaled = -1f;
    }

    private CrosshairDef? _crosshairDef;
    private float _scaled = -1f;
    private Vector2 _scaledFor;

    /// <summary>Lays the HUD out at the settings' scale whenever it or the window's size changes.</summary>
    private void ApplyScale()
    {
        float scale = _settings?.HudScale ?? 1f;
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        if (Mathf.IsEqualApprox(scale, _scaled) && screen == _scaledFor)
        {
            return;
        }

        _scaled = scale;
        _scaledFor = screen;
        var root = GetNode<Control>("Root");
        root.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        root.Position = Vector2.Zero;
        root.Scale = new Vector2(scale, scale);
        root.Size = screen / scale;
    }

    /// <summary>
    /// Why the level couldn't start (a data file's error, or anything else that stopped it part-built), shown full screen
    /// instead of the game: <paramref name="title"/>, the reason, and what to do next.
    /// </summary>
    public void ShowFatal(string message, string title = "Could not start: data problem",
        string next = "Fix the file and restart (or press F9 once the game is running).")
    {
        _error.Text = $"{title}\n\n{message}\n\n{next}";
        _error.Visible = true;
        _help.Visible = false;
        _helpTimer = 0;
    }

    /// <summary>
    /// A hint for a new player, under the top bar for <paramref name="seconds"/> (Phase 7: how a touch layout's gestures
    /// work, as your first few rounds start).
    /// </summary>
    public void Hint(string message, double seconds)
    {
        if (_hint is null)
        {
            _hint = MakeLabel(GetNode<Control>("Root"), 18, Control.LayoutPreset.CenterTop, new Vector2(0, 0), HorizontalAlignment.Center);
            _hint.Modulate = new Color(1f, 0.93f, 0.72f);
        }

        Place(_hint, Control.LayoutPreset.CenterTop, new Vector2(0, Math.Max(_linesEnd, _topBar?.Bottom ?? 40f) + 16f), Vector2.Zero);
        _hint.Text = message;
        _hint.Visible = true;
        _hintTimer = seconds;
    }

    private Label? _hint;
    private double _hintTimer;

    /// <summary>Where a line under the top bar goes (px from the top).</summary>
    public float LineTop { get; private set; } = 58f;

    private float _reserved;

    /// <summary>Keeps this much of the screen under the top bar for lines drawn by something else (a front line's score).</summary>
    public void ReserveLines(float height)
    {
        _reserved = height;
        LayOutLines();
    }

    /// <summary>Where the lines under the top bar end (px from the top): the hint goes under them.</summary>
    private float _linesEnd;

    /// <summary>
    /// Whether the view is from behind the vehicle you're in (third person). The vehicle is then drawn where the
    /// prompt's line is, under the crosshair, so its speed goes up under the top bar's lines instead.
    /// </summary>
    public Func<bool>? ChaseView { get; set; }

    private float _promptAt = 46f;
    private bool _promptUp;

    /// <summary>The prompt's line is up under the top bar (see <see cref="ChaseView"/>), for the demos.</summary>
    public bool PromptUp => _promptUp && _prompt.Visible;

    /// <summary>The prompt's line under the crosshair, or (<paramref name="up"/>) under the top bar's lines and any hint.</summary>
    private void PlacePrompt(bool up)
    {
        float at = up ? Math.Max(_linesEnd, _topBar?.Bottom ?? 40f) + 16f + (_hint is { Visible: true } hint ? hint.Size.Y + 4f : 0f) : 46f;
        if (up == _promptUp && Mathf.IsEqualApprox(at, _promptAt))
        {
            return;
        }

        (_promptUp, _promptAt) = (up, at);
        Place(_prompt, up ? Control.LayoutPreset.CenterTop : Control.LayoutPreset.Center, new Vector2(0, at), Vector2.Zero);
    }

    public void Toast(string message, double seconds = 2.0)
    {
        _toast.Text = message;
        _toastTimer = seconds;
        _toast.Visible = true;
    }

    public void OnSimEvent(in SimEvent e)
    {
        if (e.Type == SimEventType.PlayerEliminated && _feed is not null)
        {
            Eliminated(e);
        }

        if (e.Type is SimEventType.BallBroke or SimEventType.BallBounced)
        {
            BallLanded(e);
        }

        if (e.Type == SimEventType.TargetHit && e.PlayerId == _player?.Id && !PlayerHitboxes.IsPlayer(e.TargetId) && _settings.HitMarker)
        {
            _markers.Show(HitMarkKind.Target);
        }

        if (e.Type is SimEventType.CaseTaken or SimEventType.CaseDropped or SimEventType.CaseExtracted or SimEventType.HoldChanged
            or SimEventType.FlagTaken or SimEventType.FlagDropped or SimEventType.FlagReturned or SimEventType.FlagCaptured or SimEventType.VipEscaped)
        {
            ObjectiveToast(e);
            return;
        }

        if (e.PlayerId != _player?.Id)
        {
            return;
        }

        switch (e.Type)
        {
            case SimEventType.FireModeChanged:
                Toast((FireMode)e.Extra == FireMode.Ramping ? "Fire mode: RAMPING" : "Fire mode: SEMI");
                break;
            case SimEventType.RefillDenied:
                Toast(_player.Marker.Paint.LoaderFull ? "Loader already full"
                    : _player.Marker.Paint.AllInLoader ? "No pods in this one: go back behind your barrier to be filled up" : "No paint left in pods");
                break;
            case SimEventType.RefillCancelled:
                Toast("Refill cancelled");
                break;
            case SimEventType.GearReset:
                Toast("Gear reset: full loader, pods and tank");
                break;
            case SimEventType.PickupTaken:
                Toast((PickupKind)e.Extra == PickupKind.Air ? "Air tank refilled" : "Picked up a full pod");
                break;
        }
    }

    /// <summary>What just happened to the objective, from your side's point of view.</summary>
    private void ObjectiveToast(in SimEvent e)
    {
        string who = _sim.FindPlayer(e.PlayerId)?.Name ?? "Someone";
        string place = _sim.Match?.Objective?.Room?.Name ?? "room";
        string room = ModeText.The(place);
        string? line = e.Type switch
        {
            SimEventType.CaseTaken => e.PlayerId == _player.Id ? "You have the case: get it to a way out (you can't sprint with it)" : $"{who} has the case",
            SimEventType.CaseDropped => e.PlayerId == _player.Id ? "You're out: the case is down" : $"{who} is out: the case is down",
            SimEventType.CaseExtracted => e.PlayerId == _player.Id ? "You got the case out!" : $"{who} got the case out!",
            SimEventType.HoldChanged => (Pb.Sim.Match.HoldStatus)e.Extra switch
            {
                Pb.Sim.Match.HoldStatus.Ours => $"You hold {room}",
                Pb.Sim.Match.HoldStatus.Contested => $"{ModeText.TheCapital(place)} is contested",
                Pb.Sim.Match.HoldStatus.Theirs => $"They're in {room}",
                _ => null,
            },
            // Capture the flag: e.Team is the flag's side.
            SimEventType.FlagTaken => e.PlayerId == _player.Id ? "You have their flag: get it home to your base (you can't sprint with it)"
                : e.Team == _player.Team ? $"{who} has taken your flag!" : $"{who} has their flag",
            SimEventType.FlagDropped => e.Team == _player.Team ? $"{who} is out: your flag is down. Touch it to send it home"
                : e.PlayerId == _player.Id ? "You're out: their flag is down" : $"{who} is out: their flag is down",
            SimEventType.FlagReturned => e.Team == _player.Team ? "Your flag is home" : "Their flag is back at their base",
            SimEventType.FlagCaptured => e.Team == _player.Team ? (e.PlayerId == _player.Id ? "You captured their flag!" : $"{who} captured their flag!")
                : $"{who} captured your flag",
            SimEventType.VipEscaped => e.Team == _player.Team ? (e.PlayerId == _player.Id ? "You got out!" : $"{who} got out!") : $"Their VIP, {who}, got out",
            _ => null,
        };
        if (line is not null)
        {
            Toast(line, 3.0);
        }
    }

    /// <summary>
    /// A ball broke or bounced: if it was your ball bouncing off someone still in, the hit marker that says it didn't
    /// count; if it was someone else's on you, or close to you, an incoming-fire arc pointing back the way it came.
    /// </summary>
    private void BallLanded(in SimEvent e)
    {
        if (_player is null || _feedback is null)
        {
            return;
        }

        bool onPlayer = PlayerHitboxes.IsPlayer(e.TargetId);
        int hitId = onPlayer ? PlayerHitboxes.PlayerIdOf(e.TargetId) : -1;
        if (e.PlayerId == _player.Id)
        {
            if (e.Type == SimEventType.BallBounced && onPlayer && hitId != _player.Id && _settings.HitMarker && _sim.FindPlayer(hitId) is { Alive: true })
            {
                _markers.Show(HitMarkKind.Bounce);
            }

            return;
        }

        if (!_settings.IncomingFire || (!_player.Alive && !(e.Lethal && hitId == _player.Id)))
        {
            return;
        }

        // Which way it was going when it got here (a bounce reports its way out, so that's mirrored back).
        System.Numerics.Vector3 travel = e.Type == SimEventType.BallBounced ? IncomingFire.BeforeBounce(e.Velocity, e.Normal) : e.Velocity;
        if (hitId == _player.Id)
        {
            _ring.Add(travel, e.Type == SimEventType.BallBroke && e.Lethal ? IncomingKind.Hit : IncomingKind.BounceOffYou, 1f);
            return;
        }

        float distance = DistanceToBody(e.Position);
        if (distance <= _feedback.NearBreak_m)
        {
            _ring.Add(travel, IncomingKind.NearBreak, 1f - distance / MathF.Max(_feedback.NearBreak_m, 0.01f));
        }
    }

    /// <summary>How far <paramref name="point"/> is from your body: the line from your feet to your eyes.</summary>
    private float DistanceToBody(System.Numerics.Vector3 point)
    {
        System.Numerics.Vector3 feet = _player.Position, eye = _player.EyePosition, axis = eye - feet;
        float t = Math.Clamp(System.Numerics.Vector3.Dot(point - feet, axis) / MathF.Max(axis.LengthSquared(), 1e-6f), 0f, 1f);
        return System.Numerics.Vector3.Distance(point, feet + axis * t);
    }

    /// <summary>A kill feed line, and the hit marker if it was your ball.</summary>
    private void Eliminated(in SimEvent e)
    {
        PlayerState? victim = _sim.FindPlayer(e.TargetId);
        PlayerState? shooter = _sim.FindPlayer(e.PlayerId);
        if (victim is null)
        {
            return;
        }

        Color Of(PlayerState p) => _teams[p.Team % _teams.Length];
        if (e.Extra < 0)
        {
            // Playing with others: someone who left mid-round is out.
            _feed!.Add("", Colors.White, victim.Name, Of(victim), "left the game");
            return;
        }

        string part = SpectatorView.PartName((Pb.Sim.Collision.HitboxPart)e.Extra);
        string distance = shooter is null ? "" : $" · {System.Numerics.Vector3.Distance(shooter.EyePosition, victim.EyePosition):0} m";
        _feed!.Add(shooter?.Name ?? "Stray ball", shooter is null ? Colors.White : Of(shooter), victim.Name, Of(victim), part + distance);
        if (shooter == _player && victim != _player && victim.Team != shooter.Team)
        {
            Landed?.Invoke();
        }

        if (shooter == _player && _settings.HitMarker && victim != _player)
        {
            if (victim.Team == shooter.Team)
            {
                _markers.Show(HitMarkKind.Teammate, $"{victim.Name} · {part}", "TEAMMATE");
            }
            else
            {
                int left = 0;
                foreach (PlayerState p in _sim.Players)
                {
                    left += p.Alive && p.Team != _player.Team ? 1 : 0;
                }

                // (In a front line nobody's out for good: they go back behind their barrier.)
                string then = _sim.Match?.FrontLine is not null ? "sent back" : $"{(left == 0 ? "none" : left.ToString())} left";
                _markers.Show(HitMarkKind.Out, $"{victim.Name} · {part}{distance} · {then}", "HIT");
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_sim is null)
        {
            return;
        }

        _crosshair.Visible = _settings.Crosshair;
        ApplyScale();
        // The shot's mark, from the screen's pixels into the crosshair's own (the HUD may be drawn at another scale).
        Vector2? mark = _player.Alive ? ShotMark?.Invoke() : null;
        ShotMarked = mark is not null;
        _crosshair.MarkShot(mark is { } at ? _crosshair.GetGlobalTransformWithCanvas().AffineInverse() * at : null, ShotMarkColor);
        UpdatePrompt();
        if (_toastTimer > 0 && (_toastTimer -= delta) <= 0)
        {
            _toast.Visible = false;
        }

        if (_helpTimer > 0 && (_helpTimer -= delta) <= 0)
        {
            _help.Visible = false;
        }

        if (_hint is not null && _hintTimer > 0)
        {
            // Out over its last second.
            _hintTimer -= delta;
            _hint.Visible = _hintTimer > 0;
            _hint.SelfModulate = new Color(1f, 1f, 1f, (float)Math.Clamp(_hintTimer, 0.0, 1.0));
        }

        // The scoreboard is translucent, so the put-out's line and the subtitles used to read through it. The kill
        // feed, up in the corner, stays. With the board down, the line still gives way if it would cross the subtitles.
        bool board = GetTree().Root.FindChild("Scoreboard", true, false) is CanvasItem scores && scores.IsVisibleInTree();
        if (_subtitles is not null)
        {
            _subtitles.Visible = !board;
        }

        Rect2? yield = board ? new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size) : null;
        if (!board && _subtitles is not null && _subtitles.GetChildCount() > 0)
        {
            yield = _subtitles.GetGlobalRect();
        }

        _markers.YieldTo = yield;
        _arc.Text = _arcSummary();
        _uiTimer -= delta;
        if (_uiTimer > 0)
        {
            return;
        }

        _uiTimer = 0.1;
        UpdateGearText();
        UpdatePerfText();
        UpdateHitsText();
    }

    /// <summary>The warning over the gear panel: an empty tank or loader, low air, or why you can't fire.</summary>
    private void UpdateGearText()
    {
        Marker m = _player.Marker;

        // In a round there's no gear reset: you find pickups instead.
        bool round = _hudDef is not null;
        // By touch there's no R: RELOAD comes up (or is up), and there's no F6 on a phone.
        bool touch = _touchPlace is not null;
        _warning.Text = !m.Air.CanFire ? (round ? "TANK EMPTY - find an air tank" : touch ? "TANK EMPTY" : "TANK EMPTY - F6 to reset gear")
            : m.Paint.Loader == 0 ? (m.Paint.PodsRemaining > 0 ? (!touch ? "LOADER EMPTY - press R to refill" : m.Refill.Active ? string.Empty : "LOADER EMPTY - tap RELOAD")
                : m.Paint.AllInLoader ? "OUT OF PAINT - back behind your barrier"
                : round ? "OUT OF PAINT - find a pod" : touch ? "OUT OF PAINT" : "OUT OF PAINT - F6 to reset gear")
            : m.Air.BelowRegulator ? "LOW AIR - velocity dropping"
            // Compact, the stick's own ring says you're sprinting; the line would come and go with every dash.
            : _player.Sprinting && !Compact ? "sprinting (can't fire)"
            : string.Empty;
    }

    private void UpdatePerfText()
    {
        _perf.Visible = ShowPerf;
        _fps.Visible = _settings.ShowFps && !ShowPerf;
        if (_fps.Visible)
        {
            _fps.Text = $"{Performance.GetMonitor(Performance.Monitor.TimeFps):0} fps";
        }

        if (!ShowPerf)
        {
            return;
        }

        (int splats, int splatCap) = _splats();
        double fps = Performance.GetMonitor(Performance.Monitor.TimeFps);
        double frameMs = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
        _text.Clear();
        _text.Append("FPS ").Append(fps.ToString("0")).Append("  (process ").Append(frameMs.ToString("0.0")).Append(" ms)\n");
        _text.Append("sim ").Append(_driver.AverageStepMs.ToString("0.000")).Append(" ms/tick @ ")
            .Append(_sim.Config.TickRate.ToString("0")).Append(" Hz\n");
        _text.Append("balls ").Append(_sim.Ballistics.Pool.Count).Append(" / ").Append(_sim.Ballistics.Pool.Capacity).Append('\n');
        _text.Append("splats ").Append(splats).Append(" / ").Append(splatCap).Append('\n');
        _text.Append("draw calls ").Append(Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame).ToString("0")).Append('\n');
        _text.Append("FOV ").Append(_settings.FovDeg.ToString("0")).Append("°  vsync ").Append(_settings.Vsync ? "on" : "off");
        if (_sim.Stress?.Enabled == true)
        {
            _text.Append("\nSTRESS MODE: ").Append(_sim.Stress.TargetLiveBalls).Append(" balls");
        }

        _perf.Text = _text.ToString();
    }

    /// <summary>
    /// The door you're facing within reach (what interact would do to it), else the nearest pickup within reach: what
    /// it is, how far, and whether you've room for it.
    /// </summary>
    private void UpdatePrompt()
    {
        Pb.Sim.Match.PickupSet pickups = _sim.Pickups;
        if (_hudDef is null || !_player.Alive || !_sim.IsLive)
        {
            _prompt.Visible = false;
            return;
        }

        // In a vehicle: how fast, how to drive it (or that you can fire from your seat), and how to get out when it's slow
        // enough; beside a free seat, how to get in.
        // Compact (a phone's Minimal layout), the button that comes up says what it'll do (GET IN, OPEN, CLIMB), so the
        // prompt keeps to what no button says: how fast the buggy's going.
        bool touch = _touchPlace is not null;
        bool brief = Compact;
        PlacePrompt(up: _player.Vehicle >= 0 && ChaseView?.Invoke() == true);
        if (_sim.Vehicles.Of(_player) is { } vehicle)
        {
            Pb.Sim.Vehicles.VehicleParams kind = vehicle.Params;
            bool driving = vehicle.Driver == _player.Id;
            bool slow = MathF.Abs(vehicle.Speed) <= kind.ExitBelow;
            string gear = vehicle.Gear < 0 ? "R" : vehicle.Gear.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string speed = $"{MathF.Abs(vehicle.Speed) * 3.6f:0} km/h · {gear}";
            _prompt.Visible = true;
            _prompt.Modulate = new Color(0.95f, 0.92f, 0.8f);
            if (brief)
            {
                _prompt.Text = speed;
                return;
            }

            // By touch the buttons say what they do, and a phone's screen is narrow: just how fast, and getting out.
            string how = !driving ? "you can fire from your seat"
                : touch ? ""
                : $"{InputSetup.KeyName("move_forward")} / {InputSetup.KeyName("move_back")} · go and brake · {InputSetup.KeyName("move_left")} / {InputSetup.KeyName("move_right")} · steer · {InputSetup.KeyName("jump")} · handbrake · fire one-handed";
            string exit = !slow ? "slow down to get out" : touch ? "GET OUT" : $"{InputSetup.KeyName("interact")} · get out";
            _prompt.Text = how.Length > 0 ? $"{kind.DisplayName} · {speed} · {how} · {exit}" : $"{kind.DisplayName} · {speed} · {exit}";
            return;
        }

        (int nearVehicle, int nearSeat) = _sim.Vehicles.FreeSeatNear(_player.Position);
        if (nearVehicle >= 0)
        {
            Pb.Sim.Vehicles.VehicleState near = _sim.Vehicles[nearVehicle];
            bool drives = near.Params.Seats[nearSeat].Drives;
            if (brief)
            {
                _prompt.Visible = false;
                return;
            }

            _prompt.Visible = true;
            _prompt.Text = $"{(touch ? "GET IN" : InputSetup.KeyName("interact"))} · get in the {near.Params.DisplayName.ToLowerInvariant()} ({(drives ? "drive" : "ride and fire")})";
            _prompt.Modulate = new Color(0.95f, 0.92f, 0.8f);
            return;
        }

        // On a ladder, how to climb it and let go; in reach of one, how to get on.
        if (_player.OnLadder)
        {
            _prompt.Visible = true;
            _prompt.Text = touch ? "the stick · climb up or down · JUMP · let go"
                : $"{InputSetup.KeyName("move_forward")} / {InputSetup.KeyName("move_back")} · climb up or down · {InputSetup.KeyName("jump")} · let go";
            _prompt.Modulate = new Color(0.95f, 0.92f, 0.8f);
            return;
        }

        int ladder = _sim.Ladders.FindGrab(_player.Position, _player.Yaw, _sim.Config.Movement.Climbing, out bool fromTop);
        if (ladder >= 0)
        {
            if (brief)
            {
                _prompt.Visible = false;
                return;
            }

            _prompt.Visible = true;
            _prompt.Text = $"{(touch ? fromTop ? "CLIMB DOWN" : "CLIMB" : InputSetup.KeyName("interact"))} · {(fromTop ? "climb down the ladder" : "climb the ladder")}";
            _prompt.Modulate = new Color(0.95f, 0.92f, 0.8f);
            return;
        }

        int door = _player.InteractDoor >= 0 ? _player.InteractDoor
            : _sim.Doors.FindTarget(_player.EyePosition, Pb.Sim.Core.ViewAngles.Forward(_player.Yaw, _player.Pitch));
        if (door >= 0)
        {
            bool shut = _sim.Doors.Target(door) < 0.5f;
            if (brief)
            {
                _prompt.Visible = false;
                return;
            }

            _prompt.Visible = true;
            _prompt.Text = $"{(touch ? shut ? "OPEN" : "SHUT" : InputSetup.KeyName("interact"))} · {(shut ? "open the door (hold to ease it open)" : "shut the door")}";
            _prompt.Modulate = new Color(0.95f, 0.92f, 0.8f);
            return;
        }

        if (!pickups.Active)
        {
            _prompt.Visible = false;
            return;
        }

        int best = -1;
        float bestDistance = _hudDef.PickupPromptRange_m;
        for (int i = 0; i < pickups.Items.Count; i++)
        {
            System.Numerics.Vector3 d = pickups.Items[i].Position - _player.Position;
            float flat = MathF.Sqrt(d.X * d.X + d.Z * d.Z);
            if (!pickups.IsTaken(i) && MathF.Abs(d.Y) < 1.5f && flat <= bestDistance)
            {
                best = i;
                bestDistance = flat;
            }
        }

        _prompt.Visible = best >= 0;
        if (best < 0)
        {
            return;
        }

        bool air = pickups.Items[best].Kind == PickupKind.Air;
        bool room = air ? _player.Marker.Air.FillFraction < _sim.Config.Rules.AirPickupBelow : HasEmptyPod();
        string what = air ? "Air tank" : "Paint pod";
        _prompt.Text = room ? $"{what} · {bestDistance:0.0} m · walk over it" : $"{what} · {(air ? "your tank's still full" : "no empty pod slot")}";
        _prompt.Modulate = room ? new Color(0.95f, 0.92f, 0.8f) : new Color(0.7f, 0.7f, 0.68f);
    }

    private bool HasEmptyPod()
    {
        foreach (int pod in _player.Marker.Paint.Pods)
        {
            if (pod == 0)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateHitsText()
    {
        if (_hudDef is not null)
        {
            return;
        }

        _text.Clear();
        _text.Append("HITS\n");
        for (int i = 0; i < _sim.Targets.Count; i++)
        {
            _text.Append(_sim.Targets[i].Label).Append("  ").Append(_sim.Targets.HitCount(i)).Append('\n');
        }

        _hits.Text = _text.ToString();
    }

    private static Label MakeLabel(Control parent, int size, Control.LayoutPreset anchor, Vector2 offset,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = align,
            LabelSettings = new LabelSettings { FontSize = size, OutlineSize = 6, OutlineColor = new Color(0, 0, 0, 0.85f) },
        };
        parent.AddChild(label);
        Place(label, anchor, offset, Vector2.Zero);
        label.GrowHorizontal = align switch
        {
            HorizontalAlignment.Right => Control.GrowDirection.Begin,
            HorizontalAlignment.Center => Control.GrowDirection.Both,
            _ => Control.GrowDirection.End,
        };
        label.GrowVertical = anchor is Control.LayoutPreset.BottomRight or Control.LayoutPreset.CenterBottom or Control.LayoutPreset.BottomLeft
            ? Control.GrowDirection.Begin
            : Control.GrowDirection.End;
        return label;
    }

    /// <summary>
    /// Anchors a control to a screen point and offsets it from there. Anchors only (keepOffsets) —
    /// the default preset call would preserve the control's current top-left position instead.
    /// </summary>
    private static void Place(Control control, Control.LayoutPreset anchor, Vector2 offset, Vector2 size)
    {
        control.SetAnchorsPreset(anchor, keepOffsets: true);
        control.OffsetLeft = offset.X;
        control.OffsetTop = offset.Y;
        control.OffsetRight = offset.X + size.X;
        control.OffsetBottom = offset.Y + size.Y;
    }
}
