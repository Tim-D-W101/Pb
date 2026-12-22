namespace Pb.Sim.Data;

/// <summary>The front line mode's rules (rules.jsonc "frontLine").</summary>
public sealed class FrontLineDef : IValidatable
{
    /// <summary>The numbers of paintballs offered: what everyone leaves their barrier with, all in the loader.</summary>
    public int[] Balls { get; set; } = Array.Empty<int>();

    /// <summary>The number picked first.</summary>
    public int DefaultBalls { get; set; }

    /// <summary>The countdown everyone waits out behind their barrier before the first go.</summary>
    public float Countdown_s { get; set; }

    /// <summary>... and the shorter one after a point, once everyone's back behind their barriers.</summary>
    public float CountdownAfterPoint_s { get; set; }

    /// <summary>The first side to this many points wins.</summary>
    public int PointsToWin { get; set; }

    /// <summary>After this long (countdowns left out) the side with more points wins, then more hits, then nobody.</summary>
    public float MatchTime_s { get; set; }

    /// <summary>Hit, you're out of the fight this long, then back behind your own barrier with a full load.</summary>
    public float SendBack_s { get; set; }

    /// <summary>... longer by this for every <see cref="SendBackGrowEvery_s"/> of play without a point, up to <see cref="SendBackMost_s"/>.</summary>
    public float SendBackGrow_s { get; set; }

    public float SendBackGrowEvery_s { get; set; }

    public float SendBackMost_s { get; set; }

    /// <summary>Just back, balls don't count on you for this long, until you fire or cross your barrier.</summary>
    public float Shield_s { get; set; }

    /// <summary>Behind your own barrier with less than a full load, you're filled up after this long there without firing.</summary>
    public float Refill_s { get; set; }

    /// <summary>A side stands in the other's start area for this long, with none of its defenders in there, for a point.</summary>
    public float Hold_s { get; set; }

    /// <summary>
    /// While an opponent is standing in a start area, whoever was sent back to it waits out of the match until there's none
    /// (or it's a point), instead of coming back in on top of them.
    /// </summary>
    public bool TakenKeepsOut { get; set; }

    /// <summary>At this share of a full load the game says you're low.</summary>
    public float LowPaint { get; set; }

    /// <summary>Whether a teammate's ball sends you back too.</summary>
    public bool TeammateHitsCount { get; set; }

    /// <summary>Everyone starts (and comes back) this far behind their barrier ...</summary>
    public float StartBehind_m { get; set; }

    /// <summary>... and this far apart along it (closer if the barrier's too short for the side).</summary>
    public float StartSpacing_m { get; set; }

    /// <summary>How the bots play it.</summary>
    public FrontLineBotsDef Bots { get; set; } = new();

    public void Validate(Validator v)
    {
        if (Balls.Length == 0 || Balls.Any(b => b is < 1 or > 500))
        {
            v.Error(nameof(Balls), "needs at least one choice, each from 1 to 500");
        }

        if (Balls.Distinct().Count() != Balls.Length)
        {
            v.Error(nameof(Balls), "lists a number twice");
        }

        if (!Balls.Contains(DefaultBalls))
        {
            v.Error(nameof(DefaultBalls), $"{DefaultBalls} isn't one of the choices");
        }

        v.InRange(nameof(Countdown_s), Countdown_s, 0, 60);
        v.InRange(nameof(CountdownAfterPoint_s), CountdownAfterPoint_s, 0, 60);
        v.InRange(nameof(PointsToWin), PointsToWin, 1, 50);
        v.InRange(nameof(MatchTime_s), MatchTime_s, 10, 3600);
        v.InRange(nameof(SendBack_s), SendBack_s, 0.1, 60);
        v.InRange(nameof(SendBackGrow_s), SendBackGrow_s, 0, 30);
        v.InRange(nameof(SendBackGrowEvery_s), SendBackGrowEvery_s, 1, 3600);
        v.InRange(nameof(SendBackMost_s), SendBackMost_s, SendBack_s, 60);
        v.InRange(nameof(Shield_s), Shield_s, 0, 30);
        v.InRange(nameof(Refill_s), Refill_s, 0.1, 30);
        v.InRange(nameof(Hold_s), Hold_s, 0.1, 60);
        v.InRange(nameof(LowPaint), LowPaint, 0, 1);
        v.InRange(nameof(StartBehind_m), StartBehind_m, 0.5, 20);
        v.InRange(nameof(StartSpacing_m), StartSpacing_m, 0.8, 10);
        Bots.Validate(v.Scope(nameof(Bots)));
    }
}

