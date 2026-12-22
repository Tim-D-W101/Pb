using System.Numerics;
using Pb.Sim.AI;
using Pb.Sim.Core;

namespace Pb.Sim.Level;

/// <summary>
/// One end of a front line: a barrier (a line on the plan, with real cover standing along it) and the start area behind
/// it, as wide as the barrier and <see cref="Depth"/> deep. A side starts there, comes back there when hit, fills up there,
/// and the other side scores by standing there.
/// </summary>
public sealed class FrontLineEnd
{
    public FrontLineEnd(Vector3 middle, Vector3 forward, float halfWidth, float depth)
    {
        Middle = middle;
        Forward = forward;
        Across = new Vector3(-forward.Z, 0f, forward.X);
        HalfWidth = halfWidth;
        Depth = depth;
        Yaw = MathF.Atan2(-forward.X, -forward.Z);
    }

    /// <summary>The middle of the barrier's line, on the ground.</summary>
    public Vector3 Middle { get; }

    /// <summary>Square to the barrier on the plan, towards the other side's end (a unit vector).</summary>
    public Vector3 Forward { get; }

    /// <summary>Along the barrier: to the right, facing <see cref="Forward"/>.</summary>
    public Vector3 Across { get; }

    /// <summary>Half the barrier's length (m).</summary>
    public float HalfWidth { get; }

    /// <summary>How far back from the barrier the start area reaches (m).</summary>
    public float Depth { get; }

    /// <summary>The way this side faces: at the other end.</summary>
    public float Yaw { get; }

    /// <summary>The middle of the start area.</summary>
    public Vector3 AreaMiddle => Middle - Forward * (Depth * 0.5f);

    /// <summary>How far in front of the barrier's line <paramref name="point"/> is (behind it is negative), on the plan (m).</summary>
    public float Ahead(Vector3 point) => (point.X - Middle.X) * Forward.X + (point.Z - Middle.Z) * Forward.Z;

    /// <summary>How far along the barrier from its middle <paramref name="point"/> is (its right positive), on the plan (m).</summary>
    public float Along(Vector3 point) => (point.X - Middle.X) * Across.X + (point.Z - Middle.Z) * Across.Z;

    /// <summary>Whether someone standing at <paramref name="feet"/> is in the start area: behind the line, within its ends, not past its back.</summary>
    public bool Contains(Vector3 feet)
    {
        float ahead = Ahead(feet);
        return ahead <= 0f && ahead >= -Depth && MathF.Abs(Along(feet)) <= HalfWidth;
    }

    /// <summary>
    /// Where player <paramref name="index"/> of <paramref name="count"/> starts: in a row <paramref name="behind"/> back from
    /// the barrier, <paramref name="spacing"/> apart (closer if the barrier's too short for them all). On the plan: the
    /// height is the barrier's middle's.
    /// </summary>
    public Vector3 Start(int index, int count, float behind, float spacing)
    {
        float gap = count > 1 ? MathF.Min(spacing, (HalfWidth * 2f - 1f) / (count - 1)) : 0f;
        return Middle - Forward * MathF.Min(behind, Depth * 0.7f) + Across * ((index - (count - 1) * 0.5f) * gap);
    }
}

/// <summary>
/// Somewhere in a level a front line can be played (its file's "frontLine"): the ground it's kept inside, an end for each
/// side, and the cover that stands there only while one is played (<see cref="LevelLayout.ForFrontLine"/> puts it in).
/// </summary>
public sealed class FrontLineSite
{
    /// <summary>The place it's played in, its bounds the front line's own.</summary>
    public required PlaceSpec Place { get; init; }

    public required IReadOnlyList<FrontLineEnd> Ends { get; init; }

    /// <summary>The front line's own props: numbered on from the level's own primitives and owners.</summary>
    public IReadOnlyList<PropInstance> Props { get; init; } = Array.Empty<PropInstance>();

    public IReadOnlyList<LevelPrimitive> Primitives { get; init; } = Array.Empty<LevelPrimitive>();

    public IReadOnlyList<string> Owners { get; init; } = Array.Empty<string>();

    /// <summary>From one barrier's middle to the other's (m).</summary>
    public float Length => Vector3.Distance(Ends[0].Middle with { Y = 0f }, Ends[1].Middle with { Y = 0f });

    /// <summary>
    /// Side <paramref name="team"/>'s end in a match with this seed: the ends are dealt afresh each match, the same on every
    /// copy of it, so a better end is nobody's for good.
    /// </summary>
    public int EndOf(int team, ulong seed) => (int)((SeedHash.Combine(seed, 0xF207) >> 17) & 1UL) ^ (team & 1);
}
