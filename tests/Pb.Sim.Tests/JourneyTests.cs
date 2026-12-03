using Pb.Sim.Data;
using Pb.Sim.Match;

namespace Pb.Sim.Tests;

/// <summary>The circuit (docs/journey.md): the ten stops load, and the save only moves when the open stop is won.</summary>
public class JourneyTests
{
    private static readonly string[] Ids =
    {
        "yard", "warehouse", "warehouse_case", "wagons", "gantry", "chambers", "docks_case", "theatre", "their_flag", "farm",
    };

    [Fact]
    public void The_shipped_circuit_is_ten_stops_the_places_can_play()
    {
        JourneyBook book = TestData.Data.Journey;
        Assert.Equal(Ids, book.Stops.Select(s => s.Id));
        Assert.Equal("yard", book.Stops[0].PlaceId);
        Assert.Equal(3, book.Stops[0].SoloSize);
        Assert.Equal(2, book.Stops[0].TeamSize);
        Assert.Equal("easy", book.Stops[0].TierId);
        Assert.Equal(ObjectiveKind.Retrieve, book.Stops[2].Objective);
        Assert.Equal(ObjectiveKind.Hold, book.Find("gantry")!.Objective);
        Assert.Equal(ObjectiveKind.Hold, book.Find("theatre")!.Objective);
        Assert.Equal(ObjectiveKind.Flag, book.Find("their_flag")!.Objective);
        Assert.Equal(ObjectiveKind.Eliminate, book.Find("their_flag")!.SoloObjective);
        Assert.Equal("whole", book.Find("their_flag")!.PlaceId);
        JourneyStop farm = book.Stops[^1];
        Assert.Equal("farm", farm.Id);
        Assert.Equal("thornwick_woods", farm.LevelId);
        Assert.Equal("farm", farm.PlaceId);
        Assert.Equal("hard", farm.TierId);
        Assert.Equal(ObjectiveKind.Eliminate, farm.Objective);
        Assert.Equal(ObjectiveKind.Eliminate, farm.SoloObjective);
        Assert.Equal(6, farm.SoloSize);
        Assert.Equal(3, farm.TeamSize);
    }

    [Fact]
    public void Winning_the_farm_finishes_that_run_and_not_the_other()
    {
        JourneyBook book = TestData.Data.Journey;
        var save = new JourneySave();
        for (int i = 0; i < book.Stops.Count - 1; i++)
        {
            book.Note(save, solo: true, book.Stops[i].Id, won: true);
        }

        Assert.Equal("farm", book.Open(save.Runs.Solo.Cleared)!.Id);
        book.Note(save, solo: true, "farm", won: false);
        Assert.Equal("farm", book.Open(save.Runs.Solo.Cleared)!.Id);

        // The team run has not started, so a farm win there does not count and does not finish it.
        book.Note(save, solo: false, "farm", won: true);
        Assert.Equal("yard", book.Open(save.Runs.Teams.Cleared)!.Id);
        Assert.Equal("farm", book.Open(save.Runs.Solo.Cleared)!.Id);

        Assert.False(book.Finishes(save.Runs.Solo.Cleared, "farm"));
        book.Note(save, solo: true, "farm", won: true);
        Assert.Null(book.Open(save.Runs.Solo.Cleared));
        Assert.True(book.Finishes(save.Runs.Solo.Cleared, "farm"));
        Assert.False(book.Finishes(save.Runs.Solo.Cleared, "yard"));
        Assert.Equal("yard", book.Open(save.Runs.Teams.Cleared)!.Id);
        Assert.False(book.Finishes(save.Runs.Teams.Cleared, "farm"));
        book.Note(save, solo: true, "farm", won: true);
        Assert.Equal(book.Stops.Count, save.Runs.Solo.Cleared.Count);
    }

    [Fact]
    public void A_stop_stays_locked_until_the_one_before_it_is_won()
    {
        JourneyBook book = TestData.Data.Journey;
        var save = new JourneySave();
        Assert.Equal("yard", book.Open(save.Runs.Solo.Cleared)!.Id);

        book.Note(save, solo: true, "warehouse", won: true);
        Assert.Equal("yard", book.Open(save.Runs.Solo.Cleared)!.Id);
        Assert.Empty(save.Runs.Solo.Cleared);

        book.Note(save, solo: true, "yard", won: false);
        Assert.Empty(save.Runs.Solo.Cleared);

        book.Note(save, solo: true, "yard", won: true);
        Assert.Equal(new[] { "yard" }, save.Runs.Solo.Cleared);
        Assert.Equal("warehouse", book.Open(save.Runs.Solo.Cleared)!.Id);

        book.Note(save, solo: true, "yard", won: true);
        Assert.Equal(new[] { "yard" }, save.Runs.Solo.Cleared);
    }

