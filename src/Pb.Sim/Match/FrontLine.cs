using System.Numerics;
using Pb.Sim.Events;
using Pb.Sim.Level;
using Pb.Sim.Players;

namespace Pb.Sim.Match;

/// <summary>The front line mode's rules (SI), from rules.jsonc "frontLine".</summary>
public sealed class FrontLineRules
{
    /// <summary>The numbers of paintballs offered, and the one picked first.</summary>
    public required IReadOnlyList<int> Balls { get; init; }

    public required int DefaultBalls { get; init; }

    /// <summary>The countdown before the first go, and before each go after a point (s).</summary>
    public required float Countdown { get; init; }

    public required float CountdownAfterPoint { get; init; }

    public required int PointsToWin { get; init; }

    public required float MatchTime { get; init; }

    /// <summary>How long you're sent back for (s) ...</summary>
    public required float SendBack { get; init; }

    /// <summary>... this much longer (s) ...</summary>
    public required float SendBackGrow { get; init; }

    /// <summary>... for every this long nobody has scored (s of play) ...</summary>
    public required float SendBackGrowEvery { get; init; }

    /// <summary>... but never longer than this (s).</summary>
    public required float SendBackMost { get; init; }

    public required float Shield { get; init; }

    public required float Refill { get; init; }

    public required float Hold { get; init; }

    /// <summary>Whether a side's players wait to come back in while an opponent is standing in their start area.</summary>
    public required bool TakenKeepsOut { get; init; }

    /// <summary>At this share of a full load a player's low.</summary>
    public required float LowPaint { get; init; }

    public required bool TeammateHitsCount { get; init; }

    public required float StartBehind { get; init; }

    public required float StartSpacing { get; init; }

    public required FrontLineBotRules Bots { get; init; }

    /// <summary>The number of paintballs nearest <paramref name="asked"/> of those offered (the default for 0 or less).</summary>
    public int BallsFor(int asked)
    {
        if (asked <= 0)
        {
            return DefaultBalls;
        }

        int best = DefaultBalls;
        foreach (int choice in Balls)
        {
            if (Math.Abs(choice - asked) < Math.Abs(best - asked))
            {
                best = choice;
            }
        }

        return best;
    }
}

/// <summary>How bots play a front line (rules.jsonc "frontLine.bots"), SI.</summary>
/// <param name="HoldBackShare">This share of a side's bots (rounded) stays near its own barrier.</param>
/// <param name="GuardAhead">... this far in front of it (m) ...</param>
/// <param name="GuardFor">... for this long after each go, before going up with the others (s).</param>
/// <param name="RefillBelow">With nobody in sight, a load at or under this share of full sends a bot back to be filled up.</param>
/// <param name="PressAfter">An opponent out of sight this long is left, and the bot goes on (s).</param>
/// <param name="BoundMin">A presser moves up this far at a time, at least (m) ...</param>
/// <param name="BoundMax">... and at most.</param>
/// <param name="BoundCoverWithin">Cover is looked for within this of where a bound would end (m).</param>
/// <param name="BoundPauseMin">It looks out from each this long, at least (s) ...</param>
/// <param name="BoundPauseMax">... and at most.</param>
/// <param name="BoldShare">This share of a presser's bounds are bold: it goes on to the end of one with an opponent in sight ...</param>
/// <param name="FightWithin">... unless they're within this of it (m).</param>
/// <param name="FightMin">A fight from cover that settles nothing is broken off after this long, at least (s) ...</param>
/// <param name="FightMax">... and at most, with a bold bound.</param>
/// <param name="WaveWait">Behind its barrier, a presser waits for a teammate who's back in within this long, to leave together (s).</param>
/// <param name="LaneWidth">The lanes at the sides swing out this much further than the barriers' ends, halfway up (m).</param>
/// <param name="RushWithin">From this near the other side's start area, a presser goes straight in (m).</param>
/// <param name="RushWhenIn">With at most this share of the other side in, pressers go on without pausing.</param>
/// <param name="AlarmWithin">An opponent this near a side's start area is after it: the nearest of the side go for them (m).</param>
/// <param name="AlarmInterval">... told where they are this often (s).</param>
/// <param name="Chasers">... this many of them.</param>
public sealed record FrontLineBotRules(float HoldBackShare, float GuardAhead, float GuardFor, float RefillBelow, float PressAfter, float BoundMin, float BoundMax,
    float BoundCoverWithin, float BoundPauseMin, float BoundPauseMax, float BoldShare, float FightWithin, float FightMin, float FightMax,
    float WaveWait, float LaneWidth, float RushWithin, float RushWhenIn, float AlarmWithin, float AlarmInterval, int Chasers);