/// <summary>A front line in a level (a level file's "frontLine"): where in it the mode is played, and each side's end.</summary>
public sealed class FrontLineSiteDef : IValidatable
{
    /// <summary>The place (of the level's places) it's played in.</summary>
    public string Place { get; set; } = "";

    /// <summary>The ground it's kept inside (x0, z0, x1, z1), inside the place's own; the place's if left out.</summary>
    [Optional]
    public float[]? Rect_m { get; set; }

    /// <summary>The two ends, each a barrier with a start area behind it. Which side gets which is dealt every match.</summary>
    public FrontLineEndDef[] Ends { get; set; } = Array.Empty<FrontLineEndDef>();

    /// <summary>The barriers' cover (and any more up the middle), standing there only while a front line is played.</summary>
    [Optional]
    public PropPlacementDef[]? Props { get; set; }

    public void Validate(Validator v)
    {
        v.NotEmpty(nameof(Place), Place);
        if (Rect_m is not null)
        {
            LevelDefChecks.Rect(v, nameof(Rect_m), Rect_m);
        }

        if (Ends.Length != 2)
        {
            v.Error(nameof(Ends), "needs two ends, one for each side");
        }

        LevelDefChecks.Items(v, nameof(Ends), Ends);
        LevelDefChecks.Items(v, nameof(Props), Props);
    }
}

/// <summary>One end of a front line: the barrier's line on the plan, and how deep the start area behind it is.</summary>
public sealed class FrontLineEndDef : IValidatable
{
    /// <summary>
    /// The barrier's line, end to end: [[x0, z0], [x1, z1]]. The start area is as wide as it, behind it as seen from the
    /// other side's end.
    /// </summary>
    public float[][] Barrier_m { get; set; } = Array.Empty<float[]>();

    /// <summary>How far back from the line the start area reaches.</summary>
    public float Depth_m { get; set; }

    public void Validate(Validator v)
    {
        if (Barrier_m.Length != 2 || Barrier_m.Any(p => p is not { Length: 2 }))
        {
            v.Error(nameof(Barrier_m), "must be [[x0, z0], [x1, z1]]");
        }
        else if (MathF.Abs(Barrier_m[0][0] - Barrier_m[1][0]) + MathF.Abs(Barrier_m[0][1] - Barrier_m[1][1]) < 4f)
        {
            v.Error(nameof(Barrier_m), "must be at least 4 m long");
        }

        v.InRange(nameof(Depth_m), Depth_m, 2, 30);
    }
}

/// <summary>How bots play a front line (rules.jsonc "frontLine.bots").</summary>
public sealed class FrontLineBotsDef : IValidatable
{
    /// <summary>This share of a side's bots (rounded) stays near its own barrier while the others press.</summary>
    public float HoldBackShare { get; set; }

    /// <summary>... at cover about this far in front of it.</summary>
    public float GuardAhead_m { get; set; }

    /// <summary>... for this long after each go; then they press on with the others (and turn back for whoever gets through).</summary>
    public float GuardFor_s { get; set; }

    /// <summary>With nobody in sight, a bot at or under this share of a full load goes back to be filled up.</summary>
    public float RefillBelow { get; set; }

    /// <summary>In a fight, an opponent out of sight this long is left and the bot goes on with its part.</summary>
    public float PressAfter_s { get; set; }

