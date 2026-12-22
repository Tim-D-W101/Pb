using System;
using System.Collections.Generic;
using Godot;

namespace Pb.Game.Player;

/// <summary>
/// A plain shape that casts a player's (or their marker's) shadow in place of the mesh that's drawn, on the graphics presets
/// that ask for it (<c>playerShadowCell_m</c>, the phone's): a phone's one shadow map has a dot every 8 cm or so, and drawing
/// eight players of some 10,000 triangles each into it cost more than drawing the players. It's the mesh's own shape with the
/// points in each little cube of it drawn together to their middle, so it lies just inside the mesh, and it bends with the
/// same bones. Made the first time a preset wants it, once for each model.
/// </summary>
public partial class ShadowShape : MeshInstance3D
{
    private static readonly Dictionary<(string Model, float Cell), ArrayMesh> Made = new();
    private static readonly List<ShadowShape> Standing = new();
    private static float _cell;

    private MeshInstance3D _drawn = null!;
    private string _model = "";
    private float _unit = 1f;
    private bool _alone;

    /// <summary>Has a shape cast <paramref name="drawn"/>'s shadow from now on, whenever the preset asks for one.</summary>
    /// <param name="model">What tells this mesh from any other: its model's path.</param>
    /// <param name="unit">How long one of the mesh's units is (m).</param>
    public static void Behind(MeshInstance3D drawn, string model, float unit)
    {
        if (drawn.Mesh is null || drawn.GetParent() is not { } parent)
        {
            return;
        }

        var shape = new ShadowShape
        {
            Name = NameFor(drawn), Transform = drawn.Transform, Skin = drawn.Skin, Skeleton = drawn.Skeleton, Visible = false,
            CastShadow = ShadowCastingSetting.ShadowsOnly, _drawn = drawn, _model = $"{model}/{drawn.Name}", _unit = Mathf.Max(unit, 1e-5f),
            // Thin parts are drawn together to one face: it casts from both sides.
            MaterialOverride = new StandardMaterial3D { CullMode = BaseMaterial3D.CullModeEnum.Disabled },
        };
        parent.AddChild(shape);
    }

    /// <summary>The shape that casts <paramref name="drawn"/>'s shadow, if it was given one.</summary>
    public static ShadowShape? Of(GeometryInstance3D drawn) => drawn.GetParent()?.GetNodeOrNull<ShadowShape>(NameFor(drawn));

    /// <summary>The preset's size of cube (m; 0 has every mesh cast its own shadow), for the shapes there are and any to come.</summary>
    public static void Use(float cell_m)
    {
        if (cell_m == _cell)
        {
            return;
        }

        _cell = cell_m;
        foreach (ShadowShape shape in Standing)
        {
            shape.Apply();
        }
    }

    /// <summary>Whether only the shadow is to be seen (your own body in first person).</summary>
    public bool Alone
    {
        get => _alone;
        set
        {
            _alone = value;
            Apply();
        }
    }

    public override void _EnterTree()
    {
        Standing.Add(this);
        Apply();
    }

    public override void _ExitTree() => Standing.Remove(this);

    private static string NameFor(Node drawn) => drawn.Name + "Shadow";

    private void Apply()
    {
        bool stands = _cell > 0f;
        if (stands)
        {
            if (!Made.TryGetValue((_model, _cell), out ArrayMesh? shape))
            {
                Made[(_model, _cell)] = shape = Simplify(_drawn.Mesh, _cell / _unit);
                GD.Print($"Shadow shape of {_model}: {Triangles(shape)} triangles for its {Triangles(_drawn.Mesh)}");
            }

            Mesh = shape;
        }

        Visible = stands;
        _drawn.Visible = !(stands && _alone);
        _drawn.CastShadow = stands ? ShadowCastingSetting.Off : _alone ? ShadowCastingSetting.ShadowsOnly : ShadowCastingSetting.On;
    }

