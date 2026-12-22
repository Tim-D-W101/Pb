using System;
using Godot;
using Pb.Sim;
using Pb.Sim.Players;

namespace Pb.Game.Core;

/// <summary>
/// <c>-- --hands-demo</c>: your own marker, hands and sleeves in first person, for checking them by eye (or with
/// <c>--write-movie</c>): standing, turning, running, a jump and its landing, a burst, a refill from a pod, and the same marker
/// on the left shoulder. From where the round starts you; each step is printed as it starts, and it quits after the last.
/// </summary>
public sealed class HandsDemo : ICommandSource
{
    private static readonly (string Name, float Seconds)[] Steps =
    {
        ("stand", 0.6f), ("turn left", 0.5f), ("turn back", 0.5f), ("run", 1.4f), ("jump", 1.0f), ("stop", 0.5f), ("fire", 0.8f), ("refill", 0.2f),
        ("wait for the refill", 8f), ("left shoulder", 1.0f), ("right shoulder", 0.8f),
    };

    private readonly Node _host;
    private readonly SimWorld _sim;
    private readonly Action? _then;
    private int _start = -1;
    private int _step = -1;
    private int _since;
    private bool _done;
    private float _yaw;
    private float _facing;

    /// <param name="then">What comes after the last step, instead of quitting.</param>
    public HandsDemo(Node host, SimWorld sim, Action? then = null)
    {
        _host = host;
        _sim = sim;
        _then = then;
    }

    public InputCommand Next(int tick, PlayerState state)
    {
        if (_start < 0)
        {
            (_start, _facing, _yaw) = (tick, state.Yaw, state.Yaw);
        }

        float dt = _sim.Config.Dt, into = (tick - _since) * dt;
        bool refilled = _step >= 0 && Steps[_step].Name.StartsWith("wait", StringComparison.Ordinal) && !state.Marker.Refill.Active;
        if (!_done && (_step < 0 || into >= Steps[_step].Seconds || refilled))
        {
            (_step, _since, into) = (_step + 1, tick, 0f);
            if (_step >= Steps.Length)
            {
                GD.Print("HANDS DEMO done");
                _done = true;
                _step = 0;
                if (_then is not null)
                {
                    _then();
                }
                else
                {
                    _host.GetTree().QuitCleanly();
                }
            }
            else
            {
                GD.Print($"HANDS DEMO {(tick - _start) * dt:0.00} s: {Steps[_step].Name}");
            }
        }

        string now = Steps[_step].Name;
        float want = _facing + (now == "turn left" ? Mathf.DegToRad(70f) : 0f);
        _yaw += Mathf.Clamp(want - _yaw, -Mathf.DegToRad(200f) * dt, Mathf.DegToRad(200f) * dt);
        InputButtons buttons = now switch
        {
            "jump" when into < 0.1f => InputButtons.Jump,
            // The trigger pulled ten times a second.
            "fire" when into % 0.1f < 0.05f => InputButtons.Fire,
            "refill" => InputButtons.Refill,
            "left shoulder" or "right shoulder" when into < 0.05f => InputButtons.SwapShoulder,
            _ => InputButtons.None,
        };
        return new InputCommand
        {
            Tick = tick, Yaw = _yaw, Pitch = -0.04f, Buttons = buttons, Move = new System.Numerics.Vector2(0f, now is "run" or "jump" ? 1f : 0f),
        };
    }
}
