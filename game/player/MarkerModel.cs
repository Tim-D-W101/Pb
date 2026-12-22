using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Core;

namespace Pb.Game.Player;

/// <summary>
/// The generated marker, loader and tank (one model, <c>presentation.jsonc</c> → <c>markerModel</c>):
/// in first person (<see cref="ViewModel"/>) and in every opponent's hands (<see cref="CharacterVisual"/>),
/// with the marker built in code (<see cref="MarkerShape"/>) as the fallback. The model's barrel points
/// along −X as imported; placed, it points down −Z, the way a marker's frame faces.
/// </summary>
public static class MarkerModel
{
    /// <summary>
    /// The model, turned so its barrel points down −Z with its muzzle at <paramref name="muzzle"/> in its
    /// parent's frame, at <paramref name="scale"/> times its real size; null when the art is missing.
    /// </summary>
    public static Node3D? Create(MarkerModelDef def, Vector3 muzzle, float scale = 1f)
    {
        if (ArtFiles.Load<PackedScene>(def.Model) is not { } scene)
        {
            return null;
        }

        Node3D model = scene.Instantiate<Node3D>();
        model.Name = "MarkerModel";
        // A quarter turn about up takes −X (the barrel) to −Z.
        Basis basis = new Basis(Vector3.Up, -Mathf.Pi / 2f).Scaled(Vector3.One * scale);
        model.Transform = new Transform3D(basis, muzzle - basis * Point(def.Muzzle_m));
        return model;
    }

    /// <summary>
    /// In a player's hands: the model's own pictures, its loader's shell in the side's colour (marker.gdshader), given off as
    /// light by <paramref name="glow"/> as their clothes' is.
    /// </summary>
    public static void Dress(Node3D model, MarkerModelDef def, Color side, float glow)
    {
        var shader = GD.Load<Shader>("res://shaders/marker.gdshader");
        foreach (MeshInstance3D mesh in Meshes(model))
        {
            for (int i = 0; i < mesh.GetSurfaceOverrideMaterialCount(); i++)
            {
                if (mesh.Mesh?.SurfaceGetMaterial(i) is not BaseMaterial3D source)
                {
                    continue;
                }

                var material = new ShaderMaterial { Shader = shader };
                material.SetShaderParameter("albedo_tex", source.AlbedoTexture);
                material.SetShaderParameter("orm_tex", source.RoughnessTexture);
                material.SetShaderParameter("normal_tex", source.NormalTexture);
                material.SetShaderParameter("team_glow", glow);
                ColourLoader(material, model, mesh, def, side);
                mesh.SetSurfaceOverrideMaterial(i, material);
            }
        }
    }

    /// <summary>The meshes at and under <paramref name="root"/>.</summary>
    public static IEnumerable<MeshInstance3D> Meshes(Node root) =>
        root.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false).Prepend(root).OfType<MeshInstance3D>();

    /// <summary>Tells a marker's material where on <paramref name="mesh"/> its loader is, and what colour to make it.</summary>
    public static void ColourLoader(ShaderMaterial material, Node3D model, Node3D mesh, MarkerModelDef def, Color side)
    {
        // The mesh in the model's own frame, as imported: how high each of its points is there.
        Transform3D at = Transform3D.Identity;
        for (Node3D? node = mesh; node is not null && node != model; node = node.GetParent() as Node3D)
        {
            at = node.Transform * at;
        }

        material.SetShaderParameter("loader_from", new Vector4(at.Basis.X.Y, at.Basis.Y.Y, at.Basis.Z.Y, at.Origin.Y - def.LoaderFrom_m));
        material.SetShaderParameter("loader_color", new Color(side, def.LoaderColor));
    }

    /// <summary>A point on the model (as imported, metres) in the frame <see cref="Create"/> placed it in.</summary>
    public static Vector3 Point(Node3D model, float[] point) => model.Transform * Point(point);

    /// <summary>A direction on the model (as imported) in the frame <see cref="Create"/> placed it in.</summary>
    public static Vector3 Direction(Node3D model, float[] direction) => (model.Transform.Basis * Point(direction)).Normalized();

    private static Vector3 Point(float[] p) => new(p[0], p[1], p[2]);
}
