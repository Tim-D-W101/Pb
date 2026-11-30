using System.Linq;
using Godot;

namespace Pb.Game.Core;

/// <summary>
/// A demo's pictures (Phase 7): the screen as each of its steps ends, saved as <c>DIR/NN-step-name.png</c> at the
/// window's own size, when the run is drawn and names a folder for them. Movie Maker films at the project's 1600 × 900
/// whatever the window is, so a phone-shaped picture comes from these.
/// </summary>
public static class StepShots
{
    /// <param name="arg">The folder's argument (<c>--touch-shots</c>, <c>--demo-shots</c>).</param>
    public static void Take(Node node, string arg, int index, string step)
    {
        if (Args.Value(arg) is not { Length: > 0 } dir || DisplayServer.GetName() == "headless")
        {
            return;
        }

        DirAccess.MakeDirRecursiveAbsolute(dir);
        string slug = new(step.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        node.GetViewport().GetTexture().GetImage().SavePng($"{dir}/{index:00}-{slug}.png");
    }
}
