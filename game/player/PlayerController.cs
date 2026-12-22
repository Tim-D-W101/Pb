using System;
using Godot;
using Pb.Game.Core;
using Pb.Net.Client;
using Pb.Sim;
using Pb.Sim.Core;
using Pb.Sim.Players;

namespace Pb.Game.Player;

/// <summary>
/// The local player's controller: a <see cref="PawnBody"/> driven by devices (or an
/// <see cref="ICommandSource"/>), with the camera and viewmodel. The camera turns at render rate for
/// responsiveness, and its position and lean roll are interpolated between ticks, so 120 Hz physics
/// looks smooth at 144 Hz.
/// <para>
/// Two views (Phase 7): first person, from your eyes with the marker in front of you, and <b>third person</b>
/// (<see cref="ThirdPerson"/>), the camera behind your eyes and over the marker's shoulder with your own body drawn. In
/// third person the look turns the camera; each tick the point under the crosshair is found along the camera's line, and
/// the command's aim is the line from your eyes to it, so the sim (which fires from the marker toward what the eyes'
/// line meets, and knows nothing of cameras) sends the ball where the crosshair is. Where cover stops it short, that's
/// marked (<see cref="ShotMark"/>).
/// </para>
/// </summary>
public partial class PlayerController : PawnBody, IPlayerDriver, IPredictedBody
{
    private PresentationDef _view = null!;
    private GameSettings _settings = null!;
    private Node3D _head = null!;
    private float _yaw;
    private float _pitch;
    private Vector3 _previousEye;
    private Vector3 _currentEye;
    private float _previousRoll;
    private float _currentRoll;
    private float _previousShoulder = 1f;
    private float _currentShoulder = 1f;

    // Where you looked last frame, for how the marker trails a turn.
    private float _lookedYaw, _lookedPitch;

    // The seat (M5.7): the head's sway against the pulls of driving (in the body's frame) and how fast it's going, the
    // seat's velocity at the last two ticks (its pulls), and the clock the shaking runs on.
    private Vector3 _seatLag, _seatLagSpeed, _seatVelocity, _seatPull;

    /// <summary>The head's spring is stepped at least this often (Hz).</summary>
    private const float SpringRate = 120f;
    private float _shakeClock;
    private float _bobPhase;

    public Camera3D Camera { get; private set; } = null!;

    public ViewModel ViewModel { get; private set; } = null!;

    /// <summary>
    /// Your own body, drawn from your hitbox rig like anyone else's: in first person only its shadow, so you see
    /// yourself on the ground; all of it in third person, and once you're out, for the spectator camera. Without a
    /// character model (no art) it's the hitbox's boxes, and hidden in first person.
    /// </summary>
    public CharacterVisual? Body { get; private set; }

    private Vector3 _joltPush;
    private float _joltRoll;
    private float _joltStrength;
    private float _joltAge = 10f;

    /// <summary>When set, drives the player instead of devices.</summary>
    public ICommandSource? AutoPilot { get; set; }

    /// <summary>
    /// The touch screen's controls (Phase 6), where there are any: while you play by touch the stick, the buttons and the
    /// look come from them instead of the keys, the mouse and a pad.
    /// </summary>
    public Pb.Game.Ui.TouchControls? Touch { get; set; }

    /// <summary>How far in AIM is (0 out … 1 in): the view narrows by touch's aim, easing in and out.</summary>
    private float _aim;

    // ---- Third person (Phase 7)

    /// <summary>
    /// The third-person view is asked for (Settings, the view key, the touch button): the camera eases out behind you,
    /// or back into your eyes.
    /// </summary>
    public bool ThirdPerson { get; set; }

    /// <summary>How far out the view is: 0 in your eyes … 1 fully third person (eased as the view changes).</summary>
    public float ThirdShare => Smooth(_third);

    /// <summary>
    /// The command's aim: your look in first person; in third, the line from your eyes to what's under the crosshair
    /// (<see cref="CrosshairPoint"/>).
    /// </summary>
    public float AimYaw { get; private set; }

    public float AimPitch { get; private set; }

    /// <summary>Third person: the point under the crosshair, along the camera's line, as the last tick found it.</summary>
    public Vector3 CrosshairPoint { get; private set; }

    /// <summary>
    /// Third person: where the ball will break when that isn't under the crosshair (cover in the muzzle's way that the
    /// camera sees over or round, or the muzzle against a wall); null when it will go where the crosshair is.
    /// </summary>
    public Vector3? ShotMark { get; private set; }

    /// <summary>How far the camera is from your eyes now (m; 0 in first person).</summary>
    public float CameraDistance { get; private set; }

    /// <summary>Third person: where the camera's line starts (your head; over a vehicle's middle, riding). Nothing of the level may lie between it and the camera.</summary>
    public Vector3 ViewFrom { get; private set; }

    /// <summary>
    /// Aiming: AIM by touch, or the aim button held (the right mouse button, the pad's left trigger); not at a sprint. The
    /// view narrows and the look slows; in third person the camera comes in over the shoulder. Nothing the sim decides.
    /// </summary>
    public bool Aiming => Script is { } script ? script().Aim
        : Touch is { InControl: true } touch ? touch.Aiming
        : AutoPilot is null && !Muted && !State.Sprinting && Input.IsActionPressed("aim") &&
          (Input.MouseMode == Input.MouseModeEnum.Captured || Input.GetConnectedJoypads().Count > 0);

