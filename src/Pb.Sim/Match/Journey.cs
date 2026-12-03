using System.Text.Json;
using System.Text.Json.Serialization;
using Pb.Sim.Data;
using Pb.Sim.Level;

namespace Pb.Sim.Match;

/// <summary>
/// The circuit (<c>game/data/journey.jsonc</c>): ten stops, in order, each a round the game already has.
/// Free play is not this. Two runs are kept apart, so clearing a stop on your own leaves it locked with a side.
/// Engine-free, so the rules are tested here. The game writes <see cref="JourneySave"/> when a circuit round ends.
/// </summary>
public sealed class JourneyBook
{
    /// <summary>The data file, beside the other files under game/data.</summary>
    public const string FileName = "journey.jsonc";

    /// <summary>The run you play on your own (the solo mode).</summary>
    public const string Solo = "solo";

    /// <summary>The run you play with a side (the teams mode).</summary>
    public const string Teams = "teams";

    private readonly Dictionary<string, JourneyStop> _byId;

    private JourneyBook(IReadOnlyList<JourneyStop> stops)
    {
        Stops = stops;
        _byId = new Dictionary<string, JourneyStop>(stops.Count, StringComparer.Ordinal);
        foreach (JourneyStop stop in stops)
        {
            _byId[stop.Id] = stop;
        }
    }

    public IReadOnlyList<JourneyStop> Stops { get; }

    public JourneyStop? Find(string id) => _byId.TryGetValue(id, out JourneyStop? stop) ? stop : null;

    /// <summary>
    /// Reads <see cref="FileName"/> and checks every stop against the areas, the places and the rules.
    /// A stop that names something the game does not have, or a retrieve or a hold whose place has no spot, fails the load.
    /// </summary>
    public static JourneyBook Load(IDataSource source, AreaListDef areas, IReadOnlyDictionary<string, LevelLayout> levels, MatchRules rules)
    {
        JourneyDef def = Jsonc.Load<JourneyDef>(source, FileName);
        var errors = new List<string>();
        GameMode? solo = rules.FindMode(Solo);
        GameMode? teams = rules.FindMode(Teams);
        if (solo is null)
        {
            errors.Add("stops: the rules have no solo mode");
        }

        if (teams is null)
        {
            errors.Add("stops: the rules have no teams mode");
        }

        var stops = new List<JourneyStop>(def.Stops.Length);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < def.Stops.Length; i++)
        {
            JourneyStopDef stop = def.Stops[i];
            string at = $"stops[{i}]";
            if (!seen.Add(stop.Id))
            {
                errors.Add($"{at}.id: '{stop.Id}' is already a stop");
            }

            AreaEntryDef? area = null;
            foreach (AreaEntryDef entry in areas.Areas)
            {
                if (entry.Id == stop.Level)
                {
                    area = entry;
                    break;
                }
            }

            if (area is null)
            {
                errors.Add($"{at}.level: '{stop.Level}' is not an area");
                continue;
            }

            if (!levels.TryGetValue(stop.Level, out LevelLayout? level))
            {
                errors.Add($"{at}.level: '{stop.Level}' has no level");
                continue;
            }

            PlaceSpec? place = null;
            foreach (PlaceSpec candidate in level.Places)
            {
                if (candidate.Id == stop.Place)
                {
                    place = candidate;
                    break;
                }
            }

            if (place is null)
            {
                errors.Add($"{at}.place: '{stop.Place}' is not a place in {stop.Level}");
                continue;
            }

            bool tier = false;
            foreach (TierDef t in area.Tiers)
            {
                if (t.Id == stop.Tier)
                {
                    tier = true;
                    break;
                }
            }

            if (!tier)
            {
                errors.Add($"{at}.tier: '{stop.Tier}' is not a difficulty of {stop.Level}");
            }

            if (solo is not null && !solo.Sizes.Contains(stop.Solo))
            {
                errors.Add($"{at}.solo: {stop.Solo} is not a size solo offers");
            }

            if (teams is not null && !teams.Sizes.Contains(stop.Teams))
            {
                errors.Add($"{at}.teams: {stop.Teams} is not a size teams offers");
            }

            CheckObjective(errors, rules, level, place, at, nameof(JourneyStopDef.Objective), stop.Objective, MatchModeKind.Teams);
            CheckObjective(errors, rules, level, place, at, nameof(JourneyStopDef.SoloObjective), stop.SoloObjective, MatchModeKind.Solo);
            stops.Add(new JourneyStop
            {
                Id = stop.Id,
                Name = stop.Name,
                LevelId = stop.Level,
                PlaceId = stop.Place,
                TierId = stop.Tier,
                Objective = stop.Objective,
                SoloObjective = stop.SoloObjective,
                SoloSize = stop.Solo,
                TeamSize = stop.Teams,
            });
        }

