using Godot;

namespace Pb.Game.Core;

/// <summary>
/// A phone's vibration (Phase 7): a buzz when a ball puts you out, a shorter and lighter one when yours puts someone
/// else out. The device is asked only on a phone or a tablet (a computer has nothing to shake), and only while
/// Settings, Controls, Vibration is on; a request is counted either way, so a demo on a computer can check they're made.
/// </summary>
public static class Haptics
{
    /// <summary>How many buzzes have been asked for: when you were hit, and when your ball put someone out.</summary>
    public static int HitAsked { get; private set; }

    public static int LandedAsked { get; private set; }

    /// <summary>A ball has put you out.</summary>
    public static void Hit(TouchHapticsDef def, GameSettings settings)
    {
        if (Buzz(def.Hit, settings))
        {
            HitAsked++;
        }
    }

    /// <summary>Your ball has put someone out.</summary>
    public static void Landed(TouchHapticsDef def, GameSettings settings)
    {
        if (Buzz(def.Landed, settings))
        {
            LandedAsked++;
        }
    }

    private static bool Buzz(TouchBuzzDef buzz, GameSettings settings)
    {
        if (!settings.Vibration || buzz.Length_ms <= 0)
        {
            return false;
        }

        if (OS.HasFeature("mobile"))
        {
            Input.VibrateHandheld(buzz.Length_ms, buzz.Strength);
        }

        return true;
    }
}
