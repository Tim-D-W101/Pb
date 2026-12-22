using System.Numerics;
using Pb.Net.Lobby;
using Pb.Net.Packing;
using Pb.Net.Protocol;
using Pb.Net.Transport;
using Pb.Sim;
using Pb.Sim.AI;
using Pb.Sim.Collision;
using Pb.Sim.Core;
using Pb.Sim.Data;
using Pb.Sim.Events;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Pb.Sim.Players;
using Pb.Sim.Tests;

namespace Pb.Net.Tests;

/// <summary>The front line mode (Phase 8) played with others: its round as cast, and the countdown, points, trips back and paint on every copy.</summary>
public class FrontLineNetTests
{
    private const int Second = 120;
    private static readonly LagSettings Ping100 = new() { RoundTrip_ms = 100f };

    private static FrontLineRules Rules => TestData.Config.Rules.FrontLine;

    private static GameMode Mode => TestData.Config.Rules.FindMode("frontline")!;

    private static readonly LevelLayout Yard = TestData.Data.Levels["oxbarrow_works"].ForRound(Mode, "yard");

    [Theory]
    [InlineData(1, 0, 100)]
    [InlineData(2, 50, 50)]
    public void A_front_line_is_cast_with_each_side_behind_its_own_barrier_on_the_modes_clock_and_paint(int round, int asked, int balls)
    {
        NavGrid grid = NavGrid.Build(Yard, TestData.Data.Bots.Navigation);
        var world = new CollisionWorld();
        Yard.BuildCollision(world);
        CoverSet cover = CoverSet.Build(Yard, grid, TestData.Config.Movement.StandEyeHeight, TestData.Config.Movement.CrouchEyeHeight);
        ObjectiveChoice hold = TestData.Config.Rules.Objectives.Find(ObjectiveKind.Hold)!;
        TierDef tier = TestData.Data.Areas.Areas.Single(a => a.Id == "oxbarrow_works").Tiers[1];
        string[] callsigns = { "Kestrel", "Magpie", "Heron", "Rook", "Wren", "Plover", "Shrike", "Lapwing", "Dunlin", "Merlin" };
        CastRound cast = RoundCasting.Cast(Yard, cover, world, TestData.Config, TestData.Data.Bots, Mode, 4, hold, tier,
            new[] { new Person("Ada", Side: 0), new Person("Bo", Side: 1), new Person("Cy", Side: 1) }, 5, round, callsigns, "oxbarrow_works", "yard", balls: asked);
        RoundSetupMessage setup = cast.Setup;
        Assert.Equal((ObjectiveKind.Eliminate, Rules.MatchTime, 0, 0, false, balls),
            (setup.Objective, setup.TimeLimit, setup.StartPods, setup.BotPods, setup.Pickups, setup.Balls));
        Assert.Equal((4, 4), (setup.Roster.Count(e => e.Team == 0), setup.Roster.Count(e => e.Team == 1)));
        Assert.Equal(1, setup.Roster.Count(e => e.Person && e.Team == 0));

        // Every copy builds the same front line from it, the sides at the same ends as the starts were dealt for.
        SimWorld sim = RoundWorld.Build(TestData.Config, setup, Yard);
        FrontLineState front = sim.Match!.FrontLine!;
        Assert.Equal(balls, front.Balls);
        Assert.All(sim.Players, p =>
        {
            Assert.True(front.BehindOwn(p), $"{p.Name} starts at {p.Position}, not behind their own barrier");
            Assert.Equal(balls, p.Marker.Paint.Loader);
        });
        Assert.Equal(sim.Players.Count, sim.Players.Select(p => p.Position).Distinct().Count());
    }

