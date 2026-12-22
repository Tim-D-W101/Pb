using System.Numerics;
using Pb.Sim.AI;
using Pb.Sim.Events;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Pb.Sim.Players;
using Xunit.Abstractions;

namespace Pb.Sim.Tests;

/// <summary>Bots playing a front line (Phase 8): whole matches, and the parts they play in one.</summary>
[Collection(BotArenaCollection.Name)]
public class FrontLineBotTests
{
    private const int Second = 120;

    private readonly ITestOutputHelper _out;

    public FrontLineBotTests(ITestOutputHelper output)
    {
        _out = output;
    }

    private static FrontLineRules Rules => TestData.Config.Rules.FrontLine;

    /// <summary>
    /// Whole matches between even sides: they finish, they aren't stalemates (points are scored, by going forward), and
    /// people are sent back and come back all through them. The limits are far below what a dozen seeds measure (see the
    /// report), so another roll of the dice doesn't fail them.
    /// </summary>
    [Theory]
    [InlineData("oxbarrow_works", "yard", 4, 2)]
    [InlineData("rail_yard", "wagons", 3, 2)]
    [InlineData("thornwick_woods", "farm", 2, 2)]
    [InlineData("sports_ground", "whole", 4, 2)]
    [InlineData("sports_ground", "crossfire", 5, 2)]
    public void Even_sides_of_bots_finish_a_match_with_points_scored(string level, string place, int size, int seeds)
    {
        int points = 0, sentBack = 0;
        float minutes = 0f;
        for (ulong seed = 1; seed <= (ulong)seeds; seed++)
        {
            BotArena arena = BotArena.FrontLine(level, place, size, seed * 101);
            MatchState match = arena.Sim.Match!;
            arena.Run((int)((Rules.MatchTime + 120f) * Second), () => match.Phase == MatchPhase.Ended);
            FrontLineState front = match.FrontLine!;
            Assert.Equal(MatchPhase.Ended, match.Phase);
            Assert.True(match.Result.Reason is RoundEnd.FrontLineWon or RoundEnd.FrontLineTime, match.Result.Reason.ToString());
            int back = arena.Log.Count(e => e.Type == SimEventType.SentBack);
            _out.WriteLine($"{level}/{place} {size}v{size}, seed {seed * 101}: {match.Result.Reason}, side {match.Result.Winner}, " +
                           $"{front.Sides[0].Points}-{front.Sides[1].Points}, {back} sent back, {match.Elapsed:0} s");
            points += front.Sides[0].Points + front.Sides[1].Points;
            sentBack += back;
            minutes += match.Elapsed / 60f;

            // The books balance: every hit is somebody's trip back and somebody's hit.
            Assert.Equal(back, front.Sides[0].Hits + front.Sides[1].Hits);
            Assert.Equal(back, arena.Sim.Players.Sum(p => match.StatsFor(p.Id)!.TimesOut));
            Assert.Equal(front.Sides[0].Points + front.Sides[1].Points, arena.Log.Count(e => e.Type == SimEventType.PointScored));
            Assert.All(arena.Sim.Players, p => Assert.InRange(p.Marker.Paint.Loader, 0, front.Balls));
        }

        Assert.True(points >= seeds, $"{points} points in {seeds} matches: a stalemate");
        Assert.True(sentBack / minutes > 4f, $"{sentBack / minutes:0.0} sent back a minute: hardly a fight");
    }