        if (errors.Count > 0)
        {
            throw new DataException(FileName, errors);
        }

        return new JourneyBook(stops);
    }

    /// <summary>The first stop not in <paramref name="cleared"/>, or null when the run is finished.</summary>
    public JourneyStop? Open(IReadOnlyList<string> cleared)
    {
        foreach (JourneyStop stop in Stops)
        {
            if (!Contains(cleared, stop.Id))
            {
                return stop;
            }
        }

        return null;
    }

    /// <summary>
    /// A win of <paramref name="stopId"/> finished the run: it is the last stop, and the run has nothing left to open.
    /// Replaying an earlier stop after that does not. The win has already been written into <paramref name="cleared"/>.
    /// </summary>
    public bool Finishes(IReadOnlyList<string> cleared, string stopId) =>
        Stops.Count > 0 && Stops[^1].Id == stopId && Open(cleared) is null;

    /// <summary>
    /// A finished round on <paramref name="run"/> (solo or teams). A win of that run's open stop appends it.
    /// A loss leaves the list, and so does winning a stop already cleared, or one that is not open yet.
    /// The other run is not touched.
    /// </summary>
    public void Note(JourneySave save, bool solo, string stopId, bool won)
    {
        if (!won || Find(stopId) is null)
        {
            return;
        }

        List<string> cleared = solo ? save.Runs.Solo.Cleared : save.Runs.Teams.Cleared;
        if (Contains(cleared, stopId) || Open(cleared)?.Id != stopId)
        {
            return;
        }

        cleared.Add(stopId);
    }

    /// <summary>Drops ids the book does not have, and a second copy of one it does, keeping the order.</summary>
    public void Clean(JourneySave save)
    {
        Trim(save.Runs.Solo.Cleared);
        Trim(save.Runs.Teams.Cleared);
    }

    private void Trim(List<string> cleared)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        cleared.RemoveAll(id => Find(id) is null || !seen.Add(id));
    }

    private static bool Contains(IReadOnlyList<string> cleared, string id)
    {
        for (int i = 0; i < cleared.Count; i++)
        {
            if (cleared[i] == id)
            {
                return true;
            }
        }

        return false;
    }

    private static void CheckObjective(List<string> errors, MatchRules rules, LevelLayout level, PlaceSpec place, string at, string property,
        ObjectiveKind kind, MatchModeKind mode)
    {
        string key = Jsonc.KeyOf(property);
        ObjectiveChoice? choice = rules.Objectives.Find(kind);
        if (choice is null)
        {
            errors.Add($"{at}.{key}: {kind} is not an objective the game offers");
            return;
        }

        if (!choice.PlayableIn(mode))
        {
            errors.Add($"{at}.{key}: {kind} is not played {(mode == MatchModeKind.Solo ? "on your own" : "with a side")}");
            return;
        }

        LevelObjectives offered = place.Whole ? level.Objectives : level.ForPlace(place).Objectives;
        if (!offered.Offers(kind))
        {
            errors.Add($"{at}.{key}: {place.Id} has nowhere to {kind.ToString().ToLowerInvariant()}");
        }
    }
}

