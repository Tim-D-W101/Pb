using System.Globalization;
using System.Text.Json;
using Pb.Sim.Data;

namespace Pb.Sim.Tests;

/// <summary>
/// The light each place is lit with (presentation.jsonc <c>lighting</c> and <c>lightingByPlace</c>, Phase 8). The game
/// checks every value when it starts; these hold what the owner asked of the look: every place bright, its shade never
/// blue, and no room so dark that someone across it is lost.
/// </summary>
public class LightingDataTests
{
    /// <summary>Places that aren't levels: the shooting range, the menu's picture, and the Sports Ground until it's in.</summary>
    private static readonly string[] OtherPlaces = { "training_ground", "menu", "sports_ground" };

    private static readonly JsonElement Root = JsonDocument.Parse(TestData.Source.ReadAllText("presentation.jsonc"),
        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement;

    private static JsonElement Base => Root.GetProperty("lighting");

    public static TheoryData<string> Places()
    {
        var places = new TheoryData<string>();
        foreach (JsonProperty place in Root.GetProperty("lightingByPlace").EnumerateObject())
        {
            places.Add(place.Name);
        }

        return places;
    }

    [Fact]
    public void Every_level_has_a_light_of_its_own_and_every_light_a_place()
    {
        string[] lit = Root.GetProperty("lightingByPlace").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Empty(TestData.Data.Levels.Keys.Except(lit));
        Assert.Empty(lit.Except(TestData.Data.Levels.Keys).Except(OtherPlaces));
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void A_place_only_changes_keys_the_light_has(string place) => OnlyKnown(Changes(place), Base, place);

    [Theory]
    [MemberData(nameof(Places))]
    public void The_shade_and_the_rooms_are_never_blue(string place)
    {
        foreach (string colour in new[] { At(place, "ambientColor").GetString()!, At(place, "rooms", "color").GetString()! })
        {
            Assert.True(Channel(colour, 0) >= Channel(colour, 2), $"{place}: {colour} is bluer than it's red");
        }
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void The_darkest_room_is_still_light_enough_to_see_across(string place) =>
        Assert.InRange(At(place, "rooms", "least").GetSingle(), 0.25f, 2f);

    [Fact]
    public void Rooms_with_extra_light_exist()
    {
        string[] rooms = TestData.Data.Levels.Values.SelectMany(l => l.Areas)
            .Where(a => a.Indoor).Select(a => a.Name).Distinct().ToArray();
        IEnumerable<string> named = Root.GetProperty("lightingByPlace").EnumerateObject().Select(p => p.Value).Append(Base)
            .Where(l => l.TryGetProperty("rooms", out JsonElement r) && r.TryGetProperty("extra", out _))
            .SelectMany(l => l.GetProperty("rooms").GetProperty("extra").EnumerateObject()).Select(e => e.Name);
        Assert.Empty(named.Except(rooms));
    }

    private static JsonElement Changes(string place) => Root.GetProperty("lightingByPlace").GetProperty(place);

    /// <summary>A value of a place's light: its own if it changes it, else the base's.</summary>
    private static JsonElement At(string place, params string[] path) => Find(Changes(place), path) ?? Find(Base, path)!.Value;

    private static JsonElement? Find(JsonElement from, string[] path)
    {
        foreach (string key in path)
        {
            if (!from.TryGetProperty(key, out from))
            {
                return null;
            }
        }

        return from;
    }

    private static void OnlyKnown(JsonElement changes, JsonElement whole, string where)
    {
        foreach (JsonProperty change in changes.EnumerateObject())
        {
            Assert.True(whole.TryGetProperty(change.Name, out JsonElement same), $"lighting has no '{change.Name}' ({where})");
            Assert.Equal(same.ValueKind, change.Value.ValueKind);
            // (The rooms with more light than the rest go by their names: Rooms_with_extra_light_exist checks those.)
            if (same.ValueKind == JsonValueKind.Object && change.Name != "extra")
            {
                OnlyKnown(change.Value, same, $"{where}.{change.Name}");
            }
        }
    }

    private static int Channel(string colour, int i) => int.Parse(colour.TrimStart('#').AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