    [Fact]
    public void The_same_seed_plays_the_same_match()
    {
        static (string Log, Vector3[] At, int Balls) Play()
        {
            BotArena arena = BotArena.FrontLine("oxbarrow_works", "yard", 3, 77);
            arena.Run(60 * Second);
            FrontLineState front = arena.Sim.Match!.FrontLine!;
            return (string.Join(' ', arena.Log.Where(e => e.Type != SimEventType.ShotFired).Select(e => $"{e.Tick}:{e.Type}:{e.PlayerId}:{e.TargetId}")) +
                    $" {front.Sides[0].Points}-{front.Sides[1].Points} {front.Sides[0].Hits}-{front.Sides[1].Hits}",
                arena.Sim.Players.Select(p => p.Position).ToArray(), arena.Sim.Players.Sum(p => p.Marker.Paint.Loader));
        }

        (string Log, Vector3[] At, int Balls) first = Play(), second = Play();
        Assert.Contains(nameof(SimEventType.SentBack), first.Log);
        Assert.Equal(first.Log, second.Log);
        Assert.Equal(first.At, second.At);
        Assert.Equal(first.Balls, second.Balls);
    }

    [Fact]
    public void At_the_go_most_press_and_some_guard_and_nobody_moves_before_it()
    {
        BotArena arena = BotArena.FrontLine("oxbarrow_works", "yard", 4, 5);
        Vector3[] starts = arena.Sim.Players.Select(p => p.Position).ToArray();
        arena.Run((int)(Rules.Countdown * Second) - 2);
        Assert.Equal(MatchPhase.Countdown, arena.Sim.Match!.Phase);
        Assert.All(arena.Sim.Players.Zip(starts), p => Assert.True(Vector3.Distance(p.First.Position, p.Second) < 0.001f));
        Assert.Equal(0, arena.Log.Count(e => e.Type == SimEventType.ShotFired));

        arena.Run(Second);
        FrontLineState front = arena.Sim.Match.FrontLine!;
        foreach (int team in new[] { 0, 1 })
        {
            BotBrain[] side = arena.Bots.Where(b => b.Self.Team == team).ToArray();
            Assert.Equal(1, side.Count(b => b.Front == FrontDuty.Guard)); // holdBackShare of four
            Assert.Equal(3, side.Count(b => b.Front == FrontDuty.Press));
            Assert.Equal(3, side.Where(b => b.Front == FrontDuty.Press).Select(b => b.FrontLane).Distinct().Count());
        }

        // Up the field they go; and once guardFor's up without a point (it starts over with one), so do the guards.
        arena.Run(8 * Second);
        Assert.True(arena.Sim.Players.Count(p => front.SideOf(p.Team).End.Ahead(p.Position) > 5f) >= 3, "hardly anyone has left their barrier");
        arena.Run(120 * Second, () => arena.Bots.All(b => b.Front != FrontDuty.Guard));
        Assert.DoesNotContain(arena.Bots, b => b.Front == FrontDuty.Guard);
    }

    [Fact]
    public void Nearly_out_of_paint_a_bot_goes_back_and_is_filled_up()
    {
        BotArena arena = BotArena.FrontLine("oxbarrow_works", "yard", 2, 9);
        arena.Run((int)(Rules.Countdown * Second) + 2);
        FrontLineState front = arena.Sim.Match!.FrontLine!;
        BotBrain bot = arena.Bots.First(b => b.Self.Team == 0);
        foreach (BotBrain other in arena.Bots.Where(b => b.Self.Team == 1))
        {
            arena.Sim.Withdraw(other.Self.Id);
            break; // one against them, so they aren't in the thick of it all the time
        }

        FrontLineEnd own = front.SideOf(0).End;
        Assert.True(arena.Squad.Grid.TrySnap(own.Middle + own.Forward * 12f, out Vector3 out12));
        bot.Self.Position = out12;
        bot.Self.Marker.Paint.Loader = 3;
        arena.Run(30 * Second, () => arena.Log.Any(e => e.Type is SimEventType.Refilled or SimEventType.PlayerBackIn && e.PlayerId == bot.Self.Id));
        Assert.Contains(arena.Log, e => e.Type is SimEventType.Refilled or SimEventType.PlayerBackIn && e.PlayerId == bot.Self.Id);
        Assert.True(bot.Self.Marker.Paint.Loader > 50);
    }