    [Fact]
    public void A_players_front_line_numbers_come_back_on_the_copys_own_clock()
    {
        var sim = new SimWorld(TestData.Config, 7);
        sim.LoadLevel(Yard);
        PlayerState p = sim.AddPlayer(0, 0, Yard.FrontLine!.Ends[0].AreaMiddle, 0f);
        sim.AddPlayer(1, 1, Yard.FrontLine.Ends[1].AreaMiddle, 0f);
        sim.StartMatch(MatchSetup.ForFrontLine(Rules, 0));
        p.TimesOut = 4;
        p.RefillTime = Rules.Refill * 0.5f;
        p.BackInTick = 1300;
        p.ShieldUntilTick = 1720;
        p.Marker.Paint.Loader = 37;
        var grid = new PositionQuant(Yard.Bounds);
        var fields = new uint[PuppetFields.Count];
        PuppetFields.Capture(p, grid, fields, sim.Match!.FrontLine);
        PlayerState copy = new SimWorld(TestData.Config).AddPlayer(0, 0, Vector3.Zero, 0f);
        PuppetFields.FrontLine(copy, fields, Rules, ticksOn: -200, own: false);
        Assert.Equal((4, 1100, 1520, 37), (copy.TimesOut, copy.BackInTick, copy.ShieldUntilTick, copy.Marker.Paint.Loader));
        Assert.Equal(p.RefillTime, copy.RefillTime, 1);

        // In, unshielded: neither is counted. A copy's own paint is its own prediction's business.
        p.BackInTick = p.ShieldUntilTick = -1;
        PuppetFields.Capture(p, grid, fields, sim.Match.FrontLine);
        copy.Marker.Paint.Loader = 12;
        PuppetFields.FrontLine(copy, fields, Rules, ticksOn: 50, own: true);
        Assert.Equal((-1, -1, 12), (copy.BackInTick, copy.ShieldUntilTick, copy.Marker.Paint.Loader));
    }

    /// <summary>A round on the yard: bot 0 on one side, the person of <paramref name="lag"/> (player 1) and bot 2 on the other, all behind their barriers.</summary>
    private static (NetRig Rig, RigClient Copy) Round(LagSettings? lag, float timeLimit = 300f)
    {
        var rig = new NetRig { Level = Yard };
        RigClient a = rig.Join("A", lag);
        rig.Run(30);
        FrontLineSite site = Yard.FrontLine!;
        FrontLineEnd ours = site.Ends[site.EndOf(0, 7)], theirs = site.Ends[site.EndOf(1, 7)]; // (the rig's rounds have seed 7)
        Vector3 bot = ours.Start(0, 1, Rules.StartBehind, Rules.StartSpacing);
        Vector3 me = theirs.Start(0, 2, Rules.StartBehind, Rules.StartSpacing), mate = theirs.Start(1, 2, Rules.StartBehind, Rules.StartSpacing);
        rig.StartRound("frontline", timeLimit, (0, 0, false, bot.X, bot.Z), (1, 1, true, me.X, me.Z), (2, 1, false, mate.X, mate.Z));
        rig.GoLive();
        return (rig, a);
    }

    [Fact]
    public void The_countdown_holds_a_copy_still_and_lets_it_go_with_the_server()
    {
        (NetRig rig, RigClient a) = Round(Ping100);
        PlayerState onServer = rig.Sim!.FindPlayer(1)!, me = a.Session!.Local!;
        Vector3 start = onServer.Position;
        a.Script = (t, p) => new InputCommand { Tick = t, Yaw = 1f, Move = new Vector2(0f, 1f), Buttons = t % 2 == 0 ? InputButtons.Fire : InputButtons.None };
        rig.Run((int)((Rules.Countdown - 0.5f) * Second));
        Assert.Equal((MatchPhase.Countdown, MatchPhase.Countdown), (rig.Sim.Match!.Phase, a.Sim!.Match!.Phase));
        Assert.True(Vector3.Distance(start, me.Position) < 0.02f && Vector3.Distance(start, onServer.Position) < 0.02f, "it moved before the go");
        Assert.Equal((100, 100), (me.Marker.Paint.Loader, onServer.Marker.Paint.Loader));
        Assert.InRange(a.Sim.Match.FrontLine!.CountdownLeft, 0.4f, 0.8f); // (behind the server by half the round trip, and what's drawn is later still)
        Assert.Equal(1f, me.Yaw, 2);

        rig.Run(2 * Second);
        Assert.Equal(MatchPhase.Live, a.Sim.Match.Phase);
        Assert.True(Vector3.Distance(start, me.Position) > 1f);
        Assert.Equal(Enumerable.Range(1, (int)Rules.Countdown).Reverse(), a.Events.Where(e => e.Type == SimEventType.CountdownTick).Select(e => e.Extra));

        // It fires its own paint at once, and has fired as many as the server says it has.
        a.Script = null;
        rig.Run(Second);
        Assert.True(me.Marker.Paint.Loader < 100);
        Assert.Equal(onServer.Marker.Paint.Loader, me.Marker.Paint.Loader);
    }

