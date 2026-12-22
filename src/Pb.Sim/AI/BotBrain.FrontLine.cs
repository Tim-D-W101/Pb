using System.Numerics;
using Pb.Sim.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Pb.Sim.Players;

namespace Pb.Sim.AI;

/// <summary>A bot's part in a front line right now.</summary>
public enum FrontDuty : byte
{
    None,

    /// <summary>Moving up on the other side's barrier, from cover to cover along its lane.</summary>
    Press,

    /// <summary>Staying near its own barrier, for whoever gets through.</summary>
    Guard,

    /// <summary>Going for an opponent who's at (or behind) its own barrier.</summary>
    Defend,

    /// <summary>Low on paint: back behind its own barrier until it's full again.</summary>
    FillUp,

    /// <summary>Behind the other side's barrier: standing there for the point.</summary>
    Hold,
}

/// <summary>
/// Bots in a front line (<see cref="FrontLineState"/>). The squad deals the parts (<see cref="BotSquad"/>): most press, each
/// up a lane of its own (the middle and the sides), a few stay near their own barrier, and whoever's nearest goes for an
/// opponent who gets there. A presser moves up in bounds, cover to cover, watching a moment from each; it fights whoever it
/// sees from cover as in any round, but goes on once they've been out of sight a moment, and the last stretch it goes
/// straight in and stands behind their barrier for the point. Low on paint, it goes back to be filled up.
/// </summary>
public sealed partial class BotBrain
{
    private bool _frontGuard;
    private float _frontLane;
    private bool _frontRush;
    private int _intruder = -1;
    private bool _bold;
    private float _fightFor;
    private float _fightLength;
    private bool _fillUp;
    private float _boundPause;
    private int _frontPost = -1;
    private Vector3 _frontPostAt;
    private bool _frontPosted;

    /// <summary>What this bot is up to in a front line (<see cref="FrontDuty.None"/> in any other round).</summary>
    public FrontDuty Front =>
        _sim.Match?.FrontLine is not { } front ? FrontDuty.None
        : front.Against(Self.Team).End.Contains(Self.Position) ? FrontDuty.Hold
        : _fillUp ? FrontDuty.FillUp
        : _intruder >= 0 ? FrontDuty.Defend
        : _frontGuard ? FrontDuty.Guard
        : FrontDuty.Press;

    /// <summary>The lane it presses up: −1 (the left side, facing the other end) to 1 (the right).</summary>
    public float FrontLane => _frontLane;

    /// <summary>The squad's word on this bot's part: whether it stays back, and its lane.</summary>
    internal void SetFrontPart(bool guard, float lane)
    {
        if (guard != _frontGuard || lane != _frontLane)
        {
            _frontGuard = guard;
            _frontLane = lane;
            _frontPosted = false;
        }
    }

    /// <summary>The squad's word on the moment: the opponent at this side's barrier to go for (−1: none), and whether to press on without a pause.</summary>
    internal void SetFrontMoment(int intruder, bool rush)
    {
        _frontRush = rush;
        if (intruder >= 0 && intruder != _intruder && _sim.FindPlayer(intruder) is { } who)
        {
            Senses.Alarm(who.Id, who.Position);
        }

        _intruder = intruder;
    }

    /// <summary>
    /// Just put back behind its barrier (hit, or a point was scored): a fresh start there, as at the match's: nothing known
    /// of the others, no path, cover or fight.
    /// </summary>
    internal void BackIn()
    {
        if (_ride != RideState.None)
        {
            EndRide();
        }

        Senses.Forget();
        _squad.Cover.Release(Self.Id);
        _outFor = 0f;
        _hasGoal = false;
        _needPath = false;
        _arrived = false;
        _path.Clear();
        _waypoint = 0;
        _repaths = 0;
        _stuckFor = 0f;
        _cover = -1;
        _onAlarm = false;
        _hunting = false;
        _dutyPost = null;
        _vantage = -1;
        _vantageTried = false;
        _relocating = false;
        _shotsHere = 0;
        _triggerHeld = 0;
        _steady = 0f;
        _wasVisible = false;
        _quietFor = 0f;
        _doorLeaf = -1;
        _unstickFor = 0f;
        _steppingRound = 0f;
        _yaw = _wantYaw = Self.Yaw;
        _pitch = _wantPitch = 0f;
        _decideIn = 0f;
        _fillUp = false;
        _intruder = -1;
        _boundPause = 0f;
        _bold = false;
        _frontPosted = false;
        SetMode(BotMode.Idle);
        SetPhase(CoverPhase.None, 0f);
    }