/// <summary>One side of a front line: its end, its score, and how long it has been standing behind the other's barrier.</summary>
public sealed class FrontLineSide
{
    internal FrontLineSide(byte team, FrontLineEnd end)
    {
        Team = team;
        End = end;
    }

    public byte Team { get; }

    /// <summary>The barrier it starts and comes back behind.</summary>
    public FrontLineEnd End { get; }

    public int Points { get; internal set; }

    /// <summary>Opponents it has sent back (what settles equal points when time's up).</summary>
    public int Hits { get; internal set; }

    /// <summary>
    /// How long it has been holding the other side's start area, without a break (s; 0 while it isn't). It scores at
    /// <see cref="FrontLineRules.Hold"/>.
    /// </summary>
    public float Holding { get; internal set; }

    /// <summary>Someone of this side is standing in the other side's start area now, held or not (a defender in there stops the hold).</summary>
    public bool InTheirs { get; internal set; }
}

/// <summary>
/// A front line as it stands: the countdown, each side's points, hits and hold, and what the rules do to each player —
/// sent back when hit and back in behind their barrier after a few seconds, shielded a moment; filled up behind it. The
/// match (<see cref="MatchState"/>) keeps the phases and ends it. On a joining copy the server's word is put in with
/// <see cref="ApplyServer"/>.
/// </summary>
public sealed class FrontLineState
{
    private readonly FrontLineSide[] _sides;
    private readonly List<(int Player, byte Team, Vector3 At)> _starts = new();
    private int _countdownTicks;
    private int _countdownSaid;
    private int _ticksSincePoint;

    internal FrontLineState(FrontLineRules rules, FrontLineSite site, int balls, ulong seed)
    {
        Rules = rules;
        Site = site;
        Balls = balls;
        _sides = new[] { new FrontLineSide(0, site.Ends[site.EndOf(0, seed)]), new FrontLineSide(1, site.Ends[site.EndOf(1, seed)]) };
    }

    public FrontLineRules Rules { get; }

    public FrontLineSite Site { get; }

    /// <summary>A full load: what everyone leaves their barrier with.</summary>
    public int Balls { get; }

    /// <summary>The two sides, by team (0 and 1).</summary>
    public IReadOnlyList<FrontLineSide> Sides => _sides;

    /// <summary>How long the countdown still has to run (s); 0 when none is.</summary>
    public float CountdownLeft { get; private set; }

    /// <summary>The side that scored last (−1: nobody has yet).</summary>
    public int LastScorer { get; private set; } = -1;

    /// <summary>The side standing behind the other's barrier right now, the one longest at it if both are; −1 for neither.</summary>
    public int Holder
    {
        get
        {
            float a = _sides[0].Holding, b = _sides[1].Holding;
            return a <= 0f && b <= 0f ? -1 : a >= b ? 0 : 1;
        }
    }

    public FrontLineSide SideOf(int team) => _sides[team & 1];

    /// <summary>The side <paramref name="team"/> plays against.</summary>
    public FrontLineSide Against(int team) => _sides[1 - (team & 1)];

    /// <summary>The side that's ahead: more points, or as many points and more hits; −1 when there's nothing in it.</summary>
    public int Leader
    {
        get
        {
            int by = _sides[0].Points != _sides[1].Points ? _sides[0].Points - _sides[1].Points : _sides[0].Hits - _sides[1].Hits;
            return by > 0 ? 0 : by < 0 ? 1 : -1;
        }
    }

    /// <summary>
    /// Whether <paramref name="team"/>'s sent-back players have to wait because an opponent is standing in their start area
    /// (<see cref="FrontLineRules.TakenKeepsOut"/>): until there's none, or it's a point.
    /// </summary>
    public bool KeptOut(int team) => Rules.TakenKeepsOut && Against(team).InTheirs;

    /// <summary>Whether <paramref name="player"/> is behind their own barrier.</summary>
    public bool BehindOwn(PlayerState player) => SideOf(player.Team).End.Contains(player.Position);

