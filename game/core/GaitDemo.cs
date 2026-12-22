using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Player;
using Pb.Game.Ui;
using Pb.Sim;
using Pb.Sim.Core;
using Pb.Sim.Players;
using SVector3 = System.Numerics.Vector3;

namespace Pb.Game.Core;

/// <summary>
/// <c>-- --gait-demo</c>: one opponent stands, walks, runs, sprints, pulls up, strafes, backs off, walks
/// crouched, slides, jumps standing and running, turns on the spot both ways and stands looking round along a clear lane while a camera tracks them
/// from the side (from in front for the look round), for checking the animation set (or the steps or the old
/// movement clips) by eye or capturing them with <c>--write-movie</c>. <c>--gait-only=NAME</c> plays only the moves whose names start
/// with NAME (after a second's stand), to film one quickly. The moves run by sim ticks, so they play out
/// the same at any rendering speed; each is printed as it starts, and the game quits after the last.
/// </summary>
public partial class GaitDemo : Node, ICommandSource
{
    /// <summary>The lane: this far back from where the opponent starts, and this far ahead (m), clear for this far either side.</summary>
    private const float LaneBack = 2f, LaneAhead = 9.5f, LaneSide = 2f;

    private static readonly Move[] Moves =
    {
        new("stand", 1.0f, 0f, 0f, InputButtons.None),
        new("walk", 2.4f, 0f, 1f, InputButtons.Walk),
        new("run", 1.5f, 0f, 1f, InputButtons.None, Turn: true),
        new("sprint", 1.2f, 0f, 1f, InputButtons.Sprint, Turn: true),
        new("stop", 1.0f, 0f, 0f, InputButtons.None),
        new("strafe right", 1.2f, 1f, 0f, InputButtons.Walk),
        new("strafe left", 1.2f, -1f, 0f, InputButtons.Walk),
        new("back off", 2.0f, 0f, -1f, InputButtons.Walk),
        new("crouched walk", 2.4f, 0f, 1f, InputButtons.Crouch),
        new("sprint off", 1.0f, 0f, 1f, InputButtons.Sprint, Turn: true),
        new("slide", 1.0f, 0f, 1f, InputButtons.Slide),
        new("get up", 0.9f, 0f, 0f, InputButtons.None),
        new("jump", 1.2f, 0f, 0f, InputButtons.Jump),
        new("run back", 1.7f, 0f, 1f, InputButtons.None, Turn: true),
        new("running jump", 0.9f, 0f, 1f, InputButtons.Jump),
        new("stand", 1.5f, 0f, 0f, InputButtons.None),
        new("turn left", 1.6f, 0f, 0f, InputButtons.None, TurnDeg: 120f),
        new("turn right", 1.6f, 0f, 0f, InputButtons.None, TurnDeg: -120f),
        new("marker up", 1.4f, 0f, 0f, InputButtons.None, MarkerUp: true),
        new("look round", 6f, 0f, 0f, InputButtons.None, Look: true),
    };

    /// <summary>The look round: the head's turn (deg, left positive) from this many seconds into it.</summary>
    private static readonly (float From, float Head)[] LookRound = { (0f, 0f), (0.8f, 55f), (2.2f, 0f), (3.2f, -60f), (4.6f, 0f) };

    private Move[] _moves = Moves;
    private float _head;

    private SimWorld _sim = null!;
    private OpponentPawn? _walker;
    private Camera3D _camera = null!;
    private SVector3 _start;
    private SVector3 _side;
    private float _yaw;
    private float _facing = float.NaN;
    private static readonly float TurnRate = Mathf.DegToRad(240f);
    private int _first = -1;
    private int _current = -1;