    /// <summary>What a demo holds at the controls for a tick: the stick, the buttons, and the aim button.</summary>
    public readonly record struct ScriptedInput(System.Numerics.Vector2 Move, InputButtons Buttons, bool Aim);

    /// <summary>
    /// A demo at the controls (the third-person demo): what it holds this tick, in place of the keys, the mouse, a pad and
    /// the touch screen; it turns the look with <see cref="Look"/>. Unlike an <see cref="AutoPilot"/>, whose commands are
    /// taken as they come, these are made the way yours are: in third person the aim goes through the crosshair.
    /// </summary>
    public Func<ScriptedInput>? Script { get; set; }

    /// <summary>Points the look (the camera) along <paramref name="yaw"/> and <paramref name="pitch"/> (radians), as a demo does.</summary>
    public void Look(float yaw, float pitch)
    {
        _yaw = yaw;
        _pitch = Math.Clamp(pitch, -Move.MaxPitch, Move.MaxPitch);
    }

    private float _third;
    private float _ride;
    private bool _wasRiding;
    private Vector3 _pivot;
    private bool _pivotSet;
    // How far out along its way the camera is let (shares of each stretch): to the shoulder's side, back from there, and
    // along the straight line from the head. Each is pulled in at once and let back out at the data's speed.
    private float _beside = 1f, _back = 1f, _direct = 1f;
    private Vector3 _cameraAt;

    /// <summary>
    /// On a joining copy: turns the command sampled into the one the server will read (quantised and numbered), which
    /// the body then moves by, so the prediction and the server's moves agree.
    /// </summary>
    public Func<InputCommand, InputCommand>? Predict { get; set; }

    /// <summary>
    /// On a joining copy: how far the camera is drawn off the body while a small correction eases out (world space).
    /// </summary>
    public Func<System.Numerics.Vector3>? CorrectionOffset { get; set; }

    public float Yaw => _yaw;

    public float Pitch => _pitch;

    public void Initialize(SimWorld sim, PlayerState state, PresentationDef view, GameSettings settings, Color teamColor)
    {
        InitializeBody(sim, state);
        _view = view;
        _settings = settings;
        _yaw = state.Yaw;
        _pitch = state.Pitch;

        // The head is top-level so it can be interpolated independently of the body's tick steps.
        _head = new Node3D { Name = "Head", TopLevel = true };
        AddChild(_head);
        Camera = new Camera3D { Name = "Camera", Current = true, Near = view.Camera.NearClip_m, Far = view.Camera.FarClip_m };
        _head.AddChild(Camera);
        ViewModel = new ViewModel { Name = "ViewModel" };
        Camera.AddChild(ViewModel);
        ViewModel.Build(view.ViewModel, view.MarkerModel, teamColor);

        _currentEye = _previousEye = state.EyePosition.ToGodot();
        _currentRoll = _previousRoll = state.LeanRoll;
        AimYaw = _yaw;
        AimPitch = _pitch;
        _cameraAt = _currentEye;
        ApplyCamera(0f, 1f);
    }

    /// <summary>Gives you a body (see <see cref="Body"/>) in <paramref name="jersey"/>, the <paramref name="look"/>th model and tint.</summary>
    public void BuildBody(CharactersDef? characters, Color jersey, int look)
    {
        var body = new CharacterVisual { Name = "Body" };
        AddChild(body);
        body.Build(Sim, State, jersey, characters, look, _view.MarkerModel);
        // Without a model (no art) the body is its hitbox boxes: kept for the third-person view, hidden otherwise (as
        // before, when there was no body at all without the art).
        body.ShadowOnly = true;
        body.Hidden = !body.HasModel;
        Body = body;
    }

    public override void Teleport(System.Numerics.Vector3 position, float yaw)
    {
        base.Teleport(position, yaw);
        _yaw = yaw;
        _pitch = 0f;
        _currentEye = _previousEye = State.EyePosition.ToGodot();
        AimYaw = _yaw;
        AimPitch = _pitch;
        _pivotSet = false; // the third-person camera goes with you, not gliding over
        // Both poses the body interpolates between, so it doesn't slide over from where you were.
        Body?.Capture();
        Body?.Capture();
    }

    /// <summary>Front line: back behind your barrier, looking out over it, your marker and gloves wiped clean.</summary>
    public override void PutBack(float yaw)
    {
        base.PutBack(yaw);
        _currentRoll = _previousRoll = State.LeanRoll;
        Body?.StartAfresh();
    }

    /// <summary>Typing in the chat: your keys don't move you (the mouse still looks round).</summary>
    public bool Muted { get; set; }

