using Pb.Game.Core;

namespace Pb.Sim.Tests;

/// <summary>
/// The automatic render scale (Phase 7): a phone that can't hold its frame rate at the screen's full resolution is drawn
/// at a little less, step by step, and tried higher again when frames are fine, less and less often if that doesn't hold.
/// </summary>
public class RenderScaleGovernorTests
{
    private const float Target = 1f / 30f;

    private static readonly RenderScaleGovernor.Rules Rules = new(
        Least: 0.6f, Step: 0.1f, Slow: 1.15f, Fine: 1.05f, DropAfter_s: 2f, RaiseAfter_s: 20f, RaiseBackoff: 2f, RaiseAfterMost_s: 300f, Smooth_s: 0.5f,
        Gain: 0.1f);

    /// <summary>Frames of <paramref name="length"/> for <paramref name="seconds"/>; how many times the scale changed.</summary>
    private static int Run(RenderScaleGovernor governor, float length, float seconds)
    {
        int changes = 0;
        for (float t = 0f; t < seconds; t += length)
        {
            changes += governor.Frame(length, Target) ? 1 : 0;
        }

        return changes;
    }

    [Fact]
    public void Frames_on_target_leave_the_scale_where_the_player_put_it()
    {
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        Assert.Equal(0, Run(governor, Target, 120f));
        Assert.Equal(1f, governor.Scale);
        // A little over the target (a frame in thirty late) is neither slow nor a reason to try for more.
        Assert.Equal(0, Run(governor, Target * 1.1f, 120f));
        Assert.Equal(1f, governor.Scale);
    }

    [Fact]
    public void Slow_frames_take_it_down_a_step_at_a_time_and_no_lower_than_the_least()
    {
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        // 20 fps where 30 is wanted. Nothing for the first two seconds, then a step.
        Assert.Equal(0, Run(governor, 0.05f, 1.5f));
        Assert.Equal(1f, governor.Scale);
        Assert.Equal(1, Run(governor, 0.05f, 1f));
        Assert.Equal(0.9f, governor.Scale, 3);
        // Still slow, though each step shortens the frames a little: on down, two seconds a step, to the least and no
        // further.
        float t = 0f;
        int changes = 0;
        void Play(float seconds)
        {
            for (float end = t + seconds; t < end;)
            {
                float length = 0.05f - (0.9f - governor.Scale) * 0.02f;
                changes += governor.Frame(length, Target) ? 1 : 0;
                t += length;
            }
        }

        Play(60f);
        Assert.Equal(0.6f, governor.Scale, 3);
        Assert.Equal(3, changes);
        Play(60f);
        Assert.Equal(3, changes);
        Assert.Equal(0.6f, governor.Scale, 3);
    }

    [Fact]
    public void When_smaller_makes_frames_no_shorter_it_goes_back_up_and_leaves_it_there()
    {
        // A phone held back by its processor: 45 ms a frame whatever the picture's size.
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        Run(governor, 0.045f, 9f);
        Assert.Equal(0.6f, governor.Scale, 3);
        // At the bottom, still slow and no better: back to full, and left there (slow as it is) for five minutes.
        Run(governor, 0.045f, 3f);
        Assert.Equal(1f, governor.Scale, 3);
        Assert.True(governor.Resting);
        Assert.Equal(0, Run(governor, 0.045f, 290f));
        Assert.Equal(1f, governor.Scale, 3);
        // Then it may try again.
        Run(governor, 0.045f, 14f);
        Assert.False(governor.Resting);
        Assert.True(governor.Scale < 1f);
    }

    [Fact]
    public void When_smaller_helps_but_not_enough_it_stays_small()
    {
        // 60 ms a frame at full scale, 3 ms less for each step down: 48 ms at 60 %, still slow but a fifth shorter.
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        float Length() => 0.06f - (1f - governor.Scale) * 0.03f;
        for (float t = 0f; t < 120f;)
        {
            float length = Length();
            governor.Frame(length, Target);
            t += length;
        }

        Assert.Equal(0.6f, governor.Scale, 3);
        Assert.False(governor.Resting);
    }

