#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;
using Godot;
using Pb.Game.Core;
using Aabb = Pb.Sim.Collision.Aabb;
using Vector2 = Godot.Vector2;

namespace Pb.Game.World;

/// <summary>
/// A plan of where turf grows over a place, for <see cref="Turf"/>: how much of the ground it covers, how tall it stands and
/// how dry it is, a point every <see cref="TurfDef.MapCell_m"/>. Made from what the ground is there (presentation.jsonc
/// "turf"), less whatever low thing stands on it. Plain arithmetic, so a level makes it on another core while it builds.
/// </summary>
public sealed class TurfMap
{
    private readonly byte[] _bytes;

    private TurfMap(int width, int height, Vector2 from, float cell, byte[] bytes)
    {
        Width = width;
        Height = height;
        From = from;
        Cell = cell;
        _bytes = bytes;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The map's low corner (plan x, z) and the size of its squares.</summary>
    public Vector2 From { get; }

    public float Cell { get; }

    /// <summary>Red: how much of the ground the turf covers. Green: how tall it stands (half is its usual height). Blue: how dry it is.</summary>
    public Pixels Picture => new(Width, Height, Image.Format.Rgb8, _bytes);

    public static TurfMap Make(WeedField.IWeedGround ground, TurfDef def, float margin, float pickupClearance)
    {
        Aabb b = ground.Bounds;
        var from = new Vector2(b.Min.X - margin, b.Min.Z - margin);
        int width = Math.Max(1, (int)MathF.Ceiling((b.Max.X + margin - from.X) / def.MapCell_m));
        int height = Math.Max(1, (int)MathF.Ceiling((b.Max.Z + margin - from.Y) / def.MapCell_m));
        var bytes = new byte[width * height * 3];
        string last = "";
        TurfGroundDef? kind = null;
        for (int r = 0; r < height; r++)
        {
            float z = from.Y + (r + 0.5f) * def.MapCell_m;
            for (int c = 0; c < width; c++)
            {
                float x = from.X + (c + 0.5f) * def.MapCell_m;
                string material = ground.MaterialAt(x, z);
                if (!ReferenceEquals(material, last))
                {
                    last = material;
                    def.Grounds.TryGetValue(material, out kind);
                }

                if (kind is null)
                {
                    continue;
                }

                // Which ground it takes after wanders a little either side of where they meet, as the ground's own edges do:
                // grass thins out raggedly along a track, and never crosses onto what grows nothing (a floor, a road).
                float jx = CrackNetwork.Hash01(c / 2, r / 2, 0x7AF) - 0.5f + (CrackNetwork.Hash01(c, r, 0x7B0) - 0.5f) * 0.6f;
                float jz = CrackNetwork.Hash01(c / 2, r / 2, 0x7B1) - 0.5f + (CrackNetwork.Hash01(c, r, 0x7B2) - 0.5f) * 0.6f;
                if (!def.Grounds.TryGetValue(ground.MaterialAt(x + jx, z + jz), out TurfGroundDef? k))
                {
                    continue;
                }

                // Thinning out over the margin past the place, so it doesn't stop at a line.
                float past = MathF.Max(MathF.Max(b.Min.X - x, x - b.Max.X), MathF.Max(b.Min.Z - z, z - b.Max.Z));
                float inside = 1f - Math.Clamp(past / margin, 0f, 1f);
                int i = (r * width + c) * 3;
                bytes[i] = (byte)(255f * Math.Clamp(k.Cover * inside, 0f, 1f));
                bytes[i + 1] = (byte)(127.5f * Math.Clamp(k.Height * (past > 0f ? def.BeyondHeight : 1f), 0f, 2f));
                bytes[i + 2] = (byte)(255f * Math.Clamp(k.Dry, 0f, 1f));
            }
        }

        var map = new TurfMap(width, height, from, def.MapCell_m, bytes);
        // Nothing through a low slab, step or pallet (inside anything taller it can't be seen), nor over the pickups.
        foreach ((Vector2 centre, Vector2 across, Vector2 half) in ground.LowThings(def.HeightMax_m * 1.5f))
        {
            map.Clear(centre, across, half);
        }

        for (int r = 0; r < height; r++)
        {
            for (int c = 0; c < width; c++)
            {
                int i = (r * width + c) * 3;
                if (bytes[i] > 0 && ground.KeepClear(from.X + (c + 0.5f) * def.MapCell_m, from.Y + (r + 0.5f) * def.MapCell_m, pickupClearance))
                {
                    bytes[i] = 0;
                }
            }
        }

        return map;
    }

    /// <summary>Whether any turf grows in the plan rectangle.</summary>
    public bool Any(float x0, float z0, float x1, float z1)
    {
        int c0 = Math.Max(0, (int)((x0 - From.X) / Cell) - 1), c1 = Math.Min(Width - 1, (int)((x1 - From.X) / Cell) + 1);
        int r0 = Math.Max(0, (int)((z0 - From.Y) / Cell) - 1), r1 = Math.Min(Height - 1, (int)((z1 - From.Y) / Cell) + 1);
        for (int r = r0; r <= r1; r++)
        {
            for (int c = c0; c <= c1; c++)
            {
                if (_bytes[(r * Width + c) * 3] > 4)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Clears a turned rectangle: its middle, the way its first side runs, and half its sides.</summary>
    private void Clear(Vector2 centre, Vector2 across, Vector2 half)
    {
        var along = new Vector2(-across.Y, across.X);
        float reach = half.Length();
        int c0 = Math.Max(0, (int)((centre.X - reach - From.X) / Cell)), c1 = Math.Min(Width - 1, (int)((centre.X + reach - From.X) / Cell));
        int r0 = Math.Max(0, (int)((centre.Y - reach - From.Y) / Cell)), r1 = Math.Min(Height - 1, (int)((centre.Y + reach - From.Y) / Cell));
        for (int r = r0; r <= r1; r++)
        {
            for (int c = c0; c <= c1; c++)
            {
                var d = new Vector2(From.X + (c + 0.5f) * Cell, From.Y + (r + 0.5f) * Cell) - centre;
                if (MathF.Abs(d.Dot(across)) < half.X && MathF.Abs(d.Dot(along)) < half.Y)
                {
                    _bytes[(r * Width + c) * 3] = 0;
                }
            }
        }
    }
}