    public InputCommand Step(int tick, float dt)
    {
        InputCommand cmd = AutoPilot is not null ? AutoPilot.Next(tick, State)
            : Muted ? Still(tick)
            : SampleDevices(tick);
        if (AutoPilot is not null)
        {
            _yaw = cmd.Yaw;
            _pitch = cmd.Pitch;
        }

        AimYaw = cmd.Yaw;
        AimPitch = cmd.Pitch;
        if (Predict is not null)
        {
            cmd = Predict(cmd);
        }

        ApplyCommand(cmd, dt);
        Body?.Capture();

        _previousEye = _currentEye;
        _currentEye = State.EyePosition.ToGodot();
        _previousRoll = _currentRoll;
        _currentRoll = State.LeanRoll;
        _previousShoulder = _currentShoulder;
        _currentShoulder = State.Shoulder;
        // In a vehicle, the pull on the seat this tick (its change of velocity), which the head sways against.
        Vector3 seatVelocity = State.Vehicle >= 0 ? State.Velocity.ToGodot() : Vector3.Zero;
        _seatPull = State.Vehicle >= 0 && _seatVelocity != Vector3.Zero ? (seatVelocity - _seatVelocity) / dt : Vector3.Zero;
        _seatVelocity = seatVelocity;
        return cmd;
    }

    /// <summary>Hands off the controls (typing in the chat): nothing held, the aim where the view has it.</summary>
    private InputCommand Still(int tick)
    {
        (float yaw, float pitch) = Aim();
        return new InputCommand { Tick = tick, Yaw = yaw, Pitch = pitch };
    }

    /// <summary>A correction: the body back where the server had it (the replay that follows moves it on).</summary>
    void IPredictedBody.Reset(in PredictedState state) => FollowState(state.Grounded);

    /// <summary>A correction's replay: one of your earlier commands again, by the movement rules.</summary>
    void IPredictedBody.Move(in InputCommand command, float dt) => ApplyCommand(command, dt);

    /// <summary>Turns the view by <paramref name="yaw"/> and <paramref name="pitch"/> (radians; left and up), as a finger drags it.</summary>
    public void Turn(float yaw, float pitch)
    {
        if (AutoPilot is not null)
        {
            return;
        }

        _yaw += yaw;
        _pitch = Math.Clamp(_pitch + pitch * (_settings.InvertY ? -1f : 1f), -Move.MaxPitch, Move.MaxPitch);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (AutoPilot is null && e is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            // Aiming (the aim button held), the look slows as it does by touch.
            float sensitivity = _settings.MouseSensitivityDegPerCount * Units.DegreesToRadians * Mathf.Lerp(1f, _view.Touch.Aim.LookScale, _aim);
            _yaw -= motion.Relative.X * sensitivity;
            _pitch -= motion.Relative.Y * sensitivity * (_settings.InvertY ? -1f : 1f);
            _pitch = Math.Clamp(_pitch, -Move.MaxPitch, Move.MaxPitch);
        }
    }

    public override void _Process(double delta)
    {
        if (State is null)
        {
            return;
        }

        if (AutoPilot is null)
        {
            Vector2 stick = Input.GetVector("look_left", "look_right", "look_up", "look_down");
            float magnitude = stick.Length();
            if (magnitude > 0f)
            {
                float curved = Mathf.Pow(Mathf.Min(magnitude, 1f), _settings.StickCurve);
                Vector2 look = stick / magnitude * curved * _settings.StickSpeedDegps * Units.DegreesToRadians * (float)delta * Mathf.Lerp(1f, _view.Touch.Aim.LookScale, _aim);
                _yaw -= look.X;
                _pitch -= look.Y * (_settings.InvertY ? -1f : 1f);
                _pitch = Math.Clamp(_pitch, -Move.MaxPitch, Move.MaxPitch);
            }
        }

        float speed = State.HorizontalSpeed;
        if (_settings.HeadBob && IsOnFloor() && speed > 0.5f && State.Stance != Stance.Sliding && State.Vehicle < 0)
        {
            _bobPhase += speed * (float)delta / _view.Camera.HeadBobStride_m * Mathf.Tau;
        }
        else
        {
            _bobPhase = Mathf.MoveToward(_bobPhase % Mathf.Tau, 0f, (float)delta * 4f);
        }

        ViewModel.Side = State.Shoulder;
        // On a ladder, and at a buggy's wheel with the marker on its sling, it's out of sight.
        ViewModel.Lowered = State.OnLadder || State.Sling > 0.5f;
        bool drives = Sim.Vehicles.Of(State) is { } driven && State.Seat == driven.Params.DriverSeat;
        ViewModel.OneHanded = drives;
        ViewModel.RefillProgress = State.Marker.Refill.Active ? State.Marker.Refill.Progress(State.Marker.Paint.Params) : -1f;
        int capacity = State.Marker.Paint.FullLoad;
        ViewModel.LoaderFill = capacity > 0 ? (float)State.Marker.Paint.Loader / capacity : 0f;
        // The marker's own motion in your hands: how fast you're turning, walking and falling. A jump of the look (a respawn, a
        // demo's cut) isn't a turn.
        float dt = Mathf.Max((float)delta, 1e-4f);
        var turned = new Vector2(Mathf.RadToDeg(Mathf.AngleDifference(_lookedYaw, _yaw)), Mathf.RadToDeg(_pitch - _lookedPitch));
        (_lookedYaw, _lookedPitch) = (_yaw, _pitch);
        bool riding = State.Vehicle >= 0;
        ViewModel.Move((float)delta, turned.Length() > 60f ? Vector2.Zero : turned / dt, riding || State.Stance == Stance.Sliding ? 0f : speed,
            riding ? 0f : State.Velocity.Y, riding || State.OnLadder || IsOnFloor(), !_settings.HeadBob);
        ApplyCamera((float)Engine.GetPhysicsInterpolationFraction(), Mathf.Min(1f, speed / Mathf.Max(0.1f, Move.RunSpeed)));
        // Your hands on the wheel, seen from your own eyes: both, or the left alone with the marker up in the other.
        bool own = drives && !ViewModel.ThirdPerson && !ViewModel.Hidden && Camera.Current;
        World.VehicleViews.Current?.ShowHands(own ? State.Vehicle : -1, own, own && ViewModel.Lowered);
    }

