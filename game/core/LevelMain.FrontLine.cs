using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Net;
using Pb.Game.Player;
using Pb.Game.Ui;
using Pb.Sim.AI;
using Pb.Sim.Events;
using Pb.Sim.Match;
using Pb.Sim.Players;

namespace Pb.Game.Core;

/// <summary>
/// What a front line adds to the level: its lines on the HUD, whoever was sent back put in again behind their barrier (you
/// too: the camera, the controls and the clean marker), and how it stands for the log and the summary.
/// </summary>
public partial class LevelMain
{
    /// <summary>The brains walking people off (yours alone, everyone's who joined when hosting), by player: gone again as they're back in.</summary>
    private readonly Dictionary<int, BotBrain> _guides = new();

    /// <summary>You're out and don't steer: the level put a pilot in, in place of <see cref="_pilotBefore"/>.</summary>
    private bool _outOfYourHands;

    /// <summary>Hit on a front line, waiting to be put back in: the round's still yours, so it can be paused.</summary>
    private bool SentBack => _match.FrontLine is not null && _match.Phase != MatchPhase.Ended && _outOfYourHands;
    private ICommandSource? _pilotBefore;
    private FrontLineHud? _frontHud;

    // The round's tally, for the bot match's report.
    private int _frontHolds, _frontRefills, _frontBacks, _frontCountdowns;

    private void BuildFrontLineHud()
    {
        if (_match.FrontLine is not { } front)
        {
            return;
        }

        _frontHud = new FrontLineHud { Name = "FrontLineHud" };
        AddChild(_frontHud);
        _frontHud.Initialize(_sim, _player.State, front, t => TeamColor(t));
        _hud.ReserveLines(56f);
        _frontHud.Under = () => _hud.LineTop;
        _driver.AddListener(_frontHud);
    }

    /// <summary>The HUD's lines step aside for a card over the screen, the scoreboard or the pause menu.</summary>
    private void ShowFrontLineHud()
    {
        if (_frontHud is not null)
        {
            _frontHud.Visible = _overlay is null && !_scoreboard.Visible && !_pause.Open && _match.Phase is MatchPhase.Countdown or MatchPhase.Live;
        }
    }

    private void CountFrontLine(in SimEvent e)
    {
        _frontHolds += e.Type == SimEventType.HoldStarted ? 1 : 0;
        _frontRefills += e.Type == SimEventType.Refilled ? 1 : 0;
        _frontBacks += e.Type == SimEventType.PlayerBackIn && e.Extra >= 0 ? 1 : 0;
        _frontCountdowns += e.Type == SimEventType.MatchPhaseChanged && e.Extra == (int)MatchPhase.Countdown ? 1 : 0;
    }

    /// <summary>
    /// Someone's behind their barrier again, sent back or because of a point: drawn there from now on (nothing in between),
    /// their paint wiped off, and whoever steers them steering again.
    /// </summary>
    private void OnBackIn(in SimEvent e)
    {
        if (_guides.Remove(e.PlayerId, out BotBrain? guide))
        {
            _squad.Remove(guide);
        }

        if (e.PlayerId == _player.State.Id)
        {
            YoureBackIn(e.Value);
            return;
        }

        int who = e.PlayerId;
        if (_pawns.FirstOrDefault(p => p.State.Id == who) is not { } pawn)
        {
            return;
        }

        if (pawn.Pilot is NetCommandSource person)
        {
            person.WalkOff = null;
        }

        pawn.PutBack(e.Value);
        _splats.WipeOff(pawn.Visual);
    }

