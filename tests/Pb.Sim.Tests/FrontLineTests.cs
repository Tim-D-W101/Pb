using System.Numerics;
using Pb.Sim.AI;
using Pb.Sim.Data;
using Pb.Sim.Events;
using Pb.Sim.Gear;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Pb.Sim.Players;

namespace Pb.Sim.Tests;

/// <summary>The front line mode (Phase 8): its rules one by one, without bots, on Oxbarrow Works' yard.</summary>
public class FrontLineTests
{
    private const int Second = 120;

    private static FrontLineRules Rules => TestData.Config.Rules.FrontLine;

    private static readonly LevelLayout Yard = TestData.Data.Levels["oxbarrow_works"].ForRound(TestData.Config.Rules.FindMode("frontline"), "yard");

    /// <summary>Two a side behind their own barriers, as the spawn planner puts them; players 0 and 1 are team 0, 2 and 3 team 1.</summary>
    private static Match2v2 Start(int balls = 100, SimConfig? config = null, float? timeLimit = null, bool live = true, ulong seed = 1)
    {
        config ??= TestData.Config;
        var sim = new SimWorld(config, seed);
        sim.LoadLevel(Yard);
        FrontLineRules rules = config.Rules.FrontLine;
        for (int i = 0; i < 4; i++)
        {
            FrontLineEnd end = Yard.FrontLine!.Ends[Yard.FrontLine.EndOf(i / 2, seed)];
            sim.AddPlayer(i, (byte)(i / 2), end.Start(i % 2, 2, rules.StartBehind, rules.StartSpacing), end.Yaw);
        }

        MatchSetup setup = MatchSetup.ForFrontLine(rules, 0, balls);
        sim.StartMatch(timeLimit is { } t
            ? new MatchSetup
            {
                HeroId = 0, Mode = setup.Mode, Format = setup.Format, Balls = setup.Balls, TimeLimit = t, StartPods = 0, BotPods = 0, Pickups = false,
            }
            : setup);
        sim.GoLive();
        var match = new Match2v2(sim);
        if (live)
        {
            match.UntilLive();
        }

        return match;
    }

    /// <summary>The rules file with an edit, for a rule the shipped data has the other way.</summary>
    private static SimConfig With(string from, string to)
    {
        string text = TestData.Source.ReadAllText("rules.jsonc");
        Assert.Contains(from, text);
        return GameData.Load(new EditedDataSource(TestData.Source).Edit("rules.jsonc", t => t.Replace(from, to))).Config;
    }

    private sealed class Match2v2
    {
        private readonly InputCommand[] _commands;

        public Match2v2(SimWorld sim)
        {
            Sim = sim;
            _commands = new InputCommand[sim.Players.Count];
        }

        public SimWorld Sim { get; }

        public MatchState Match => Sim.Match!;

        public FrontLineState Front => Match.FrontLine!;

        public PlayerState Player(int id) => Sim.FindPlayer(id)!;

        /// <summary>What player i presses this tick (nothing, looking where they look, unless given).</summary>
        public Func<PlayerState, InputCommand>? Script { get; set; }

        public List<SimEvent> Step(int ticks = 1, Func<bool>? until = null)
        {
            var events = new List<SimEvent>();
            for (int t = 0; t < ticks; t++)
            {
                for (int i = 0; i < _commands.Length; i++)
                {
                    PlayerState p = Sim.Players[i];
                    _commands[i] = Script?.Invoke(p) ?? new InputCommand { Yaw = p.Yaw, Pitch = p.Pitch };
                    _commands[i].Tick = Sim.Tick;
                }

                Sim.Step(_commands);
                events.AddRange(Sim.Events.Items.ToArray());
                Sim.Events.Clear();
                if (until?.Invoke() == true)
                {
                    break;
                }
            }

            return events;
        }

        public List<SimEvent> UntilLive()
        {
            List<SimEvent> events = Step(20 * Second, () => Match.Phase != MatchPhase.Countdown);
            Assert.Equal(MatchPhase.Live, Match.Phase);
            return events;
        }