    /// <param name="towardSun">Which way the sun is (world, level): the camera watches from that side, so the walker is lit.</param>
    public void Start(SimWorld sim, IReadOnlyList<OpponentPawn> opponents, Hud hud, float farClip, SVector3 towardSun)
    {
        _sim = sim;
        // The nearest clear lane to the first opponent (or --gait-who's), searched outwards on a 2 m grid.
        int who = int.TryParse(Args.Value("--gait-who"), out int w) ? w : 1;
        _walker = opponents.Where(o => o.State.Alive).ElementAtOrDefault(who - 1);
        bool found = false;
        SVector3 origin = _walker?.State.Position ?? SVector3.Zero;
        for (int ring = 0; ring <= 40 && _walker is not null && !found; ring++)
        {
            for (int x = -ring; x <= ring && !found; x++)
            {
                for (int z = -ring; z <= ring && !found; z++)
                {
                    if (System.Math.Max(System.Math.Abs(x), System.Math.Abs(z)) != ring ||
                        !Ground(origin + new SVector3(x * 2f, 0f, z * 2f), out SVector3 at))
                    {
                        continue;
                    }

                    for (int i = 0; i < 8 && !found; i++)
                    {
                        float yaw = i * Mathf.Pi / 4f;
                        if (Clear(at, yaw))
                        {
                            (_start, _yaw, found) = (at, yaw, true);
                        }
                    }
                }
            }
        }

        hud.Visible = false;
        if (_walker is null || !found)
        {
            GD.PushError("GAIT DEMO found no clear lane for anyone to walk; quitting");
            GetTree().QuitCleanly(1);
            return;
        }

        if (Args.Value("--gait-only") is { Length: > 0 } only)
        {
            _moves = Moves.Take(1).Concat(Moves.Skip(1).Where(m => m.Name.StartsWith(only, System.StringComparison.Ordinal))).ToArray();
        }

        _walker.Teleport(_start, _yaw);
        _walker.Steer(this);
        SVector3 ahead = ViewAngles.FlatForward(_yaw);
        _side = new SVector3(-ahead.Z, 0f, ahead.X);
        if (SVector3.Dot(_side, towardSun) < 0f)
        {
            _side = -_side;
        }

        _camera = new Camera3D { Name = "GaitCamera", Fov = 50f, Far = farClip, Near = 0.05f };
        AddChild(_camera);
        _camera.MakeCurrent();
        Track();
        GD.Print($"GAIT DEMO {_walker.State.Name} walks a lane from {_start}, facing {Mathf.RadToDeg(_yaw):0}°");
    }

    public override void _Process(double delta)
    {
        if (_walker is not null)
        {
            Track();
            Measure((float)delta);
        }
    }

    // How the feet behave in each move, printed as the next starts: steps a second, how far a foot slides
    // while it's down (it shouldn't), and how far the hips rise and fall.
    private readonly Vector3[] _toe = new Vector3[2];
    private readonly bool[] _down = new bool[2];
    private int _steps;
    private float _slide;
    private float _downTime;
    private float _time;
    private float _hipsLow = float.MaxValue, _hipsHigh = float.MinValue;

    // Jitter: each frame, the head, both hands and the hips relative to the body's root; the biggest jump from one frame
    // to the next (cm) and the biggest jerk (the change in that jump, cm), which is what a pop shows as.
    private static readonly string[] Watched = { "Head", "LeftHand", "RightHand", "Hips" };
    private readonly Vector3[] _was = new Vector3[Watched.Length];
    private readonly Vector3[] _wasStep = new Vector3[Watched.Length];
    private int _samples;
    private int _posedSeen;
    private float _jump, _jerk, _changeJerk;
    private string _changeAt = "";
    private string _jerkBone = "";
    private int _measured = -1;
    private int _standingSteps;
    private float _settledAt;

    /// <summary>Each move is measured from this long after it starts.</summary>
    private const float Settle = 0.6f;