    /// <summary>Aims <paramref name="shooter"/> at <paramref name="target"/>'s chest, firing every so often while <paramref name="fire"/>.</summary>
    private static InputCommand Shoot(int tick, PlayerState shooter, PlayerState target, bool fire)
    {
        (float yaw, float pitch) = ViewAngles.FromDirection(target.Position + new Vector3(0f, 1.15f, 0f) - shooter.EyePosition);
        return new InputCommand { Tick = tick, Yaw = yaw, Pitch = pitch, Buttons = fire && tick % 12 == 0 ? InputButtons.Fire : InputButtons.None };
    }

    [Fact]
    public void Hit_a_copy_counts_down_and_comes_back_in_where_the_server_puts_it_and_is_predicted_again()
    {
        (NetRig rig, RigClient a) = Round(Ping100);
        rig.Run((int)((Rules.Countdown + 0.5f) * Second));
        PlayerState onServer = rig.Sim!.FindPlayer(1)!, shooter = rig.Sim.FindPlayer(0)!;
        FrontLineEnd own = rig.Sim.Match!.FrontLine!.SideOf(1).End;
        Vector3 start = onServer.Position;

        // Out in front of its barrier (put there by the server, a correction to the copy), and hit.
        onServer.Position = own.Middle + own.Forward * 3f;
        rig.Run(Second / 2);
        shooter.Position = onServer.Position + new Vector3(1.6f, 0f, 0f);
        rig.BotScript = (t, p) => p.Id == 0 ? Shoot(t, p, onServer, onServer.Alive) : new InputCommand { Tick = t, Yaw = p.Yaw, Pitch = p.Pitch };
        rig.Run(3 * Second, () => !onServer.Alive);
        Assert.False(onServer.Alive, "the bot should have hit A");
        rig.BotScript = null;
        shooter.Position = rig.Sim.Match.FrontLine.SideOf(0).End.AreaMiddle;

        rig.Run(Second / 2);
        PlayerState me = a.Session!.Local!;
        Assert.True(a.Session.Following);
        Assert.False(me.Alive);
        float left = FrontLineState.BackInAfter(onServer, rig.Sim.Tick, rig.Sim.Dt), shown = FrontLineState.BackInAfter(me, a.Sim!.Tick, a.Sim.Dt);
        Assert.InRange(shown, left - 0.15f, left + 0.15f);
        Assert.Single(a.Events, e => e.Type == SimEventType.SentBack && e.TargetId == 1);
        Assert.Equal((1, 1), (a.Sim.Match!.FrontLine!.Sides[0].Hits, me.TimesOut));

        // Back in on its start, full and shielded, and walking from there at once.
        rig.Run((int)(Rules.SendBack * Second) + Second / 2, () => a.Events.Any(e => e.Type == SimEventType.PlayerBackIn && e.PlayerId == 1));
        SimEvent back = Assert.Single(a.Events, e => e.Type == SimEventType.PlayerBackIn && e.PlayerId == 1);
        Assert.True(Vector3.Distance(back.Position, start) < 0.05f, $"back in at {back.Position}, not {start}");
        Assert.True(me.Alive && !a.Session.Following);
        Assert.Equal(100, me.Marker.Paint.Loader);
        Assert.InRange(FrontLineState.ShieldLeft(me, a.Sim.Tick, a.Sim.Dt), Rules.Shield - 0.4f, Rules.Shield + 0.1f);
        int corrections = a.Session.Corrections;
        a.Script = (t, p) => new InputCommand { Tick = t, Yaw = own.Yaw + MathF.PI * 0.5f, Move = new Vector2(0f, 1f), Buttons = InputButtons.Walk };
        rig.Run(Second);
        a.Script = null;
        rig.Run(Second / 2);
        Assert.True(Vector3.Distance(me.Position, start) > 1.5f, $"A should be walking again, at {me.Position}");
        Assert.True(Vector3.Distance(me.Position, onServer.Position) < 0.05f, $"{Vector3.Distance(me.Position, onServer.Position) * 100f:0} cm from where the server has A");
        Assert.True(a.Session.Corrections - corrections <= 1, $"{a.Session.Corrections - corrections} corrections after coming back in");
    }