    /// <summary>
    /// World position where the drawn barrel tip appears (for the ball's visual blend): the first-person marker's, or in
    /// third person your body's, which is where the sim has the muzzle.
    /// </summary>
    public Vector3 VisualMuzzlePosition() => _third > 0.5f ? Sim.SolveShot(State).Origin.ToGodot() : ViewModel.ApparentMuzzle(Camera);

    /// <summary>
    /// A ball hit you, pushing along <paramref name="push"/> at <paramref name="speed"/> (m/s): the view jolts,
    /// rolling away from the side it came from, harder the faster the ball.
    /// </summary>
    public void Jolt(Vector3 push, float speed)
    {
        var flat = new Vector3(push.X, 0f, push.Z);
        if (flat.LengthSquared() < 1e-4f)
        {
            return;
        }

        _joltPush = flat.Normalized();
        Vector3 right = new(Mathf.Cos(_yaw), 0f, -Mathf.Sin(_yaw));
        // Hit from the left (pushed right), the view rolls right, as a head knocked that way would.
        _joltRoll = _joltPush.Dot(right) >= 0f ? 1f : -1f;
        _joltStrength = Mathf.Clamp(speed / 90f, 0.3f, 1f) * _settings.CameraJolt;
        _joltAge = 0f;
    }

    private void ApplyCamera(float alpha, float bobWeight)
    {
        _joltAge += (float)GetProcessDeltaTime();
        Vector3 eye = _previousEye.Lerp(_currentEye, alpha) + (CorrectionOffset?.Invoke().ToGodot() ?? Vector3.Zero);
        float bob = _settings.HeadBob ? Mathf.Sin(_bobPhase) * _view.Camera.HeadBobAmplitude_m * bobWeight : 0f;
        _head.GlobalPosition = eye + new Vector3(0f, bob, 0f);
        // Leaning right rolls the view clockwise (negative about the view axis), by part of the body's roll.
        float roll = Mathf.Lerp(_previousRoll, _currentRoll, alpha) * _view.Camera.LeanRoll;
        // A hit jolts the view: it rolls and nudges, but never turns off where you aim.
        float jolt = _joltAge < 0.03f ? _joltAge / 0.03f : Mathf.Exp(-(_joltAge - 0.03f) / 0.07f);
        _head.GlobalPosition += _joltPush * (_view.Camera.HitJolt_m * _joltStrength * jolt);
        roll += _joltRoll * Mathf.DegToRad(_view.Camera.HitJolt_deg) * _joltStrength * jolt;
        _head.Rotation = new Vector3(_pitch, _yaw, -roll);
        float wider = Seat(eye) is { } seat ? seat : 0f;

        // AIM (by touch, or the aim button) narrows the view a little (presentation only: the sim aims where you look
        // either way).
        TouchAimDef aim = _view.Touch.Aim;
        float step = aim.Ease_s > 0f ? (float)GetProcessDeltaTime() / aim.Ease_s : 1f;
        _aim = Mathf.MoveToward(_aim, Aiming ? 1f : 0f, step);
        float narrow = Mathf.Lerp(1f, aim.FovScale, _aim);
        PlaceCamera(alpha);

        // Settings store horizontal FOV at 16:9; Godot's camera FOV is vertical. Wider screens gain width (Hor+).
        float horizontal = Mathf.DegToRad((_settings.FovDeg + wider) * narrow);
        Camera.Fov = Mathf.RadToDeg(2f * Mathf.Atan(Mathf.Tan(horizontal * 0.5f) * 9f / 16f));
    }