    [Fact]
    public void Frames_many_times_too_long_are_still_told_apart()
    {
        // A software renderer (how this is watched without a phone): 800 ms a frame at full scale where 17 is wanted, and
        // 300 ms at 60 %. Far too slow either way, but smaller is much better, so it stays small.
        const float target = 1f / 60f;
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        for (int frame = 0; frame < 2000; frame++)
        {
            governor.Frame(0.8f - (1f - governor.Scale) * 1.25f, target);
        }

        Assert.Equal(0.6f, governor.Scale, 3);
        Assert.False(governor.Resting);
    }

    [Fact]
    public void A_stall_is_one_long_frame_not_a_slow_place()
    {
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        Run(governor, Target, 5f);
        // Five seconds in one frame (the game was in the background), then on target again.
        Assert.False(governor.Frame(5f, Target));
        Assert.Equal(0, Run(governor, Target, 10f));
        Assert.Equal(1f, governor.Scale);
    }

    [Fact]
    public void Fine_frames_bring_it_back_up_to_the_players_scale_and_no_higher()
    {
        var governor = new RenderScaleGovernor(Rules, most: 0.85f);
        Run(governor, 0.05f, 5f);
        Assert.Equal(0.65f, governor.Scale, 3);
        // On target: nothing for twenty seconds (and the second or so the smoothed frame length takes to come down), then
        // a step up; and so on up to the player's own 85 %.
        Assert.Equal(0, Run(governor, Target, 19f));
        Assert.Equal(1, Run(governor, Target, 4f));
        Assert.Equal(0.75f, governor.Scale, 3);
        Run(governor, Target, 200f);
        Assert.Equal(0.85f, governor.Scale, 3);
    }

    [Fact]
    public void A_step_up_that_does_not_hold_is_tried_again_less_and_less_often()
    {
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        // A phone that holds 30 fps at 90 % and not at 100 %: slow whenever it's at full scale.
        float Length() => governor.Scale > 0.95f ? 0.05f : Target;
        var waits = new List<float>();
        float sinceDrop = 0f;
        for (float t = 0f; t < 1500f;)
        {
            float length = Length();
            float before = governor.Scale;
            governor.Frame(length, Target);
            t += length;
            sinceDrop += length;
            if (governor.Scale > before)
            {
                waits.Add(sinceDrop);
            }
            else if (governor.Scale < before)
            {
                sinceDrop = 0f;
            }
        }

        // It tried 100 % again after about 20 s, 40 s, 80 s, 160 s, then every 300 s: each wait about double the last.
        Assert.True(waits.Count >= 5, $"{waits.Count} tries");
        Assert.InRange(waits[0], 19f, 22f);
        Assert.InRange(waits[1], 39f, 43f);
        Assert.InRange(waits[2], 79f, 83f);
        Assert.InRange(waits[3], 159f, 163f);
        Assert.InRange(waits[4], 299f, 303f);
        Assert.Equal(300f, governor.RaiseAfter, 1);
        // And all the while it was at 90 % but for the two seconds of each try.
        Assert.Equal(0.9f, governor.Scale, 3);
    }

    [Fact]
    public void A_step_up_that_holds_puts_the_wait_back_and_a_new_scale_from_the_player_starts_again()
    {
        var governor = new RenderScaleGovernor(Rules, most: 1f);
        bool hot = true;
        float Length() => hot && governor.Scale > 0.95f ? 0.05f : Target;
        float t = 0f;
        void Play(float seconds)
        {
            for (float end = t + seconds; t < end;)
            {
                float length = Length();
                governor.Frame(length, Target);
                t += length;
            }
        }

        // Down to 90 %, a try at 100 % that fails, and the wait doubles.
        Play(30f);
        Assert.Equal(0.9f, governor.Scale, 3);
        Assert.Equal(40f, governor.RaiseAfter, 1);
        // The phone cools: the next try holds, and once it has stood as long as its wait the wait is the first again.
        hot = false;
        Play(45f);
        Assert.Equal(1f, governor.Scale, 3);
        Play(45f);
        Assert.Equal(20f, governor.RaiseAfter, 1);

        // The player picks 75 % in Settings: that's the most now, and where it starts.
        governor.Reset(0.75f);
        Assert.Equal(0.75f, governor.Scale, 3);
        Play(60f);
        Assert.Equal(0.75f, governor.Scale, 3);
    }
}
