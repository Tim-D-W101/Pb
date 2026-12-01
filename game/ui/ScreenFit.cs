using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace Pb.Game.Ui;

/// <summary>
/// Whether a screen of the interface fits the screen it's on, for the runs that check a phone's (the menus' touch demo,
/// and the round tour for a round's own screens): its buttons in reach, nothing past the right edge and, by touch, no key
/// named for what a finger does.
/// </summary>
public static class ScreenFit
{
    public static bool OnScreen(Control control)
    {
        Rect2 r = control.GetGlobalRect();
        Vector2 screen = TouchUi.Screen;
        return r.Position.X >= -1f && r.Position.Y >= -1f && r.End.X <= screen.X + 1f && r.End.Y <= screen.Y + 1f;
    }

    /// <summary>
    /// The buttons under <paramref name="screen"/> that are off the screen: those not in a page that scrolls to them, or
    /// (<paramref name="strict"/>) any.
    /// </summary>
    public static string? OffScreen(Node screen, bool strict = false)
    {
        string[] off = screen.FindChildren("*", nameof(Button), owned: false).OfType<Button>()
            .Where(b => b.IsVisibleInTree() && !OnScreen(b) && (strict || ScrollOf(b) is null)).Select(b => b.Text).ToArray();
        return off.Length > 0 ? $"off the screen: {string.Join(", ", off)}" : null;
    }

    /// <summary>The page that scrolls <paramref name="control"/>, if it's in one.</summary>
    public static ScrollContainer? ScrollOf(Control control)
    {
        for (Node? n = control.GetParent(); n is not null; n = n.GetParent())
        {
            if (n is ScrollContainer scroll)
            {
                return scroll;
            }
        }

        return null;
    }

    /// <summary>What's wider than the screen: a page wider than its scroller (it'd be cut off), or anything past the right edge.</summary>
    public static string? TooWide(Node screen)
    {
        var wide = new List<string>();
        foreach (ScrollContainer scroll in screen.FindChildren("*", nameof(ScrollContainer), owned: false).OfType<ScrollContainer>().Where(s => s.IsVisibleInTree()))
        {
            if (scroll.GetChildCount() > 0 && scroll.GetChild(0) is Control content && content.GetCombinedMinimumSize().X > scroll.Size.X + 1f &&
                scroll.HorizontalScrollMode == ScrollContainer.ScrollMode.Disabled)
            {
                wide.Add($"{scroll.Name} needs {content.GetCombinedMinimumSize().X:0} px of {scroll.Size.X:0}");
            }
        }

        // The pages scroll up and down only: anything past the right edge can't be reached.
        float right = TouchUi.Screen.X + 1f;
        foreach (Control c in screen.FindChildren("*", nameof(Control), owned: false).OfType<Control>().Where(c => c.IsVisibleInTree() && c is Button or LineEdit or Label))
        {
            if (c.GetGlobalRect().End.X > right)
            {
                wide.Add($"{(c is Button b ? b.Text : c.Name)} past the right edge ({c.GetGlobalRect().End.X:0} of {TouchUi.Screen.X:0})");
            }
        }

        return wide.Count > 0 ? string.Join(", ", wide.Take(6)) : null;
    }

    /// <summary>
    /// The words on show under <paramref name="screen"/> that name a key ("Next player (Space)", "press R to refill",
    /// "(Enter; Esc to leave it)"): on a phone there's none to press, so nothing should.
    /// </summary>
    public static string? KeysNamed(Node screen)
    {
        var named = new List<string>();
        foreach (Control c in screen.FindChildren("*", nameof(Control), owned: false).OfType<Control>().Where(c => c.IsVisibleInTree()))
        {
            string? words = c switch { Button b => b.Text, Label l => l.Text, LineEdit e => e.PlaceholderText, _ => null };
            if (words is { Length: > 0 } && KeyName.IsMatch(words))
            {
                named.Add($"\"{words.ReplaceLineEndings(" ")}\"");
            }
        }

        return named.Count > 0 ? $"names a key: {string.Join(", ", named.Take(6))}" : null;
    }

    /// <summary>"(Space)", "(Enter; Esc to leave it)", "(X)", "(Q/E)", "(F2)", "press R".</summary>
    private static readonly Regex KeyName =
        new(@"\((Space|Enter|Esc|Tab|Shift|Ctrl|Alt)\b[^)]*\)|\(([A-Z]|[A-Z]/[A-Z]|F\d{1,2})\)|\b[Pp]ress (the )?[A-Z0-9][A-Za-z0-9]*\b", RegexOptions.CultureInvariant);
}