    /// <summary>What to do next in a front line: fill up, stand where the point is, fight, defend, or get on with its part.</summary>
    private void DecideFrontLine(FrontLineState front, Awareness? f, bool seen)
    {
        FrontLineBotRules b = front.Rules.Bots;
        if (front.Against(Self.Team).End.Contains(Self.Position))
        {
            // Behind their barrier: nothing takes it out again, not even an empty loader (three seconds there is a point,
            // and everyone's full again); it shoots from in there.
            _fillUp = false;
            BackToFrontPart();
            return;
        }

        int loader = Self.Marker.Paint.Loader;
        if (_fillUp ? loader >= front.Balls : loader == 0 || (!seen && loader <= b.RefillBelow * front.Balls))
        {
            _fillUp = !_fillUp;
            if (_fillUp)
            {
                Shout(CalloutKind.Refill);
            }
        }

        if (_fillUp)
        {
            if (Mode != BotMode.Resupply)
            {
                SetMode(BotMode.Resupply);
                GoTo(OwnRow(front), BotGait.Run);
            }

            return;
        }

        if (seen && !GoingIn(front, f!) && !(Dashing && FlatDistance(f!.LastKnown, Self.Position) > b.FightWithin))
        {
            if (Mode != BotMode.Engage)
            {
                StartEngage(f!);
                _fightFor = 0f;
                _fightLength = b.FightMin + (b.FightMax - b.FightMin) * _rng.NextFloat();
            }
            else if (_fightFor >= _fightLength && !_frontGuard && _intruder < 0 && Phase is CoverPhase.Hiding or CoverPhase.None)
            {
                // Neither's getting anywhere: on to the next cover, whatever they do.
                BackToFrontPart();
                NextBound(front, bold: true);
            }
            else
            {
                CheckCover(f!);
            }

            return;
        }

        if (!seen && Mode == BotMode.Engage && f is { Spotted: true } && f.SinceSeen < b.PressAfter)
        {
            return; // they ducked: a moment for them to show again
        }

        if (_intruder >= 0 && _sim.FindPlayer(_intruder) is { Alive: true } intruder)
        {
            if (Mode != BotMode.Push || _arrived || !_hasGoal || FlatDistance(_goal, intruder.Position) > 2f)
            {
                SetMode(BotMode.Push);
                GoTo(_squad.Grid.TrySnap(intruder.Position, out Vector3 at) ? at : intruder.Position, BotGait.Run);
            }

            return;
        }

        BackToFrontPart();
    }

    /// <summary>On its way up to the next cover.</summary>
    private bool Pressing => Mode == BotMode.Idle && !_frontGuard;

    /// <summary>On a bold bound: sprinting for the next cover, not stopping to shoot.</summary>
    private bool Dashing => _bold && _hasGoal && !_arrived && Pressing && _sim.Match?.FrontLine is not null;

    private void BackToFrontPart()
    {
        if (Mode != BotMode.Idle)
        {
            SetMode(BotMode.Idle);
            Stop();
            _boundPause = 0f;
            _frontPosted = false;
        }
    }

    /// <summary>
    /// On the last stretch to their barrier, and the one it sees isn't in its way (not near that barrier): it doesn't stop to
    /// fight, but goes on in, shooting as it can.
    /// </summary>
    private bool GoingIn(FrontLineState front, Awareness f)
    {
        FrontLineEnd theirs = front.Against(Self.Team).End;
        float within = front.Rules.Bots.RushWithin;
        return !_frontGuard && Mode == BotMode.Idle && FlatDistance(Self.Position, theirs.AreaMiddle) < within &&
               FlatDistance(f.LastKnown, theirs.AreaMiddle) > within;
    }

    /// <summary>Its part in a front line, with nobody to fight: fill up, hold, guard or press on.</summary>
    private void ActFrontLine(FrontLineState front, float dt)
    {
        FrontLineEnd theirs = front.Against(Self.Team).End;
        if (theirs.Contains(Self.Position))
        {
            HoldTheirs(theirs, dt);
        }
        else if (_frontGuard)
        {
            GuardOwn(front, dt);
        }
        else
        {
            PressOn(front, dt);
        }
    }

    /// <summary>Filling up: back to the row it started in, then down behind the barrier, watching the front, until it's full.</summary>
    private void ActFillUp(FrontLineState front, float dt)
    {
        FrontLineEnd own = front.SideOf(Self.Team).End;
        if (_hasGoal && !_arrived)
        {
            FollowPath(dt);
            LookAlongPath();
            return;
        }

        if (!own.Contains(Self.Position))
        {
            GoTo(OwnRow(front), BotGait.Run);
            return;
        }

        Stop();
        _cmd.Buttons |= InputButtons.Crouch;
        _wantYaw = Sweep(own.Yaw, dt);
        _wantPitch = 0f;
    }

