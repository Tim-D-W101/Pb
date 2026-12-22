using System;
using System.Globalization;
using Godot;
using Pb.Game.Core;
using Pb.Sim;
using Pb.Sim.Events;
using Pb.Sim.Match;
using Pb.Sim.Players;

namespace Pb.Game.Ui;

/// <summary>
/// A front line in plain words, on a layer of its own so it's up while you're sent back too: the score under the top bar,
/// whoever's holding a barrier (or what your own trip back is doing) under that, and the countdown big in the middle.
/// Everything it says is read from <see cref="FrontLineState"/> and your <see cref="PlayerState"/>. Display only.
/// </summary>
public partial class FrontLineHud : CanvasLayer, ISimEventListener
{
    /// <summary>GO and a point stay up this long (s).</summary>
    private const double SayFor = 1.4;

    private SimWorld _sim = null!;
    private PlayerState _you = null!;
    private FrontLineState _front = null!;
    private Func<int, Color> _colourOf = null!;
    private Label _score = null!;
    private Label _now = null!;
    private Label _big = null!;
    private string _said = "";
    private Color _saidIn = Colors.White;
    private double _saidLeft;

    /// <summary>Where the score's line goes, in pixels down from the top (under the top bar, wherever the HUD has it).</summary>
    public Func<float>? Under { get; set; }

    /// <summary>What the three lines say now (for the demos and the bot match's log).</summary>
    public string Text => string.Join(" | ", _score.Text, _now.Text, _big.Text);

    public void Initialize(SimWorld sim, PlayerState you, FrontLineState front, Func<int, Color> colourOf)
    {
        _sim = sim;
        _you = you;
        _front = front;
        _colourOf = colourOf;
        Layer = 7; // over the hit moment, under the briefing and the summary
        var root = new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        bool phone = TouchUi.Phone;
        _score = Line(root, phone ? 18 : 24);
        _now = Line(root, phone ? 16 : 20);
        _big = Line(root, phone ? 44 : 72);
    }

    public void OnSimEvent(in SimEvent e)
    {
        switch (e.Type)
        {
            case SimEventType.MatchPhaseChanged when e.Extra == (int)MatchPhase.Live:
                Say("GO!", Colors.White);
                break;
            case SimEventType.PointScored:
                Say(e.Team == _you.Team ? "POINT!" : "THEIR POINT", _colourOf(e.Team));
                break;
            case SimEventType.Refilled when e.PlayerId == _you.Id:
                Say($"{e.Extra} paintballs", Colors.White);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_front is null)
        {
            return;
        }

        _saidLeft = Math.Max(0.0, _saidLeft - delta);
        int us = _you.Team & 1;
        _score.Text = $"You {_front.SideOf(us).Points} : {_front.SideOf(1 - us).Points} Them  ·  first to {_front.Rules.PointsToWin}";
        MatchPhase phase = _sim.Match?.Phase ?? MatchPhase.Briefing;
        (string now, Color colour) = phase == MatchPhase.Live ? Now(us) : ("", Colors.White);
        _now.Text = now;
        _now.Modulate = colour;
        bool counting = phase == MatchPhase.Countdown;
        _big.Text = _saidLeft > 0 ? _said
            : counting ? MathF.Ceiling(_front.CountdownLeft).ToString("0", CultureInfo.InvariantCulture)
            : "";
        _big.Modulate = _saidLeft > 0 ? _saidIn : Colors.White;

        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float top = Under?.Invoke() ?? 58f;
        float line = _score.GetThemeFontSize("font_size") * 1.35f;
        Place(_score, screen, top, line);
        Place(_now, screen, top + line, line);
        Place(_big, screen, screen.Y * 0.24f, _big.GetThemeFontSize("font_size") * 1.35f);
    }

    /// <summary>What matters most right now: a hold (theirs on your barrier first), else your own trip back, shield or load.</summary>
    private (string Text, Color Colour) Now(int us)
    {
        FrontLineSide ours = _front.SideOf(us), theirs = _front.SideOf(1 - us);
        float hold = _front.Rules.Hold;
        string trip = _you.Alive ? ""
            : _front.KeptOut(us) ? "They're behind your barrier: you're back in when they're gone"
            : $"Back in {Seconds(FrontLineState.BackInAfter(_you, _sim.Tick, _sim.Dt))}";
        if (theirs.Holding > 0f)
        {
            return ($"They're holding your barrier: {Seconds(hold - theirs.Holding)} left to stop it" + (trip.Length > 0 ? $"  ·  {trip}" : ""), _colourOf(1 - us));
        }

        if (ours.Holding > 0f)
        {
            return ($"Holding their barrier: {Seconds(hold - ours.Holding)} to a point", _colourOf(us));
        }

        if (trip.Length > 0)
        {
            return (trip, Colors.White);
        }

        float shield = FrontLineState.ShieldLeft(_you, _sim.Tick, _sim.Dt);
        if (shield > 0f)
        {
            return ($"Paint can't touch you for {Seconds(shield)}, till you fire or cross your barrier", Colors.White);
        }

        if (_you.RefillTime > 0f)
        {
            return ($"Filling up… {_front.RefillShare(_you) * 100f:0}%", Colors.White);
        }

        return _front.Low(_you) ? ("Low on paint: back behind your barrier to be filled up", new Color(1f, 0.75f, 0.3f)) : ("", Colors.White);
    }

    private static string Seconds(float s) => MathF.Max(0f, s).ToString("0.0", CultureInfo.InvariantCulture) + " s";

    private void Say(string text, Color colour)
    {
        _said = text;
        _saidIn = colour;
        _saidLeft = SayFor;
    }

    private static Label Line(Control root, int size)
    {
        var label = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.85f));
        label.AddThemeConstantOverride("outline_size", Math.Max(5, size / 6));
        root.AddChild(label);
        return label;
    }

    private static void Place(Label label, Vector2 screen, float top, float height)
    {
        label.Position = new Vector2(0f, top);
        label.Size = new Vector2(screen.X, height);
    }
}