        /// <summary>
        /// <paramref name="shooter"/> stands up close to <paramref name="victim"/>, on the side <paramref name="from"/> is, and puts
        /// one ball in their chest; both are back where they stood by the end, as it landed.
        /// </summary>
        public List<SimEvent> Shoot(PlayerState shooter, PlayerState victim, Vector3? from = null)
        {
            Vector3 was = shooter.Position;
            shooter.Position = victim.Position + (from ?? new Vector3(1.6f, 0f, 0f));
            bool fired = false;
            Script = p =>
            {
                if (p != shooter)
                {
                    return new InputCommand { Yaw = p.Yaw, Pitch = p.Pitch };
                }

                (float yaw, float pitch) = BotAim.Solve(Sim.Config, p.EyePosition, victim.Position + new Vector3(0f, victim.EyeHeight * 0.72f, 0f), Vector3.Zero);
                bool pull = !fired && p.Marker.Paint.Loader > 0 && Sim.Tick % 2 == 0;
                fired |= pull;
                return new InputCommand { Yaw = yaw, Pitch = pitch, Buttons = pull ? InputButtons.Fire : InputButtons.None };
            };
            List<SimEvent> events = Step(20);
            Script = null;
            shooter.Position = was;
            Assert.Contains(events, e => e.Type == SimEventType.ShotFired && e.PlayerId == shooter.Id);
            Assert.Contains(events, e => e.Type == SimEventType.BallBroke && e.TargetId == PlayerHitboxes.ReceiverIdOf(victim));
            return events;
        }
    }

    [Fact]
    public void The_countdown_holds_everyone_behind_their_barrier_but_lets_them_look_round()
    {
        Match2v2 m = Start(live: false);
        Assert.Equal(MatchPhase.Countdown, m.Match.Phase);
        Assert.False(m.Sim.IsLive);
        Assert.Equal(Rules.Countdown, m.Front.CountdownLeft, 2);
        Assert.All(m.Sim.Players, p => Assert.True(m.Front.BehindOwn(p)));

        // Pressing everything at once: they turn, and that's all. (Hosts move players by the same IsLive the sim fires by.)
        float turn = m.Player(0).Yaw + 0.8f;
        m.Script = p => new InputCommand { Yaw = turn, Pitch = 0.1f, Move = new Vector2(0f, 1f), Buttons = m.Sim.Tick % 2 == 0 ? InputButtons.Fire : InputButtons.None };
        List<SimEvent> events = m.Step((int)(Rules.Countdown * Second) - 2);
        Assert.Equal(MatchPhase.Countdown, m.Match.Phase);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.ShotFired);
        Assert.All(m.Sim.Players, p => Assert.Equal(100, p.Marker.Paint.Loader));
        Assert.Equal(turn, m.Player(0).Yaw, 3);
        Assert.Equal(0f, m.Match.Elapsed);

