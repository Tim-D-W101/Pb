#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// The leaves of the hedges (walls of the "hedge" material): sprigs from the trees' picture of boughs standing out of their
/// sides and tops, so a clipped block reads as a hedge. Looks only, and close in: they stand out of the wall by no more than
/// presentation.jsonc "woods" hedgeOut_m, so paint still breaks where the picture says and nobody's hidden by them.
/// </summary>
public static class Hedges
{
    /// <summary>The kit's hedge.</summary>
    private const string HedgeMaterial = "hedge";

    private const float ChunkSize = 40f;

    /// <summary>The sprigs under <paramref name="woods"/>'s care (a preset's leaf share thins them with the trees'); how many.</summary>
    public static int Build(Woods woods, LevelLayout level, WoodsDef def)
    {
        var chunks = new Dictionary<(int, int), List<(Transform3D, Color, Color)>>();
        var random = new Random(0x4ED6E);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        Color[] tints = Array.ConvertAll(def.HedgeColors, c => Color.FromHtml(c).SrgbToLinear());
        int count = 0;
        foreach (LevelPrimitive p in level.Primitives)
        {
            if (p.Role != PrimitiveRole.Wall || p.Kind != PrimitiveKind.Box || level.Materials[p.Material].Id != HedgeMaterial)
            {
                continue;
            }

            var basis = new Basis(new Quaternion(p.Rotation.X, p.Rotation.Y, p.Rotation.Z, p.Rotation.W));
            Vector3 centre = p.Center.ToGodot(), half = p.HalfExtents.ToGodot();
            // Its two long sides and its top (its ends too: they're where you walk through).
            (Vector3 Out, Vector3 Across, Vector3 Up, float O, float A, float U)[] faces =
            {
                (basis.X, basis.Z, basis.Y, half.X, half.Z, half.Y), (-basis.X, basis.Z, basis.Y, half.X, half.Z, half.Y),
                (basis.Z, basis.X, basis.Y, half.Z, half.X, half.Y), (-basis.Z, basis.X, basis.Y, half.Z, half.X, half.Y),
                (basis.Y, basis.X, basis.Z, half.Y, half.X, half.Z),
            };
            foreach ((Vector3 outward, Vector3 across, Vector3 up, float o, float a, float u) in faces)
            {
                bool top = outward.Y > 0.5f;
                int sprigs = (int)MathF.Round(4f * a * u * def.Hedge_perM2);
                for (int i = 0; i < sprigs; i++)
                {
                    float size = R(def.HedgeSprig_m[0], def.HedgeSprig_m[1]);
                    // A card leans out of the face by its tip: as far as it may stand out of it.
                    float lean = MathF.Asin(Mathf.Clamp(def.HedgeOut_m * R(0.5f, 1f) / (size * 0.5f), 0f, 0.95f));
                    Vector3 at = centre + outward * o + across * (a * R(-1f, 1f)) + up * (u * R(-1f, 1f));
                    float turn = R(0f, Mathf.Tau);
                    Vector3 flat = across * MathF.Cos(turn) + up * MathF.Sin(turn);
                    Vector3 tip = (flat * MathF.Cos(lean) + outward * MathF.Sin(lean)).Normalized();
                    Vector3 side = tip.Cross(outward).Normalized();
                    var placed = new Basis(side, tip, side.Cross(tip)).Scaled(Vector3.One * size);
                    // Lit by the face it's on, and by the sky; darker low down.
                    Vector3 normal = (outward + Vector3.Up * (top ? 0f : 0.45f) + flat * 0.25f).Normalized();
                    float light = R(0.8f, 1.12f) * (top ? 1.05f : Mathf.Lerp(0.72f, 1f, Mathf.Clamp((at.Y - centre.Y + u) / (2f * u), 0f, 1f)));
                    var key = ((int)MathF.Floor(at.X / ChunkSize), (int)MathF.Floor(at.Z / ChunkSize));
                    if (!chunks.TryGetValue(key, out var list))
                    {
                        chunks[key] = list = new List<(Transform3D, Color, Color)>();
                    }

                    Color tint = tints[random.Next(tints.Length)] * light;
                    list.Add((new Transform3D(placed, at), tint with { A = 1f }, new Color(normal.X, normal.Y, normal.Z, random.Next(2))));
                    count++;
                }
            }
        }

        if (count > 0)
        {
            woods.AddSprigs(chunks, def);
        }

        return count;
    }
}
