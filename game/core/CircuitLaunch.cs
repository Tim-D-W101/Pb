using System;
using System.Linq;
using Pb.Game.Ui;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;

namespace Pb.Game.Core;

/// <summary>
/// Starting one circuit stop: the same session fields free play stores, plus the stop id and which run.
/// Free play clears the stop id, so a circuit round and a free-play round never share it.
/// </summary>
public static class CircuitLaunch
{
    /// <summary>The round a stop starts, once it's written into <see cref="GameSession"/>.</summary>
    public readonly record struct Round(AreaEntryDef Entry, PlaceSpec Place, GameMode Mode, int Size, ObjectiveChoice Objective, TierDef Tier);

    /// <summary>Stores <paramref name="stop"/> on <paramref name="solo"/> and returns what the loading card should say.</summary>
    public static Round Apply(GameData data, JourneyStop stop, bool solo)
    {
        AreaEntryDef entry = data.Areas.Areas.FirstOrDefault(a => a.Id == stop.LevelId)
            ?? throw new InvalidOperationException($"No area '{stop.LevelId}'.");
        if (!data.Levels.TryGetValue(stop.LevelId, out LevelLayout? level))
        {
            throw new InvalidOperationException($"No level '{stop.LevelId}'.");
        }

        PlaceSpec place = level.PlaceOf(stop.PlaceId);
        string modeId = solo ? JourneyBook.Solo : JourneyBook.Teams;
        GameMode mode = data.Config.Rules.FindMode(modeId)
            ?? throw new InvalidOperationException($"The rules have no {modeId} mode.");
        ObjectiveKind kind = solo ? stop.SoloObjective : stop.Objective;
        ObjectiveChoice objective = data.Config.Rules.Objectives.Find(kind)
            ?? throw new InvalidOperationException($"The rules have no {kind}.");
        TierDef tier = entry.Tiers.FirstOrDefault(t => t.Id == stop.TierId)
            ?? throw new InvalidOperationException($"{entry.DisplayName} has no difficulty '{stop.TierId}'.");
        int size = solo ? stop.SoloSize : stop.TeamSize;
        GameSession.LevelId = entry.Id;
        GameSession.PlaceId = place.Id;
        GameSession.ModeId = mode.Id;
        GameSession.Size = size;
        GameSession.TierId = tier.Id;
        GameSession.ObjectiveId = RecordBook.IdOf(kind);
        GameSession.StopId = stop.Id;
        GameSession.JourneySolo = solo;
        GameSession.ReturnTo = "circuit";
        return new Round(entry, place, mode, size, objective, tier);
    }

    /// <summary>The loading card's line, the same shape as free play's.</summary>
    public static string Line(Round round)
    {
        string what = round.Objective.Kind == ObjectiveKind.Eliminate ? "" : $" · {round.Objective.DisplayName}";
        return $"{round.Mode.DisplayName} · {ModeText.Size(round.Mode, round.Size)}{what} · {round.Tier.DisplayName}";
    }

    /// <summary>A circuit round is a round of yours, so the profile remembers it the way free play does.</summary>
    public static void Remember(GameData data, Round round)
    {
        RecordBook records = Profile.Load(data.Areas);
        records.Remember(round.Entry.Id, round.Place.Id, round.Mode.Id, round.Size, round.Tier.Id, RecordBook.IdOf(round.Objective.Kind));
        Profile.Save(records);
    }
}