        // Each whole second is told once (the first with the match's start), and then it's go: the clock starts, and they fire.
        int[] told = events.Where(e => e.Type == SimEventType.CountdownTick).Select(e => e.Extra).ToArray();
        Assert.Equal(Enumerable.Range(1, (int)Rules.Countdown).Reverse(), told);
        m.Step(4);
        Assert.Equal(MatchPhase.Live, m.Match.Phase);
        Assert.True(m.Match.Elapsed > 0f);
        Assert.Contains(m.Step(30), e => e.Type == SimEventType.ShotFired);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(200, 200)]
    [InlineData(170, 200)]
    public void Everyone_leaves_their_barrier_with_the_chosen_number_all_in_the_loader(int asked, int expected)
    {
        Match2v2 m = Start(asked, live: false);
        Assert.Equal(expected, m.Front.Balls);
        Assert.All(m.Sim.Players, p =>
        {
            Assert.Equal((expected, expected, 0), (p.Marker.Paint.Loader, p.Marker.Paint.FullLoad, p.Marker.Paint.PodsRemaining));
            Assert.True(p.Marker.Paint.AllInLoader);
        });
        Assert.Equal(new[] { 50, 100, 200 }, Rules.Balls);
    }

    [Fact]
    public void Each_ball_fired_is_one_fewer_and_an_empty_loader_fires_nothing()
    {
        Match2v2 m = Start(50);
        PlayerState p = m.Player(0);
        p.Position = m.Front.SideOf(0).End.Middle + m.Front.SideOf(0).End.Forward * 4f; // out in front: nothing fills them up
        m.Script = q => new InputCommand { Yaw = q.Yaw, Pitch = 0.3f, Buttons = q == p && m.Sim.Tick % 2 == 0 ? InputButtons.Fire : InputButtons.None };
        List<SimEvent> events = m.Step(12 * Second);
        Assert.Equal(50, events.Count(e => e.Type == SimEventType.ShotFired));
        Assert.Equal(0, p.Marker.Paint.Loader);
        SimEvent low = Assert.Single(events, e => e.Type == SimEventType.PaintLow);
        Assert.Equal((0, (int)(Rules.LowPaint * 50)), (low.PlayerId, low.Extra));
        Assert.True(m.Front.Low(p));
    }

    [Fact]
    public void Back_behind_your_own_barrier_you_are_filled_up_after_a_while_without_firing()
    {
        Match2v2 m = Start();
        PlayerState p = m.Player(0);
        Drain(p, 90);
        FrontLineEnd own = m.Front.SideOf(0).End, theirs = m.Front.SideOf(1).End;
        Vector3 home = own.AreaMiddle;

        // Not out in the open, and not behind theirs.
        p.Position = own.Middle + own.Forward * 5f;
        m.Step(4 * Second);
        Assert.Equal(10, p.Marker.Paint.Loader);

        // Behind it, for all but a moment of it; then leaving starts it over.
        p.Position = home;
        m.Step((int)(Rules.Refill * Second) - 12);
        Assert.InRange(m.Front.RefillShare(p), 0.9f, 1f);
        p.Position = own.Middle + own.Forward * 1f;
        m.Step(2);
        Assert.Equal(0f, m.Front.RefillShare(p));

        // Firing starts it over too.
        p.Position = home;
        m.Step(Second);
        float before = m.Front.RefillShare(p);
        m.Script = q => new InputCommand { Yaw = q.Yaw, Pitch = 0.6f, Buttons = q == p ? InputButtons.Fire : InputButtons.None };
        m.Step(2);
        m.Script = null;
        Assert.True(m.Front.RefillShare(p) < before * 0.2f, $"{m.Front.RefillShare(p):0.00} on after firing, {before:0.00} before");

        List<SimEvent> events = m.Step((int)(Rules.Refill * Second) + 2);
        SimEvent full = Assert.Single(events, e => e.Type == SimEventType.Refilled);
        Assert.Equal((0, 100), (full.PlayerId, full.Extra));
        Assert.Equal(100, p.Marker.Paint.Loader);
        Assert.False(m.Front.Low(p));
        Assert.DoesNotContain(m.Step(4 * Second), e => e.Type == SimEventType.Refilled);
        Assert.False(theirs.Contains(p.Position));
    }

    private static void Drain(PlayerState p, int balls) => p.Marker.Paint.Loader -= balls;

    [Fact]
    public void A_hit_sends_you_back_behind_your_own_barrier_full_again_after_three_seconds()
    {
        Match2v2 m = Start();
        PlayerState shooter = m.Player(0), victim = m.Player(2);
        FrontLineEnd own = m.Front.SideOf(1).End;
        Vector3 start = victim.Position;
        victim.Position = own.Middle + own.Forward * 6f;
        Vector3 where = victim.Position;
        Drain(victim, 60);
        List<SimEvent> events = m.Shoot(shooter, victim);
        int hitTick = events.Single(e => e.Type == SimEventType.PlayerEliminated).Tick;
        SimEvent sent = Assert.Single(events, e => e.Type == SimEventType.SentBack);
        Assert.Equal((0, 2, 1, Rules.SendBack), (sent.PlayerId, sent.TargetId, (int)sent.Team, sent.Value));
        Assert.Equal(where, sent.Position);
        Assert.False(victim.Alive);
        Assert.True(victim.Present);
        Assert.Equal(1, victim.TimesOut);
        Assert.Equal(1, m.Match.StatsFor(2)!.TimesOut);
        Assert.Equal(1, m.Match.StatsFor(0)!.Eliminations);
        Assert.Equal((1, 0), (m.Front.Sides[0].Hits, m.Front.Sides[1].Hits));
        Assert.InRange(FrontLineState.BackInAfter(victim, m.Sim.Tick, m.Sim.Dt), 0.1f, Rules.SendBack);

        // Nobody's out of the match for good, so it goes on; and they're back on their start, on their feet, full and shielded.
        List<SimEvent> back = m.Step((int)(Rules.SendBack * Second) + 2, () => victim.Alive);
        SimEvent backIn = Assert.Single(back, e => e.Type == SimEventType.PlayerBackIn);
        Assert.Equal((2, victim.ShieldUntilTick), (backIn.PlayerId, backIn.Extra));
        Assert.Equal(Rules.SendBack, (backIn.Tick - hitTick) / (float)Second, 2);
        Assert.Equal(start, victim.Position);
        Assert.Equal(own.Yaw, victim.Yaw);
        Assert.Equal(100, victim.Marker.Paint.Loader);
        Assert.Equal(-1, victim.EliminatedBy);
        Assert.Equal(-1, victim.BackInTick);
        Assert.Equal(Rules.Shield, FrontLineState.ShieldLeft(victim, m.Sim.Tick, m.Sim.Dt), 1);
        Assert.Equal(MatchPhase.Live, m.Match.Phase);
        Assert.Equal(-1, m.Match.StatsFor(2)!.OutTick);
    }

    /// <summary>Two sides that keep each other from scoring are out for longer and longer, up to a most; a point starts it over.</summary>
    [Fact]
    public void The_longer_nobody_scores_the_longer_you_are_sent_back_till_a_point()
    {
        Match2v2 m = Start();
        float dt = m.Sim.Dt;
        Assert.Equal(Rules.SendBack, m.Front.SendBackNow(dt));
        m.Step((int)(Rules.SendBackGrowEvery * Second) + 1);
        float grown = Rules.SendBack + Rules.SendBackGrow;
        Assert.Equal(grown, m.Front.SendBackNow(dt), 3);
        PlayerState shooter = m.Player(0), victim = m.Player(2);
        victim.Position = m.Front.SideOf(1).End.Middle + m.Front.SideOf(1).End.Forward * 6f;
        List<SimEvent> events = m.Shoot(shooter, victim);
        SimEvent sent = Assert.Single(events, e => e.Type == SimEventType.SentBack);
        Assert.Equal(grown, sent.Value, 3);
        SimEvent back = Assert.Single(m.Step((int)(grown * Second) + 2, () => victim.Alive), e => e.Type == SimEventType.PlayerBackIn);
        Assert.Equal(grown, (back.Tick - sent.Tick) / (float)Second, 2);

        // Never past the most, however long it goes on.
        m.Step((int)(Rules.SendBackGrowEvery * (Rules.SendBackMost / Rules.SendBackGrow + 1f) * Second));
        Assert.Equal(Rules.SendBackMost, m.Front.SendBackNow(dt), 3);

        // A point, and it's the short one again.
        Break(m);
        m.Step((int)(Rules.Hold * Second) + 2, () => m.Match.Phase != MatchPhase.Live);
        Assert.Equal(1, m.Front.Sides[0].Points);
        Assert.Equal(Rules.SendBack, m.Front.SendBackNow(dt));
    }

    [Fact]
    public void Just_back_in_balls_dont_count_on_you_until_the_shield_runs_out()
    {
        Match2v2 m = Start();
        PlayerState shooter = m.Player(0), victim = m.Player(2);
        SentAndBack(m, shooter, victim);
        List<SimEvent> events = m.Shoot(shooter, victim);
        Assert.True(victim.Alive);
        Assert.DoesNotContain(events, e => e.Type is SimEventType.PlayerEliminated or SimEventType.SentBack);

        // The shooter's hold on the area is nothing with a defender in it; once the shield's gone the next ball counts.
        m.Step((int)(Rules.Shield * Second));
        Assert.Equal(0f, FrontLineState.ShieldLeft(victim, m.Sim.Tick, m.Sim.Dt));
        m.Shoot(shooter, victim);
        Assert.False(victim.Alive);
        Assert.Equal(2, victim.TimesOut);
    }

    [Fact]
    public void The_shield_goes_when_you_fire_and_when_you_cross_your_barrier()
    {
        Match2v2 m = Start();
        PlayerState shooter = m.Player(0), victim = m.Player(2);
        SentAndBack(m, shooter, victim);
        Assert.True(victim.ShieldedAt(m.Sim.Tick));
        m.Script = p => new InputCommand { Yaw = p.Yaw, Pitch = 0.5f, Buttons = p == victim && m.Sim.Tick % 2 == 0 ? InputButtons.Fire : InputButtons.None };
        m.Step(4);
        m.Script = null;
        Assert.False(victim.ShieldedAt(m.Sim.Tick));
        m.Shoot(shooter, victim);
        Assert.False(victim.Alive);

        SentAndBack(m, shooter, victim, already: true);
        Assert.True(victim.ShieldedAt(m.Sim.Tick));
        FrontLineEnd own = m.Front.SideOf(1).End;
        victim.Position = own.Middle + own.Forward * 3f; // (clear of the cover that stands along the line)
        m.Step(1);
        Assert.False(victim.ShieldedAt(m.Sim.Tick));
        m.Shoot(shooter, victim);
        Assert.False(victim.Alive);
    }

    private static void SentAndBack(Match2v2 m, PlayerState shooter, PlayerState victim, bool already = false)
    {
        if (!already)
        {
            m.Shoot(shooter, victim);
        }

        Assert.False(victim.Alive);
        m.Step((int)(Rules.SendBack * Second) + 2, () => victim.Alive);
        Assert.True(victim.Alive);
    }

    [Fact]
    public void A_teammates_ball_sends_nobody_back_unless_the_rules_say_so()
    {
        Match2v2 m = Start();
        List<SimEvent> events = m.Shoot(m.Player(0), m.Player(1));
        Assert.True(m.Player(1).Alive);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.SentBack);

        Match2v2 strict = Start(config: With("\"teammateHitsCount\": false", "\"teammateHitsCount\": true"));
        events = strict.Shoot(strict.Player(0), strict.Player(1));
        Assert.Contains(events, e => e.Type == SimEventType.SentBack && e.TargetId == 1);
        Assert.False(strict.Player(1).Alive);
        Assert.Equal((0, 0), (strict.Front.Sides[0].Hits, strict.Front.Sides[1].Hits)); // a hit on your own is no hit for either side
    }

    /// <summary>Everyone of team 1 out in front of their barrier, and player 0 behind it.</summary>
    private static FrontLineEnd Break(Match2v2 m)
    {
        FrontLineEnd theirs = m.Front.SideOf(1).End;
        for (int i = 2; i < 4; i++)
        {
            m.Player(i).Position = theirs.Middle + theirs.Forward * 4f + theirs.Across * (i == 2 ? -2f : 2f);
        }

        m.Player(0).Position = theirs.AreaMiddle;
        return theirs;
    }

    [Fact]
    public void Standing_behind_their_barrier_for_three_seconds_is_a_point_and_everyone_goes_back()
    {
        Match2v2 m = Start();
        Vector3[] starts = m.Sim.Players.Select(p => p.Position).ToArray();
        Break(m);
        Drain(m.Player(1), 70);
        List<SimEvent> events = m.Step(2);
        SimEvent began = Assert.Single(events, e => e.Type == SimEventType.HoldStarted);
        Assert.Equal((0, 0), (began.PlayerId, (int)began.Team));
        Assert.Equal(0, m.Front.Holder);
        Assert.True(m.Front.Sides[0].InTheirs);

        m.Step(Second);
        Assert.Equal(1f, m.Front.Sides[0].Holding, 1);
        events = m.Step((int)(Rules.Hold * Second), () => m.Match.Phase == MatchPhase.Countdown);
        SimEvent point = Assert.Single(events, e => e.Type == SimEventType.PointScored);
        Assert.Equal((0, 1, 0f), ((int)point.Team, point.Extra, point.Value));
        Assert.Equal(Rules.Hold, (point.Tick - began.Tick + 1) / (float)Second, 2);
        Assert.Equal((1, 0, 0), (m.Front.Sides[0].Points, m.Front.Sides[1].Points, m.Front.LastScorer));

        // Everyone's behind their own barrier again, filled up, for a shorter countdown; the clock waits.
        Assert.Equal(4, events.Count(e => e.Type == SimEventType.PlayerBackIn && e.Extra == -1));
        Assert.Equal(starts, m.Sim.Players.Select(p => p.Position));
        Assert.All(m.Sim.Players, p => Assert.Equal(100, p.Marker.Paint.Loader));
        Assert.Equal(-1, m.Front.Holder);
        Assert.Equal(Rules.CountdownAfterPoint, m.Front.CountdownLeft, 1);
        float elapsed = m.Match.Elapsed;
        m.UntilLive();
        Assert.Equal(elapsed, m.Match.Elapsed, 1);
    }

    [Fact]
    public void A_hold_starts_over_when_they_leave_or_a_defender_comes_in()
    {
        Match2v2 m = Start();
        FrontLineEnd theirs = Break(m);
        int almost = (int)(Rules.Hold * Second) - 6;
        m.Step(almost);
        Assert.True(m.Front.Sides[0].Holding > Rules.Hold * 0.9f);
        m.Player(0).Position = theirs.Middle + theirs.Forward * 0.4f;
        SimEvent stopped = Assert.Single(m.Step(1), e => e.Type == SimEventType.HoldStopped);
        Assert.Equal(0, stopped.Team);
        Assert.InRange(stopped.Value, Rules.Hold * 0.9f, Rules.Hold);
        Assert.Equal((0f, -1), (m.Front.Sides[0].Holding, m.Front.Holder));

        // Back in: it runs from nothing. A defender among them stops it, though they're still in there.
        m.Player(0).Position = theirs.AreaMiddle;
        m.Step(almost);
        Vector3 out0 = m.Player(2).Position;
        m.Player(2).Position = theirs.AreaMiddle + theirs.Across * 1.5f;
        Assert.Contains(m.Step(1), e => e.Type == SimEventType.HoldStopped);
        Assert.True(m.Front.Sides[0].InTheirs);
        m.Step(2 * Second);
        Assert.Equal((0f, 0), (m.Front.Sides[0].Holding, m.Front.Sides[0].Points));

        // The defender gone again (or hit), it counts from the start again, and all of it.
        m.Player(2).Position = out0;
        m.Step(almost);
        Assert.Equal(0, m.Front.Sides[0].Points);
        m.Step(12);
        Assert.Equal(1, m.Front.Sides[0].Points);
    }

    [Fact]
    public void Hitting_the_only_one_holding_stops_it_and_a_second_holder_keeps_it_going()
    {
        Match2v2 m = Start();
        FrontLineEnd theirs = Break(m);
        m.Step(Second);
        m.Shoot(m.Player(2), m.Player(0), theirs.Across * 1.6f);
        Assert.False(m.Player(0).Alive);
        Assert.Equal(0f, m.Front.Sides[0].Holding);

        m = Start();
        theirs = Break(m);
        m.Player(0).Position = theirs.AreaMiddle - theirs.Across * 1.5f;
        m.Player(1).Position = theirs.AreaMiddle + theirs.Across * 1.5f;
        m.Step(Second);
        float before = m.Front.Sides[0].Holding;
        m.Player(0).Alive = false;
        Assert.DoesNotContain(m.Step(10), e => e.Type == SimEventType.HoldStopped);
        Assert.True(m.Front.Sides[0].Holding > before);
    }

    [Fact]
    public void While_their_area_is_taken_whoever_was_sent_back_waits()
    {
        Match2v2 m = Start();
        Assert.True(Rules.TakenKeepsOut);
        PlayerState victim = m.Player(2);
        FrontLineEnd theirs = Break(m);
        m.Player(3).Position = theirs.AreaMiddle + theirs.Across * 2f; // a defender in there: no point while it goes on
        m.Shoot(m.Player(1), victim);
        Assert.False(victim.Alive);
        m.Step((int)((Rules.SendBack + 2f) * Second));
        Assert.False(victim.Alive);
        Assert.True(m.Front.KeptOut(1));
        Assert.Equal(0f, FrontLineState.BackInAfter(victim, m.Sim.Tick, m.Sim.Dt));

        // The way's clear again: in they come, at once.
        m.Player(0).Position = theirs.Middle + theirs.Forward * 8f;
        Assert.Contains(m.Step(2), e => e.Type == SimEventType.PlayerBackIn && e.PlayerId == 2);
        Assert.True(victim.Alive);
    }

    [Fact]
    public void Coming_back_to_a_start_someone_stands_in_you_get_the_next_one_free()
    {
        Match2v2 m = Start();
        PlayerState victim = m.Player(2), mate = m.Player(3);
        Vector3 own = victim.Position, others = mate.Position;
        FrontLineEnd end = m.Front.SideOf(1).End;
        victim.Position = end.Middle + end.Forward * 5f;
        m.Shoot(m.Player(0), victim);
        mate.Position = own + end.Across * 0.2f;
        m.Step((int)(Rules.SendBack * Second) + 2, () => victim.Alive);
        Assert.Equal(others, victim.Position);
    }

    [Fact]
    public void Three_points_win_the_match()
    {
        Match2v2 m = Start();
        for (int point = 1; point <= Rules.PointsToWin; point++)
        {
            Assert.Equal(MatchPhase.Live, m.Match.Phase);
            Break(m);
            m.Step((int)(Rules.Hold * Second) + 2, () => m.Match.Phase != MatchPhase.Live);
            Assert.Equal(point, m.Front.Sides[0].Points);
            if (point < Rules.PointsToWin)
            {
                m.UntilLive();
            }
        }

        Assert.Equal(MatchPhase.Ended, m.Match.Phase);
        Assert.Equal((RoundEnd.FrontLineWon, 0), (m.Match.Result.Reason, m.Match.Result.Winner));
        Assert.Equal((RoundOutcome.FrontLineWon, RoundOutcome.FrontLineLost), (m.Match.OutcomeFor(0), m.Match.OutcomeFor(1)));
    }

    [Fact]
    public void Both_sides_scoring_the_same_winning_point_plays_on()
    {
        Match2v2 m = Start(config: With("\"pointsToWin\": 3", "\"pointsToWin\": 1"));
        FrontLineEnd a = m.Front.SideOf(0).End, b = m.Front.SideOf(1).End;
        void Swap()
        {
            m.Player(0).Position = b.AreaMiddle;
            m.Player(1).Position = b.AreaMiddle + b.Across;
            m.Player(2).Position = a.AreaMiddle;
            m.Player(3).Position = a.AreaMiddle + a.Across;
        }

        Swap();
        List<SimEvent> events = m.Step((int)(Rules.Hold * Second) + 2, () => m.Match.Phase != MatchPhase.Live);
        Assert.Equal(2, events.Count(e => e.Type == SimEventType.PointScored));
        Assert.Equal((1, 1, MatchPhase.Countdown), (m.Front.Sides[0].Points, m.Front.Sides[1].Points, m.Match.Phase));
        m.UntilLive();
        Break(m);
        m.Step((int)(Rules.Hold * Second) + 2, () => m.Match.Phase != MatchPhase.Live);
        Assert.Equal((2, 1, 0), (m.Front.Sides[0].Points, m.Front.Sides[1].Points, m.Match.Result.Winner));
    }

    [Theory]
    [InlineData(1, 0, 0, 5, 0)]
    [InlineData(0, 1, 5, 0, 1)]
    [InlineData(1, 1, 4, 5, 1)]
    [InlineData(2, 2, 5, 4, 0)]
    [InlineData(0, 0, 0, 0, -1)]
    [InlineData(1, 1, 3, 3, -1)]
    public void Time_up_goes_to_points_then_hits_then_nobody(int points0, int points1, int hits0, int hits1, int winner)
    {
        Match2v2 m = Start(timeLimit: 2f);
        m.Front.ApplyServer(0, points0, hits0, 0f, false);
        m.Front.ApplyServer(1, points1, hits1, 0f, false);
        m.Step(3 * Second, () => m.Match.Phase == MatchPhase.Ended);
        Assert.Equal((RoundEnd.FrontLineTime, winner), (m.Match.Result.Reason, m.Match.Result.Winner));
        Assert.Equal(2f, m.Match.Elapsed, 1);
        Assert.Equal(winner, m.Front.Leader);
        Assert.Equal(winner < 0 ? RoundOutcome.FrontLineDrawn : winner == 0 ? RoundOutcome.FrontLineWon : RoundOutcome.FrontLineLost, m.Match.OutcomeFor(0));
        Assert.Equal(winner < 0 ? RoundOutcome.FrontLineDrawn : winner == 1 ? RoundOutcome.FrontLineWon : RoundOutcome.FrontLineLost, m.Match.OutcomeFor(1));
        Assert.Equal(Rules.MatchTime, MatchSetup.ForFrontLine(Rules, 0).TimeLimit);
    }

    [Fact]
    public void A_side_that_has_all_left_loses_and_someone_who_left_never_comes_back()
    {
        Match2v2 m = Start();
        m.Sim.Withdraw(2);
        List<SimEvent> events = m.Step(5 * Second);
        Assert.Equal(MatchPhase.Live, m.Match.Phase);
        Assert.DoesNotContain(events, e => e.Type is SimEventType.PlayerBackIn or SimEventType.SentBack);
        m.Sim.Withdraw(3);
        m.Step(2);
        Assert.Equal((RoundEnd.LastStanding, 0), (m.Match.Result.Reason, m.Match.Result.Winner));
    }

    [Fact]
    public void The_ends_are_dealt_by_the_seed_and_nobody_starts_a_front_line_where_there_is_none()
    {
        FrontLineSite site = Yard.FrontLine!;
        int first = Enumerable.Range(1, 200).Count(s => site.EndOf(0, (ulong)s) == 0);
        Assert.InRange(first, 70, 130);
        Assert.All(Enumerable.Range(1, 20), s => Assert.NotEqual(site.EndOf(0, (ulong)s), site.EndOf(1, (ulong)s)));

        var sim = new SimWorld(TestData.Config);
        sim.LoadLevel(TestData.Data.Levels["oxbarrow_works"]);
        sim.AddPlayer(0, 0, Vector3.Zero, 0f);
        Assert.Throws<InvalidOperationException>(() => sim.StartMatch(MatchSetup.ForFrontLine(Rules, 0)));
    }
}
