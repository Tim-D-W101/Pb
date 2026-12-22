using Godot;

namespace Pb.Game.Player;

/// <summary>
/// How a closed hand lies on what it holds, for the players' hands (<see cref="CharacterVisual"/>) and your own in first
/// person (<see cref="ViewArms"/>): the gloves are all modelled closed round a bar (tools/art/players/glove.py).
/// </summary>
public static class Grasp
{
    /// <summary>
    /// The hand's turn on a bar: its thumb towards <paramref name="thumb"/> along the bar (+Z on a left hand, −Z on a right),
    /// the hand (+Y) as near along <paramref name="along"/> as the bar lets it, and +X out of the palm.
    /// </summary>
    public static Basis Turn(Vector3 thumb, Vector3 along, bool right)
    {
        thumb = thumb.Normalized();
        Vector3 y = (along - thumb * along.Dot(thumb)).Normalized();
        Vector3 z = right ? -thumb : thumb;
        return new Basis(y.Cross(z), y, z);
    }
}
