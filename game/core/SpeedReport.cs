#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Pb.Game.Core;

/// <summary>What the speed test measured: each counted frame's real length, in numbers a person can use.</summary>
public sealed record SpeedNumbers
{
    public required int Frames { get; init; }

    /// <summary>Frames a second over the whole of it.</summary>
    public required float Average_fps { get; init; }

    /// <summary>The slowest 1% of the frames, as frames a second: what it falls to when it's busiest.</summary>
    public required float Slowest_fps { get; init; }

    /// <summary>The usual frame (the median) and the longest one (ms).</summary>
    public required float Usual_ms { get; init; }

    public required float Longest_ms { get; init; }

    /// <summary>What nine frames in ten took at least (ms): it never came near a screen's rate if this is well under it.</summary>
    public required float Quick_ms { get; init; }

    /// <summary>Frames long enough to be seen as a jerk.</summary>
    public required int Spikes { get; init; }

    /// <summary>The fight's and the fly-round's own averages (frames a second).</summary>
    public required float Fight_fps { get; init; }

    public required float Fly_fps { get; init; }

    /// <param name="fight">The fight's frames (s each).</param>
    /// <param name="fly">The fly-round's.</param>
    public static SpeedNumbers Of(IReadOnlyList<float> fight, IReadOnlyList<float> fly, float spikeTimes, float spike_ms)
    {
        float[] all = fight.Concat(fly).OrderBy(f => f).ToArray();
        if (all.Length == 0)
        {
            return new SpeedNumbers { Frames = 0, Average_fps = 0f, Slowest_fps = 0f, Usual_ms = 0f, Longest_ms = 0f, Quick_ms = 0f, Spikes = 0, Fight_fps = 0f, Fly_fps = 0f };
        }

        static float Rate(IEnumerable<float> frames)
        {
            double seconds = 0;
            int count = 0;
            foreach (float f in frames)
            {
                seconds += f;
                count++;
            }

            return seconds > 0 ? (float)(count / seconds) : 0f;
        }

        float usual = all[all.Length / 2];
        float spike = Math.Max(usual * spikeTimes, spike_ms / 1000f);
        return new SpeedNumbers
        {
            Frames = all.Length,
            Average_fps = Rate(all),
            Slowest_fps = Rate(all.Skip(all.Length - Math.Max(1, (all.Length + 99) / 100))),
            Usual_ms = usual * 1000f,
            Longest_ms = all[^1] * 1000f,
            Quick_ms = all[all.Length / 10] * 1000f,
            Spikes = all.Count(f => f >= spike),
            Fight_fps = Rate(fight),
            Fly_fps = Rate(fly),
        };
    }
}

/// <summary>What the test ran on and how it was drawn: only what bears on the speed, and nothing that says whose it is.</summary>
public sealed record SpeedFacts
{
    public required bool Phone { get; init; }

    /// <summary>The graphics card, as its driver names it, and the renderer.</summary>
    public required string Card { get; init; }

    public required string Renderer { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    /// <summary>The screen's refresh rate (Hz), or 0 if it won't say.</summary>
    public required float Refresh_hz { get; init; }

    public required string Preset { get; init; }

    /// <summary>Whether parts of the preset have been changed in Settings.</summary>
    public required bool OwnParts { get; init; }

    public required float RenderScale { get; init; }

    public required bool AutoScale { get; init; }

    /// <summary>The frame cap in Settings (0: none), lifted for the test.</summary>
    public required int FrameCap { get; init; }

    public required string Processor { get; init; }

    public required string System { get; init; }

    /// <summary>The build's line (its version and date).</summary>
    public required string Build { get; init; }
}

/// <summary>What the test suggests changing: one setting, to one value.</summary>
public sealed record SpeedChange(SpeedSetting Setting, string Value, string Words);

public enum SpeedSetting
{
    /// <summary>The graphics preset, by name.</summary>
    Preset,

    /// <summary>The render scale (a share, invariant culture).</summary>
    RenderScale,

    /// <summary>The frame cap (frames a second).</summary>
    FrameCap,

    /// <summary>The automatic render scale, on.</summary>
    AutoScale,
}

/// <summary>
/// The speed test's result in plain words: what the numbers mean, whether it's smooth, and one thing to change if
/// something would suit better. Plain C#, so <c>dotnet test</c> checks what it tells people.
/// </summary>
public sealed class SpeedReport
{
    /// <summary>What can be chosen in Settings, in order: the presets lightest first, the render scales.</summary>
    public readonly record struct Choices(IReadOnlyList<string> Presets, IReadOnlyList<float> RenderScales, IReadOnlyList<int> FrameCaps);

