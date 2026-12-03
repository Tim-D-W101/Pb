using System.Diagnostics;
using System.Text;
using Godot;

namespace Pb.Game.Core;

/// <summary>
/// How long each part of loading a level took (M5.8), printed as one line once the round is ready, so a slow load can be
/// told apart: the data, the bots' grid, the world's meshes, the dressing, the characters.
/// </summary>
public sealed class LoadClock
{
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    private readonly StringBuilder _parts = new();
    private double _last;

    // The frames drawn between the parts (Phase 7, the loading bar): when the wait under way began (-1: none is), how
    // long they've taken in all, and how many.
    private double _waitFrom = -1;
    private double _waited;
    private int _waits;

    /// <summary>The part since the last one ended was <paramref name="what"/>.</summary>
    public void Lap(string what)
    {
        double now = _watch.Elapsed.TotalMilliseconds;
        _parts.Append(_parts.Length > 0 ? ", " : "").Append(what).Append(' ').Append((now - _last).ToString("0")).Append(" ms");
        _last = now;
    }

    /// <summary>A frame is about to be drawn between two parts: the wait for it is no part's time.</summary>
    public void Wait()
    {
        if (_waitFrom < 0)
        {
            _waitFrom = _watch.Elapsed.TotalMilliseconds;
        }
    }

    /// <summary>The frame has been drawn: the next part's time starts now.</summary>
    public void Resume()
    {
        if (_waitFrom < 0)
        {
            return;
        }

        double waited = _watch.Elapsed.TotalMilliseconds - _waitFrom;
        _last += waited;
        _waited += waited;
        _waits++;
        _waitFrom = -1;
    }

    /// <summary>Every part so far, with how long it took.</summary>
    public string Parts => _parts.ToString();

    /// <summary>The line: every part, the whole (the building alone, then the frames drawn between its parts), and how long since the engine started.</summary>
    public string Line => $"Load: {_parts}; {_watch.Elapsed.TotalMilliseconds - _waited:0} ms in all" +
                          (_waits > 0 ? $" and {_waited:0} ms for the {_waits} frames drawn between its parts" : "") +
                          $", ready {Time.GetTicksMsec() / 1000.0:0.0} s after the start";
}