    [Fact]
    public void With_the_other_side_gone_from_it_a_bot_stands_behind_their_barrier_till_its_a_point()
    {
        BotArena arena = BotArena.FrontLine("oxbarrow_works", "yard", 2, 3);
        arena.Run((int)(Rules.Countdown * Second) + 2);
        FrontLineState front = arena.Sim.Match!.FrontLine!;
        foreach (BotBrain b in arena.Bots.Where(b => b.Self.Team == 1))
        {
            // Out for the whole of it.
            b.Self.Alive = false;
            b.Self.BackInTick = int.MaxValue;
        }

        arena.Run(40 * Second, () => front.Sides[0].Points > 0);
        Assert.Equal(1, front.Sides[0].Points);
        _out.WriteLine($"across an empty yard and a point in {arena.Sim.Match.Elapsed:0.0} s");
    }

    /// <summary>A hold needs no paint, and behind their barrier it keeps them out: a bot there doesn't go home to fill up.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public void Holding_the_other_barrier_a_bot_stays_for_the_point_however_little_paint_it_has(int loader)
    {
        BotArena arena = BotArena.FrontLine("oxbarrow_works", "yard", 2, 3);
        arena.Run((int)(Rules.Countdown * Second) + 2);
        FrontLineState front = arena.Sim.Match!.FrontLine!;
        foreach (BotBrain b in arena.Bots.Where(b => b.Self.Team == 1))
        {
            b.Self.Alive = false;
            b.Self.BackInTick = int.MaxValue;
        }

        BotBrain[] mine = arena.Bots.Where(b => b.Self.Team == 0).ToArray();
        arena.Sim.Withdraw(mine[1].Self.Id);
        Assert.True(arena.Squad.Grid.TrySnap(front.SideOf(1).End.AreaMiddle, out Vector3 inside));
        mine[0].Self.Position = inside;
        mine[0].Self.Marker.Paint.Loader = loader;
        arena.Run((int)((Rules.Hold + 1f) * Second), () => front.Sides[0].Points > 0);
        Assert.Equal(1, front.Sides[0].Points);
    }

    [Fact]
    public void Someone_standing_behind_their_barrier_is_gone_for()
    {
        BotArena arena = BotArena.FrontLine("oxbarrow_works", "yard", 2, 4);
        arena.Run((int)(Rules.Countdown * Second) + 3 * Second);
        FrontLineState front = arena.Sim.Match!.FrontLine!;
        BotBrain[] defenders = arena.Bots.Where(b => b.Self.Team == 1).ToArray();
        PlayerState intruder = arena.Sim.FindPlayer(0)!;
        Assert.True(arena.Squad.Grid.TrySnap(front.SideOf(1).End.AreaMiddle, out Vector3 inside));
        intruder.Position = inside;
        float[] from = defenders.Select(b => Vector3.Distance(b.Self.Position, inside)).ToArray();
        arena.Run(Second / 2, () => defenders.Any(b => b.Front == FrontDuty.Defend));
        Assert.Contains(defenders, b => b.Front == FrontDuty.Defend);
        arena.Run(3 * Second, () => !intruder.Alive);
        Assert.True(!intruder.Alive || defenders.Where((b, i) => Vector3.Distance(b.Self.Position, inside) < from[i] - 1f).Any(), "nobody turned back for them");
    }

    [Fact]
    public void A_front_line_plays_without_allocating_once_warm()
    {
        // The busiest there is, five a side; long enough for hits, comings back, and a point's restart.
        BotArena arena = BotArena.FrontLine("oxbarrow_works", "yard", 5, 21);
        arena.Log.Capacity = 60_000;
        arena.Run(60 * Second);
        int before = arena.Log.Count(e => e.Type == SimEventType.PlayerBackIn);
        long allocated = Allocations.During(() => arena.Run(20 * Second));
        Assert.True(arena.Log.Count(e => e.Type == SimEventType.PlayerBackIn) > before, "nobody came back in while it was measured");
        Assert.True(allocated == 0, $"{allocated} bytes allocated by ten bots over 20 s");
    }
}
