using Godot;
using Pb.Game.World;

namespace Pb.Game.Core;

/// <summary>
/// The automatic render scale at work (Phase 7): times each drawn frame by the clock (not by the frame's own delta, which
/// a fixed frame rate or a film makes up), asks <see cref="RenderScaleGovernor"/> what to draw the 3D view at, and sets
/// it. It rests while the game is paused, and for the data's first seconds in a place.
/// </summary>
public partial class AutoRenderScale : Node
{
    private RenderScaleGovernor _governor = null!;
    private GraphicsDef _graphics = null!;
    private ulong _last;
    private float _settling;

    /// <summary>The frames' real length, smoothed (s): what the lines it prints quote (the governor's own average counts a stall as a few frames).</summary>
    private float _taking;

    /// <summary>The share of the screen's resolution the 3D view is drawn at now.</summary>
    public float Scale => _governor.Scale;

    /// <summary>How many times it has changed the scale (for the checks).</summary>
    public int Changes { get; private set; }

    public void Start(GraphicsDef graphics, float most)
    {
        _graphics = graphics;
        _governor = new RenderScaleGovernor(graphics.AutoScale.Rules, most);
        _settling = graphics.AutoScale.Settle_s;
        GD.Print($"RENDER: automatic render scale on, from {most * 100f:0} % down to {Mathf.Min(graphics.AutoScale.Least, most) * 100f:0} %");
    }

    /// <summary>The player's own scale has changed (Settings): from there again.</summary>
    public void Reset(float most)
    {
        _governor.Reset(most);
        _last = 0;
    }

    public override void _ExitTree() =>
        GD.Print($"RENDER: automatic render scale ended at {_governor.Scale * 100f:0} % after {Changes} change{(Changes == 1 ? "" : "s")}, frames taking about {_taking * 1000f:0} ms");

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float seconds = _last == 0 ? 0f : (now - _last) / 1e6f;
        _last = now;
        if (_settling > 0f)
        {
            _settling -= seconds;
            return;
        }

        // A frame should take the frame cap's time; with no cap, the screen's (60 a second where it won't say).
        float refresh = DisplayServer.ScreenGetRefreshRate();
        float target = 1f / (Engine.MaxFps > 0 ? Engine.MaxFps : refresh > 1f ? refresh : 60f);
        float was = _governor.Scale;
        _taking = _taking <= 0f ? seconds : Mathf.Lerp(_taking, seconds, 0.1f);
        if (_governor.Frame(seconds, target))
        {
            Changes++;
            Atmosphere.ApplyRenderScale(GetViewport(), _governor.Scale, _graphics);
            GD.Print($"RENDER: the 3D view at {_governor.Scale * 100f:0} % now (it was {was * 100f:0} %): frames were taking about " +
                     $"{_taking * 1000f:0} ms where {target * 1000f:0} ms is wanted");
            _taking = 0f;
        }
    }
}