    /// <summary>How long until <paramref name="player"/>, sent back, is in again as of <paramref name="tick"/> (s; 0: they're in).</summary>
    public static float BackInAfter(PlayerState player, int tick, float dt) =>
        player.Alive || player.BackInTick < 0 ? 0f : MathF.Max(0f, (player.BackInTick - tick) * dt);

    /// <summary>How long <paramref name="player"/>'s shield still lasts as of <paramref name="tick"/> (s; 0: none).</summary>
    public static float ShieldLeft(PlayerState player, int tick, float dt) => MathF.Max(0f, (player.ShieldUntilTick - tick) * dt);

    /// <summary>How far on <paramref name="player"/>'s fill-up behind the barrier is, 0 to 1.</summary>
    public float RefillShare(PlayerState player) => Math.Clamp(player.RefillTime / Rules.Refill, 0f, 1f);

    /// <summary>Low on paint: at or under the share of a full load the rules call low.</summary>
    public bool Low(PlayerState player) => player.Marker.Paint.Loader <= Rules.LowPaint * Balls;

    /// <summary>A joining copy: the state as the server has it.</summary>
    internal void ApplyServer(float countdownLeft, int lastScorer)
    {
        CountdownLeft = countdownLeft;
        LastScorer = lastScorer;
    }

    /// <summary>A joining copy: one side as the server has it.</summary>
    internal void ApplyServer(int team, int points, int hits, float holding, bool inTheirs)
    {
        FrontLineSide side = _sides[team];
        side.Points = points;
        side.Hits = hits;
        side.Holding = holding;
        side.InTheirs = inTheirs;
    }

    /// <summary>The match is set up: where everyone stands is where they start, and come back.</summary>
    internal void SetUp(IReadOnlyList<PlayerState> players)
    {
        _starts.Clear();
        foreach (PlayerState p in players)
        {
            _starts.Add((p.Id, p.Team, p.Position));
        }
    }

    internal void StartCountdown(SimWorld sim, float seconds)
    {
        _countdownTicks = Math.Max(1, (int)MathF.Round(seconds / sim.Dt));
        _countdownSaid = int.MaxValue;
        CountdownLeft = _countdownTicks * sim.Dt;
        SayCountdown(sim);
    }

    /// <summary>One tick of the countdown, telling each whole second left; true when it's over.</summary>
    internal bool CountDown(SimWorld sim)
    {
        _countdownTicks--;
        CountdownLeft = MathF.Max(0f, _countdownTicks * sim.Dt);
        if (_countdownTicks > 0)
        {
            SayCountdown(sim);
            return false;
        }

        return true;
    }

    private void SayCountdown(SimWorld sim)
    {
        int seconds = (int)MathF.Ceiling(CountdownLeft - 0.5f * sim.Dt);
        if (seconds < _countdownSaid)
        {
            _countdownSaid = seconds;
            sim.Events.Add(new SimEvent
            {
                Type = SimEventType.CountdownTick, Tick = sim.Tick, PlayerId = -1, TargetId = -1, ColliderId = -1, Extra = seconds,
            });
        }
    }

    /// <summary>
    /// How long being hit now sends you back for (s): the longer nobody has scored, the longer, so two sides that keep each
    /// other from getting through don't do so for ever.
    /// </summary>
    public float SendBackNow(float dt) =>
        MathF.Min(Rules.SendBackMost, Rules.SendBack + Rules.SendBackGrow * MathF.Floor(_ticksSincePoint * dt / Rules.SendBackGrowEvery));

    /// <summary>
    /// One live tick, after its balls have flown: whoever was hit is sent back; each side's hold on the other's start area
    /// runs or stops; whoever's time is up comes back in; and everyone behind their own barrier fills up. True when a side
    /// scored (both can, on the same tick).
    /// </summary>
    internal bool Update(SimWorld sim, MatchState match, int firstEvent)
    {
        _ticksSincePoint++;
        int count = sim.Events.Count;
        for (int i = firstEvent; i < count; i++)
        {
            SimEvent e = sim.Events.Items[i];
            if (e.Type == SimEventType.PlayerEliminated && sim.FindPlayer(e.TargetId) is { } victim)
            {
                SendBack(sim, match, victim, e.PlayerId);
            }
            else if (e.Type == SimEventType.ShotFired && sim.FindPlayer(e.PlayerId) is { } shooter)
            {
                shooter.RefillTime = 0f;
            }
        }

        bool scored = false;
        for (int s = 0; s < _sides.Length; s++)
        {
            scored |= UpdateHold(sim, _sides[s]);
        }

        if (scored)
        {
            return true;
        }

        IReadOnlyList<PlayerState> players = sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerState p = players[i];
            if (!p.Alive)
            {
                if (p.BackInTick >= 0 && sim.Tick >= p.BackInTick && !p.Left && !KeptOut(p.Team))
                {
                    BackIn(sim, p, sim.Tick + 1 + (int)MathF.Round(Rules.Shield / sim.Dt));
                }

                continue;
            }

            UpdateIn(sim, p);
        }