    /// <summary>A place behind its own barrier, in the row everyone starts in, at its lane.</summary>
    private Vector3 OwnRow(FrontLineState front)
    {
        FrontLineEnd own = front.SideOf(Self.Team).End;
        Vector3 at = own.Middle - own.Forward * MathF.Min(front.Rules.StartBehind, own.Depth * 0.7f) + own.Across * (_frontLane * own.HalfWidth * 0.7f);
        return _squad.Grid.TrySnap(at, out Vector3 snapped) && own.Contains(snapped) ? snapped : Home;
    }

    /// <summary>Behind their barrier: to the back of their start area, down, facing where they come back and the ground they'd run in over.</summary>
    private void HoldTheirs(FrontLineEnd theirs, float dt)
    {
        Vector3 back = theirs.Middle - theirs.Forward * (theirs.Depth - 0.8f) + theirs.Across * (_frontLane * theirs.HalfWidth * 0.7f);
        if (!_frontPosted || _frontPost != -2)
        {
            _frontPosted = true;
            _frontPost = -2;
            _frontPostAt = _squad.Grid.TrySnap(back, out Vector3 snapped) && theirs.Contains(snapped) ? snapped : Self.Position;
            GoTo(_frontPostAt, BotGait.Run);
        }

        if (_hasGoal && !_arrived)
        {
            FollowPath(dt);
        }
        else
        {
            Stop();
            _cmd.Buttons |= InputButtons.Crouch;
        }

        _wantYaw = Sweep(theirs.Yaw, dt);
        _wantPitch = 0f;
    }

    /// <summary>Staying back: at cover near its own barrier, watching the front.</summary>
    private void GuardOwn(FrontLineState front, float dt)
    {
        FrontLineEnd own = front.SideOf(Self.Team).End;
        if (!_frontPosted || _frontPost == -2)
        {
            _frontPosted = true;
            Vector3 ideal = own.Middle + own.Forward * front.Rules.Bots.GuardAhead + own.Across * (_frontLane * own.HalfWidth);
            _frontPost = FrontCover(ideal, front.Rules.Bots.BoundCoverWithin, own.Forward, float.MinValue, own);
            _frontPostAt = _frontPost >= 0 ? _squad.Cover.Points[_frontPost].Position : OwnRow(front);
            GoTo(_frontPostAt, Archetype.MoveGait);
        }

        if (_hasGoal && !_arrived)
        {
            FollowPath(dt);
            LookAlongPath();
            return;
        }

        WatchFrom(_frontPost, own.Yaw, dt);
    }

    /// <summary>
    /// Moving up: a bound to cover nearer their barrier along its lane, a moment there looking out for whoever's ahead, and
    /// the next; from close enough, straight in behind it.
    /// </summary>
    private void PressOn(FrontLineState front, float dt)
    {
        FrontLineBotRules b = front.Rules.Bots;
        FrontLineEnd theirs = front.Against(Self.Team).End;
        if (_boundPause > 0f)
        {
            _boundPause -= dt;
            WatchFrom(_cover, YawTo(Self.Position, theirs.Middle), dt);
            return;
        }

        if (!_hasGoal && WaitsForTeammate(front))
        {
            WatchFrom(-1, YawTo(Self.Position, theirs.Middle), dt);
            return;
        }

        if (!_hasGoal)
        {
            NextBound(front, _frontRush || _rng.NextFloat() < b.BoldShare);
        }

        FollowPath(dt);
        LookAlongPath();
        if (Dashing && _cmd.Move.Y >= _sim.Config.Movement.SprintMinForwardInput)
        {
            _cmd.Buttons |= InputButtons.Sprint;
        }

        if (_arrived)
        {
            _hasGoal = false;
            _boundPause = _frontRush ? 0f : b.BoundPauseMin + (b.BoundPauseMax - b.BoundPauseMin) * _rng.NextFloat();
        }
    }

    /// <summary>Still behind its barrier with a teammate about to come back in: worth a moment, two going up together do better than one.</summary>
    private bool WaitsForTeammate(FrontLineState front)
    {
        if (_frontRush || !front.BehindOwn(Self) || front.KeptOut(Self.Team))
        {
            return false;
        }

        float within = front.Rules.Bots.WaveWait;
        IReadOnlyList<PlayerState> players = _sim.Players;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerState p = players[i];
            if (p.Team == Self.Team && !p.Alive && !p.Left && p.BackInTick >= 0 && FrontLineState.BackInAfter(p, _tick, _sim.Dt) <= within)
            {
                return true;
            }
        }

