using Godot;
using Pb.Sim.Match;

namespace Pb.Game.Core;

/// <summary>
/// How far the two circuit runs have got, in <c>user://journey.json</c>, beside the profile and not inside it.
/// The rules live in the sim's <see cref="JourneyBook"/>; this only reads and writes the file. An unreadable file is
/// set aside as journey.bad.json and the runs start afresh, so a broken save never stops the game.
/// </summary>
public static class JourneyProgress
{
    private const string Path = "user://journey.json";

    /// <summary>The saved runs, or a fresh pair.</summary>
    public static JourneySave Load()
    {
        if (!FileAccess.FileExists(Path))
        {
            return new JourneySave();
        }

        using FileAccess? file = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        JourneySave? save = file is null ? null : JourneySave.FromJson(file.GetAsText());
        if (save is not null)
        {
            return save;
        }

        GD.PushWarning($"Ignoring unreadable {Path}; it's kept as journey.bad.json");
        DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(Path), ProjectSettings.GlobalizePath("user://journey.bad.json"));
        return new JourneySave();
    }

    public static void Save(JourneySave save)
    {
        using FileAccess? file = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        if (file is null)
        {
            GD.PushWarning($"Couldn't save {Path}: {FileAccess.GetOpenError()}");
            return;
        }

        file.StoreString(save.ToJson());
    }

    /// <summary>Deletes the save, so a run starts from the yard. The circuit tour does this once, at the start.</summary>
    public static void Clear()
    {
        if (FileAccess.FileExists(Path))
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));
        }
    }

    /// <summary>
    /// A circuit round ended. A win of that run's open stop is appended; a loss, a re-win and a win of a stop that
    /// is not open yet leave the list. The other run is not touched.
    /// </summary>
    public static void Note(JourneyBook book, string stopId, bool solo, bool won)
    {
        JourneySave save = Load();
        book.Clean(save);
        book.Note(save, solo, stopId, won);
        Save(save);
    }
}
