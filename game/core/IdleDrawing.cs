using Godot;
using Pb.Game.Ui;

namespace Pb.Game.Core;

/// <summary>
/// A still screen isn't drawn again on a phone (Phase 7). The engine draws every frame whether or not anything on the
/// screen has changed: a menu nobody is touching was drawn sixty times a second (thirty at a phone's frame cap), the
/// whole screen each time, for as long as it stood there, and so was a paused round. On a phone that's battery and
/// heat spent on nothing, in just the places a phone gets left: the menu, the lobby, a round paused because a call
/// came in. With this on, the engine draws a frame only when something on the screen has changed (its "low processor
/// usage" mode): a tap, a scroll, a list filling in. A round turns it off: there every frame differs, and the mode
/// costs a few milliseconds' sleep between frames that a round can't spare.
/// <para>
/// A computer never has it on: its menus have the place behind them, drifting, and its fans aren't a pocket.
/// </para>
/// </summary>
public static class IdleDrawing
{
    /// <summary>
    /// Whether a still screen is left undrawn: asked for by a menu, the lobby, a paused round (true) or by a round that's
    /// running (false). Only a phone (or a computer told to act as one) takes it up.
    /// </summary>
    public static bool Idle
    {
        get => OS.LowProcessorUsageMode;
        set => OS.LowProcessorUsageMode = value && TouchUi.Phone;
    }
}