    [Fact]
    public void The_two_runs_do_not_unlock_each_other()
    {
        JourneyBook book = TestData.Data.Journey;
        var save = new JourneySave();
        book.Note(save, solo: true, "yard", won: true);
        book.Note(save, solo: true, "warehouse", won: true);
        Assert.Equal("warehouse_case", book.Open(save.Runs.Solo.Cleared)!.Id);
        Assert.Equal("yard", book.Open(save.Runs.Teams.Cleared)!.Id);
        Assert.Empty(save.Runs.Teams.Cleared);

        book.Note(save, solo: false, "yard", won: true);
        Assert.Equal(new[] { "yard", "warehouse" }, save.Runs.Solo.Cleared);
        Assert.Equal(new[] { "yard" }, save.Runs.Teams.Cleared);
    }

    [Fact]
    public void A_finished_run_and_a_save_round_trip()
    {
        JourneyBook book = TestData.Data.Journey;
        var save = new JourneySave();
        foreach (string id in Ids)
        {
            book.Note(save, solo: true, id, won: true);
        }

        Assert.Equal(Ids, save.Runs.Solo.Cleared);
        Assert.Null(book.Open(save.Runs.Solo.Cleared));
        book.Note(save, solo: true, "farm", won: true);
        Assert.Equal(10, save.Runs.Solo.Cleared.Count);

        JourneySave? again = JourneySave.FromJson(save.ToJson());
        Assert.NotNull(again);
        Assert.Equal(Ids, again.Runs.Solo.Cleared);
        Assert.Empty(again.Runs.Teams.Cleared);
        Assert.Equal(1, again.Version);

        Assert.Null(JourneySave.FromJson("{"));
        Assert.Null(JourneySave.FromJson(""));

        JourneySave? dirty = JourneySave.FromJson("""
            { "version": 1, "runs": { "solo": { "cleared": ["warehouse", "nope", "warehouse"] }, "teams": { "cleared": [] } } }
            """);
        Assert.NotNull(dirty);
        book.Clean(dirty);
        Assert.Equal(new[] { "warehouse" }, dirty.Runs.Solo.Cleared);
        Assert.Equal("yard", book.Open(dirty.Runs.Solo.Cleared)!.Id);
    }

    [Fact]
    public void A_stop_the_game_cannot_play_fails_to_load()
    {
        Expect("is not an area", s => s.Replace("\"level\": \"oxbarrow_works\"", "\"level\": \"no_such_works\"", StringComparison.Ordinal));
        Expect("is not a place", s => s.Replace("\"place\": \"yard\"", "\"place\": \"nowhere\"", StringComparison.Ordinal));
        Expect("is not a difficulty", s => s.Replace("\"tier\": \"easy\"", "\"tier\": \"nightmare\"", StringComparison.Ordinal));
        Expect("is not a size solo offers", s => s.Replace("\"solo\": 3", "\"solo\": 5", StringComparison.Ordinal));
        Expect("is not a size teams offers", s => s.Replace("\"teams\": 2", "\"teams\": 7", StringComparison.Ordinal));
        Expect("not played on your own", s => s.Replace("\"id\": \"yard\"", "\"id\": \"yard\"", StringComparison.Ordinal)
            .Replace("\"soloObjective\": \"eliminate\"", "\"soloObjective\": \"flag\"", StringComparison.Ordinal));
        Expect("has nowhere to hold", s => First(s, "\"objective\": \"eliminate\"", "\"objective\": \"hold\""));
        Expect("has nowhere to retrieve", s => First(s, "\"soloObjective\": \"eliminate\"", "\"soloObjective\": \"retrieve\""));
    }

    private static void Expect(string fragment, Func<string, string> edit)
    {
        var source = new EditedDataSource(TestData.Source).Edit(JourneyBook.FileName, edit);
        DataException ex = Assert.Throws<DataException>(() =>
            JourneyBook.Load(source, TestData.Data.Areas, TestData.Data.Levels, TestData.Data.Config.Rules));
        Assert.Contains(fragment, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>Replaces the first occurrence, so a later stop that really does offer it stays as it is.</summary>
    private static string First(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(at >= 0, from);
        return string.Concat(text.AsSpan(0, at), to, text.AsSpan(at + from.Length));
    }
}
