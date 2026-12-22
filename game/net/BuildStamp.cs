using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Godot;

namespace Pb.Game.Net;

/// <summary>
/// What a copy tells a host about itself, so only copies that play by the same rules play together: the build (the stamp
/// packaging writes into res://build.txt, the commit or tag the build came from; "dev" when run from the source) and a
/// hash of every data file. The stamp's second line is the day that commit was made, for people to read: the main menu
/// shows both (<see cref="Line"/>), so a PC and a phone can be seen to have the same build.
/// </summary>
public static class BuildStamp
{
    private const string Source = "dev";
    private static string[]? _stamp;
    private static string? _data;

    /// <summary>The build's version alone: what copies compare to know they're the same build.</summary>
    public static string Build => Stamp[0];

    /// <summary>The day the build's commit was made ("2026-12-22"), or null when run from the source.</summary>
    public static string? Date => Stamp.Length > 1 ? Stamp[1] : null;

    /// <summary>
    /// The build in words: "Build 9c6acd3, 2026-12-22", or that this is a run from the source. (A commit's whole name is
    /// cut to its first seven letters, as GitHub shows it.)
    /// </summary>
    public static string Line => Build == Source ? "Run from the source, not a numbered build"
        : $"Build {(Build.Length == 40 ? Build[..7] : Build)}{(Date is { } date ? $", {date}" : "")}";

    /// <summary>SHA-256 of every file under res://data, paths and contents, in order of path.</summary>
    public static string DataHash => _data ??= HashData();

    /// <summary>The stamp's lines (tools/package/build-stamp.sh): the version, then the date.</summary>
    private static string[] Stamp => _stamp ??= Read();

    private static string[] Read()
    {
        const string Path = "res://build.txt";
        string[] lines = FileAccess.FileExists(Path)
            ? FileAccess.GetFileAsString(Path).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            : Array.Empty<string>();
        return lines.Length > 0 ? lines : new[] { Source };
    }

    private static string HashData()
    {
        var files = new List<string>();
        Collect("res://data", files);
        files.Sort(StringComparer.Ordinal);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string path in files)
        {
            sha.AppendData(Encoding.UTF8.GetBytes(path));
            sha.AppendData(FileAccess.GetFileAsBytes(path));
        }

        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    private static void Collect(string dir, List<string> into)
    {
        using DirAccess? d = DirAccess.Open(dir);
        if (d is null)
        {
            return;
        }

        foreach (string file in d.GetFiles())
        {
            if (file.EndsWith(".jsonc", StringComparison.Ordinal) || file.EndsWith(".json", StringComparison.Ordinal))
            {
                into.Add(dir + "/" + file);
            }
        }

        foreach (string sub in d.GetDirectories())
        {
            Collect(dir + "/" + sub, into);
        }
    }
}