    private static int Triangles(Mesh mesh)
    {
        int count = 0;
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            count += mesh.SurfaceGetArrays(surface)[(int)ArrayMesh.ArrayType.Index].AsInt32Array().Length / 3;
        }

        return count;
    }

    /// <summary><paramref name="mesh"/> with the points in each cube of <paramref name="cell"/> (its own units) drawn together to their middle.</summary>
    private static ArrayMesh Simplify(Mesh mesh, float cell)
    {
        var simple = new ArrayMesh();
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
            Vector3[] points = arrays[(int)ArrayMesh.ArrayType.Vertex].AsVector3Array();
            int[] corners = arrays[(int)ArrayMesh.ArrayType.Index].AsInt32Array();
            Variant boned = arrays[(int)ArrayMesh.ArrayType.Bones];
            int[] bones = boned.VariantType == Variant.Type.Nil ? Array.Empty<int>() : boned.AsInt32Array();
            float[] weights = bones.Length == 0 ? Array.Empty<float>() : arrays[(int)ArrayMesh.ArrayType.Weights].AsFloat32Array();
            int per = points.Length == 0 ? 0 : bones.Length / points.Length;

            var cubes = new Dictionary<Vector3I, int>();
            var cubeOf = new int[points.Length];
            var sums = new List<Vector3>();
            var counts = new List<int>();
            for (int i = 0; i < points.Length; i++)
            {
                var cube = (Vector3I)(points[i] / cell).Floor();
                if (!cubes.TryGetValue(cube, out int at))
                {
                    cubes[cube] = at = sums.Count;
                    sums.Add(Vector3.Zero);
                    counts.Add(0);
                }

                cubeOf[i] = at;
                sums[at] += points[i];
                counts[at]++;
            }

            // Each cube's point follows the bones of the mesh's point nearest it.
            var middles = new Vector3[sums.Count];
            var nearest = new int[sums.Count];
            var off = new float[sums.Count];
            for (int c = 0; c < middles.Length; c++)
            {
                middles[c] = sums[c] / counts[c];
                off[c] = float.MaxValue;
            }

            for (int i = 0; i < points.Length; i++)
            {
                int c = cubeOf[i];
                float d = points[i].DistanceSquaredTo(middles[c]);
                if (d < off[c])
                {
                    (off[c], nearest[c]) = (d, i);
                }
            }

            var kept = new List<int>();
            var seen = new HashSet<(int, int, int)>();
            for (int t = 0; t + 2 < corners.Length; t += 3)
            {
                int a = cubeOf[corners[t]], b = cubeOf[corners[t + 1]], c = cubeOf[corners[t + 2]];
                if (a == b || b == c || c == a)
                {
                    continue;
                }

                int low = Math.Min(a, Math.Min(b, c)), high = Math.Max(a, Math.Max(b, c));
                if (seen.Add((low, a + b + c - low - high, high)))
                {
                    kept.AddRange(new[] { a, b, c });
                }
            }

            if (kept.Count == 0)
            {
                continue;
            }

            var made = new Godot.Collections.Array();
            made.Resize((int)ArrayMesh.ArrayType.Max);
            made[(int)ArrayMesh.ArrayType.Vertex] = middles;
            made[(int)ArrayMesh.ArrayType.Index] = kept.ToArray();
            ArrayMesh.ArrayFormat flags = 0;
            if (per > 0)
            {
                var boneOf = new int[middles.Length * per];
                var weightOf = new float[middles.Length * per];
                for (int c = 0; c < middles.Length; c++)
                {
                    Array.Copy(bones, nearest[c] * per, boneOf, c * per, per);
                    Array.Copy(weights, nearest[c] * per, weightOf, c * per, per);
                }

                made[(int)ArrayMesh.ArrayType.Bones] = boneOf;
                made[(int)ArrayMesh.ArrayType.Weights] = weightOf;
                flags = per == 8 ? ArrayMesh.ArrayFormat.FlagUse8BoneWeights : 0;
            }

            simple.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, made, flags: flags);
        }

        return simple;
    }
}
