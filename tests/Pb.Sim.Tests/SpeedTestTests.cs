using System.Numerics;
using Pb.Game.Core;
using Pb.Sim.AI;
using Pb.Sim.Collision;
using Pb.Sim.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Xunit;

namespace Pb.Sim.Tests;

/// <summary>
/// The speed test (speedtest.jsonc): the round it names exists, its marks and its way round are clear of the place, its
/// fight can't put anyone out, and what it tells people follows from what it measured.
/// </summary>
public class SpeedTestTests
{
    private static readonly SpeedTestDef Def = Jsonc.Load<SpeedTestDef>(TestData.Source, SpeedTestDef.File);

    private static readonly SpeedReport.Choices Choices = new(new[] { "mobile", "low", "medium", "high", "ultra" },
        new[] { 1f, 0.85f, 0.75f, 0.67f, 0.5f }, new[] { 0, 30, 60, 90, 120 });

    private static readonly Lazy<SimWorld> World = new(() =>
    {
        var sim = new SimWorld(TestData.Config);
        sim.LoadLevel(TestData.Data.Levels[Def.Level]);
        return sim;
    });

    private static LevelLayout Level => TestData.Data.Levels[Def.Level];

    [Fact]
    public void It_runs_a_round_the_game_has_with_a_mark_for_everyone()
    {
        AreaEntryDef area = TestData.Data.Areas.Areas.Single(a => a.Id == Def.Level);
        Assert.Contains(area.Tiers, t => t.Id == Def.Tier);
        GameMode mode = TestData.Config.Rules.FindMode(Def.Mode)!;
        Assert.Equal(MatchModeKind.Teams, mode.Kind);
        Assert.True(mode.PlayersFor(Def.Size) <= TestData.Config.Rules.MaxPlayers);
        Assert.Equal(Def.Size - 1, Def.Fight.Mates_m.Length);
        Assert.Equal(Def.Size, Def.Fight.Opponents_m.Length);
        Assert.InRange(Def.Length_s, 45f, 75f); // "about a minute"
        foreach (string preset in Def.PresetCost.Keys)
        {
            Assert.Contains(preset, Choices.Presets);
        }
    }

    [Fact]
    public void Its_way_round_is_clear_of_everything_in_the_place()
    {
        var path = new FlyPath(Def.Fly.Path_m, Level.GroundAt);
        Assert.InRange(path.Length / Def.Fly.Length_s, 4f, 14f); // m/s: slow enough to see, quick enough to get round
        Vector3 at = path.At(0f);
        for (float along = 0.5f; along <= path.Length; along += 0.5f)
        {
            Vector3 next = path.At(along);
            Assert.False(World.Value.Collision.SweepSphere(at, next, 0.45f, out SweepHit hit),
                $"something in the way {along:0} m along, near ({next.X:0.0}, {next.Y:0.0}, {next.Z:0.0})");
            Assert.True(next.Y - Level.GroundAt(next.X, next.Z) > 1.2f, $"too low {along:0} m along");
            at = next;
        }
    }

    [Fact]
    public void Everyone_in_its_fight_has_room_to_stand_and_a_clear_line()
    {
        foreach ((float[] mark, IReadOnlyList<float[]> across) in Marks())
        {
            // Room for a body where they stand and as far as they sway.
            float ground = Level.GroundAt(mark[0], mark[1]);
            float reach = Def.Fight.Sway_m + 0.2f;
            foreach (float height in new[] { 0.75f, 1.2f, 1.6f })
            {
                Assert.False(World.Value.Collision.SweepSphere(new Vector3(mark[0] - reach, ground + height, mark[1]), new Vector3(mark[0] + reach, ground + height, mark[1]),
                    0.35f, out _), $"no room at ({mark[0]}, {mark[1]})");
            }

            // Nothing between them and the gap they fire at.
            Vector2 gap = SpeedPilot.GapFor(mark[0], across);
            foreach (float side in new[] { -Def.Fight.Sway_m, 0f, Def.Fight.Sway_m })
            {
                var eye = new Vector3(mark[0] + side, ground + 1.5f, mark[1]);
                var to = new Vector3(gap.X, Level.GroundAt(gap.X, gap.Y) + Def.Fight.Aim_m, gap.Y);
                Assert.False(World.Value.Collision.SweepSphere(eye, to, 0.05f, out _), $"something in the way from ({mark[0]}, {mark[1]})");
            }
        }
    }

