using System;
using Godot;
using Pb.Sim.Core;
using Pb.Sim.Gear;

namespace Pb.Game.Ui;

/// <summary>
/// The gear readout at the bottom right (spec §6: loader count, pods remaining, air gauge in bar),
/// drawn rather than written:
/// <list type="bullet">
/// <item>the fire mode;</item>
/// <item>a loader whose bowl holds balls of your paint up to how full it is, with its count, and a thin bar under the count while you refill;</item>
/// <item>a pod for each pod, filled to what's left in it, and the balls left in them all;</item>
/// <item>the tank's pressure as a bar marked where the regulator gives out (below it the ball slows), amber at the low warning, red below the regulator, with the figure in bar.</item>
/// </list>
/// It reads the marker for display only.
/// </summary>
public partial class GearPanel : Control
{
    public static readonly Vector2 PanelSize = new(300f, 150f);

    /// <summary>The panel drawn small (a phone's Minimal layout): one strip, the loader's count, the pods and the air's bar.</summary>
    public static readonly Vector2 CompactSize = new(190f, 34f);

    /// <summary>
    /// Drawn small (Phase 7, a phone's Minimal layout): a strip beside the touch controls' top row with the loader and
    /// its count, a pod for each pod and the air as a bar, where the whole panel has the fire mode, the figures and room.
    /// </summary>
    public bool Compact
    {
        get => _compact;
        set
        {
            if (_compact != value)
            {
                _compact = value;
                CustomMinimumSize = DrawnSize;
                QueueRedraw();
            }
        }
    }

    /// <summary>The panel's size as it's drawn now.</summary>
    public Vector2 DrawnSize => _compact ? CompactSize : PanelSize;

    private bool _compact;

    private static readonly Color Back = new(0f, 0f, 0f, 0.38f);
    private static readonly Color Line = new(0.86f, 0.86f, 0.82f, 0.9f);
    private static readonly Color Dim = new(0.66f, 0.66f, 0.62f);
    private static readonly Color Empty = new(0.1f, 0.1f, 0.1f, 0.55f);
    private static readonly Color AirGood = new(0.35f, 0.8f, 0.45f);
    private static readonly Color AirLow = new(0.95f, 0.7f, 0.2f);
    private static readonly Color AirOut = new(0.95f, 0.3f, 0.25f);

    private Marker? _marker;
    private Color _paint = Colors.Orange;
    private float _lowPaint = 0.2f;
    private Font _font = null!;
    private double _redraw;