/// <summary>One stop, resolved against the data.</summary>
public sealed class JourneyStop
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string LevelId { get; init; }

    public required string PlaceId { get; init; }

    public required string TierId { get; init; }

    /// <summary>What you do with a side.</summary>
    public required ObjectiveKind Objective { get; init; }

    /// <summary>What you do on your own (flag is teams only, so that stop is last one standing).</summary>
    public required ObjectiveKind SoloObjective { get; init; }

    /// <summary>Opponents, on your own.</summary>
    public required int SoloSize { get; init; }

    /// <summary>Players a side.</summary>
    public required int TeamSize { get; init; }
}

/// <summary>The circuit as it's written in journey.jsonc.</summary>
public sealed class JourneyDef : IValidatable
{
    public JourneyStopDef[] Stops { get; set; } = Array.Empty<JourneyStopDef>();

    public void Validate(Validator v)
    {
        if (Stops.Length == 0)
        {
            v.Error(nameof(Stops), "must list at least one stop");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Stops.Length; i++)
        {
            Stops[i].Validate(v.Item(nameof(Stops), i));
            if (!seen.Add(Stops[i].Id))
            {
                v.Error(nameof(Stops), $"'{Stops[i].Id}' is listed twice");
            }
        }
    }
}

/// <summary>One stop in the file. Every number and name lives here, not in code.</summary>
public sealed class JourneyStopDef : IValidatable
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string Level { get; set; } = "";

    public string Place { get; set; } = "";

    /// <summary>What you do with a side.</summary>
    public ObjectiveKind Objective { get; set; }

    /// <summary>What you do on your own.</summary>
    public ObjectiveKind SoloObjective { get; set; }

    public string Tier { get; set; } = "";

    /// <summary>Opponents, on your own.</summary>
    public int Solo { get; set; }

    /// <summary>Players a side.</summary>
    public int Teams { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Id), Id);
        v.NotEmpty(nameof(Name), Name);
        v.NotEmpty(nameof(Level), Level);
        v.NotEmpty(nameof(Place), Place);
        v.NotEmpty(nameof(Tier), Tier);
        v.Positive(nameof(Solo), Solo);
        v.Positive(nameof(Teams), Teams);
    }
}

/// <summary>One run's cleared stops, in the order they were won.</summary>
public sealed class JourneyRunSave
{
    public List<string> Cleared { get; set; } = new();
}

/// <summary>The two runs, kept apart.</summary>
public sealed class JourneyRunsSave
{
    public JourneyRunSave Solo { get; set; } = new();

    public JourneyRunSave Teams { get; set; } = new();
}

/// <summary>
/// <c>user://journey.json</c>, beside the profile and not inside it. Version 1. A file that can't be read
/// comes back null and the caller starts afresh. The book, not this file, decides what a win does.
/// </summary>
public sealed class JourneySave
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public int Version { get; set; } = 1;

    public JourneyRunsSave Runs { get; set; } = new();

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>The save in <paramref name="json"/>, or null if it can't be read.</summary>
    public static JourneySave? FromJson(string json)
    {
        try
        {
            JourneySave? data = JsonSerializer.Deserialize<JourneySave>(json, Json);
            if (data is null)
            {
                return null;
            }

            data.Runs ??= new JourneyRunsSave();
            data.Runs.Solo ??= new JourneyRunSave();
            data.Runs.Teams ??= new JourneyRunSave();
            data.Runs.Solo.Cleared ??= new List<string>();
            data.Runs.Teams.Cleared ??= new List<string>();
            data.Runs.Solo.Cleared.RemoveAll(string.IsNullOrEmpty);
            data.Runs.Teams.Cleared.RemoveAll(string.IsNullOrEmpty);
            data.Version = 1;
            return data;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