    [Fact]
    public void Nobody_in_its_fight_stands_where_the_paint_goes()
    {
        var all = Marks().Select(m => m.Mark).ToList();
        foreach ((float[] mark, IReadOnlyList<float[]> across) in Marks())
        {
            Vector2 gap = SpeedPilot.GapFor(mark[0], across);
            foreach (float[] other in all.Where(o => o != mark))
            {
                // Where the line crosses the other's depth, from either end of the sway: a body, its own sway and a hand's room.
                float share = (other[1] - mark[1]) / (gap.Y - mark[1]);
                if (share <= 0.02f)
                {
                    continue;
                }

                foreach (float side in new[] { -Def.Fight.Sway_m, 0f, Def.Fight.Sway_m })
                {
                    float x = mark[0] + side + (gap.X - mark[0] - side) * share;
                    Assert.True(MathF.Abs(x - other[0]) > Def.Fight.Sway_m + 0.45f,
                        $"({mark[0]}, {mark[1]}) fires within {MathF.Abs(x - other[0]):0.00} m of ({other[0]}, {other[1]})");
                }
            }
        }
    }

    [Fact]
    public void The_numbers_are_what_the_frames_say()
    {
        // 198 frames of 10 ms and two of 100 ms: 200 frames in 2.18 s.
        float[] fight = Enumerable.Repeat(0.01f, 99).Append(0.1f).ToArray();
        SpeedNumbers n = SpeedNumbers.Of(fight, fight, Def.SpikeTimes, Def.Spike_ms);
        Assert.Equal(200, n.Frames);
        Assert.Equal(200 / 2.18f, n.Average_fps, 1);
        Assert.Equal(10f, n.Slowest_fps, 1);
        Assert.Equal(10f, n.Usual_ms, 2);
        Assert.Equal(100f, n.Longest_ms, 1);
        Assert.Equal(2, n.Spikes);
        // A frame that's twice the usual length but still quick isn't a jerk anyone sees.
        Assert.Equal(0, SpeedNumbers.Of(Enumerable.Repeat(0.004f, 99).Append(0.012f).ToArray(), Array.Empty<float>(), Def.SpikeTimes, Def.Spike_ms).Spikes);
        // Nothing measured is nothing, not a division by it.
        Assert.Equal(0f, SpeedNumbers.Of(Array.Empty<float>(), Array.Empty<float>(), Def.SpikeTimes, Def.Spike_ms).Average_fps);
    }

    [Theory]
    // Room to spare: as many presets up as it covers, and none past the top.
    [InlineData("medium", 200f, 120f, SpeedSetting.Preset, "high")]
    [InlineData("low", 200f, 120f, SpeedSetting.Preset, "high")]
    [InlineData("medium", 600f, 400f, SpeedSetting.Preset, "ultra")]
    // Smooth, with nothing to spare: it stays.
    [InlineData("medium", 80f, 45f, null, null)]
    [InlineData("ultra", 300f, 200f, null, null)]
    // A quick average with jerky frames has no room to spare.
    [InlineData("medium", 200f, 40f, null, null)]
    [InlineData("medium", 126f, 31f, null, null)]
    // Too slow: down as many as it takes, and on the lowest a smaller picture.
    [InlineData("high", 45f, 30f, SpeedSetting.Preset, "medium")]
    [InlineData("ultra", 22f, 14f, SpeedSetting.Preset, "high")]
    [InlineData("ultra", 18f, 12f, SpeedSetting.Preset, "medium")]
    [InlineData("medium", 20f, 12f, SpeedSetting.Preset, "low")]
    [InlineData("low", 45f, 30f, SpeedSetting.RenderScale, "0.75")]
    [InlineData("low", 10f, 6f, SpeedSetting.RenderScale, "0.5")]
    public void A_computer_is_told_what_suits_it(string preset, float average, float slowest, SpeedSetting? setting, string? value)
    {
        SpeedReport report = Report(Facts(preset), average, slowest);
        Assert.Equal(setting, report.Change?.Setting);
        Assert.Equal(value, report.Change?.Value);
        Assert.NotEmpty(report.Verdict);
        Assert.NotEmpty(report.Detail);
    }

