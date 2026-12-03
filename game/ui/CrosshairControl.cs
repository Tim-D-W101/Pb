using Godot;

namespace Pb.Game.Ui;

/// <summary>
/// Minimal toggleable crosshair, outlined, in one of the settings' styles: four ticks and a centre dot ("cross-dot"),
/// the ticks alone ("cross"), the dot alone ("dot"), or a ring round the dot ("circle").
/// </summary>
public partial class CrosshairControl : Control
{
    private float _size = 6f;
    private float _gap = 3f;
    private float _thickness = 2f;
    private Color _color = Colors.White;
    private string _style = "cross-dot";

    public void Configure(float size, float gap, float thickness, Color color, string style = "cross-dot")
    {
        _size = size;
        _gap = gap;
        _thickness = thickness;
        _color = color;
        _style = style;
        QueueRedraw();
    }

    private float _markerLeft;
    private float _markerTime = 0.35f;
    private Color _markerColor = Colors.White;

    /// <summary>Flashes the hit marker: four ticks round the crosshair that fade out.</summary>
    public void Flash(float seconds, Color color)
    {
        _markerTime = seconds;
        _markerLeft = seconds;
        _markerColor = color;
        QueueRedraw();
    }

    private Vector2? _shot;
    private Color _shotColor = new(1f, 0.35f, 0.3f);

    /// <summary>
    /// The third-person view's mark (Phase 7): where the ball will break when that isn't under the crosshair (cover in the
    /// muzzle's way), at <paramref name="at"/> in this control's own pixels; null takes it away.
    /// </summary>
    public void MarkShot(Vector2? at, Color color)
    {
        if (at == _shot && color == _shotColor)
        {
            return;
        }

        _shot = at;
        _shotColor = color;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_markerLeft > 0f)
        {
            _markerLeft -= (float)delta;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Vector2 c = Size * 0.5f;
        if (_shot is { } at)
        {
            // A small crossed ring where the paint will land: the cover that's in the marker's way.
            float r = _size + 2f, k = r * 0.55f;
            foreach ((Color col, float w) in new[] { (new Color(0, 0, 0, 0.8f), _thickness + 2f), (_shotColor, _thickness) })
            {
                DrawArc(at, r, 0f, Mathf.Tau, 32, col, w, true);
                DrawLine(at + new Vector2(-k, -k), at + new Vector2(k, k), col, w, true);
                DrawLine(at + new Vector2(-k, k), at + new Vector2(k, -k), col, w, true);
            }
        }

        if (_markerLeft > 0f)
        {
            var colour = _markerColor with { A = Mathf.Clamp(_markerLeft / _markerTime, 0f, 1f) };
            float inner = _gap + _size + 3f;
            float outer = inner + 9f;
            foreach (Vector2 d in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                Vector2 unit = d.Normalized();
                DrawLine(c + unit * inner, c + unit * outer, new Color(0, 0, 0, colour.A * 0.8f), _thickness + 2f);
                DrawLine(c + unit * inner, c + unit * outer, colour, _thickness);
            }
        }

        var outline = new Color(0, 0, 0, 0.8f);
        bool ticks = _style is "cross-dot" or "cross", dot = _style is "cross-dot" or "dot" or "circle";
        foreach ((Color col, float extra) in new[] { (outline, 2f), (_color, 0f) })
        {
            float w = _thickness + extra;
            if (ticks)
            {
                DrawLine(c + new Vector2(_gap, 0), c + new Vector2(_gap + _size, 0), col, w);
                DrawLine(c - new Vector2(_gap, 0), c - new Vector2(_gap + _size, 0), col, w);
                DrawLine(c + new Vector2(0, _gap), c + new Vector2(0, _gap + _size), col, w);
                DrawLine(c - new Vector2(0, _gap), c - new Vector2(0, _gap + _size), col, w);
            }

            if (_style == "circle")
            {
                DrawArc(c, _gap + _size * 0.6f, 0f, Mathf.Tau, 48, col, w, true);
            }

            if (dot)
            {
                DrawCircle(c, (w + 0.5f) * 0.5f * (_style == "dot" ? 1.6f : 1f), col);
            }
        }
    }
}
