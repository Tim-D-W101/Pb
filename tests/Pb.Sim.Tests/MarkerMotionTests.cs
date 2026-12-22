using System.Numerics;
using Pb.Game.Player;
using Xunit;

namespace Pb.Sim.Tests;

/// <summary>Your marker's motion in first person: small, back to rest on its own, and the same at any frame rate.</summary>
public class MarkerMotionTests
{
    private static readonly MarkerMotion.Rules Rules = new(
        Trail_s: 0.022f, TrailMost_deg: 1.6f, TrailSettle_s: 0.07f, TrailShift_mpdeg: 0.0026f,
        Step_m: 1.15f, StepFull_mps: 4.2f, BobSide_m: 0.0055f, BobUp_m: 0.0035f, BobRoll_deg: 0.5f,
        Float_mpmps: 0.005f, FloatMost_m: 0.016f, Dip_m: 0.028f, DipFull_mps: 4f, Settle_s: 0.085f,
        KickBack_m: 0.012f, KickUp_deg: 0.8f, KickRoll_deg: 0.7f, KickRecover_s: 0.09f);

    [Fact]
    public void Standing_still_it_does_not_move()
    {
        var motion = new MarkerMotion(Rules);
        for (int i = 0; i < 100; i++)
        {
            motion.Update(1f / 60f, Vector2.Zero, 0f, 0f, grounded: true, steady: false);
            Assert.Equal(0f, motion.Offset.Length(), 5);
            Assert.Equal(0f, motion.Turn_deg.Length(), 5);
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    [InlineData(240)]
    public void A_landing_dips_it_as_far_as_the_rules_say_and_it_comes_back(int fps)
    {
        var motion = new MarkerMotion(Rules);
        float dt = 1f / fps;
        motion.Update(dt, Vector2.Zero, 0f, 0f, grounded: true, steady: false);
        // Falling as fast as counts in full, but with no lag behind the fall, so only the dip shows.
        var still = new MarkerMotion(Rules with { Float_mpmps = 0f });
        still.Update(dt, Vector2.Zero, 0f, -5f, grounded: false, steady: false);
        float lowest = 0f;
        for (float t = 0f; t < 1f; t += dt)
        {
            still.Update(dt, Vector2.Zero, 0f, 0f, grounded: true, steady: false);
            lowest = MathF.Min(lowest, still.Offset.Y);
        }

        Assert.InRange(lowest, -Rules.Dip_m * 1.001f, -Rules.Dip_m * 0.8f);
        Assert.InRange(still.Offset.Y, -0.0005f, 0.0005f);
    }

    [Fact]
    public void Turning_it_trails_the_look_and_never_by_more_than_the_most()
    {
        var motion = new MarkerMotion(Rules);
        for (int i = 0; i < 60; i++)
        {
            // Left and up, fast.
            motion.Update(1f / 60f, new Vector2(400f, 200f), 0f, 0f, grounded: true, steady: false);
        }

        Assert.InRange(motion.Turn_deg.Y, -Rules.TrailMost_deg, -1f);
        Assert.True(motion.Turn_deg.X < 0f);
        Assert.True(motion.Offset.X > 0f && motion.Offset.Y < 0f);
        Assert.InRange(new Vector2(motion.Turn_deg.X, motion.Turn_deg.Y).Length(), 0f, Rules.TrailMost_deg + 0.001f);
        for (int i = 0; i < 60; i++)
        {
            motion.Update(1f / 60f, Vector2.Zero, 0f, 0f, grounded: true, steady: false);
        }

        Assert.InRange(motion.Turn_deg.Length(), 0f, 0.01f);
    }

    [Fact]
    public void Running_it_bobs_within_its_limits_and_steady_it_does_not()
    {
        var bobbing = new MarkerMotion(Rules);
        var steady = new MarkerMotion(Rules);
        float side = 0f, up = 0f;
        for (int i = 0; i < 600; i++)
        {
            bobbing.Update(1f / 60f, Vector2.Zero, 5f, 0f, grounded: true, steady: false);
            steady.Update(1f / 60f, new Vector2(90f, 0f), 5f, 0f, grounded: true, steady: true);
            side = MathF.Max(side, MathF.Abs(bobbing.Offset.X));
            up = MathF.Max(up, MathF.Abs(bobbing.Offset.Y));
            Assert.Equal(0f, steady.Offset.Length(), 5);
        }

        Assert.InRange(side, Rules.BobSide_m, Rules.BobSide_m * 1.26f);
        Assert.InRange(up, Rules.BobUp_m, Rules.BobUp_m * 1.26f);
    }

    [Fact]
    public void Each_ball_kicks_it_and_it_is_back_in_time()
    {
        var motion = new MarkerMotion(Rules);
        motion.Fire();
        motion.Update(0.001f, Vector2.Zero, 0f, 0f, grounded: true, steady: true);
        Assert.InRange(motion.Offset.Z, 0.9f * Rules.KickBack_m, Rules.KickBack_m);
        Assert.InRange(motion.Turn_deg.X, 0.9f * Rules.KickUp_deg, Rules.KickUp_deg);
        motion.Update(Rules.KickRecover_s, Vector2.Zero, 0f, 0f, grounded: true, steady: true);
        Assert.Equal(0f, motion.Offset.Length(), 5);
    }
}
