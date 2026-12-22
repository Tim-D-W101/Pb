using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;

namespace Pb.Game.World;

/// <summary>
/// A vehicle modelled by script (tools/art/vehicles; Phase 8): its named parts' meshes and the material that draws them
/// (shaders/vehicle.gdshader), of which each vehicle has one of its own paint colour and number. Null without the art
/// (<c>--no-art</c>), where the shapes built in code are drawn instead.
/// </summary>
public sealed class VehicleModel
{
    private readonly Dictionary<string, Mesh> _parts = new(StringComparer.Ordinal);
    private Texture2D? _albedo, _normal, _masks;

    public Mesh? Part(string name) => _parts.GetValueOrDefault(name);

    /// <summary>The model at <paramref name="path"/>, or null if there isn't one or it lacks one of <paramref name="needed"/>.</summary>
    public static VehicleModel? Load(string? path, params string[] needed)
    {
        if (string.IsNullOrEmpty(path) || ArtFiles.Load<PackedScene>(path) is not { } scene)
        {
            return null;
        }

        var model = new VehicleModel();
        Node root = scene.Instantiate();
        foreach (Node node in root.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false))
        {
            if (node is MeshInstance3D { Mesh: { } mesh } part)
            {
                model._parts[part.Name] = mesh;
                if (model._albedo is null && mesh.SurfaceGetMaterial(0) is BaseMaterial3D source)
                {
                    model._albedo = source.AlbedoTexture;
                    model._normal = source.NormalTexture;
                    model._masks = source.RoughnessTexture;
                }
            }
        }

        root.Free();
        foreach (string name in needed)
        {
            if (!model._parts.ContainsKey(name))
            {
                GD.PushError($"{path} has no part '{name}'; the shape built in code is drawn instead");
                return null;
            }
        }

        return model;
    }

    /// <summary>A material that draws the model in this paint, with this number (from 0) on its discs.</summary>
    public ShaderMaterial Material(Color paint, int number = 0) => Material(_albedo, _normal, _masks, paint, number);

    /// <summary>The vehicles' material over these pictures.</summary>
    public static ShaderMaterial Material(Texture2D? albedo, Texture2D? normal, Texture2D? masks, Color paint, int number)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/vehicle.gdshader") };
        material.SetShaderParameter("albedo_tex", albedo!);
        material.SetShaderParameter("normal_tex", normal!);
        material.SetShaderParameter("masks_tex", masks!);
        material.SetShaderParameter("paint", paint);
        material.SetShaderParameter("number", number);
        return material;
    }
}
