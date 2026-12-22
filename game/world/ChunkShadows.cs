using System.Collections.Generic;
using Godot;

namespace Pb.Game.World;

/// <summary>
/// The level's shadows on a phone, where draw calls cost most: everything solid in a chunk is drawn into the shadow map as
/// one surface, whatever its materials (a shadow has no colour), instead of one for each. The meshes you see then cast none.
/// </summary>
public sealed class ChunkShadows
{
    private readonly Dictionary<(int Cx, int Cz), (List<Vector3> Positions, List<Vector3> Normals)> _chunks = new();

    /// <summary>Adds triangles (three corners each, in the level's own coordinates) to a chunk's shadow.</summary>
    public void Add((int Cx, int Cz) chunk, IEnumerable<Vector3> positions, IEnumerable<Vector3> normals)
    {
        if (!_chunks.TryGetValue(chunk, out (List<Vector3> Positions, List<Vector3> Normals) all))
        {
            _chunks[chunk] = all = (new List<Vector3>(), new List<Vector3>());
        }

        all.Positions.AddRange(positions);
        all.Normals.AddRange(normals);
    }

    /// <summary>Puts a mesh that only casts a shadow under <paramref name="parent"/> for each chunk.</summary>
    public void Place(Node parent)
    {
        foreach (((int cx, int cz), (List<Vector3> positions, List<Vector3> normals)) in _chunks)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            var tool = new SurfaceTool();
            tool.CreateFromArrays(arrays);
            tool.Index();
            parent.AddChild(new MeshInstance3D
            {
                Name = $"Shadow_{cx}_{cz}",
                Mesh = ShapeMesh.WithLods(tool.Commit()),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
            });
        }

        _chunks.Clear();
    }
}