    [Fact]
    public void Points_and_holds_stand_the_same_on_every_copy_and_a_point_puts_everyone_back()
    {
        (NetRig rig, RigClient a) = Round(Ping100);
        rig.Run((int)((Rules.Countdown + 0.5f) * Second));
        FrontLineState front = rig.Sim!.Match!.FrontLine!, copy = a.Sim!.Match!.FrontLine!;
        FrontLineEnd theirs = front.SideOf(1).End;
        PlayerState me = a.Session!.Local!;
        Vector3 myStart = me.Position, botStart = rig.Sim.FindPlayer(0)!.Position;
        for (int point = 1; point <= Rules.PointsToWin; point++)
        {
            rig.Sim.FindPlayer(0)!.Position = theirs.AreaMiddle;
            rig.Sim.FindPlayer(1)!.Position = theirs.Middle + theirs.Forward * 6f;
            rig.Sim.FindPlayer(2)!.Position = theirs.Middle + theirs.Forward * 6f + theirs.Across * 2f;
            rig.Run(2 * Second);
            Assert.Equal(0, copy.Holder);
            Assert.InRange(copy.Sides[0].Holding, 1.6f, 2.05f);
            rig.Run((int)((Rules.Hold - 1f) * Second), () => a.Events.Count(e => e.Type == SimEventType.PointScored) == point);
            Assert.Equal((point, point, 0), (front.Sides[0].Points, copy.Sides[0].Points, copy.LastScorer));
            rig.Run(Second / 4);
            if (point < Rules.PointsToWin)
            {
                Assert.Equal(MatchPhase.Countdown, a.Sim.Match.Phase);
                Assert.True(Vector3.Distance(me.Position, myStart) < 0.05f, $"at {me.Position} after the point, not back at {myStart}");
                Assert.True(Vector3.Distance(a.Sim.FindPlayer(0)!.Position, botStart) < 0.1f);
                rig.Run((int)((Rules.CountdownAfterPoint + 0.5f) * Second));
                Assert.Equal(MatchPhase.Live, a.Sim.Match.Phase);
            }
        }

        rig.Run(Second);
        Assert.Equal(MatchPhase.Ended, a.Sim.Match.Phase);
        Assert.Equal(rig.Sim.Match.Result, a.Sim.Match.Result);
        Assert.Equal((RoundEnd.FrontLineWon, RoundOutcome.FrontLineLost), (a.Sim.Match.Result.Reason, a.Sim.Match.OutcomeFor(1)));
    }

    [Fact]
    public void A_full_load_from_behind_the_barrier_comes_from_the_server()
    {
        (NetRig rig, RigClient a) = Round(Ping100);
        PlayerState onServer = rig.Sim!.FindPlayer(1)!, me = a.Session!.Local!;
        a.Script = (t, p) => new InputCommand { Tick = t, Yaw = p.Yaw, Pitch = 0.6f, Buttons = t % 2 == 0 && t % 240 < 120 && p.Marker.Paint.Loader > 80 ? InputButtons.Fire : InputButtons.None };
        rig.Run((int)((Rules.Countdown + 6f) * Second), () => me.Marker.Paint.Loader <= 80);
        a.Script = null;
        rig.Run(Second / 2);
        Assert.Equal(onServer.Marker.Paint.Loader, me.Marker.Paint.Loader);
        Assert.True(me.Marker.Paint.Loader < 100);
        rig.Run((int)((Rules.Refill + 0.5f) * Second));
        Assert.Equal((100, 100), (onServer.Marker.Paint.Loader, me.Marker.Paint.Loader));
        Assert.Contains(a.Events, e => e.Type == SimEventType.Refilled && e.PlayerId == 1);
    }

    [Fact]
    public void The_lobby_carries_the_number_of_balls()
    {
        var rig = new NetRig();
        var lobby = new LobbyHost(rig.Server, rig.Settings, TestData.Config.Rules,
            new LobbyChoices { LevelId = "oxbarrow_works", PlaceId = "yard", ModeId = "frontline", Size = 3, Balls = 200 }, () => rig.Now,
            new LobbyMember { Name = "Host" });
        RigClient a = rig.Join("Ada");
        for (int i = 0; i < 20; i++)
        {
            rig.Tick();
            lobby.Update();
        }

        Assert.Equal(("frontline", 3, 200), (a.Net.Lobby!.Choices.ModeId, a.Net.Lobby.Choices.Size, a.Net.Lobby.Choices.Balls));
    }
}