    public SpeedReport(SpeedNumbers numbers, SpeedFacts facts, SpeedTestDef def, Choices choices)
    {
        Numbers = numbers;
        Facts = facts;
        Target_fps = !facts.Phone ? def.Smooth_fps : facts.FrameCap > 0 ? facts.FrameCap : def.PhoneBest_fps;
        // How many times over it's smooth: 1 is just smooth, 2 has as much again to spare. The average and the slowest
        // frames both have to be, so the lesser counts.
        Room = Math.Min(numbers.Average_fps / Target_fps, numbers.Slowest_fps / (Target_fps * def.SlowestShare));
        // Held by the screen: hardly a frame came quicker than the screen shows them, and most came just as quick.
        float refresh_ms = facts.Refresh_hz > 1f ? 1000f / facts.Refresh_hz : 0f;
        Held = refresh_ms > 0f && numbers.Quick_ms >= refresh_ms * (1f - def.HeldWithin) && numbers.Usual_ms <= refresh_ms * (1f + def.HeldWithin);
        (Verdict, Detail, Change) = facts.Phone ? ForPhone(def, choices) : ForComputer(def, choices);
    }

    public SpeedNumbers Numbers { get; }

    public SpeedFacts Facts { get; }

    /// <summary>The frames a second it was judged against.</summary>
    public float Target_fps { get; }

    public float Room { get; }

    /// <summary>Whether the screen's refresh rate held it (it couldn't draw faster than the screen shows).</summary>
    public bool Held { get; }

    /// <summary>One line: "Your PC can play on High".</summary>
    public string Verdict { get; } = "";

    /// <summary>Why, in a sentence or two.</summary>
    public string Detail { get; } = "";

    /// <summary>What to change, if anything would suit better.</summary>
    public SpeedChange? Change { get; }

    private (string, string, SpeedChange?) ForComputer(SpeedTestDef def, Choices choices)
    {
        string now = Name(Facts.Preset);
        string measured = $"On {now} it drew {Numbers.Average_fps:0} frames a second on average and {Numbers.Slowest_fps:0} at its slowest; {Target_fps:0} is smooth.";
        int at = IndexOf(choices.Presets, Facts.Preset);
        if (Room >= 1f)
        {
            // Room to spare goes to a sharp picture first: a view drawn small and scaled up is the most seen.
            float full = Facts.RenderScale > 0f && Facts.RenderScale < 0.999f ? 1f / (Facts.RenderScale * Facts.RenderScale) : 1f;
            if (full > 1f && Room >= full)
            {
                return ("Your PC can draw a sharper picture", $"{measured} There's room to draw the 3D view at the screen's full resolution.",
                    new SpeedChange(SpeedSetting.RenderScale, "1", "Use 100% render scale"));
            }

            // The phone's preset is lighter than any of a computer's: not one of the steps down, but a step up from it is.
            int up = at;
            float left = Room;
            while (full <= 1f && at >= 0 && up + 1 < choices.Presets.Count && left >= def.CostOf(choices.Presets[up + 1]))
            {
                up++;
                left /= def.CostOf(choices.Presets[up]);
            }

            if (up > at)
            {
                string better = choices.Presets[up];
                return ($"Your PC can play on {Name(better)}", $"{measured} There's room for {Name(better)}. Run the test again on it to be sure.",
                    new SpeedChange(SpeedSetting.Preset, better, $"Use {Name(better)}"));
            }

            return ($"{now} suits your PC", Held ? $"{measured} The screen shows no more than {Facts.Refresh_hz:0}, so it may have more to give." : measured, null);
        }

        if (Numbers.Average_fps >= Target_fps * def.Plenty)
        {
            return ($"{now} suits your PC, with a jerk here and there", $"{measured} Lighter graphics wouldn't cure that; closing other programs may.", null);
        }

        int down = at;
        float room = Room;
        int lightest = choices.Presets.Count > 1 ? Math.Max(0, IndexOf(choices.Presets, "low")) : 0;
        while (at >= 0 && down > lightest && room < 1f)
        {
            room *= def.CostOf(choices.Presets[down]);
            down--;
        }

        if (down < at)
        {
            string lighter = choices.Presets[down];
            return ($"{Name(lighter)} would suit your PC better", $"{measured} {Name(lighter)} is lighter to draw.",
                new SpeedChange(SpeedSetting.Preset, lighter, $"Use {Name(lighter)}"));
        }

        if (Smaller(choices.RenderScales) is { } scale)
        {
            return ($"{now} is heavy for your PC", $"{measured} Drawing the 3D view at {scale * 100f:0}% of the screen's resolution would help.",
                new SpeedChange(SpeedSetting.RenderScale, scale.ToString("0.###", CultureInfo.InvariantCulture), $"Use {scale * 100f:0}% render scale"));
        }

        return ("This is the lightest the game goes", $"{measured} Closing other programs may help.", null);
    }