    /// <summary>
    /// The camera in the head (first person), or out behind it (third person, Phase 7). Third person: a pivot at your eyes
    /// (in a vehicle, over its middle at its seats' eye height), followed on a short spring; from it the camera sits back,
    /// to the marker's side and up, in the look's own frame (no roll, no seat sway), nearer while you aim. A ball of the
    /// camera's size is swept from your head out to the side, then back to that place, against the level the paint
    /// meets (walls, ground, props, trunks; doors and buggies too, on foot) and the camera stops where it stops: pulled
    /// in at once, let back out at a set speed, so it's never through a wall. All but in your head, your body isn't drawn.
    /// </summary>
    private void PlaceCamera(float alpha)
    {
        ThirdPersonDef def = _view.ThirdPerson;
        float dt = (float)GetProcessDeltaTime();
        float blend = def.Blend_s > 0f ? dt / def.Blend_s : 1f;
        _third = Mathf.MoveToward(_third, ThirdPerson ? 1f : 0f, blend);
        ViewModel.ThirdPerson = _third > 0f;
        if (_third <= 0f)
        {
            Camera.Transform = Transform3D.Identity;
            _cameraAt = Camera.GlobalPosition;
            CameraDistance = 0f;
            _pivotSet = false;
            _beside = _back = _direct = 1f;
            ShotMark = null;
            ShowBody(false);
            return;
        }

        float third = Smooth(_third);
        Vector3 eye = _previousEye.Lerp(_currentEye, alpha) + (CorrectionOffset?.Invoke().ToGodot() ?? Vector3.Zero);
        Pb.Sim.Vehicles.VehicleState? ride = Sim.Vehicles.Of(State);
        Vector3 over = eye;
        if (ride is not null && World.VehicleViews.Current is { } views)
        {
            Transform3D drawn = views.Drawn(ride.Id, alpha);
            float seat = State.Seat >= 0 && State.Seat < ride.Params.Seats.Count ? ride.Params.Seats[State.Seat].At.Y : 0f;
            over = drawn.Origin + drawn.Basis.Orthonormalized().Y * (seat + ride.Params.SeatedEyeHeight);
        }

        if (ride is not null && !_wasRiding && AutoPilot is null)
        {
            // Getting in: the look comes down, so the buggy sits in the lower half of the view with the way ahead over it.
            _pitch = Math.Min(_pitch, Mathf.DegToRad(def.VehicleLook_deg));
        }

        _wasRiding = ride is not null;
        _ride = Mathf.MoveToward(_ride, ride is not null ? 1f : 0f, blend);
        float riding = Smooth(_ride);
        Vector3 want = eye.Lerp(over, riding);
        if (!_pivotSet || want.DistanceTo(_pivot) > 3f || def.Follow_s <= 0f)
        {
            _pivot = want;
            _pivotSet = true;
        }
        else
        {
            _pivot = _pivot.Lerp(want, 1f - Mathf.Exp(-dt / def.Follow_s));
        }

        // Its place from the pivot, in the look's frame: over the marker's shoulder on foot, behind the middle of a vehicle.
        float side = Mathf.Clamp(Mathf.Lerp(_previousShoulder, _currentShoulder, alpha), -1f, 1f);
        Vector3 foot = new Vector3(def.Side_m * side, def.Up_m, def.Back_m).Lerp(new Vector3(def.AimSide_m * side, def.AimUp_m, def.AimBack_m), _aim);
        var seated = new Vector3(0f, def.VehicleUp_m, Mathf.Lerp(def.VehicleBack_m, def.VehicleAimBack_m, _aim));
        Vector3 offset = foot.Lerp(seated, riding);
        Basis look = Basis.FromEuler(new Vector3(_pitch, _yaw, 0f));
        // The camera's way out, a ball of its size swept along it, in two stretches: from your head (over the vehicle's
        // middle, riding), which is always in the clear, out to the side and up; then straight back from there. (The pivot
        // trails your head, so round a corner it could be in the wall you passed: the way starts at the head itself.)
        // Stopped on the way back (your back to a wall), the camera is beside your head with the view ahead clear. One
        // straight line from the head to its place would bring it in behind your head, which would then fill the view.
        Vector3 from = eye.Lerp(over, riding);
        bool dynamic = ride is null;
        Vector3 aside = _pivot + look * new Vector3(offset.X, offset.Y, 0f) - from;
        Vector3 backward = look * new Vector3(0f, 0f, offset.Z);
        _beside = LetOut(_beside, ClearShare(from, aside, def.Radius_m, dynamic), aside.Length(), def.Release_mps, dt);
        Vector3 shoulder = from + aside * _beside;
        _back = LetOut(_back, ClearShare(shoulder, backward, def.Radius_m, dynamic), backward.Length(), def.Release_mps, dt);
        Vector3 place = shoulder + backward * _back;
        // And nothing between your head and it: round the end of a thin wall the two stretches can reach where no line
        // from your head does, the wall then between you and the camera. There it comes in along that line.
        Vector3 line = place - from;
        _direct = LetOut(_direct, ClearShare(from, line, def.Radius_m, dynamic), line.Length(), def.Release_mps, dt);
        place = from + line * _direct;
        ViewFrom = from;

        // Between the views the camera rides out from the head (or back in) along that same clear line.
        Transform3D head = _head.GlobalTransform;
        var basis = new Basis(head.Basis.GetRotationQuaternion().Slerp(look.GetRotationQuaternion(), third));
        Camera.GlobalTransform = new Transform3D(basis, head.Origin.Lerp(place, third));
        _cameraAt = Camera.GlobalPosition;
        CameraDistance = _cameraAt.DistanceTo(eye);
        ShowBody(CameraDistance > def.HideWithin_m && third > 0.5f);
        MarkShot(def);
    }