        return false;
    }

    private void NextBound(FrontLineState front, bool bold)
    {
        FrontLineBotRules b = front.Rules.Bots;
        FrontLineEnd own = front.SideOf(Self.Team).End, theirs = front.Against(Self.Team).End;
        _bold = bold;
        _boundPause = 0f;
        float total = MathF.Max(front.Site.Length, 1f);
        float at = own.Ahead(Self.Position);
        if (FlatDistance(Self.Position, theirs.AreaMiddle) <= b.RushWithin || at > total)
        {
            // Close enough: in behind it, at its lane's side of it.
            _bold = true;
            Vector3 inside = theirs.AreaMiddle - theirs.Across * (_frontLane * theirs.HalfWidth * 0.6f);
            _squad.Cover.Release(Self.Id);
            _cover = -1;
            GoTo(_squad.Grid.TrySnap(inside, out Vector3 snapped) && theirs.Contains(snapped) ? snapped : theirs.AreaMiddle, BotGait.Run);
            return;
        }

        // The lane: out to the side of the ground in the middle of it, closing on the barriers at either end.
        float next = MathF.Min(MathF.Max(at, 0f) + b.BoundMin + (b.BoundMax - b.BoundMin) * _rng.NextFloat(), total);
        float share = next / total;
        float width = own.HalfWidth + (theirs.HalfWidth - own.HalfWidth) * share;
        float out_ = MathF.Sin(MathF.PI * Math.Clamp(share, 0f, 1f)) * b.LaneWidth;
        Vector3 middle = Vector3.Lerp(own.Middle, theirs.Middle, share);
        Vector3 ideal = middle + own.Across * (_frontLane * (width * 0.7f + out_));
        if (_sim.Level?.Place?.Bounds is { } ground)
        {
            ideal.X = Math.Clamp(ideal.X, ground.Min.X + 1.5f, ground.Max.X - 1.5f);
            ideal.Z = Math.Clamp(ideal.Z, ground.Min.Z + 1.5f, ground.Max.Z - 1.5f);
        }

        _cover = FrontCover(ideal, b.BoundCoverWithin, own.Forward, at + 2f, own);
        Vector3 goal = _cover >= 0 ? _squad.Cover.Points[_cover].Position : _squad.Grid.TrySnap(ideal, out Vector3 open) ? open : theirs.AreaMiddle;
        GoTo(goal, BotGait.Run);
    }

    /// <summary>At a cover point (or where it stands), looking out from it the way the other side is.</summary>
    private void WatchFrom(int cover, float yaw, float dt)
    {
        _cover = cover;
        if (cover >= 0)
        {
            HoldCover(peek: true);
        }
        else
        {
            Stop();
        }

        _wantYaw = Sweep(yaw, dt);
        _wantPitch = 0f;
    }

    /// <summary>
    /// The free cover nearest <paramref name="ideal"/> (within <paramref name="within"/> of it) that's between its back and
    /// the way <paramref name="forward"/>, at least <paramref name="beyond"/> ahead of the barrier, claimed; −1 for none.
    /// </summary>
    private int FrontCover(Vector3 ideal, float within, Vector3 forward, float beyond, FrontLineEnd own)
    {
        CoverSet cover = _squad.Cover;
        ideal.Y = Self.Position.Y;
        cover.Near(ideal, within, _near);
        int best = -1;
        float bestScore = float.MinValue;
        for (int k = 0; k < _near.Count; k++)
        {
            int i = _near[k];
            CoverPoint p = cover.Points[i];
            int holder = cover.ClaimedBy(i);
            if ((holder != -1 && holder != Self.Id) || p.Stranded || !p.CanShoot || own.Ahead(p.Position) < beyond ||
                Vector3.Dot(p.Normal, forward) > -0.35f || !Inside(p.Position))
            {
                continue; // taken, no use, not far enough on, or open towards them
            }

            float score = TieBreak(i) * 2f - FlatDistance(p.Position, ideal);
            if (score > bestScore && _squad.Grid.Connected(Self.Position, p.Position))
            {
                bestScore = score;
                best = i;
            }
        }

        return best >= 0 && cover.Claim(best, Self.Id) ? best : -1;
    }

    /// <summary>Inside the ground the match is played on.</summary>
    private bool Inside(Vector3 at) => _sim.Level?.Place is not { } place || place.Contains(at);
}
