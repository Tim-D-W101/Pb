using System.Numerics;
using Pb.Game.Player;
using Pb.Sim.Core;

namespace Pb.Sim.Tests;

/// <summary>
/// The third-person view's sums (Phase 7): the aim the game sends is the line from your eyes to the point under the
/// camera's crosshair, so the sim's shot (from the marker toward what the eyes' line meets) goes there; and the stick
/// pushes by the camera's heading whatever the aim's.
/// </summary>
public class ThirdPersonTests
{
    private const float Most = 40f * MathF.PI / 180f, MaxPitch = 85f * MathF.PI / 180f;

    /// <summary>The camera over the right shoulder of eyes at <paramref name="eye"/>, looking along the angles.</summary>
    private static Vector3 Camera(Vector3 eye, float yaw, float pitch, float back = 2.4f, float side = 0.75f, float up = 0.35f) =>
        eye + ViewAngles.Right(yaw) * side + ViewAngles.Up(yaw, pitch) * up - ViewAngles.Forward(yaw, pitch) * back;

    [Theory]
    [InlineData(0f, 0f, 60f)]
    [InlineData(1.1f, -0.2f, 25f)]
    [InlineData(-2.4f, 0.3f, 8f)]
    [InlineData(3.0f, 0.05f, 2.5f)]
    public void The_eyes_line_along_the_aim_passes_through_the_point_under_the_crosshair(float yaw, float pitch, float range)
    {
        var eye = new Vector3(4f, 1.6f, -7f);
        Vector3 forward = ViewAngles.Forward(yaw, pitch);
        Vector3 camera = Camera(eye, yaw, pitch);
        // The crosshair's point: so far along the camera's line from level with the eyes.
        Vector3 start = ThirdPersonAim.LineStart(camera, forward, eye);
        Vector3 point = start + forward * range;
        // The search starts level with the eyes, not at the camera behind them.
        Assert.InRange(Vector3.Dot(start - eye, forward), -1e-4f, 1e-4f);

        (float aimYaw, float aimPitch) = ThirdPersonAim.Toward(eye, point, forward, yaw, pitch, Most, MaxPitch);
        Vector3 along = ViewAngles.Forward(aimYaw, aimPitch);
        Vector3 to = point - eye;
        float miss = Vector3.Cross(along, to).Length();
        Assert.True(miss < 2e-3f, $"the eyes' line misses the point by {miss} m at {range} m");
        Assert.True(Vector3.Dot(along, to) > 0f);
        // The camera's line runs to the right of your eyes, so the aim turns right of the camera's heading (yaw falls):
        // all but nothing far off, more the nearer the point.
        float turned = ThirdPersonAim.Wrap(aimYaw - yaw);
        Assert.True(turned < 0f, $"the aim turned {turned} rad: left of the camera's heading, with the camera over the right shoulder");
        Assert.InRange(-turned, 0f, range > 20f ? 0.04f : 0.35f);
    }

    [Fact]
    public void A_point_almost_beside_you_turns_the_aim_no_further_than_the_most()
    {
        var eye = new Vector3(0f, 1.6f, 0f);
        Vector3 forward = ViewAngles.Forward(0f, 0f);
        // Half a metre ahead and two to the right: 76° round.
        var point = new Vector3(2f, 1.6f, -0.5f);
        (float yaw, float pitch) = ThirdPersonAim.Toward(eye, point, forward, 0f, 0f, Most, MaxPitch);
        Assert.Equal(-Most, yaw, 4);
        Assert.Equal(0f, pitch, 4);
        // Beside or behind the eyes there's no line to take: the camera's own.
        Assert.Equal((0.3f, 0.1f), ThirdPersonAim.Toward(eye, new Vector3(1f, 1.6f, 0.2f), ViewAngles.Forward(0.3f, 0.1f), 0.3f, 0.1f, Most, MaxPitch));
        // And never past the pitch the game allows.
        (_, float up) = ThirdPersonAim.Toward(eye, new Vector3(0f, 30f, -1f), ViewAngles.Forward(0f, 1.4f), 0f, 1.4f, Most, MaxPitch);
        Assert.InRange(up, 0f, MaxPitch);
    }

    [Theory]
    [InlineData(0.4f, 0.1f)]
    [InlineData(-1.3f, -0.9f)]
    [InlineData(2.9f, -3.0f)]
    public void The_stick_pushes_by_the_cameras_heading_whatever_the_aims(float cameraYaw, float aimYaw)
    {
        foreach (Vector2 push in new[] { new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(-0.6f, 0.8f) })
        {
            Vector2 turned = ThirdPersonAim.MoveByCamera(push, cameraYaw, aimYaw);
            // Where the body goes: the command's push, by the aim's heading (as the movement rules read it).
            Vector3 goes = ViewAngles.Right(aimYaw) * turned.X + ViewAngles.FlatForward(aimYaw) * turned.Y;
            Vector3 wanted = ViewAngles.Right(cameraYaw) * push.X + ViewAngles.FlatForward(cameraYaw) * push.Y;
            Assert.True(Vector3.Distance(goes, wanted) < 1e-4f, $"pushed {push} by a camera at {cameraYaw}: went {goes}, not {wanted}");
            Assert.Equal(push.Length(), turned.Length(), 4);
        }
    }
}
