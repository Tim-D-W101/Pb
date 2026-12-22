using System;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;

namespace Pb.Game.Player;

/// <summary>
/// Your own arms in first person (Phase 8; made by tools/art/hands.sh): the trigger hand closed on the pistol grip, the other
/// round the foregrip, in gloves and a jersey with your side's colour. Refilling, the support hand lets go of the foregrip,
/// goes down out of view for a pod, comes up with it, tips it into the loader and goes back, in step with the sim's refill.
/// Its frame is the marker's (<see cref="ViewModel"/>'s). Without the art, <see cref="HandShape"/>'s coded hands do it instead.
/// </summary>
public partial class ViewArms : Node3D
{
    private ViewModelDef _def = null!;
    private Node3D _support = null!;
    private Node3D _pod = null!;
    private Transform3D _holding;
    private Transform3D _pouring;

    /// <summary>Where the pod's mouth is as it pours, and which way it points (this node's frame).</summary>
    public Vector3 Mouth { get; private set; }

    public Vector3 Pour { get; private set; }

    /// <summary>
    /// The arms on <paramref name="marker"/> (as <see cref="MarkerModel.Create"/> placed it), or null when their art is missing.
    /// </summary>
    /// <param name="dress">Gives a mesh its view-model materials (its own pictures, your side's colour).</param>
    /// <param name="pod">Makes the pod your support hand brings up: along +Z, its mouth <see cref="ViewModelRefillDef.PodAbove_m"/> past the hand.</param>
    public static ViewArms? TryCreate(ViewModelDef def, MarkerModelDef markerModel, Node3D marker, Action<Node3D> dress, Func<Node3D> pod)
    {
        if (ArtFiles.Load<PackedScene>(def.Arms) is not { } scene)
        {
            return null;
        }

        Node3D model = scene.Instantiate<Node3D>();
        if (model.FindChild("trigger", owned: false) is not Node3D trigger || model.FindChild("support", owned: false) is not Node3D support)
        {
            GD.PushWarning($"{def.Arms} has no trigger and support arm; the coded hands are used");
            model.Free();
            return null;
        }

        var arms = new ViewArms { Name = "Arms", _def = def, _support = support };
        foreach (Node3D arm in new[] { trigger, support })
        {
            arm.GetParent()?.RemoveChild(arm);
            arm.Owner = null;
            arms.AddChild(arm);
        }

        model.Free();
        Vector3 size = Vector3.One * markerModel.ViewScale;
        Transform3D Held(float[] at, float[] up, float[] along, bool right) => new(
            Grasp.Turn(MarkerModel.Direction(marker, up), ViewModel.MarkerPoint(Validator.ToVector3(along)), right).Scaled(size),
            MarkerModel.Point(marker, at));
        trigger.Transform = Held(markerModel.TriggerHold_m, markerModel.TriggerHoldUp, def.TriggerAlong, right: true);
        arms._holding = Held(markerModel.SupportHold_m, markerModel.SupportHoldUp, def.SupportAlong, right: false);

        // Tipping a pod in: held round its middle, thumb towards its mouth, the mouth over the loader.
        ViewModelRefillDef refill = def.Refill;
        arms.Mouth = MarkerModel.Point(marker, refill.Mouth_m);
        arms.Pour = ViewModel.MarkerPoint(Validator.ToVector3(refill.Pour)).Normalized();
        Basis pouring = Grasp.Turn(arms.Pour, ViewModel.MarkerPoint(Validator.ToVector3(refill.Along)), right: false).Scaled(size);
        arms._pouring = new Transform3D(pouring, arms.Mouth - pouring.Z * refill.PodAbove_m);
        support.Transform = arms._holding;
        dress(trigger);
        dress(support);
        arms._pod = pod();
        arms._pod.Visible = false;
        support.AddChild(arms._pod);
        return arms;
    }

    /// <summary>
    /// The support arm this far through a refill (<paramref name="f"/>, 0-1; 1 when there isn't one), <paramref name="time"/> for the
    /// shake as it pours. True while paint is running out of the pod.
    /// </summary>
    public bool Pose(float f, float time)
    {
        ViewModelRefillDef refill = _def.Refill;
        Vector3 away = ViewModel.MarkerPoint(Validator.ToVector3(refill.Away_m));
        // Off the foregrip, down out of view, up with the pod; then the same backwards.
        float off = Mathf.SmoothStep(0f, refill.Gone, f) * (1f - Mathf.SmoothStep(1f - refill.Gone, 1f, f));
        float up = Mathf.SmoothStep(refill.Gone, refill.Pouring, f) * (1f - Mathf.SmoothStep(refill.Poured, 1f - refill.Gone, f));
        bool pod = f > refill.Gone && f < 1f - refill.Gone;
        Transform3D from = pod ? _pouring : _holding;
        float gone = pod ? 1f - up : off;
        float shake = pod ? Mathf.Sin(time * 21f) * refill.Shake_m * Mathf.SmoothStep(0.85f, 1f, up) : 0f;
        // Going down it turns off what it held, the wrist leading.
        var turned = new Basis(Vector3.Back, Mathf.DegToRad(refill.AwayTurn_deg) * gone);
        _support.Transform = new Transform3D(turned * from.Basis, from.Origin + away * gone + Pour * shake);
        _pod.Visible = pod;
        return pod && up > 0.97f;
    }
}