    /// <param name="lowPaint">Below this share of the loader the count turns amber (and red when it's empty).</param>
    public void Initialize(Marker marker, Color paint, float lowPaint)
    {
        _marker = marker;
        _paint = paint;
        _lowPaint = lowPaint;
        _font = ThemeDB.FallbackFont;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = DrawnSize;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        // Ten times a second is plenty for counts; the refill bar moves smoothly enough at that too.
        if ((_redraw -= delta) <= 0)
        {
            _redraw = 0.1;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_marker is not { } m)
        {
            return;
        }

        if (_compact)
        {
            DrawCompact(m);
            return;
        }

        DrawStyleBox(new StyleBoxFlat
        {
            BgColor = Back,
            CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10,
        }, new Rect2(Vector2.Zero, PanelSize));

        string mode = m.Fire.Mode == FireMode.Ramping ? (m.Fire.IsRamping ? "RAMPING ››" : "RAMPING") : "SEMI";
        Text(new Vector2(14f, 24f), mode, 15, Dim);

        // The loader: a bowl of balls on its neck, the count beside it.
        PaintSupply paint = m.Paint;
        float full = paint.FullLoad > 0 ? (float)paint.Loader / paint.FullLoad : 0f;
        Loader(new Vector2(38f, 58f), 20f, full);
        string count = paint.Loader.ToString();
        // Running low, the count turns amber, and red once it's empty.
        Color counted = paint.Loader == 0 ? AirOut : full < _lowPaint ? AirLow : Colors.White;
        Text(new Vector2(72f, 74f), count, 34, counted);
        float countWidth = _font.GetStringSize(count, HorizontalAlignment.Left, -1, 34).X;
        Text(new Vector2(78f + countWidth, 74f), "/ " + paint.FullLoad, 16, Dim);
        if (m.Refill.Active)
        {
            Bar(new Rect2(72f, 82f, 150f, 4f), m.Refill.Progress(paint.Params), AirLow, Array.Empty<float>());
            Text(new Vector2(228f, 88f), "REFILL", 12, AirLow);
        }
        else if (full < _lowPaint && paint.PodsRemaining > 0)
        {
            Text(new Vector2(228f, 88f), paint.Loader == 0 ? "EMPTY" : "LOW", 12, counted);
        }

        // The pods, each filled to what's left in it, and the balls left in them all.
        // (A front line has none: it's all in the loader.)
        ReadOnlySpan<int> pods = paint.AllInLoader ? default : paint.Pods;
        for (int i = 0; i < pods.Length; i++)
        {
            float left = paint.Params.PodCapacity > 0 ? (float)pods[i] / paint.Params.PodCapacity : 0f;
            Pod(new Rect2(14f + i * 17f, 96f, 11f, 24f), left);
        }

        Text(new Vector2(paint.AllInLoader ? 14f : 22f + pods.Length * 17f, 116f), paint.AllInLoader ? "all in the loader" : paint.PodsRemaining + " in pods", 15, Dim);

        // The air: a little bottle, the bar marked at the regulator and the low warning, the figure.
        AirTank air = m.Air;
        float fill = air.Params.FillPressure;
        Color state = air.BelowRegulator ? AirOut : air.Pressure < air.Params.LowWarningPressure ? AirLow : AirGood;
        Bottle(new Vector2(14f, 132f), state);
        Bar(new Rect2(46f, 130f, 168f, 9f), air.FillFraction, state,
            new[] { air.Params.RegulatorPressure / fill, air.Params.LowWarningPressure / fill });
        Text(new Vector2(222f, 140f), (air.Pressure / Units.BarToPascals).ToString("0") + " bar", 15, Colors.White);
    }

