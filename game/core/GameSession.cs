namespace Pb.Game.Core;

/// <summary>
/// What the menus chose, carried across scene changes: the area (its level), the place in it, the mode,
/// size, objective and difficulty tier to play. Empty when a scene is run directly (the level then takes its
/// options from the command line, or picks the first area, the whole of it, the first mode at its default
/// size, and "normal").
/// </summary>
public static class GameSession
{
    public static string? LevelId { get; set; }

    /// <summary>Where in the area (its level's "places"); null for the first, the whole of it.</summary>
    public static string? PlaceId { get; set; }

    public static string? TierId { get; set; }

    public static string? ModeId { get; set; }

    /// <summary>The size for <see cref="ModeId"/>: opponents (solo), players (free-for-all) or players a side (teams).</summary>
    public static int? Size { get; set; }

    /// <summary>Front line: how many paintballs everyone leaves their barrier with (null: the rules' first pick).</summary>
    public static int? Balls { get; set; }

    /// <summary>"eliminate", "retrieve", "hold", "flag" or "escort" (solo and teams; free-for-all is always eliminate).</summary>
    public static string? ObjectiveId { get; set; }

    /// <summary>The circuit stop this round is, or null for free play and for a game with others.</summary>
    public static string? StopId { get; set; }

    /// <summary>Which circuit run, when <see cref="StopId"/> is set: on your own, or with a side.</summary>
    public static bool JourneySolo { get; set; } = true;

    /// <summary>The menu to open on returning to the main scene ("levels" after free play, "circuit" after a circuit round, "speed" after the speed test).</summary>
    public static string? ReturnTo { get; set; }

    /// <summary>
    /// The next round starts as soon as it's built, without its briefing: you asked for the round you've just played again.
    /// Read, and put back, as that round is set up.
    /// </summary>
    public static bool StraightIn { get; set; }

    /// <summary>
    /// The next level to load runs the speed test (<see cref="SpeedTest"/>) on the round speedtest.jsonc names, whatever
    /// the menus last chose. Read, and put back, as that level is set up.
    /// </summary>
    public static bool SpeedTest { get; set; }

    /// <summary>Something to tell you back at the menu (why a game with others ended).</summary>
    public static string? Notice { get; set; }

    public const string MainScene = "res://scenes/Main.tscn";

    public const string LevelScene = "res://scenes/Level.tscn";

    public const string RangeScene = "res://scenes/Range.tscn";

    /// <summary>Playing with others: who's in, between rounds.</summary>
    public const string LobbyScene = "res://scenes/Lobby.tscn";

    /// <summary>The dedicated server (-- --server).</summary>
    public const string ServerScene = "res://scenes/Server.tscn";
}
