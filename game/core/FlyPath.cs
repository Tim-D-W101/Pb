#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Pb.Game.Core;

/// <summary>
/// The speed test's way round a place: a smooth curve through its points, a height above the ground at each, flown at one
/// speed from end to end. Plain C#, so a test can walk it and see that nothing's in the way.
/// </summary>
public sealed class FlyPath
{
    /// <summary>The curve's cut into pieces about this long (m): short enough that the speed is even.</summary>
    private const float Piece = 0.5f;

    private readonly List<Vector3> _points = new();
    private readonly List<float> _along = new();

    /// <param name="path">[x, metres above the ground, z] each.</param>
    /// <param name="groundAt">The ground's height at (x, z).</param>
    public FlyPath(IReadOnlyList<float[]> path, Func<float, float, float> groundAt)
    {
        Vector3 At(int i)
        {
            float[] p = path[Math.Clamp(i, 0, path.Count - 1)];
            return new Vector3(p[0], p[1], p[2]);
        }

        for (int i = 0; i < path.Count - 1; i++)
        {
            Vector3 a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
            int steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(b, c) / Piece));
            for (int k = 0; k < steps; k++)
            {
                Add(Curve(a, b, c, d, k / (float)steps), groundAt);
            }
        }

        Add(At(path.Count - 1), groundAt);
    }

    /// <summary>The whole way (m).</summary>
    public float Length => _along[^1];

    /// <summary>Where it is <paramref name="along"/> metres on (its ends, before the start and past the end).</summary>
    public Vector3 At(float along)
    {
        int i = _along.BinarySearch(along);
        i = i >= 0 ? i : ~i - 1;
        if (i < 0)
        {
            return _points[0];
        }

        if (i >= _points.Count - 1)
        {
            return _points[^1];
        }

        return Vector3.Lerp(_points[i], _points[i + 1], (along - _along[i]) / (_along[i + 1] - _along[i]));
    }

    private void Add(Vector3 p, Func<float, float, float> groundAt)
    {
        p.Y += groundAt(p.X, p.Z);
        float along = _points.Count == 0 ? 0f : _along[^1] + Vector3.Distance(_points[^1], p);
        if (_points.Count > 0 && along <= _along[^1])
        {
            return; // the same point twice
        }

        _points.Add(p);
        _along.Add(along);
    }

    /// <summary>Catmull-Rom: through b and c, leaving and arriving along their neighbours.</summary>
    private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
        0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
}
