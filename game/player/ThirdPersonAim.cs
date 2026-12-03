#nullable enable
using System;
using System.Numerics;

namespace Pb.Game.Player;

/// <summary>
/// The third-person view's sums (Phase 7), plain C# so <c>dotnet test</c> checks them: where the camera's line starts
/// its search for the point under the crosshair, the aim from your eyes to that point, and the stick's push turned from
/// the camera's heading to the aim's. Angles as everywhere: yaw 0 faces −Z and turns left as it grows, pitch looks up.
/// </summary>
public static class ThirdPersonAim
{
    /// <summary>
    /// Where the search along the camera's line starts: level with your eyes (the foot of the perpendicular from them),
    /// so nothing between the camera and you counts as under the crosshair; at the camera itself if that's ahead of them.
    /// </summary>
    public static Vector3 LineStart(Vector3 camera, Vector3 forward, Vector3 eye) =>
        camera + forward * MathF.Max(0f, Vector3.Dot(eye - camera, forward));

    /// <summary>
    /// The aim from <paramref name="eye"/> to <paramref name="point"/> (the point under the crosshair), held within
    /// <paramref name="most"/> of the camera's own yaw and pitch (a point almost beside you would turn you side on) and
    /// within the pitch the game allows. A point beside or behind the eyes (less than <paramref name="ahead"/> along the
    /// camera's line from them) gives the camera's own angles: there's no line to take.
    /// </summary>
    public static (float Yaw, float Pitch) Toward(Vector3 eye, Vector3 point, Vector3 forward, float cameraYaw, float cameraPitch, float most, float maxPitch,
        float ahead = 0.3f)
    {
        Vector3 to = point - eye;
        float flat = MathF.Sqrt(to.X * to.X + to.Z * to.Z);
        if (Vector3.Dot(to, forward) < ahead || flat < 1e-3f)
        {
            return (cameraYaw, cameraPitch);
        }

        float yaw = cameraYaw + Math.Clamp(Wrap(MathF.Atan2(-to.X, -to.Z) - cameraYaw), -most, most);
        float pitch = Math.Clamp(cameraPitch + Math.Clamp(MathF.Atan2(to.Y, flat) - cameraPitch, -most, most), -maxPitch, maxPitch);
        return (yaw, pitch);
    }

    /// <summary>
    /// The stick's push (x right, y forward) as the command wants it: the player pushes by the camera's heading, the
    /// command's is by the aim's, so it's turned by the difference and forward stays away from the camera.
    /// </summary>
    public static Vector2 MoveByCamera(Vector2 move, float cameraYaw, float aimYaw)
    {
        float d = Wrap(cameraYaw - aimYaw);
        float c = MathF.Cos(d), n = MathF.Sin(d);
        return new Vector2(move.X * c - move.Y * n, move.X * n + move.Y * c);
    }

    /// <summary>An angle brought into −π … π.</summary>
    public static float Wrap(float angle)
    {
        angle %= MathF.Tau;
        return angle > MathF.PI ? angle - MathF.Tau : angle < -MathF.PI ? angle + MathF.Tau : angle;
    }
}
