using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Level;

namespace Pb.Game.World;

/// <summary>
/// The props drawn by a model, gathered up as the level is built and then placed a chunk at a time: every sandbag wall of
/// one chunk is one MultiMesh, so a row of twenty costs a phone one draw call, not twenty.
/// </summary>
public sealed class PropModels
{
    private readonly float _chunk;
    private readonly Dictionary<string, List<(Mesh Mesh, Transform3D At)>?> _parts = new(StringComparer.Ordinal);
    private readonly Dictionary<(Mesh Mesh, ShaderMaterial? Paint, int Cx, int Cz), List<Transform3D>> _placed = new();

    /// <summary>The materials of the models that come in colours of their own, by model and colour, and how many of each model are placed.</summary>
    private readonly Dictionary<(string Model, string Colour), ShaderMaterial?> _paints = new();
    private readonly Dictionary<string, int> _painted = new(StringComparer.Ordinal);

    public PropModels(float chunk) => _chunk = chunk;

    /// <summary>Adds a prop. False if its model doesn't load: something else must draw it.</summary>
    public bool Add(PropInstance prop)
    {
        string? path = prop.Type.Def.Model;
        if (string.IsNullOrWhiteSpace(path) || Parts(path) is not { } parts)
        {
            return false;
        }

        var turned = new Basis(Vector3.Up, prop.Yaw);
        float[]? offset = prop.Type.Def.ModelOffset_m;
        Vector3 at = prop.Position.ToGodot() + (offset is { Length: 3 } ? turned * new Vector3(offset[0], offset[1], offset[2]) : Vector3.Zero);
        var place = new Transform3D((turned * new Basis(Vector3.Up, Mathf.DegToRad(prop.Type.Def.ModelYaw_deg))).Scaled(Vector3.One * prop.Type.Def.ModelScale), at);
        ShaderMaterial? paint = PaintFor(path, prop.Type.Def.ModelPaints);
        foreach ((Mesh mesh, Transform3D within) in parts)
        {
            var key = (mesh, paint, (int)MathF.Floor(at.X / _chunk), (int)MathF.Floor(at.Z / _chunk));
            if (!_placed.TryGetValue(key, out List<Transform3D>? list))
            {
                _placed[key] = list = new List<Transform3D>();
            }

            list.Add(place * within);
        }

        return true;
    }

    /// <summary>Puts everything added into the level under <paramref name="parent"/>.</summary>
    public void Place(Node parent)
    {
        foreach (((Mesh mesh, ShaderMaterial? paint, int cx, int cz), List<Transform3D> list) in _placed)
        {
            // Placed round the middle of the group, so its distance (and with it the model's level of detail) is right.
            Vector3 middle = Vector3.Zero;
            foreach (Transform3D t in list)
            {
                middle += t.Origin / list.Count;
            }

            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = list.Count };
            for (int i = 0; i < list.Count; i++)
            {
                many.SetInstanceTransform(i, new Transform3D(list[i].Basis, list[i].Origin - middle));
            }

            parent.AddChild(new MultiMeshInstance3D { Name = $"Models_{cx}_{cz}", Multimesh = many, MaterialOverride = paint, Position = middle }, forceReadableName: true);
        }

        _placed.Clear();
    }

    /// <summary>
    /// The material that draws a model made by script (<see cref="VehicleModel"/>) in the next of its paint colours, one for
    /// each model and colour; null for a model that comes as it is.
    /// </summary>
    private ShaderMaterial? PaintFor(string path, string[]? colours)
    {
        if (colours is not { Length: > 0 })
        {
            return null;
        }

        int placed = _painted.GetValueOrDefault(path);
        _painted[path] = placed + 1;
        string colour = colours[placed % colours.Length];
        if (!_paints.TryGetValue((path, colour), out ShaderMaterial? material))
        {
            material = VehicleModel.Load(path)?.Material(new Color(colour));
            _paints[(path, colour)] = material;
        }

        return material;
    }

    /// <summary>The meshes in a model's scene and where each sits in it, or null if the model doesn't load.</summary>
    private List<(Mesh Mesh, Transform3D At)>? Parts(string path)
    {
        if (_parts.TryGetValue(path, out List<(Mesh Mesh, Transform3D At)>? known))
        {
            return known;
        }

        List<(Mesh Mesh, Transform3D At)>? parts = null;
        if (ArtFiles.Load<PackedScene>(path) is { } scene)
        {
            parts = new List<(Mesh Mesh, Transform3D At)>();
            Node root = scene.Instantiate();
            Gather(root, Transform3D.Identity, parts);
            root.Free();
        }

        _parts[path] = parts;
        return parts;
    }

    private static void Gather(Node node, Transform3D above, List<(Mesh Mesh, Transform3D At)> parts)
    {
        Transform3D here = node is Node3D placed ? above * placed.Transform : above;
        if (node is MeshInstance3D { Mesh: { } mesh })
        {
            parts.Add((mesh, here));
        }

        foreach (Node child in node.GetChildren())
        {
            Gather(child, here, parts);
        }
    }
}