    private (string, string, SpeedChange?) ForPhone(SpeedTestDef def, Choices choices)
    {
        string measured = $"It drew {Numbers.Average_fps:0} frames a second on average and {Numbers.Slowest_fps:0} at its slowest; " +
                          $"{(Facts.FrameCap > 0 ? $"you play at {Target_fps:0}" : $"{Target_fps:0} is smooth")}.";
        if (Room >= 1f)
        {
            // Twice the frame rate, if it held that here with a tenth to spare, or as fast as its screen can show it.
            int best = (int)def.PhoneBest_fps;
            bool can = (Numbers.Average_fps >= best * 1.1f || (Held && Numbers.Average_fps >= best * 0.96f)) && Numbers.Slowest_fps >= best * def.SlowestShare;
            if (Facts.FrameCap > 0 && Facts.FrameCap < best && can && choices.FrameCaps.Contains(best))
            {
                return ($"Your phone can play at {best} frames a second", $"{measured} {best} looks smoother, and uses more of the battery.",
                    new SpeedChange(SpeedSetting.FrameCap, best.ToString(CultureInfo.InvariantCulture), $"Play at {best}"));
            }

            return ("The game suits your phone", measured, null);
        }

        if (Numbers.Average_fps >= Target_fps * def.Plenty)
        {
            return ("The game suits your phone, with a jerk here and there", $"{measured} Closing other apps, or letting the phone cool, may help.", null);
        }

        if (choices.Presets.Count > 0 && Facts.Preset != choices.Presets[0])
        {
            string lightest = choices.Presets[0];
            return ($"{Name(lightest)} graphics would suit your phone better", $"{measured} {Name(lightest)} is made for phones.",
                new SpeedChange(SpeedSetting.Preset, lightest, $"Use {Name(lightest)}"));
        }

        if (!Facts.AutoScale)
        {
            return ("Your phone needs a little help here", $"{measured} The game can draw the 3D view a little smaller whenever frames drop.",
                new SpeedChange(SpeedSetting.AutoScale, "on", "Lower it when frames drop"));
        }

        if (Smaller(choices.RenderScales) is { } scale)
        {
            return ("Your phone works hard here", $"{measured} Drawing the 3D view at {scale * 100f:0}% of the screen's resolution would help.",
                new SpeedChange(SpeedSetting.RenderScale, scale.ToString("0.###", CultureInfo.InvariantCulture), $"Use {scale * 100f:0}% render scale"));
        }

        return ("This is the lightest the game goes", $"{measured} Closing other apps, or letting the phone cool, may help.", null);
    }

    /// <summary>The biggest render scale that would be smooth, else the smallest there is; null if it's there already.</summary>
    private float? Smaller(IReadOnlyList<float> scales)
    {
        float[] smaller = scales.Where(s => s < Facts.RenderScale - 0.001f).OrderByDescending(s => s).ToArray();
        if (smaller.Length == 0)
        {
            return null;
        }

        // Not everything a frame costs goes with the picture's size: the length is taken to go with the scale, not its square.
        float[] enough = smaller.Where(s => Room * Facts.RenderScale / s >= 1f).ToArray();
        return enough.Length > 0 ? enough[0] : smaller[^1];
    }

    private static int IndexOf(IReadOnlyList<string> list, string what)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == what)
            {
                return i;
            }
        }

        return -1;
    }

    private static string Name(string preset) => preset.Length == 0 ? preset : char.ToUpperInvariant(preset[0]) + preset[1..];

    /// <summary>The result's figures, for the card: a name and a value each.</summary>
    public IReadOnlyList<(string Name, string Value)> Rows()
    {
        SpeedNumbers n = Numbers;
        return new (string, string)[]
        {
            ("Average", $"{n.Average_fps:0} frames a second"),
            ("Slowest 1%", $"{n.Slowest_fps:0} frames a second"),
            ("Jerks", n.Spikes == 0 ? "none" : $"{n.Spikes}, the longest {n.Longest_ms:0} ms"),
            ("Graphics card", Facts.Card),
            ("Renderer", Facts.Renderer),
            ("Resolution", $"{Facts.Width} × {Facts.Height}"),
            ("Graphics", Name(Facts.Preset) + (Facts.OwnParts ? ", with your changes" : "")),
            ("Render scale", $"{Facts.RenderScale * 100f:0}%" + (Facts.AutoScale ? ", lowered when frames drop" : "")),
            ("Game", Facts.Build),
        };
    }

    /// <summary>The whole result as text, for the Copy button and the log.</summary>
    public string Text()
    {
        SpeedNumbers n = Numbers;
        var lines = new List<string> { "Pb speed test", $"{Verdict}. {Detail}" };
        lines.AddRange(Rows().Select(r => $"{r.Name}: {r.Value}"));
        lines.Add(string.Create(CultureInfo.InvariantCulture,
            $"Frames: {n.Frames}, the usual one {n.Usual_ms:0.0} ms; the fight {n.Fight_fps:0} a second, the fly-round {n.Fly_fps:0}"));
        lines.Add($"Screen: {(Facts.Refresh_hz > 1f ? $"{Facts.Refresh_hz:0} Hz" : "refresh rate not known")}{(Held ? ", which held the test back" : "")}; " +
                  $"frame cap in play: {(Facts.FrameCap > 0 ? $"{Facts.FrameCap}" : "none")}");
        lines.Add($"Processor: {Facts.Processor}");
        lines.Add($"System: {Facts.System}");
        return string.Join("\n", lines);
    }
}