    /// <summary>
    /// The strip: the loader's bowl and its count (amber when it's low, red when empty, a thin bar under it while you
    /// refill), a pod for each pod, and the air as a bar marked at the regulator (green, amber at the low warning, red below
    /// the regulator). No figures but the count: on a phone's screen they'd be too small to read at a glance.
    /// </summary>
    private void DrawCompact(Marker m)
    {
        DrawStyleBox(new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0.26f),
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
        }, new Rect2(Vector2.Zero, CompactSize));

        PaintSupply paint = m.Paint;
        float full = paint.FullLoad > 0 ? (float)paint.Loader / paint.FullLoad : 0f;
        Loader(new Vector2(17f, 15f), 10f, full, 2.2f);
        string count = paint.Loader.ToString();
        Color counted = paint.Loader == 0 ? AirOut : full < _lowPaint ? AirLow : Colors.White;
        Text(new Vector2(33f, 26f), count, 24, counted);
        // Room for three digits whatever the count, so the pods and the air don't shift as you fire.
        float x = 33f + Math.Max(_font.GetStringSize("000", HorizontalAlignment.Left, -1, 24).X, _font.GetStringSize(count, HorizontalAlignment.Left, -1, 24).X) + 7f;
        if (m.Refill.Active)
        {
            Bar(new Rect2(33f, 29f, x - 40f, 3f), m.Refill.Progress(paint.Params), AirLow, Array.Empty<float>());
        }

        ReadOnlySpan<int> pods = paint.AllInLoader ? default : paint.Pods;
        for (int i = 0; i < pods.Length; i++)
        {
            float left = paint.Params.PodCapacity > 0 ? (float)pods[i] / paint.Params.PodCapacity : 0f;
            Pod(new Rect2(x + i * 10f, 8f, 7f, 19f), left);
        }

        x += pods.Length * 10f + 6f;
        AirTank air = m.Air;
        float fill = air.Params.FillPressure;
        Color state = air.BelowRegulator ? AirOut : air.Pressure < air.Params.LowWarningPressure ? AirLow : AirGood;
        Bar(new Rect2(x, 14f, Math.Max(20f, CompactSize.X - 9f - x), 7f), air.FillFraction, state,
            new[] { air.Params.RegulatorPressure / fill, air.Params.LowWarningPressure / fill });
        // The fire mode, when it isn't the one the marker starts in: small, under the air (brighter while it's ramping).
        if (m.Fire.Mode == FireMode.Ramping)
        {
            Text(new Vector2(x, 31f), m.Fire.IsRamping ? "RAMP ››" : "RAMP", 10, m.Fire.IsRamping ? Colors.White : Dim);
        }
    }

    /// <summary>A loader's bowl (a circle on a short neck) with balls stacked in it up to <paramref name="full"/>.</summary>
    private void Loader(Vector2 centre, float radius, float full, float ball = 3.1f)
    {
        DrawRect(new Rect2(centre.X - radius * 0.25f, centre.Y + radius - 2f, radius * 0.5f, radius * 0.45f), Line);
        DrawCircle(centre, radius, Empty);
        // balls in rows from the bottom, packed in a hexagonal pattern, up to the fill level.
        float level = centre.Y + radius - full * radius * 2f;
        Color shade = _paint.Darkened(0.25f), shine = _paint.Lightened(0.45f);
        int row = 0;
        for (float y = centre.Y + radius - ball - 1f; y > centre.Y - radius; y -= ball * 1.75f, row++)
        {
            if (y < level)
            {
                break;
            }

            for (float x = centre.X - radius + ball + (row % 2 == 0 ? 0f : ball); x < centre.X + radius; x += ball * 2.05f)
            {
                var p = new Vector2(x, y);
                if (p.DistanceTo(centre) > radius - ball - 0.5f)
                {
                    continue;
                }

                DrawCircle(p, ball, shade);
                DrawCircle(p - new Vector2(0.6f, 0.6f), ball * 0.78f, _paint);
                DrawCircle(p - new Vector2(1.2f, 1.2f), ball * 0.3f, shine);
            }
        }

        DrawArc(centre, radius, 0f, Mathf.Tau, 40, Line, 1.6f, true);
        // The lid's hinge across the top.
        DrawLine(centre + new Vector2(-radius * 0.5f, -radius * 0.86f), centre + new Vector2(radius * 0.5f, -radius * 0.86f), Line, 2f, true);
    }

    /// <summary>A pod: a rounded tube with a cap, filled from the bottom.</summary>
    private void Pod(Rect2 r, float left)
    {
        var body = new Rect2(r.Position + new Vector2(0f, 3f), r.Size - new Vector2(0f, 3f));
        DrawRect(body, Empty);
        if (left > 0f)
        {
            float h = body.Size.Y * left;
            DrawRect(new Rect2(body.Position.X, body.End.Y - h, body.Size.X, h), _paint);
        }

        DrawRect(body, Line, false, 1.4f);
        DrawRect(new Rect2(r.Position.X + 1.5f, r.Position.Y, r.Size.X - 3f, 3.5f), Line);
    }

    /// <summary>An air bottle lying down: its body, the regulator on its end.</summary>
    private void Bottle(Vector2 at, Color state)
    {
        DrawRect(new Rect2(at.X, at.Y - 5f, 20f, 10f), state.Darkened(0.35f));
        DrawRect(new Rect2(at.X, at.Y - 5f, 20f, 10f), Line, false, 1.4f);
        DrawRect(new Rect2(at.X + 20f, at.Y - 3f, 6f, 6f), Line);
    }

    /// <summary>A bar filled to <paramref name="value"/>, with ticks at the given fractions.</summary>
    private void Bar(Rect2 r, float value, Color color, float[] ticks)
    {
        DrawRect(r, Empty);
        DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * Math.Clamp(value, 0f, 1f), r.Size.Y)), color);
        foreach (float t in ticks)
        {
            float x = r.Position.X + r.Size.X * Math.Clamp(t, 0f, 1f);
            DrawLine(new Vector2(x, r.Position.Y - 3f), new Vector2(x, r.End.Y + 3f), Line, 1.5f);
        }

        DrawRect(r, Line, false, 1.2f);
    }

    private void Text(Vector2 at, string text, int size, Color color)
    {
        DrawStringOutline(_font, at, text, HorizontalAlignment.Left, -1, size, 4, new Color(0f, 0f, 0f, 0.7f));
        DrawString(_font, at, text, HorizontalAlignment.Left, -1, size, color);
    }
}