        return false;
    }

    /// <summary>After a point: everyone (still in the match) back behind their barrier with a full load, and nobody holding anything.</summary>
    internal void Restart(SimWorld sim)
    {
        _ticksSincePoint = 0;
        foreach (FrontLineSide side in _sides)
        {
            side.Holding = 0f;
            side.InTheirs = false;
        }

        IReadOnlyList<PlayerState> players = sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            // Everyone to their own start at once: nobody can be standing in it.
            if (!players[i].Left)
            {
                BackIn(sim, players[i], -1, StartOf(players[i]));
            }
        }
    }

    private void SendBack(SimWorld sim, MatchState match, PlayerState victim, int by)
    {
        victim.TimesOut++;
        victim.RefillTime = 0f;
        victim.ShieldUntilTick = -1;
        float outFor = SendBackNow(sim.Dt);
        victim.BackInTick = victim.Left ? -1 : sim.Tick + Math.Max(1, (int)MathF.Round(outFor / sim.Dt));
        if (match.StatsFor(victim.Id) is { } stats)
        {
            stats.TimesOut++;
        }

        if (sim.FindPlayer(by) is { } shooter && shooter.Team != victim.Team)
        {
            SideOf(shooter.Team).Hits++;
        }

        if (!victim.Left)
        {
            sim.Events.Add(new SimEvent
            {
                Type = SimEventType.SentBack, Tick = sim.Tick, PlayerId = by, TargetId = victim.Id, Team = victim.Team, ColliderId = -1,
                Position = victim.Position, Value = outFor,
            });
        }
    }

    /// <summary>One side's hold on the other's start area this tick; true when it's a point.</summary>
    private bool UpdateHold(SimWorld sim, FrontLineSide side)
    {
        FrontLineEnd area = Against(side.Team).End;
        int holder = -1;
        bool defended = false;
        IReadOnlyList<PlayerState> players = sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerState p = players[i];
            if (!p.Alive || !p.Present || !area.Contains(p.Position))
            {
                continue;
            }

            if (p.Team == side.Team)
            {
                holder = holder < 0 ? p.Id : holder;
            }
            else
            {
                defended = true;
            }
        }

        side.InTheirs = holder >= 0;
        if (holder < 0 || defended)
        {
            if (side.Holding > 0f)
            {
                float lost = side.Holding;
                side.Holding = 0f;
                sim.Events.Add(new SimEvent
                {
                    Type = SimEventType.HoldStopped, Tick = sim.Tick, PlayerId = -1, TargetId = -1, ColliderId = -1, Team = side.Team, Value = lost,
                    Position = area.AreaMiddle,
                });
            }

            return false;
        }

        if (side.Holding <= 0f)
        {
            sim.Events.Add(new SimEvent
            {
                Type = SimEventType.HoldStarted, Tick = sim.Tick, PlayerId = holder, TargetId = -1, ColliderId = -1, Team = side.Team, Value = Rules.Hold,
                Position = area.AreaMiddle,
            });
        }

        side.Holding += sim.Dt;
        if (side.Holding < Rules.Hold - 0.5f * sim.Dt)
        {
            return false;
        }

        side.Points++;
        LastScorer = side.Team;
        sim.Events.Add(new SimEvent
        {
            Type = SimEventType.PointScored, Tick = sim.Tick, PlayerId = holder, TargetId = -1, ColliderId = -1, Team = side.Team, Extra = side.Points,
            Value = Against(side.Team).Points, Position = area.AreaMiddle,
        });
        return true;
    }

    /// <summary>Someone in, this tick: their shield goes as they cross their barrier; behind it they fill up; low on paint, they're told once.</summary>
    private void UpdateIn(SimWorld sim, PlayerState p)
    {
        bool behindOwn = BehindOwn(p);
        if (!behindOwn && p.ShieldUntilTick >= 0)
        {
            p.ShieldUntilTick = -1;
        }

        Gear.PaintSupply paint = p.Marker.Paint;
        if (behindOwn && paint.Loader < Balls)
        {
            p.RefillTime += sim.Dt;
            if (p.RefillTime >= Rules.Refill - 0.5f * sim.Dt)
            {
                p.RefillTime = 0f;
                p.ToldLow = false;
                p.Marker.Restock(Balls);
                sim.Events.Add(new SimEvent
                {
                    Type = SimEventType.Refilled, Tick = sim.Tick, PlayerId = p.Id, TargetId = -1, ColliderId = -1, Team = p.Team, Extra = Balls,
                    Position = p.Position,
                });
            }
        }
        else
        {
            p.RefillTime = 0f;
        }

        if (!p.ToldLow && Low(p))
        {
            p.ToldLow = true;
            sim.Events.Add(new SimEvent
            {
                Type = SimEventType.PaintLow, Tick = sim.Tick, PlayerId = p.Id, TargetId = -1, ColliderId = -1, Team = p.Team, Extra = paint.Loader,
                Position = p.Position,
            });
        }
    }

    private void BackIn(SimWorld sim, PlayerState player, int shieldUntil) => BackIn(sim, player, shieldUntil, ClearStartFor(sim, player));

    private void BackIn(SimWorld sim, PlayerState player, int shieldUntil, Vector3 at)
    {
        float yaw = SideOf(player.Team).End.Yaw;
        sim.ApplyBackIn(player, at, yaw, shieldUntil);
        sim.Events.Add(new SimEvent
        {
            Type = SimEventType.PlayerBackIn, Tick = sim.Tick, PlayerId = player.Id, TargetId = -1, ColliderId = -1, Team = player.Team,
            Position = at, Value = yaw, Extra = shieldUntil,
        });
    }

    /// <summary>Where <paramref name="player"/> started: theirs to come back to.</summary>
    private Vector3 StartOf(PlayerState player)
    {
        foreach ((int id, _, Vector3 at) in _starts)
        {
            if (id == player.Id)
            {
                return at;
            }
        }

        return SideOf(player.Team).End.AreaMiddle;
    }

    /// <summary>Their own start, unless someone's standing in it: then the first of their side's that's clear.</summary>
    private Vector3 ClearStartFor(SimWorld sim, PlayerState player)
    {
        Vector3 own = StartOf(player);
        if (IsClear(sim, own, player))
        {
            return own;
        }

        for (int i = 0; i < _starts.Count; i++)
        {
            if (_starts[i].Team == player.Team && IsClear(sim, _starts[i].At, player))
            {
                return _starts[i].At;
            }
        }

        return own;
    }

    private static bool IsClear(SimWorld sim, Vector3 at, PlayerState except)
    {
        float apart = sim.Config.Movement.CapsuleRadius * 2.2f;
        IReadOnlyList<PlayerState> players = sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerState p = players[i];
            if (p != except && p.Alive && p.Present && Vector3.DistanceSquared(p.Position, at) < apart * apart)
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// A front line's end: a side has its points (and more than the other: both can score on one tick, and then it goes on), or
/// everyone on a side has left. Time running out is the match's to call (<see cref="MatchState"/>).
/// </summary>
public sealed class FrontLineMode : IMatchMode
{
    public static readonly FrontLineMode Instance = new();

    public MatchResult Evaluate(SimWorld sim, MatchState match)
    {
        FrontLineState front = match.FrontLine!;
        int a = front.Sides[0].Points, b = front.Sides[1].Points;
        if (a != b && Math.Max(a, b) >= front.Rules.PointsToWin)
        {
            return new MatchResult(RoundEnd.FrontLineWon, a > b ? 0 : 1);
        }

        bool side0 = false, side1 = false, person = false;
        IReadOnlyList<PlayerState> players = sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerState p = players[i];
            if (!p.Left)
            {
                side0 |= p.Team == 0;
                side1 |= p.Team != 0;
                person |= match.Setup.IsPerson(p.Id);
            }
        }

        if (side0 != side1)
        {
            return new MatchResult(RoundEnd.LastStanding, side0 ? 0 : 1);
        }

        return match.Setup.EndWhenPeopleOut && !person && match.Setup.People.Count > 0 ? new MatchResult(RoundEnd.PeopleOut, front.Leader) : MatchResult.Undecided;
    }
}