    [Fact]
    public void Its_words_are_plain()
    {
        Assert.Equal("Your PC can play on High", Report(Facts("medium"), 200f, 120f).Verdict);
        Assert.Equal("Medium suits your PC", Report(Facts("medium"), 80f, 45f).Verdict);
        // The picture's sharpness comes before a richer preset.
        SpeedReport small = Report(Facts("medium") with { RenderScale = 0.75f }, 200f, 120f);
        Assert.Equal((SpeedSetting.RenderScale, "1"), (small.Change!.Setting, small.Change.Value));
        // On the lightest of everything there's nothing to press.
        SpeedReport least = Report(Facts("low") with { RenderScale = 0.5f }, 20f, 10f);
        Assert.Null(least.Change);
    }

    [Fact]
    public void A_phone_is_judged_by_its_own_frame_cap()
    {
        SpeedFacts phone = Facts("mobile") with { Phone = true, FrameCap = 30, AutoScale = true, Refresh_hz = 60f };
        Assert.Null(Report(phone, 45f, 32f).Change);
        // Held at its screen's 60 the whole way: it can play at 60.
        SpeedReport held = Report(phone, 60f, 52f);
        Assert.True(held.Held);
        Assert.Equal((SpeedSetting.FrameCap, "60"), (held.Change!.Setting, held.Change.Value));
        // Slow, with the automatic scale off: that on; with it on, a smaller picture; on a computer's preset, the phone's.
        Assert.Equal(SpeedSetting.AutoScale, Report(phone with { AutoScale = false }, 22f, 14f).Change!.Setting);
        Assert.Equal((SpeedSetting.RenderScale, "0.67"), (Report(phone, 22f, 14f).Change!.Setting, Report(phone, 22f, 14f).Change!.Value));
        Assert.Equal((SpeedSetting.Preset, "mobile"), (Report(phone with { Preset = "medium" }, 22f, 14f).Change!.Setting, Report(phone with { Preset = "medium" }, 22f, 14f).Change!.Value));
    }

    [Fact]
    public void What_it_copies_says_what_it_ran_on()
    {
        string text = Report(Facts("medium"), 80f, 45f).Text();
        foreach (string part in new[] { "80 frames a second", "45 frames a second", "Some Graphics 1", "Forward+", "1920 × 1080", "Medium", "100%", "Build abc, 2026-12-22", "Some Processor" })
        {
            Assert.Contains(part, text, StringComparison.Ordinal);
        }
    }

    private static IEnumerable<(float[] Mark, IReadOnlyList<float[]> Across)> Marks()
    {
        var ours = new List<float[]> { Def.Fight.You_m };
        ours.AddRange(Def.Fight.Mates_m);
        return ours.Select(m => (m, (IReadOnlyList<float[]>)Def.Fight.Opponents_m)).Concat(Def.Fight.Opponents_m.Select(m => (m, (IReadOnlyList<float[]>)ours)));
    }

    private static SpeedFacts Facts(string preset) => new()
    {
        Phone = false, Card = "Some Graphics 1", Renderer = "Forward+ (vulkan)", Width = 1920, Height = 1080, Refresh_hz = 144f, Preset = preset, OwnParts = false,
        RenderScale = 1f, AutoScale = false, FrameCap = 0, Processor = "Some Processor, 8 threads", System = "Windows 11", Build = "Build abc, 2026-12-22",
    };

    private static SpeedReport Report(SpeedFacts facts, float average, float slowest)
    {
        var numbers = new SpeedNumbers
        {
            Frames = 4000, Average_fps = average, Slowest_fps = slowest, Usual_ms = 1000f / average, Longest_ms = 1500f / slowest, Quick_ms = 980f / average, Spikes = 1,
            Fight_fps = average, Fly_fps = average,
        };
        return new SpeedReport(numbers, facts, Def, Choices);
    }
}