    private void Measure(float delta)
    {
        if (_walker!.Visual.Model is not { } model || _current < 0)
        {
            return;
        }

        if (_measured != _current)
        {
            if (_measured >= 0 && _time > 0f)
            {
                CharacterPoser poser = model.Poser;
                float slide = poser.CheckDown > 0f ? poser.CheckSlide / poser.CheckDown : 0f;
                Check(_moves[_measured].Name, slide, _jerk, _changeJerk, poser.CheckHandMiss, poser.CheckMiss, poser.GunHandGap, poser.GunChestClear);
                GD.Print($"GAIT DEMO   {_moves[_measured].Name}: {_steps / Mathf.Max(_time - _settledAt, 0.01f):0.0} steps/s, feet slide {slide:0.000} m/s while down, " +
                         $"hips {_hipsLow:0.00}–{_hipsHigh:0.00} m up, ankles up to {poser.CheckMiss * 100f:0.0} cm off their marks, " +
                         $"head/hands/hips jump up to {_jump * 100f:0.0} cm a frame, jerk up to {_jerk * 100f:0.0} cm ({_jerkBone}), " +
                         $"{_changeJerk * 100f:0.0} cm going into it ({_changeAt}), wrists up to {poser.CheckHandMiss * 100f:0.0} cm off the marker, " +
                         $"a hand up to {poser.GunHandGap * 100f:0.0} cm from the marker, the marker {poser.GunChestClear * 100f:0.0} cm off the spine, " +
                         $"feet held up to {poser.CheckLock * 100f:0.0} cm off their clips' paths, {poser.StandingSteps - _standingSteps} steps standing");
                _standingSteps = poser.StandingSteps;
                poser.CheckSlide = poser.CheckDown = poser.CheckMiss = poser.CheckHandMiss = poser.CheckLock = 0f;
                poser.GunHandGap = 0f;
                poser.GunChestClear = 1f;
            }

            _measured = _current;
            _steps = 0;
            _settledAt = 0f;
            _slide = _downTime = _time = 0f;
            _hipsLow = float.MaxValue;
            _hipsHigh = float.MinValue;
            _jump = _jerk = _changeJerk = 0f;
        }

        float floor = _walker.State.Position.Y;
        _time += delta;
        model.Poser.MeasureGun = true;
        _frameTime = delta;
        if (_time - delta < Settle && _time >= Settle)
        {
            // Measured once the move has settled in (not the start, the turn or the stop). The marker coming up
            // spends the first part of its move on the way, so that part isn't the hold.
            model.Poser.CheckSlide = model.Poser.CheckDown = model.Poser.CheckMiss = model.Poser.CheckHandMiss = model.Poser.CheckLock = 0f;
            model.Poser.GunHandGap = 0f;
            model.Poser.GunChestClear = 1f;
            _steps = 0;
            _settledAt = _time;
        }
        for (int i = 0; i < 2; i++)
        {
            Vector3 toe = model.Attachment(i == 0 ? "LeftToeBase" : "RightToeBase").GlobalPosition;
            bool down = model.Steps is { } steps ? (i == 0 ? steps.LeftPlanted : steps.RightPlanted) : toe.Y - floor < 0.06f;

            if (down && _down[i])
            {
                _slide += new Vector2(toe.X - _toe[i].X, toe.Z - _toe[i].Z).Length();
                _downTime += delta;
            }
            else if (down && !_down[i])
            {
                _steps++;
            }

            _down[i] = down;
            _toe[i] = toe;
        }

        float hips = model.Attachment("Hips").GlobalPosition.Y - floor;
        _hipsLow = Mathf.Min(_hipsLow, hips);
        _hipsHigh = Mathf.Max(_hipsHigh, hips);

        // The head, hands and hips as drawn, in the body's own frame: the poser's last pass of each frame (read here, a
        // bone's attachment can still hold the clip's pose from before the frame's IK). Each frame counts once, and the
        // moves follow on from each other, the first from the first frame drawn.
        CharacterPoser posed = model.Poser;
        if (posed.PosedFrames == _posedSeen)
        {
            return;
        }

        _posedSeen = posed.PosedFrames;
        for (int b = 0; b < Watched.Length; b++)
        {
            Vector3 at = posed.Posed[b];
            Vector3 step = at - _was[b];
            if (_samples >= 2 && _time < Settle)
            {
                // Going into the move from the last: starting, stopping, turning, crouching.
                float change = (step - _wasStep[b]).Length();
                if (change > _changeJerk)
                {
                    _changeJerk = change;
                    _changeAt = $"{Watched[b]} {_time:0.00} s in, step {step * 100f:0.0} cm after {_wasStep[b] * 100f:0.0} cm";
                }
            }

            if (_samples >= 2 && _time >= Settle)
            {
                _jump = Mathf.Max(_jump, step.Length());
                float jerk = (step - _wasStep[b]).Length();
                if (jerk > _jerk)
                {
                    _jerk = jerk;
                    _jerkBone = Watched[b];
                }
            }

            _wasStep[b] = step;
            _was[b] = at;
        }

        _samples++;
    }

