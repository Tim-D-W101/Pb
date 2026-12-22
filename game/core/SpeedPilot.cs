#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;
using Pb.Sim;
using Pb.Sim.AI;
using Pb.Sim.Core;
using Pb.Sim.Data;
using Pb.Sim.Players;

namespace Pb.Game.Core;

/// <summary>
/// Someone's part in the speed test's fight: they keep to their mark, stepping from side to side of it, and fire in
/// bursts at the gap across from them, so paint flies past people and nobody's hit. It goes by the sim's ticks alone, so
/// it plays out the same on every machine. A bot thinks all the while, as it would in a round (that's part of what a
/// round costs), and has its own way again once the fight's over.
/// </summary>
public sealed class SpeedPilot : ICommandSource
{
    private readonly SimConfig _config;
    private readonly SpeedFightDef _fight;
    private readonly ICommandSource? _own;
    private readonly Vector3 _mark;
    private readonly Vector3 _aim;
    private readonly int _who;
    private int _firstTick = -1;

    /// <param name="own">The bot's own pilot; null for you, who stand still once it's over.</param>
    /// <param name="mark">Where they stand.</param>
    /// <param name="aim">The gap they fire at.</param>
    /// <param name="who">Which of them this is: nobody's in step with the next.</param>
    public SpeedPilot(SimConfig config, SpeedFightDef fight, ICommandSource? own, Vector3 mark, Vector3 aim, int who)
    {
        _config = config;
        _fight = fight;
        _own = own;
        _mark = mark;
        _aim = aim;
        _who = who;
    }

    /// <summary>Whether the fight's still on.</summary>
    public bool Fighting { get; set; } = true;

    public InputCommand Next(int tick, PlayerState state)
    {
        InputCommand own = _own?.Next(tick, state) ?? new InputCommand { Tick = tick, Yaw = state.Yaw, Pitch = state.Pitch };
        if (!Fighting || !state.Alive)
        {
            return own;
        }

        if (_firstTick < 0)
        {
            _firstTick = tick;
        }

        float t = (tick - _firstTick) * _config.Dt + _who * 0.61f;
        (float yaw, float pitch) = BotAim.Solve(_config, state.EyePosition, _aim, Vector3.Zero);

        // Along the line they face, to the mark; across it, to the mark and the sway.
        var ahead = new Vector3(-MathF.Sin(yaw), 0f, -MathF.Cos(yaw));
        var right = new Vector3(-ahead.Z, 0f, ahead.X);
        Vector3 off = _mark - state.Position;
        float across = Vector3.Dot(off, right) + _fight.Sway_m * MathF.Sin(t * MathF.Tau / _fight.Sway_s);
        var move = new Vector2(across, Vector3.Dot(off, ahead)) * 2.5f;
        if (move.LengthSquared() > 1f)
        {
            move = Vector2.Normalize(move);
        }

        float burst = t % (_fight.Burst_s + _fight.Rest_s);
        bool pull = burst < _fight.Burst_s && burst * _fight.Pulls_hz % 1f < 0.5f;
        return new InputCommand { Tick = tick, Move = move, Yaw = yaw, Pitch = pitch, Buttons = pull ? InputButtons.Fire : InputButtons.None };
    }

    /// <summary>
    /// The gap in a side's line nearest across from <paramref name="x"/>: halfway between two neighbours of
    /// <paramref name="line"/> ([x, z] each).
    /// </summary>
    public static Vector2 GapFor(float x, IReadOnlyList<float[]> line)
    {
        var order = new List<float[]>(line);
        order.Sort((a, b) => a[0].CompareTo(b[0]));
        Vector2 best = default;
        float nearest = float.MaxValue;
        for (int i = 0; i + 1 < order.Count; i++)
        {
            var gap = new Vector2((order[i][0] + order[i + 1][0]) * 0.5f, (order[i][1] + order[i + 1][1]) * 0.5f);
            if (MathF.Abs(gap.X - x) < nearest)
            {
                nearest = MathF.Abs(gap.X - x);
                best = gap;
            }
        }

        return best;
    }
}
