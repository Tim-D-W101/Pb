using System.Numerics;
using Pb.Sim.Collision;

namespace Pb.Sim.Match;

/// <summary>
/// Whether there's floor and room to stand somewhere, asked of the level's collision as it's built (doors left out:
/// they move). For moving a start or a flag's base off the wall it was dealt against.
/// </summary>
internal static class StandingRoom
{
    /// <summary>The floor is looked for this far above and below where it's expected (a kerb, a slope).</summary>
    private const float FloorReach = 0.35f;

    private const float Probe = 0.04f;

    /// <summary>
    /// Floor within a step of <paramref name="feet"/>'s height, and a body <paramref name="height"/> tall and
    /// <paramref name="radius"/> round standing on it touching nothing above a step up. <paramref name="floor"/> is
    /// where the feet would be.
    /// </summary>
    public static bool At(CollisionWorld world, Vector3 feet, float radius, float height, float step, out Vector3 floor)
    {
        floor = feet;
        Vector3 above = feet + new Vector3(0f, FloorReach + Probe, 0f);
        Vector3 below = feet - new Vector3(0f, FloorReach + Probe, 0f);
        if (!world.SweepSphere(above, below, Probe, out SweepHit hit, includeDynamic: false))
        {
            return false;
        }

        float y = hit.Point.Y - Probe;
        if (MathF.Abs(y - feet.Y) > step)
        {
            return false;
        }

        floor = new Vector3(feet.X, y, feet.Z);
        Vector3 low = floor + new Vector3(0f, step + radius, 0f);
        Vector3 high = floor + new Vector3(0f, MathF.Max(height - radius, step + radius + 0.01f), 0f);
        return !world.SweepSphere(low, high, radius, out _, includeDynamic: false);
    }

    /// <summary>Nothing between two spots to stand, a step up from the floor and at the top of a body: a way to walk across.</summary>
    public static bool Between(CollisionWorld world, Vector3 from, Vector3 to, float radius, float height, float step)
    {
        var low = new Vector3(0f, step + radius, 0f);
        var high = new Vector3(0f, MathF.Max(height - radius, step + radius + 0.01f), 0f);
        return !world.SweepSphere(from + low, to + low, radius, out _, includeDynamic: false) &&
               !world.SweepSphere(from + high, to + high, radius, out _, includeDynamic: false);
    }
}