    public InputCommand Next(int tick, PlayerState me)
    {
        if (_first < 0)
        {
            _first = tick;
        }

        float seconds = (tick - _first) * _sim.Config.Dt;
        int index = 0;
        float yaw = _yaw;
        float start = 0f;
        for (float end = _moves[0].Seconds; index < _moves.Length - 1 && seconds >= end; end += _moves[index].Seconds)
        {
            start = end;
            index++;
            if (_moves[index].Turn)
            {
                yaw += Mathf.Pi;
            }

            yaw += Mathf.DegToRad(_moves[index].TurnDeg);
        }

        if (index != _current)
        {
            _current = index;
            GD.Print($"GAIT DEMO {_moves[index].Name} at tick {tick}, {SVector3.Dot(me.Position - _start, ViewAngles.FlatForward(_yaw)):0.0} m down the lane");
        }

        if (index == _moves.Length - 1 && seconds >= Total())
        {
            GD.Print("GAIT DEMO done");
            if (Args.Has("--gait-check"))
            {
                // CI: the steps as measured above, against what the play-test's fixes brought them to (with room to spare).
                bool ok = _failures.Count == 0 && _checked > 0;
                float jerkLimit = Look?.FrameLimit(MaxJerk, _frameTime) ?? MaxJerk, changeLimit = Look?.FrameLimit(MaxChange, _frameTime) ?? MaxChange;
                GD.Print($"SMOKE {(ok ? "PASS" : "FAIL")}: gait check over {_checked} moves at {1f / Mathf.Max(_frameTime, 1e-4f):0} fps (jerk up to " +
                         $"{jerkLimit * 100f:0.0} cm, going into a move {changeLimit * 100f:0.0} cm){(ok ? "" : ": " + string.Join("; ", _failures))}");
                GetTree().QuitCleanly(ok ? 0 : 1);
                return new InputCommand { Tick = tick, Yaw = _facing };
            }

            GetTree().QuitCleanly();
        }

        Move move = _moves[index];
        // Hit: the marker comes up in the trigger hand. The pilot keeps them there for the move.
        me.Alive = !move.MarkerUp;
        // Looking round, the head turns to each look in turn at a bot's pace (brain.jsonc "headTurnSpeed_degps").
        float look = 0f;
        if (move.Look)
        {
            foreach ((float from, float head) in LookRound)
            {
                look = seconds - start >= from ? head : look;
            }
        }

        _head = Mathf.MoveToward(_head, Mathf.DegToRad(look), Mathf.DegToRad(300f) * _sim.Config.Dt);
        // Turning round at a normal bot's pace (difficulty.jsonc "turnSpeed_degps"), not in one tick: the steps round it
        // are part of what's shown, and an instant flip is nothing a bot does.
        _facing = float.IsNaN(_facing) ? yaw : _facing + Mathf.Clamp(Mathf.AngleDifference(_facing, yaw), -TurnRate * _sim.Config.Dt, TurnRate * _sim.Config.Dt);
        return new InputCommand
        {
            Tick = tick, Yaw = _facing, Pitch = 0f, HeadYaw = _head, Buttons = move.Buttons, Move = new System.Numerics.Vector2(move.Right, move.Forward),
        };
    }

    // The gait check's limits (--gait-check): a planted foot's slide (m/s), the head's and hands' jerk in a move and going
    // into it from the last (m, a frame: at 30 fps and above; below that, plus what the body's own smooth motion changes
    // a frame by, CharactersDef.FrameLimit), how far a wrist is from its grip and an ankle from its mark (m). A turned
    // torso leaves a wrist short of the authored point (the arm only reaches so far); a hand whose middle is further than
    // MaxGunGap from the marker's mesh has let go of it, and a marker vertex closer than ChestRadius to the spine, at chest
    // height, is inside the torso.
    private const float MaxSlide = 0.3f, MaxJerk = 0.025f, MaxChange = 0.04f, MaxWristMiss = 0.09f, MaxAnkleMiss = 0.035f;
    private const float MaxGunGap = 0.08f, ChestRadius = 0.10f;

    /// <summary>The characters' look (for the check's limits at low frame rates).</summary>
    public CharactersDef? Look { get; set; }

    private float _frameTime;
    private readonly List<string> _failures = new();
    private int _checked;

