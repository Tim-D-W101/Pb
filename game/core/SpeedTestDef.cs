#nullable enable
using System;
using System.Collections.Generic;
using Pb.Sim.Data;

namespace Pb.Game.Core;

/// <summary>
/// The speed test's numbers (speedtest.jsonc): where it's run, the fight's marks and the fly-round's way, how long each
/// lasts, and what counts as smooth. Plain C#, so <c>dotnet test</c> checks the data and that the way is clear.
/// </summary>
public sealed class SpeedTestDef : IValidatable
{
    public const string File = "speedtest.jsonc";

    public string Level { get; set; } = "";

    public string Mode { get; set; } = "";

    public int Size { get; set; }

    public string Tier { get; set; } = "";

    /// <summary>The first seconds aren't counted, nor the first after the view changes.</summary>
    public float Settle_s { get; set; }

    public float Cut_s { get; set; }

    public SpeedFightDef Fight { get; set; } = new();

    public SpeedFlyDef Fly { get; set; } = new();

    /// <summary>Frames a second that are smooth on a computer.</summary>
    public float Smooth_fps { get; set; }

    /// <summary>What a phone with no frame cap is held to (one with a cap, to the cap).</summary>
    public float PhoneBest_fps { get; set; }

    /// <summary>The slowest 1% of frames may come at this share of the smooth rate.</summary>
    public float SlowestShare { get; set; }

    /// <summary>An average this many times the smooth rate leaves nothing for lighter graphics to cure.</summary>
    public float Plenty { get; set; }

    /// <summary>A spike: this many times the usual frame's length, and at least <see cref="Spike_ms"/>.</summary>
    public float SpikeTimes { get; set; }

    public float Spike_ms { get; set; }

    /// <summary>Within this share of the screen's refresh rate, the screen held it there.</summary>
    public float HeldWithin { get; set; }

    /// <summary>What a preset takes of the one below it (2: frames twice as long), by its name.</summary>
    public Dictionary<string, float> PresetCost { get; set; } = new();

    public float PresetCostOtherwise { get; set; }

    /// <summary>The whole test's length (s): what the menu says it takes, and what the count on the screen runs down.</summary>
    public float Length_s => Settle_s + Fight.Length_s + Cut_s + Fly.Length_s;

    public float CostOf(string preset) => PresetCost.TryGetValue(preset, out float cost) ? cost : PresetCostOtherwise;

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Level), Level);
        v.NotEmpty(nameof(Mode), Mode);
        v.NotEmpty(nameof(Tier), Tier);
        v.InRange(nameof(Size), Size, 1, 20);
        v.InRange(nameof(Settle_s), Settle_s, 0, 30);
        v.InRange(nameof(Cut_s), Cut_s, 0, 10);
        Fight.Validate(v.Scope(nameof(Fight)));
        Fly.Validate(v.Scope(nameof(Fly)));
        v.InRange(nameof(Smooth_fps), Smooth_fps, 10, 500);
        v.InRange(nameof(PhoneBest_fps), PhoneBest_fps, 10, 500);
        v.InRange(nameof(SlowestShare), SlowestShare, 0.05, 1);
        v.InRange(nameof(Plenty), Plenty, 1, 10);
        v.InRange(nameof(SpikeTimes), SpikeTimes, 1.1, 20);
        v.InRange(nameof(Spike_ms), Spike_ms, 1, 1000);
        v.InRange(nameof(HeldWithin), HeldWithin, 0, 0.5);
        v.InRange(nameof(PresetCostOtherwise), PresetCostOtherwise, 1, 20);
        foreach ((string name, float cost) in PresetCost)
        {
            v.InRange($"{nameof(PresetCost)}.{name}", cost, 1, 20);
        }
    }
}

/// <summary>The speed test's fight: where everyone stands, how they sway, and how they fire.</summary>
public sealed class SpeedFightDef : IValidatable
{
    public float Length_s { get; set; }

    public float[] You_m { get; set; } = Array.Empty<float>();

    public float[][] Mates_m { get; set; } = Array.Empty<float[]>();

    public float[][] Opponents_m { get; set; } = Array.Empty<float[]>();

    public float Sway_m { get; set; }

    public float Sway_s { get; set; }

    public float Pulls_hz { get; set; }

    public float Burst_s { get; set; }

    public float Rest_s { get; set; }

    /// <summary>How high the balls pass the other side (m above the ground there).</summary>
    public float Aim_m { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Length_s), Length_s, 1, 300);
        v.InRange(nameof(Sway_m), Sway_m, 0, 5);
        v.InRange(nameof(Sway_s), Sway_s, 0.5, 30);
        v.InRange(nameof(Pulls_hz), Pulls_hz, 0.5, 30);
        v.InRange(nameof(Burst_s), Burst_s, 0.1, 30);
        v.InRange(nameof(Rest_s), Rest_s, 0, 30);
        v.InRange(nameof(Aim_m), Aim_m, 0, 10);
        Mark(v, nameof(You_m), You_m);
        for (int i = 0; i < Mates_m.Length; i++)
        {
            Mark(v, $"{nameof(Mates_m)}[{i}]", Mates_m[i]);
        }

        if (Opponents_m.Length < 2)
        {
            v.Error(nameof(Opponents_m), "needs two at least: everyone fires at the gaps between them");
        }

        for (int i = 0; i < Opponents_m.Length; i++)
        {
            Mark(v, $"{nameof(Opponents_m)}[{i}]", Opponents_m[i]);
        }
    }

    private static void Mark(Validator v, string name, float[] at)
    {
        if (at.Length != 2)
        {
            v.Error(name, "must be [x, z] (m)");
        }
    }
}

/// <summary>The speed test's fly-round: the points it passes and where it looks.</summary>
public sealed class SpeedFlyDef : IValidatable
{
    public float Length_s { get; set; }

    /// <summary>[x, metres above the ground, z] each.</summary>
    public float[][] Path_m { get; set; } = Array.Empty<float[]>();

    public float LookAhead_m { get; set; }

    public float LookDown_deg { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(Length_s), Length_s, 1, 300);
        v.InRange(nameof(LookAhead_m), LookAhead_m, 0.5, 100);
        v.InRange(nameof(LookDown_deg), LookDown_deg, -45, 60);
        if (Path_m.Length < 2)
        {
            v.Error(nameof(Path_m), "needs at least two points");
        }

        for (int i = 0; i < Path_m.Length; i++)
        {
            if (Path_m[i].Length != 3)
            {
                v.Error($"{nameof(Path_m)}[{i}]", "must be [x, metres above the ground, z]");
            }
        }
    }
}