    /// <summary>
    /// You're in again: your own eyes (or the third-person camera), your controls, the HUD, and a clean mask and marker. A
    /// script or a bot that played you before plays on.
    /// </summary>
    private void YoureBackIn(float yaw)
    {
        if (_outOfYourHands)
        {
            _player.AutoPilot = _pilotBefore;
            _pilotBefore = null;
            _outOfYourHands = false;
        }

        _player.PutBack(yaw);
        _maskSpray.Clear();
        _markerPaint.Clear();
        if (_player.Body is { } body)
        {
            _splats.WipeOff(body);
        }

        _lastHitTravel = null;
        _hitBy = null;
        if (_spectator is null)
        {
            return;
        }

        _player.ViewModel.Hidden = false;
        _player.Camera.MakeCurrent();
        _spectator.QueueFree();
        _spectator = null;
        _hitMoment.Settle();
        _hud.BackInTheRound();
        if (_overlay is not null)
        {
            _hud.Visible = false;
        }
        else if (!_pause.Open)
        {
            CaptureMouse();
        }
    }

    /// <summary>The round tour's way to a front line's summary: a hit doesn't end one for you, but the other side leaving does.</summary>
    private void EveryoneElseLeaves()
    {
        foreach (PlayerState p in _sim.Players.Where(p => p.Team != _player.State.Team))
        {
            _sim.Withdraw(p.Id);
        }
    }

    /// <summary>"Your side 3, theirs 1." and who was ahead on hits when that settled it, for the summary's headline.</summary>
    private string FrontLineLine()
    {
        FrontLineState front = _match.FrontLine!;
        FrontLineSide us = front.SideOf(_player.State.Team), them = front.Against(_player.State.Team);
        string score = $"Your side {us.Points}, theirs {them.Points}";
        return us.Points != them.Points || _match.Result.Reason != RoundEnd.FrontLineTime ? $"{score}."
            : us.Hits != them.Hits ? $"{score} when time ran out, and it went to {(us.Hits > them.Hits ? "yours" : "theirs")} on hits: {us.Hits} against {them.Hits}."
            : $"{score} when time ran out, and {us.Hits} hits each.";
    }

    private FrontLineFacts FrontLineScore()
    {
        FrontLineState front = _match.FrontLine!;
        FrontLineSide us = front.SideOf(_player.State.Team), them = front.Against(_player.State.Team);
        return new FrontLineFacts(us.Points, them.Points, us.Hits, them.Hits);
    }

    /// <summary>How it stands, for the bot match's log ("" in every other round).</summary>
    private string FrontLineNow()
    {
        if (_match.FrontLine is not { } front)
        {
            return "";
        }

        FrontLineSide a = front.Sides[0], b = front.Sides[1];
        return $"; points {a.Points}-{b.Points}, sent back {b.Hits}-{a.Hits}, you have {_player.State.Marker.Paint.Loader} balls" +
               (front.Holder >= 0 ? $", side {front.Holder} holding for {front.SideOf(front.Holder).Holding:0.0} s" : "");
    }

    /// <summary>
    /// The bot match's line for a front line, and whether it went by its rules: everyone sent back came back in, nobody had
    /// more than a full load, and the match ended on points or on time.
    /// </summary>
    private bool FrontLineReport()
    {
        if (_match.FrontLine is not { } front)
        {
            return true;
        }

        FrontLineSide a = front.Sides[0], b = front.Sides[1];
        int over = _sim.Players.Count(p => p.Marker.Paint.Loader > front.Balls);
        int stuck = _sim.Players.Count(p => !p.Alive && !p.Left && !front.KeptOut(p.Team) && _sim.Tick - p.BackInTick > (int)_sim.Config.TickRate);
        bool ok = over == 0 && stuck == 0 && _match.Result.Reason is RoundEnd.FrontLineWon or RoundEnd.FrontLineTime;
        GD.Print($"BOT MATCH front line: {_match.Result.Reason}, points {a.Points}-{b.Points}, hits {a.Hits}-{b.Hits}, {_match.Stats.Sum(s => s.TimesOut)} sent back and " +
                 $"{_frontBacks} back in ({stuck} stuck), {_frontRefills} filled up with {front.Balls} ({over} with more), {_frontHolds} holds started, " +
                 $"{_frontCountdowns} countdowns; you were sent back {_match.StatsFor(_player.State.Id)!.TimesOut} times, camera {(_player.State.Alive == (_spectator is null) ? "in step" : "OUT OF STEP")}");
        return ok && _player.State.Alive == (_spectator is null);
    }
}