    private void Check(string move, float slide, float jerk, float change, float wrist, float ankle, float gunGap, float gunInChest)
    {
        _checked++;
        // Out, the marker is up in the trigger hand and the other hand is meant to leave it: only the gun is checked.
        if (move == "marker up")
        {
            float upGap = Look?.FrameLimit(MaxGunGap, _frameTime) ?? MaxGunGap;
            Fail(gunGap > upGap, $"{move}: the trigger hand {gunGap * 100f:0.0} cm from the marker (limit {upGap * 100f:0.0})");
            Fail(gunInChest < ChestRadius, $"{move}: the marker comes within {gunInChest * 100f:0.0} cm of the spine");
            return;
        }

        Fail(slide > MaxSlide, $"{move}: feet slide {slide:0.000} m/s");
        float maxJerk = Look?.FrameLimit(MaxJerk, _frameTime) ?? MaxJerk, maxChange = Look?.FrameLimit(MaxChange, _frameTime) ?? MaxChange;
        // At a low frame rate a hand can be a frame behind the marker. The gap allowed grows the same way the jerk does.
        float gunGapLimit = Look?.FrameLimit(MaxGunGap, _frameTime) ?? MaxGunGap;
        Fail(jerk > maxJerk, $"{move}: jerk {jerk * 100f:0.0} cm (limit {maxJerk * 100f:0.0})");
        Fail(change > maxChange, $"{move}: {change * 100f:0.0} cm going into it (limit {maxChange * 100f:0.0})");
        Fail(wrist > MaxWristMiss, $"{move}: a wrist {wrist * 100f:0.0} cm off its grip");
        Fail(ankle > MaxAnkleMiss, $"{move}: an ankle {ankle * 100f:0.0} cm off its mark");
        Fail(gunGap > gunGapLimit, $"{move}: a hand {gunGap * 100f:0.0} cm from the marker (limit {gunGapLimit * 100f:0.0})");
        Fail(gunInChest < ChestRadius, $"{move}: the marker comes within {gunInChest * 100f:0.0} cm of the spine (chest is {ChestRadius * 100f:0.0})");
    }

    private void Fail(bool failed, string what)
    {
        if (failed)
        {
            _failures.Add(what);
        }
    }

    private float Total()
    {
        float total = 0f;
        foreach (Move m in _moves)
        {
            total += m.Seconds;
        }

        return total;
    }

    /// <summary>From the side of the lane, level with the hips, keeping its distance; for the look round, closer, from in front and to the side.</summary>
    private void Track()
    {
        SVector3 at = _walker!.State.Position;
        bool look = _current >= 0 && _moves[_current].Look;
        SVector3 eye = look
            ? at + (_side * 0.7f + ViewAngles.FlatForward(_walker.State.Yaw)) * 2.4f + new SVector3(0f, 1.5f, 0f)
            : at + _side * 5.5f + new SVector3(0f, 1.1f, 0f);
        _camera.GlobalPosition = eye.ToGodot();
        _camera.LookAt((at + new SVector3(0f, look ? 1.25f : 0.95f, 0f)).ToGodot(), Vector3.Up);
    }

    /// <summary>The ground under <paramref name="near"/>, if it's within a couple of metres of its height.</summary>
    private bool Ground(SVector3 near, out SVector3 at)
    {
        bool hit = _sim.Collision.SweepSphere(near + new SVector3(0f, 2f, 0f), near - new SVector3(0f, 2f, 0f), 0f, out var floor);
        at = hit ? floor.Point : near;
        return hit;
    }

    /// <summary>Whether the lane from <paramref name="from"/> along <paramref name="yaw"/> has room to stand and level ground all along it.</summary>
    private bool Clear(SVector3 from, float yaw)
    {
        SVector3 ahead = ViewAngles.FlatForward(yaw);
        SVector3 side = new(-ahead.Z, 0f, ahead.X);
        for (float d = -LaneBack; d <= LaneAhead; d += 0.5f)
        {
            foreach (float s in new[] { -LaneSide, 0f, LaneSide })
            {
                SVector3 at = from + ahead * d + side * s;
                bool room = !_sim.Collision.SweepSphere(at + new SVector3(0f, 0.45f, 0f), at + new SVector3(0f, 1.6f, 0f), 0.4f, out _);
                bool ground = _sim.Collision.SweepSphere(at + new SVector3(0f, 0.3f, 0f), at - new SVector3(0f, 0.3f, 0f), 0f, out var floor) &&
                              System.MathF.Abs(floor.Point.Y - from.Y) < 0.1f;
                if (!room || !ground || !(_sim.Level?.Bounds.Contains(at + new SVector3(0f, 1f, 0f)) ?? true))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>One move: how long, the stick (right and forward), the buttons, whether it turns round first, and whether it's the look round.</summary>
    private readonly record struct Move(string Name, float Seconds, float Right, float Forward, InputButtons Buttons, bool Turn = false, bool Look = false,
        float TurnDeg = 0f, bool MarkerUp = false);
}