    /// <summary>Pressing, a bot moves up between this far ...</summary>
    public float BoundMin_m { get; set; }

    /// <summary>... and this far at a time ...</summary>
    public float BoundMax_m { get; set; }

    /// <summary>... to cover within this of where the bound would end (the open ground there if there's none).</summary>
    public float BoundCoverWithin_m { get; set; }

    /// <summary>It looks out from there between this long ...</summary>
    public float BoundPauseMin_s { get; set; }

    /// <summary>... and this long before it goes on.</summary>
    public float BoundPauseMax_s { get; set; }

    /// <summary>This share of its bounds are bold: the bot goes on to the end of one with an opponent in sight ...</summary>
    public float BoldShare { get; set; }

    /// <summary>... unless they're within this of it.</summary>
    public float FightWithin_m { get; set; }

    /// <summary>A presser's fight from cover that settles nothing is broken off after between this long ...</summary>
    public float FightMin_s { get; set; }

    /// <summary>... and this long, and the bot goes on with a bold bound.</summary>
    public float FightMax_s { get; set; }

    /// <summary>Behind its barrier, a presser waits for a teammate who's back in within this long, so they leave together.</summary>
    public float WaveWait_s { get; set; }

    /// <summary>The lanes at the sides swing out this much wider than the barriers, halfway between them.</summary>
    public float LaneWidth_m { get; set; }

    /// <summary>From this near the other side's start area a bot goes straight in, and only stops for an opponent who's near it too.</summary>
    public float RushWithin_m { get; set; }

    /// <summary>With at most this share of the other side in, a side's bots go on without stopping to look.</summary>
    public float RushWhenIn { get; set; }

    /// <summary>An opponent within this of a side's start area is after it: the nearest of that side go for them ...</summary>
    public float AlarmWithin_m { get; set; }

    /// <summary>... told where they are this often ...</summary>
    public float AlarmInterval_s { get; set; }

    /// <summary>... and this many of them.</summary>
    public int Chasers { get; set; }

    public void Validate(Validator v)
    {
        v.InRange(nameof(HoldBackShare), HoldBackShare, 0, 1);
        v.InRange(nameof(GuardAhead_m), GuardAhead_m, 0, 40);
        v.InRange(nameof(GuardFor_s), GuardFor_s, 0, 3600);
        v.InRange(nameof(RefillBelow), RefillBelow, 0, 1);
        v.InRange(nameof(PressAfter_s), PressAfter_s, 0, 60);
        v.InRange(nameof(BoundMin_m), BoundMin_m, 2, 60);
        v.InRange(nameof(BoundMax_m), BoundMax_m, BoundMin_m, 60);
        v.InRange(nameof(BoundCoverWithin_m), BoundCoverWithin_m, 1, 30);
        v.InRange(nameof(BoundPauseMin_s), BoundPauseMin_s, 0, 30);
        v.InRange(nameof(BoundPauseMax_s), BoundPauseMax_s, BoundPauseMin_s, 30);
        v.InRange(nameof(BoldShare), BoldShare, 0, 1);
        v.InRange(nameof(FightWithin_m), FightWithin_m, 0, 60);
        v.InRange(nameof(FightMin_s), FightMin_s, 0, 120);
        v.InRange(nameof(FightMax_s), FightMax_s, FightMin_s, 120);
        v.InRange(nameof(WaveWait_s), WaveWait_s, 0, 30);
        v.InRange(nameof(LaneWidth_m), LaneWidth_m, 0, 40);
        v.InRange(nameof(RushWithin_m), RushWithin_m, 2, 60);
        v.InRange(nameof(RushWhenIn), RushWhenIn, 0, 1);
        v.InRange(nameof(AlarmWithin_m), AlarmWithin_m, 0, 60);
        v.InRange(nameof(AlarmInterval_s), AlarmInterval_s, 0.1, 30);
        v.InRange(nameof(Chasers), Chasers, 0, 10);
    }
}