    /// <summary>
    /// Your body drawn whole (third person) or only its shadow (first person, or the camera all but in it). Set only when
    /// what the view wants changes, so a demo filming you from outside keeps you drawn; and not once you're out, when the
    /// level draws you as the spectator's camera leaves your eyes.
    /// </summary>
    private void ShowBody(bool whole)
    {
        if (Body is null || !State.Alive)
        {
            _wholeAsked = null;
            return;
        }

        if (_wholeAsked == whole)
        {
            return;
        }

        _wholeAsked = whole;
        if (Body.HasModel)
        {
            Body.ShadowOnly = !whole;
        }
        else
        {
            Body.Hidden = !whole;
        }
    }

    private bool? _wholeAsked;

    /// <summary>
    /// How much of the stretch from <paramref name="from"/> along <paramref name="way"/> a ball of
    /// <paramref name="radius"/> gets before the level stops it (0 … 1), a finger's width short of the contact so the
    /// next sweep doesn't start touching.
    /// </summary>
    private float ClearShare(Vector3 from, Vector3 way, float radius, bool dynamic)
    {
        float length = way.Length();
        if (length < 1e-3f || !Sim.Collision.SweepSphere(from.ToSim(), (from + way).ToSim(), radius, out Pb.Sim.Collision.SweepHit hit, includeDynamic: dynamic))
        {
            return 1f;
        }

        return Mathf.Clamp((hit.T * length - 0.01f) / length, 0f, 1f);
    }

    /// <summary>A share of a stretch <paramref name="length"/> long: pulled in to <paramref name="clear"/> at once, let back out at <paramref name="speed"/> (m/s).</summary>
    private static float LetOut(float now, float clear, float length, float speed, float dt) =>
        clear <= now || length < 1e-3f ? clear : Mathf.Min(clear, now + speed * dt / length);

