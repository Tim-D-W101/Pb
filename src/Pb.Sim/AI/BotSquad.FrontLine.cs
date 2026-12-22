using System.Numerics;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Pb.Sim.Players;

namespace Pb.Sim.AI;

/// <summary>
/// The squad's part in a front line: who stays back and which lane each of the others presses up (dealt afresh after every
/// point), who goes for an opponent at their barrier, and when the other side's few enough to go straight on.
/// </summary>
public sealed partial class BotSquad
{
    private FrontLineState? _frontDealtFor;
    private int _frontDealtPoints = -1;
    private float _frontLeft;
    private float _frontGuardLeft;

    private void UpdateFrontLine(FrontLineState front)
    {
        int points = front.Sides[0].Points + front.Sides[1].Points;
        if (!ReferenceEquals(_frontDealtFor, front) || points != _frontDealtPoints)
        {
            _frontDealtFor = front;
            _frontDealtPoints = points;
            _frontLeft = 0f;
            _frontGuardLeft = front.Rules.Bots.GuardFor;
            DealFrontParts(front, 0, points);
            DealFrontParts(front, 1, points);
        }

        if (_frontGuardLeft > 0f && (_frontGuardLeft -= Sim.Dt) <= 0f)
        {
            // Nobody has come yet, or whoever was sent back covers it now: the guards go up too, by their own way.
            foreach (BotBrain bot in _bots)
            {
                bot.SetFrontPart(false, bot.FrontLane);
            }
        }

        _frontLeft -= Sim.Dt;
        if (_frontLeft > 0f)
        {
            return;
        }

        _frontLeft = front.Rules.Bots.AlarmInterval;
        FrontMoment(front, 0);
        FrontMoment(front, 1);
    }

    /// <summary>
    /// A side's parts: the share that stays back (those whose way is to hold a post or watch first), and a lane for each,
    /// spread from one side to the other in an order that turns with every point.
    /// </summary>
    private void DealFrontParts(FrontLineState front, byte team, int points)
    {
        int bots = 0;
        foreach (BotBrain bot in _bots)
        {
            bots += bot.Self.Team == team ? 1 : 0;
        }

        if (bots == 0)
        {
            return;
        }

        int back = Math.Clamp((int)MathF.Round(bots * front.Rules.Bots.HoldBackShare), 0, bots - 1);
        int guards = 0, k = 0;
        int turn = (int)((Sim.MatchSeed >> (8 + team)) % 97UL) + points;
        for (int pass = 0; pass < 2; pass++)
        {
            // Holders of posts and watchers first; then whoever, if that left the share short.
            foreach (BotBrain bot in _bots)
            {
                bool keeps = bot.Archetype.Idle is Data.BotIdle.Post or Data.BotIdle.Overwatch && bot.Archetype.UseCover;
                if (bot.Self.Team == team && guards < back && (pass == 1 || keeps) && !(pass == 1 && keeps && guards >= back) && !_frontGuards.Contains(bot))
                {
                    _frontGuards.Add(bot);
                    guards++;
                }
            }
        }

        int press = bots - guards, g = 0;
        foreach (BotBrain bot in _bots)
        {
            if (bot.Self.Team != team)
            {
                continue;
            }

            if (_frontGuards.Contains(bot))
            {
                bot.SetFrontPart(true, guards == 1 ? 0f : g / (guards - 1f) * 2f - 1f);
                g++;
            }
            else
            {
                int lane = (k + turn) % press;
                bot.SetFrontPart(false, press == 1 ? (turn % 3) - 1f : lane / (press - 1f) * 2f - 1f);
                k++;
            }
        }

        _frontGuards.Clear();
    }

    private readonly List<BotBrain> _frontGuards = new(8);

    /// <summary>
    /// The moment, for side <paramref name="team"/>: the opponent nearest its start area, if any's near enough to be after it,
    /// for the nearest few to go for; and whether the other side's thin enough to press straight on.
    /// </summary>
    private void FrontMoment(FrontLineState front, byte team)
    {
        FrontLineBotRules b = front.Rules.Bots;
        FrontLineEnd own = front.SideOf(team).End;
        PlayerState? intruder = null;
        float nearest = own.HalfWidth + b.AlarmWithin;
        int theirs = 0, theirsIn = 0;
        IReadOnlyList<PlayerState> players = Sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerState p = players[i];
            if (p.Team == team || p.Left)
            {
                continue;
            }

            theirs++;
            if (!p.Alive)
            {
                continue;
            }

            theirsIn++;
            float d = own.Contains(p.Position) ? 0f : Flat(p.Position - own.AreaMiddle);
            if (d < nearest)
            {
                nearest = d;
                intruder = p;
            }
        }

        bool rush = theirs > 0 && theirsIn <= theirs * b.RushWhenIn;
        SortTeam(team, own.AreaMiddle);
        for (int k = 0; k < _byDistance.Count; k++)
        {
            _byDistance[k].SetFrontMoment(intruder is not null && k < b.Chasers ? intruder.Id : -1, rush);
        }
    }
}