    /// <summary>
    /// Third person: where the ball will break, if that isn't the point under the crosshair. The sim's own answer for
    /// your aim as it stands (the muzzle against a wall breaks there; else the first thing on the muzzle's line to the aim
    /// point), marked when it's further than the data says from the crosshair's point.
    /// </summary>
    private void MarkShot(ThirdPersonDef def)
    {
        ShotMark = null;
        if (_third < 1f || !State.Alive || AutoPilot is not null || State.OnLadder)
        {
            return;
        }

        ShotSolution shot = Sim.SolveShot(State);
        System.Numerics.Vector3 breaks = shot.AimPoint;
        if (shot.MuzzleBlocked)
        {
            breaks = shot.Origin;
        }
        else if (Sim.Collision.SweepSphere(shot.Origin, shot.AimPoint, 0.01f, out Pb.Sim.Collision.SweepHit cover) && cover.T < 0.995f)
        {
            breaks = cover.Point;
        }

        // Near cover only: further off it's the ball's own drop that decides, and a grazing line over far ground would
        // put a mark on every long shot.
        if (System.Numerics.Vector3.Distance(breaks, shot.Origin) <= def.BlockedWithin_m &&
            System.Numerics.Vector3.Distance(breaks, CrosshairPoint.ToSim()) > def.BlockedBeyond_m)
        {
            ShotMark = breaks.ToGodot();
        }
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    /// <summary>
    /// Third person, each tick: the point under the crosshair along the camera's line (the level and the other players,
    /// from level with your eyes on, so nothing between the camera and you counts), and the aim from your eyes to it,
    /// held within the data's angle of the camera's own line. In first person (or with something else at the controls),
    /// your look.
    /// </summary>
    private (float Yaw, float Pitch) Aim()
    {
        if (_third <= 0f)
        {
            return (_yaw, _pitch);
        }

        ShotParams shot = Sim.Config.Shot;
        System.Numerics.Vector3 eye = State.EyePosition, camera = _cameraAt.ToSim();
        System.Numerics.Vector3 forward = ViewAngles.Forward(_yaw, _pitch);
        System.Numerics.Vector3 start = ThirdPersonAim.LineStart(camera, forward, eye);
        System.Numerics.Vector3 far = start + forward * shot.MaxAimDistance;
        float nearest = float.MaxValue;
        if (Sim.Collision.SweepSphere(start, far, 0f, out Pb.Sim.Collision.SweepHit wall))
        {
            nearest = wall.T;
        }

        if (Sim.Receivers.SweepSphere(start, far, 0f, Sim.Tick, State.Id, out Pb.Sim.Collision.HitboxHit body) && body.T < nearest)
        {
            nearest = body.T;
        }

        System.Numerics.Vector3 point = nearest <= 1f ? start + (far - start) * nearest : start + forward * shot.ConvergenceDistance;
        CrosshairPoint = point.ToGodot();
        (float yaw, float pitch) = ThirdPersonAim.Toward(eye, point, forward, _yaw, _pitch, Mathf.DegToRad(_view.ThirdPerson.AimMost_deg), Move.MaxPitch);
        // Between the views the aim goes over with the camera.
        float third = Smooth(_third);
        return (Mathf.LerpAngle(_yaw, yaw, third), Mathf.Lerp(_pitch, pitch, third));
    }

    /// <summary>
    /// Third person on foot: the stick's push is by the camera's heading, where the command's is by the aim's (a point
    /// close by turns the aim off the camera's line): turned by the difference, so forward stays away from the camera.
    /// </summary>
    private System.Numerics.Vector2 MoveByCamera(System.Numerics.Vector2 move, float aimYaw)
    {
        if (_third <= 0f || State.Vehicle >= 0 || State.OnLadder)
        {
            return move;
        }

        return ThirdPersonAim.MoveByCamera(move, _yaw, aimYaw);
    }

    /// <summary>
    /// In a vehicle (M5.7): the view from the seat as the body's drawn, taking its lean and pitch; the head swaying
    /// against the pulls of driving on a spring, and shaken by the engine and rough ground. Returns how much wider the view
    /// is at its speed (deg), or null out of a vehicle.
    /// </summary>
    private float? Seat(Vector3 eye)
    {
        float dt = (float)GetProcessDeltaTime();
        if (Sim.Vehicles.Of(State) is not { } ride || State.Seat < 0 || World.VehicleViews.Current is not { } views)
        {
            _seatLag = _seatLagSpeed = Vector3.Zero;
            return null;
        }

        VehicleViewDef def = views.Def;
        Transform3D drawn = views.Drawn(ride.Id, (float)Engine.GetPhysicsInterpolationFraction());
        Basis body = drawn.Basis.Orthonormalized();
        System.Numerics.Vector3 at = ride.Params.Seats[State.Seat].At;
        Vector3 seatEye = drawn * new Vector3(at.X, at.Y + ride.Params.SeatedEyeHeight, -at.Z);

        // The head against the pulls (a spring in the body's frame), held to its reach. Stepped in pieces of at most a
        // 120th of a second: in one step of a long frame (a hitch, or a film at 4 frames a second) the stiff spring
        // overshot further each frame until the view was lost in infinities.
        Vector3 target = (body.Inverse() * -_seatPull * def.HeadLag_mpmps2).LimitLength(def.HeadLagMax_m);
        float w = Mathf.Tau * def.HeadLag_hz;
        int steps = Math.Clamp((int)MathF.Ceiling(dt * SpringRate), 1, 64);
        float h = dt / steps;
        for (int k = 0; k < steps; k++)
        {
            _seatLagSpeed += ((target - _seatLag) * (w * w) - _seatLagSpeed * (2f * def.HeadLagDamping * w)) * h;
            _seatLag = (_seatLag + _seatLagSpeed * h).LimitLength(def.HeadLagMax_m * 1.5f);
        }

        if (!_seatLag.IsFinite() || !_seatLagSpeed.IsFinite())
        {
            _seatLag = _seatLagSpeed = Vector3.Zero;
        }

        // Shaken: by the engine as it revs, and by the ground as it goes (rough on loose stuff).
        _shakeClock += dt;
        float revs = Mathf.Clamp(ride.Rpm / Mathf.Max(ride.Params.MaxRpm, 1f), 0f, 1f);
        float pace = Mathf.Clamp(Mathf.Abs(ride.Speed) / Mathf.Max(ride.Params.MaxSpeed, 1f), 0f, 1f);
        float rough = Roughness(ride, views);
        Vector3 shake = Wobble(_shakeClock * 40f) * (def.EngineShake_m * revs) + Wobble(_shakeClock * 13f + 7f) * (def.GroundShake_m * rough * pace);
        _head.GlobalPosition += seatEye - eye + body * (_seatLag + shake);

        // The view takes part of the body's lean and pitch (its turn about its own heading).
        Vector3 f = -body.Z;
        Basis heading = new(Vector3.Up, Mathf.Atan2(-f.X, -f.Z));
        Basis tilt = Basis.Identity.Slerp(body * heading.Inverse(), def.SeatTilt);
        _head.GlobalBasis = tilt * _head.GlobalBasis;
        return def.FovAtSpeed_deg * pace;
    }

    /// <summary>How rough the ground under the vehicle rides (1 loose stones and dirt, a half grass and mud, little on hard ground).</summary>
    private float Roughness(Pb.Sim.Vehicles.VehicleState ride, World.VehicleViews views)
    {
        if (!ride.Touches(2) || Sim.Role == SimRole.Client && Sim.PredictedVehicle != ride.Id)
        {
            return 0.5f;
        }

        int surface = ride.Surface[2].Value;
        string name = surface < Sim.Config.Surfaces.Count ? Sim.Config.Surfaces.Names[surface] : "";
        return views.Def.Spray.TryGetValue(name, out string? kind) ? kind switch { "dust" => 1f, "smoke" => 0.15f, _ => 0.5f } : 0.5f;
    }

    /// <summary>A smooth wander in each axis, about −1 … 1, at <paramref name="t"/> (sines at unrelated rates).</summary>
    private static Vector3 Wobble(float t) => new(
        0.5f * Mathf.Sin(t * 1.00f) + 0.3f * Mathf.Sin(t * 2.31f + 1.3f) + 0.2f * Mathf.Sin(t * 5.17f + 2.1f),
        0.5f * Mathf.Sin(t * 1.13f + 0.7f) + 0.3f * Mathf.Sin(t * 2.71f + 2.9f) + 0.2f * Mathf.Sin(t * 4.63f + 0.4f),
        0.5f * Mathf.Sin(t * 0.91f + 2.2f) + 0.3f * Mathf.Sin(t * 2.07f + 0.2f) + 0.2f * Mathf.Sin(t * 5.71f + 1.7f));

    private InputCommand SampleDevices(int tick)
    {
        // In a vehicle the view turns with it, as your head would, so steering doesn't leave you looking off the side.
        if (Sim.Vehicles.Of(State) is { } ride)
        {
            if (_rideYaw is { } last)
            {
                _yaw += Mathf.AngleDifference(last, ride.Yaw);
            }

            _rideYaw = ride.Yaw;
        }
        else
        {
            _rideYaw = null;
        }

        // Playing by touch: the stick, the buttons (and the look, as the fingers move) are the touch controls'.
        (float aimYaw, float aimPitch) = Aim();
        if (Script is { } script)
        {
            ScriptedInput held = script();
            return new InputCommand { Tick = tick, Move = MoveByCamera(held.Move, aimYaw), Yaw = aimYaw, Pitch = aimPitch, Buttons = held.Buttons };
        }

        if (Touch is { InControl: true } touch)
        {
            Vector2 stick = touch.Move;
            return new InputCommand
            {
                Tick = tick,
                Move = MoveByCamera(new System.Numerics.Vector2(stick.X, stick.Y), aimYaw),
                Yaw = aimYaw,
                Pitch = aimPitch,
                Buttons = touch.TakeButtons(),
            };
        }

        bool mouseCaptured = Input.MouseMode == Input.MouseModeEnum.Captured;
        bool padConnected = Input.GetConnectedJoypads().Count > 0;
        bool acceptInput = mouseCaptured || padConnected;

        Vector2 move = acceptInput ? Input.GetVector("move_left", "move_right", "move_back", "move_forward") : Vector2.Zero;
        InputButtons buttons = InputButtons.None;
        if (acceptInput)
        {
            foreach ((string action, InputButtons button) in Bindings)
            {
                if (Input.IsActionPressed(action))
                {
                    buttons |= button;
                }
            }

            // Crouch and walk can be toggles (Controls): a press latches them, the next lets go; sprinting stands you up.
            buttons = Toggle(buttons, InputButtons.Crouch, _settings.CrouchToggle, ref _crouchHeld, ref _crouchLatched, (buttons & InputButtons.Sprint) != 0);
            buttons = Toggle(buttons, InputButtons.Walk, _settings.WalkToggle, ref _walkHeld, ref _walkLatched, (buttons & InputButtons.Sprint) != 0);

            // One button bound to both (the pad's refill button): facing a door or a ladder (or on one) it's interact,
            // anywhere else it refills.
            const InputButtons Both = InputButtons.Interact | InputButtons.Refill;
            if ((buttons & Both) == Both)
            {
                bool interact = State.OnLadder || Sim.Doors.FindTarget(State.EyePosition, Pb.Sim.Core.ViewAngles.Forward(aimYaw, aimPitch)) >= 0 ||
                                Sim.Ladders.FindGrab(State.Position, aimYaw, Move.Climbing, out _) >= 0 ||
                                State.Vehicle >= 0 || Sim.Vehicles.FreeSeatNear(State.Position).Vehicle >= 0;
                buttons &= interact ? ~InputButtons.Refill : ~InputButtons.Interact;
            }
        }

        return new InputCommand
        {
            Tick = tick,
            Move = MoveByCamera(new System.Numerics.Vector2(move.X, move.Y), aimYaw),
            Yaw = aimYaw,
            Pitch = aimPitch,
            Buttons = buttons,
        };
    }

    private bool _crouchHeld, _crouchLatched, _walkHeld, _walkLatched;
    private float? _rideYaw;

    /// <summary>
    /// A button as a toggle: each press flips it on or off, and <paramref name="release"/> lets go of it; as a hold it's
    /// just whether it's down.
    /// </summary>
    private static InputButtons Toggle(InputButtons buttons, InputButtons button, bool toggle, ref bool held, ref bool latched, bool release)
    {
        bool down = (buttons & button) != 0;
        if (!toggle)
        {
            held = down;
            latched = false;
            return buttons;
        }

        if (down && !held)
        {
            latched = !latched;
        }

        held = down;
        if (release)
        {
            latched = false;
        }

        return latched ? buttons | button : buttons & ~button;
    }

    /// <summary>Input actions (input.jsonc) and the command buttons they hold down.</summary>
    private static readonly (string Action, InputButtons Button)[] Bindings =
    {
        ("fire", InputButtons.Fire),
        ("sprint", InputButtons.Sprint),
        ("crouch", InputButtons.Crouch),
        ("walk", InputButtons.Walk),
        ("refill", InputButtons.Refill),
        ("interact", InputButtons.Interact),
        ("fire_mode", InputButtons.ToggleFireMode),
        ("lean_left", InputButtons.LeanLeft),
        ("lean_right", InputButtons.LeanRight),
        ("swap_shoulder", InputButtons.SwapShoulder),
        ("slide", InputButtons.Slide),
        ("jump", InputButtons.Jump),
        ("callout", InputButtons.Callout),
    };
}
