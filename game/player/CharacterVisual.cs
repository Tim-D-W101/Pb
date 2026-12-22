using System.Linq;
using Godot;
using Pb.Game.Ballistics;
using Pb.Game.Core;
using Pb.Sim;
using Pb.Sim.Collision;
using Pb.Sim.Level;
using Pb.Sim.Players;

namespace Pb.Game.Player;

/// <summary>
/// Draws a character from the sim's hitbox rig, interpolated between ticks. With a rigged model
/// (<see cref="CharacterModel"/>) the body is the model, posed to match the hitboxes, and the gear
/// (marker, loader, tank) is the generated marker model (<see cref="MarkerModel"/>) held along the
/// marker's box, or without it shapes fitted inside the gear's boxes (<see cref="GearShapes"/>), with
/// the hands on the marker; without a model, every hitbox is drawn as a box, so what you see is
/// exactly what you can hit. Each part is an unscaled node with the box or shapes under it, so splats
/// parented to a part keep their shape and move with it.
/// </summary>
public partial class CharacterVisual : Node3D
{
    private readonly Node3D[] _parts = new Node3D[HitboxRig.PartCount];
    private readonly MeshInstance3D?[] _meshes = new MeshInstance3D?[HitboxRig.PartCount];
    private readonly Vector3[] _half = new Vector3[HitboxRig.PartCount];
    private readonly int[] _indexOfPart = new int[16];
    private PosedBox[] _previous = new PosedBox[HitboxRig.PartCount];
    private PosedBox[] _current = new PosedBox[HitboxRig.PartCount];
    private HitboxPose _poseBefore;
    private HitboxPose _poseNow;
    /// <summary>Moved further than this in a tick (m), they were put there, not walked: drawn there at once, with nothing in between.</summary>
    private const float JumpBeyond_m = 3f;

    private SimWorld _sim = null!;
    private PlayerState _state = null!;
    private CharacterModel? _model;
    private CharactersDef? _look;
    private float _standEye;
    private float _refillPhase = 1f;

    // A refill broken off and begun again before the hand was back: where the hand was, in the body's own frame, and how much
    // of that is left to ease out of.
    private Vector3 _refillHand;
    private Vector3 _refillFrom;
    private float _refillEase;

    // Getting on and off a ladder, as drawn: how far the marker's gone onto the back (0-1), and the turn towards the ladder
    // (or away) that's still to come, and how long ago it began.
    private readonly PosedBox[] _slungBoxes = new PosedBox[HitboxRig.PartCount];
    private float _slung;
    private float _yawShown = float.NaN;
    private float _turnFrom;
    private float _turnAge = float.MaxValue;
    private bool _wasClimbing;
    private Vector3 _flinchPush;
    private float _flinchAge = 10f;
    private float _kneesOut;
    private float _elbowsOut;
    private LadderLimbs? _limbs;
    private float _flinchStrength;
    private float _breathPhase;
    private float _exertion;
    // Out of the round: how long ago, and the gear's boxes as they were the tick before (the raise starts from them).
    private float _outAge = -1f;
    private readonly PosedBox[] _lastIn = new PosedBox[HitboxRig.PartCount];
    private bool _wasIn;
    private Color _paint = Colors.White;
    private Node3D? _pod;
    private float _crouchEye;
    private bool _captured;
    private float _shoulderShown;
    private float _shoulderSpeed;
    private float _eyeShown = float.NaN;
    private float _eyeSpeed;
    private float _eyeLag;
    private float _leanShown;
    private float _leanSpeed;
    private readonly PosedBox[] _drawnBoxes = new PosedBox[HitboxRig.PartCount];
    private Vector3 _lastFeet;
    private bool _shadowOnly;
    private Node3D? _marker;
    private MarkerModelDef? _markerDef;
    private readonly System.Collections.Generic.Dictionary<GeometryInstance3D, (GeometryInstance3D.ShadowCastingSetting Cast, bool Visible)> _drawn = new();
    private StepGait.GroundQuery _ground = null!;
    private Vector3 _velocityShown;

    public bool HasModel => _model is not null;

    /// <summary>Which of the cast this is: their model's place in the data's list (-1 without one).</summary>
    public int Cast { get; private set; } = -1;

    /// <summary>Not drawn at all (your own body without a model, its hitbox boxes, outside the third-person view).</summary>
    public bool Hidden { get; set; }

    /// <summary>How far the drawn body is from the sim's eye height this frame (m; the crouch's ease, above).</summary>
    public float EyeLag => _eyeLag;

    /// <summary>The drawn model, if the character has one (null: hitbox boxes).</summary>
    public CharacterModel? Model => _model;

    /// <summary>
    /// Only the character's shadow shows (your own body in first person): the model casts its shadow but
    /// isn't drawn, and the gear is left out with the arms in the clips' carry, so no shadow of a marker
    /// that isn't drawn falls across the one in your hands. False draws all of it.
    /// </summary>
    public bool ShadowOnly
    {
        get => _shadowOnly;
        set
        {
            _shadowOnly = value;
            if (_model is null)
            {
                return;
            }

            foreach (Node node in _model.FindChildren("*", nameof(GeometryInstance3D), true, false))
            {
                if (node is GeometryInstance3D geometry)
                {
                    Draw(geometry);
                }
            }

            foreach (HitboxPart gear in new[] { HitboxPart.Marker, HitboxPart.Loader, HitboxPart.Tank })
            {
                _parts[_indexOfPart[(int)gear]].Visible = !value;
            }

            if (_model.Poser.HandsOnMarker == value)
            {
                _model.Poser.HandsOnMarker = !value;
                _model.Poser.StartAfresh("after being hidden"); // (nobody saw the hands leave the marker, or come back to it)
            }
        }
    }

    /// <param name="index">Which model and tint: models are dealt in turn, and each further copy of a model gets the next tint.</param>
    /// <param name="marker">The marker model for the gear; null (or its art missing) draws the coded marker's shapes.</param>
    public void Build(SimWorld sim, PlayerState state, Color jersey, CharactersDef? characters = null, int index = 0, MarkerModelDef? marker = null)
    {
        _sim = sim;
        _state = state;
        _look = characters;
        _ground = Ground;
        _paint = jersey;
        _standEye = sim.Config.Movement.StandEyeHeight;
        _crouchEye = sim.Config.Movement.CrouchEyeHeight;
        TopLevel = true;
        var box = new BoxMesh { Size = Vector3.One };
        _sim.PlayerHits.PoseNow(state, _current);
        _poseNow = _poseBefore = HitboxPose.Of(state);
        _lastFeet = state.Position.ToGodot();
        if (characters is { Models.Length: > 0 })
        {
            int copy = index / characters.Models.Length;
            Color tint = characters.Tints.Length > 0 ? Color.FromHtml(characters.Tints[copy % characters.Tints.Length]) : Colors.White;
            _model = CharacterModel.TryCreate(characters.Models[index % characters.Models.Length], tint, jersey, characters);
            if (_model is not null)
            {
                Cast = index % characters.Models.Length;
                AddChild(_model);
                // Their own timing for breathing and shifting weight.
                _model.Steps?.Vary(state.Id * 7919 + index);
                _breathPhase = (state.Id * 0.618034f) % 1f;
            }
        }

        // Gear keeps its size, so its model or shapes are built once: the marker model (loader and bottle
        // included) along the marker's box with its muzzle at the box's front, or a shape in each box.
        if (_model is not null && marker is not null)
        {
            foreach (PosedBox gear in _current)
            {
                if (gear.Part == HitboxPart.Marker)
                {
                    _marker = MarkerModel.Create(marker, new Vector3(0f, marker.MuzzleAbove_m, -gear.HalfExtents.Z));
                    _markerDef = _marker is null ? null : marker;
                    if (_marker is not null)
                    {
                        MarkerModel.Dress(_marker, marker, jersey, characters!.TeamGlow);
                        foreach (MeshInstance3D mesh in MarkerModel.Meshes(_marker).ToList())
                        {
                            float unit = 1f;
                            for (Node3D? node = mesh; node is not null; node = node.GetParent() as Node3D)
                            {
                                unit *= node.Transform.Basis.Scale.X;
                            }

                            ShadowShape.Behind(mesh, marker.Model, unit);
                        }
                    }
                }
            }
        }

        for (int i = 0; i < _parts.Length; i++)
        {
            HitboxPart part = _current[i].Part;
            _indexOfPart[(int)part] = i;
            _parts[i] = new Node3D { Name = part.ToString() };
            AddChild(_parts[i]);
            if (_model is not null && IsGear(part))
            {
                if (_marker is null)
                {
                    GearShapes.Build(_parts[i], part, _current[i].HalfExtents.ToGodot() * 2f, jersey, index + 1);
                }
                else if (part == HitboxPart.Marker)
                {
                    _parts[i].AddChild(_marker);
                }

                continue;
            }

            _meshes[i] = new MeshInstance3D { Mesh = box, MaterialOverride = MaterialFor(part, jersey), Visible = _model is null };
            _parts[i].AddChild(_meshes[i]);
        }

        Capture();
        ApplyPose(1f);
    }

    /// <summary>What a splat at <paramref name="point"/> on <paramref name="part"/> should stick to.</summary>
    public SplatAnchor PartNode(HitboxPart part, Vector3 point) =>
        _model?.PartNode(part, point) ?? new SplatAnchor(_parts[_indexOfPart[(int)part]]);

    /// <summary>
    /// Front line: back behind their barrier, drawn there at once and as they first were: gear in the shoulder, nothing
    /// left of the way they went out (<see cref="Pb.Game.Ballistics.SplatSystem.WipeOff"/> takes the paint off).
    /// </summary>
    public void StartAfresh()
    {
        _captured = false;
        _eyeShown = float.NaN;
        _outAge = -1f;
        _flinchAge = 10f;
        _velocityShown = Vector3.Zero;
        _lastFeet = _state.Position.ToGodot();
        _yawShown = float.NaN;
        _refillEase = 0f;
        _model?.Poser.StartAfresh();
        Capture();
    }

    /// <summary>Call once per sim tick, after the player moved: the pose to interpolate towards.</summary>
    public void Capture()
    {
        (_previous, _current) = (_current, _previous);
        _sim.PlayerHits.PoseNow(_state, _current);
        _poseBefore = _poseNow;
        _poseNow = HitboxPose.Of(_state);
        if (!_captured || System.Numerics.Vector3.DistanceSquared(_poseBefore.Position, _poseNow.Position) > JumpBeyond_m * JumpBeyond_m)
        {
            // The first, or put somewhere else at once (back behind their barrier): nothing to come from (drawn from the
            // default, the gear came in from the world's origin).
            System.Array.Copy(_current, _previous, _current.Length);
            _poseBefore = _poseNow;
            _captured = true;
        }

        if (_poseNow.Alive)
        {
            _outAge = -1f;
            System.Array.Copy(_current, _lastIn, _current.Length);
            _wasIn = true;
        }
        else if (_outAge < 0f)
        {
            // Out already when first drawn: nothing to raise from, so the gear's up from the start.
            _outAge = _wasIn ? 0f : 60f;
        }
    }

    public override void _Process(double delta)
    {
        if (_state is not null)
        {
            Visible = _state.Present && !Hidden;
            if (_outAge >= 0f)
            {
                _outAge += (float)delta;
            }

            ApplyPose((float)Engine.GetPhysicsInterpolationFraction());
        }
    }

    private void ApplyPose(float alpha)
    {
        // Crouching and standing up, the sim moves the eye at one speed from the first tick to the last; drawn that way the
        // body dropped and rose like a lift (the hands 8 cm in a frame from a standstill, 14 cm at 30 fps). The drawn body
        // follows it at a capped acceleration instead (Follow), easing in and out alike at any frame rate, a little behind
        // the hitboxes for the moment it takes; the lean and the shoulder swap likewise.
        float eyeSim = Mathf.Lerp(_poseBefore.EyeHeight, _poseNow.EyeHeight, alpha);
        float leanSim = Mathf.Lerp(_poseBefore.LeanRoll, _poseNow.LeanRoll, alpha);
        float shoulderSim = Mathf.Lerp(_poseBefore.Shoulder, _poseNow.Shoulder, alpha);
        float dt = (float)GetProcessDeltaTime();
        if (float.IsNaN(_eyeShown) || !_poseNow.Alive || _state.OnLadder || dt <= 0f || dt > 0.25f)
        {
            _eyeShown = eyeSim;
            _eyeSpeed = 0f;
            _leanShown = leanSim;
            _leanSpeed = 0f;
            _shoulderShown = shoulderSim;
            _shoulderSpeed = 0f;
        }
        else
        {
            // Each as fast as it can go without its pace changing faster than the data's (characters.crouchAccel_mps2...).
            Follow.Toward(ref _eyeShown, ref _eyeSpeed, eyeSim, _look?.CrouchAccel_mps2 ?? 20f, dt);
            Follow.Toward(ref _leanShown, ref _leanSpeed, leanSim, _look?.LeanAccel_radps2 ?? 20f, dt);
            Follow.Toward(ref _shoulderShown, ref _shoulderSpeed, shoulderSim, _look?.ShoulderAccel_ps2 ?? 80f, dt);
            _shoulderShown = Mathf.Clamp(_shoulderShown, -1f, 1f);
        }

        // Never held to a distance behind (clamped, a bot ducking and standing straight back up was pulled up 5 cm in a
        // frame): the follow always catches up on its own. Only something no crouch can do (a jump of more than this, a
        // respawn) puts it straight where the sim has it.
        if (Mathf.Abs(_eyeShown - eyeSim) > (_look?.CrouchResetBeyond_m ?? 1f))
        {
            _eyeShown = eyeSim;
            _eyeSpeed = 0f;
        }

        _eyeLag = _eyeShown - eyeSim;
        // The body and gear drawn from the pose between the last two ticks, with the eye height and the lean as drawn
        // (above): posed by the sim's own rig, so they're where the hitboxes would be for it.
        LadderEase(alpha, dt);
        var drawn = new HitboxPose(System.Numerics.Vector3.Lerp(_poseBefore.Position, _poseNow.Position, alpha), _yawShown,
            Mathf.Lerp(_poseBefore.Pitch, _poseNow.Pitch, alpha), _eyeShown, _leanShown, _shoulderShown,
            _poseNow.Alive, _poseNow.Present, Mathf.Lerp(_poseBefore.Tuck, _poseNow.Tuck, alpha), LerpAngle(_poseBefore.HeadYaw, _poseNow.HeadYaw, alpha),
            _slung >= 1f, Mathf.Lerp(_poseBefore.Sling, _poseNow.Sling, alpha));
        HitboxRig.Pose(drawn, _sim.Config.Hitboxes, _sim.Config.Movement.LeanPivotBelowEye, _drawnBoxes);
        float slung = Mathf.SmoothStep(0f, 1f, _slung);
        if (_slung is > 0f and < 1f)
        {
            HitboxRig.Pose(drawn with { Climbing = true }, _sim.Config.Hitboxes, _sim.Config.Movement.LeanPivotBelowEye, _slungBoxes);
        }

        // Just out, the gear comes up over the head over a moment (the sim has it up at once; nothing counts on it now).
        float raise = Raise();
        bool raising = _outAge >= 0f && raise < 1f;
        for (int i = 0; i < _parts.Length; i++)
        {
            Quaternion q;
            Vector3 centre;
            if (raising && IsGearOrArms(_current[i].Part))
            {
                ref PosedBox a = ref _lastIn[i];
                ref PosedBox b = ref _current[i];
                q = Quat(a).Slerp(Quat(b), raise);
                centre = a.Center.ToGodot().Lerp(b.Center.ToGodot(), raise);
                _half[i] = a.HalfExtents.ToGodot().Lerp(b.HalfExtents.ToGodot(), alpha);
            }
            else
            {
                q = Quat(_drawnBoxes[i]);
                centre = _drawnBoxes[i].Center.ToGodot();
                _half[i] = _drawnBoxes[i].HalfExtents.ToGodot();
                if (_slung is > 0f and < 1f && IsGearOrArms(_current[i].Part))
                {
                    q = q.Slerp(Quat(_slungBoxes[i]), slung);
                    centre = centre.Lerp(_slungBoxes[i].Center.ToGodot(), slung);
                }
            }

            _parts[i].GlobalTransform = new Transform3D(new Basis(q), centre);
            if (_meshes[i] is { } mesh)
            {
                mesh.Scale = _half[i] * 2f;
            }
        }

        if (_model is not null && _look is not null)
        {
            PoseModel(alpha);
        }
    }

    private static float LerpAngle(float from, float to, float t) => Mathf.LerpAngle(from, to, t);

    /// <summary>
    /// The way the body's drawn facing this frame, and how far the marker's gone onto its back. Getting on a ladder the sim
    /// turns a player to it and slings the marker at once, in the first tick; drawn, both take characters.ladderTurn_s.
    /// </summary>
    private void LadderEase(float alpha, float dt)
    {
        float time = _look?.LadderTurn_s ?? 0f;
        bool climbing = _poseNow.Climbing && _poseNow.Alive;
        // (The tick it changes, the sim's own turn is all in that tick: not split over the frames drawn within it.)
        float yaw = _poseBefore.Climbing != _poseNow.Climbing ? _poseNow.Yaw : Mathf.LerpAngle(_poseBefore.Yaw, _poseNow.Yaw, alpha);
        if (time <= 0f || dt <= 0f || dt > 0.25f || !_poseNow.Alive || float.IsNaN(_yawShown))
        {
            _slung = climbing ? 1f : 0f;
            _turnAge = float.MaxValue;
        }
        else
        {
            if (climbing != _wasClimbing)
            {
                _turnFrom = Mathf.AngleDifference(yaw, _yawShown);
                _turnAge = 0f;
            }

            _slung = Mathf.MoveToward(_slung, climbing ? 1f : 0f, dt / time);
            _turnAge += dt;
            yaw += _turnAge < time ? _turnFrom * (1f - Mathf.SmoothStep(0f, time, _turnAge)) : 0f;
        }

        _wasClimbing = climbing;
        _yawShown = yaw;
    }

    /// <summary>Stands the model where the player stands and hands the poser this frame's pose.</summary>
    private void PoseModel(float alpha)
    {
        Vector3 feet = _poseBefore.Position.ToGodot().Lerp(_poseNow.Position.ToGodot(), alpha);
        float yaw = _yawShown;
        float eye = _eyeShown;
        _model!.GlobalTransform = new Transform3D(new Basis(Vector3.Up, yaw), feet);

        CharacterPoser poser = _model.Poser;
        poser.Forward = new Vector3(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));
        poser.Right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
        poser.HipDrop = Mathf.Max(0f, _standEye - eye) * _look!.HipDropPerEyeDrop;
        poser.LeanRoll = _leanShown;
        poser.Pitch = _poseNow.Alive ? Mathf.Lerp(_poseBefore.Pitch, _poseNow.Pitch, alpha) : 0f;
        // A flinch snaps the upper body away from the hit and eases it back.
        _flinchAge += (float)GetProcessDeltaTime();
        float flinch = _flinchAge < 0.04f ? _flinchAge / 0.04f : Mathf.Exp(-(_flinchAge - 0.04f) / 0.15f);
        poser.Flinch = flinch > 0.01f ? Vector3.Up.Cross(_flinchPush) * (_flinchStrength * flinch) : Vector3.Zero;
        poser.RightHanded = _shoulderShown >= 0f;
        poser.GripInHand = new Vector2(_look.GripInHand_m[0], _look.GripInHand_m[1]);
        poser.MostReachOut = Mathf.DegToRad(_look.ReachOut_deg);
        poser.HeadYaw = _poseNow.Alive ? Mathf.LerpAngle(_poseBefore.HeadYaw, _poseNow.HeadYaw, alpha) : 0f;
        poser.Breath = Breathe((float)GetProcessDeltaTime());
        poser.SupportRaise = _shadowOnly ? 0f : Raise();

        // Hands on the marker: the trigger hand round the pistol grip, the other round the foregrip. Swapping shoulders,
        // each hand slides along the marker from its old grip to its new one as the marker crosses the face (the drawn
        // shoulder, on its spring), so they trade grips smoothly and stay on the marker the whole way.
        int marker = _indexOfPart[(int)HitboxPart.Marker];
        Transform3D frame = _parts[marker].GlobalTransform;
        Vector3 triggerGrip, supportGrip, triggerUp = Vector3.Up, supportUp = Vector3.Up;
        if (_marker is not null && _markerDef is not null)
        {
            triggerGrip = MarkerModel.Point(_marker, _markerDef.TriggerHold_m);
            supportGrip = MarkerModel.Point(_marker, _markerDef.SupportHold_m);
            triggerUp = MarkerModel.Direction(_marker, _markerDef.TriggerHoldUp);
            supportUp = MarkerModel.Direction(_marker, _markerDef.SupportHoldUp);
        }
        else
        {
            Vector3 half = _half[marker];
            Vector3 Grip(float along) => new(0f, -half.Y - _look.GripDrop_m, half.Z * (1f - 2f * along));
            triggerGrip = Grip(_look.TriggerGrip);
            supportGrip = Grip(_look.SupportGrip);
        }

        float rightHanded = Mathf.SmoothStep(-1f, 1f, _shoulderShown);
        Hold On(float share, float side)
        {
            Vector3 grip = frame * supportGrip.Lerp(triggerGrip, share);
            Vector3 up = frame.Basis * supportUp.Lerp(triggerUp, share);
            // The hand comes at the grip from between straight behind it and its own shoulder, so the wrist needn't bend far.
            Vector3 shoulder = feet + Vector3.Up * (eye - 0.2f) + poser.Right * (0.19f * side);
            return HoldOf(grip, up, poser.Forward * 0.6f + (grip - shoulder).Normalized() * 0.8f, side > 0f);
        }

        Hold right = On(rightHanded, 1f), left = On(1f - rightHanded, -1f);
        (Hold trigger, Hold support) = poser.RightHanded ? (right, left) : (left, right);
        poser.TriggerHand = trigger.Wrist;
        poser.TriggerHold = (trigger.Turn, 1f);
        (support, float held) = Refill(support, feet, eye, poser);
        poser.SupportHand = support.Wrist;
        poser.SupportHold = (support.Turn, held);

        // Out: the support hand leaves the marker and goes up, open, over the head on its own side.
        if (poser.SupportRaise > 0f)
        {
            float side = poser.RightHanded ? -1f : 1f;
            Vector3 up = feet + Vector3.Up * (eye + 0.12f + _look.OutHandAbove_m) + poser.Right * (_look.OutHandOut_m * side) + poser.Forward * 0.04f;
            poser.SupportHand = poser.SupportHand.Lerp(up, poser.SupportRaise);
            poser.SupportHold = (poser.SupportHold.Turn, poser.SupportHold.Held * (1f - Mathf.SmoothStep(0f, 0.35f, poser.SupportRaise)));
        }

        // Getting on or off a ladder: the hands leave the marker, going onto the back, for the rails either side ahead.
        if (_slung > 0f)
        {
            float share = Mathf.SmoothStep(0f, 1f, _slung), side = poser.RightHanded ? 1f : -1f;
            Vector3 rails = feet + Vector3.Up * (eye - 0.3f) + poser.Forward * 0.38f;
            poser.TriggerHand = poser.TriggerHand.Lerp(rails + poser.Right * (0.24f * side), share);
            poser.SupportHand = poser.SupportHand.Lerp(rails - poser.Right * (0.24f * side), share);
            poser.TriggerHold = (poser.TriggerHold.Turn, poser.TriggerHold.Held * (1f - share));
            poser.SupportHold = (poser.SupportHold.Turn, poser.SupportHold.Held * (1f - share));
        }

        Seated(poser, alpha);

        // On a ladder: hands and feet on the rungs (the gear's slung on the back, by its hitboxes).
        if (_state.Ladder >= 0 && _state.Ladder < _sim.Ladders.Count && _state.LadderPhase == LadderPhase.Climbing)
        {
            LadderSpec ladder = _sim.Ladders[_state.Ladder];
            _limbs ??= new LadderLimbs();
            _limbs.Update(ladder, _state.Ladder, feet, _look.LadderLimbMove_s, _look.LadderLimbSwing_m, (float)GetProcessDeltaTime());
            poser.Ladder = new CharacterPoser.LadderGrip(_limbs.LeftFoot, _limbs.RightFoot, _limbs.LeftHand, _limbs.RightHand, ladder.Forward.ToGodot());
            poser.LadderHipsIn = _look.LadderHipsIn_m;
            poser.LadderHipsDown = _look.LadderHipsDown_m;
            poser.SupportRaise = 0f;
        }
        else
        {
            poser.Ladder = null;
            _limbs?.Leave();
        }

        // The legs: planted steps where the body goes, or the clips by the ground the feet covered. Sitting in a vehicle,
        // they're still (it's the vehicle that's moving), tucked up as far as they go.
        bool seated = _state.Vehicle >= 0;
        Vector3 moved = seated ? Vector3.Zero : feet - _lastFeet;
        _lastFeet = feet;
        float crouch = (_standEye - eye) / Mathf.Max(_standEye - _crouchEye, 0.01f);
        float delta = (float)GetProcessDeltaTime();
        // Tucked in behind something: knees (crouched) and elbows out to the sides, clear of it.
        float ease = 1f - Mathf.Exp(-delta / 0.15f);
        if (_look.Steps is { } fit)
        {
            float knees = crouch > 0.2f && _poseNow.Alive ? Closeness(feet, poser.Forward, 0.42f, fit.KneeReach_m, fit.KneeClose_m) * Mathf.Clamp(crouch, 0f, 1f) : 0f;
            float elbows = _poseNow.Alive ? Closeness(feet, poser.Forward, eye - 0.48f, fit.ElbowReach_m, fit.ElbowClose_m) : 0f;
            _kneesOut = Mathf.Lerp(_kneesOut, knees, ease);
            poser.ElbowsOut = _elbowsOut = Mathf.Lerp(_elbowsOut, elbows, ease);
        }

        if (_model.Blender is { } blender)
        {
            // The animation set: the body's velocity in its own frame (followed a little, as the steps did), how far it's
            // crouched as drawn, sprinting, the lean as drawn, the refill, out; and the ground under the feet, for stairs.
            Vector3 velocity = seated ? Vector3.Zero : _state.Velocity.ToGodot() with { Y = 0f };
            _velocityShown = _velocityShown.Lerp(velocity, 1f - Mathf.Exp(-delta / 0.08f));
            blender.Velocity = new Vector2(_velocityShown.Dot(poser.Right), _velocityShown.Dot(poser.Forward));
            blender.Crouch = seated ? 0f : Mathf.Clamp(crouch, 0f, 1f);
            blender.Sprinting = _state.Sprinting && !seated;
            float most = _sim.Config.Movement.LeanAngle;
            blender.Lean = most > 1e-4f ? _leanShown / most : 0f;
            Pb.Sim.Gear.Marker gear = _state.Marker;
            blender.Refill = gear.Refill.Active && _state.Alive && !_shadowOnly ? gear.Refill.Progress(gear.Paint.Params) : -1f;
            blender.Out = !_poseNow.Alive;
            blender.Seated = !seated || _state.Seat < 0 || _sim.Vehicles.Of(_state) is not { } ride ? 0
                : ride.Params.Seats[System.Math.Min(_state.Seat, ride.Params.Seats.Count - 1)].Drives ? 1 : 2;
            blender.SeatAim = 1f - _poseNow.Sling;
            blender.Airborne = !_state.Grounded && !_state.OnLadder && !seated;
            blender.Rising = _state.Velocity.Y;
            blender.Sliding = _state.Stance == Stance.Sliding && _state.Alive && !seated;
            blender.Stepping = _state.Grounded && _state.Stance != Stance.Sliding && !_state.OnLadder && !seated;
            poser.Ground = _ground;
            poser.FloorHeight = feet.Y;
        }
        else if (_model.Steps is { } steps)
        {
            steps.KneesOut = _kneesOut;
            steps.Update(feet, yaw, crouch, poser.HipDrop, _shoulderShown, _state.Stance == Stance.Sliding,
                _state.Grounded || seated, delta, _ground);
        }
        else
        {
            _model.Gait?.Update(moved, seated ? Vector3.Zero : _state.Velocity.ToGodot(), poser.Forward, crouch, _state.Stance == Stance.Sliding,
                _state.Grounded || seated, delta);
        }
    }

    /// <summary>
    /// In a vehicle's seat (M5.7): the body sits square to it, leaning and pitching with it as it's drawn, the hips on the
    /// seat and the feet on the floor ahead, the chest turned toward where the eyes look; swaying against the vehicle's turn.
    /// The driver's hands are on the steering wheel, turning with it, the marker on its sling; pulling the trigger brings
    /// the trigger hand up to it while the other stays on the wheel. A passenger holds the marker as anywhere else.
    /// </summary>
    private void Seated(CharacterPoser poser, float alpha)
    {
        if (_state.Vehicle < 0 || _state.Seat < 0 || _sim.Vehicles.Of(_state) is not { } ride || World.VehicleViews.Current is not { } views ||
            _state.Seat >= ride.Params.Seats.Count)
        {
            poser.Seat = null;
            poser.SeatTwist = 0f;
            _seatYaw = null;
            return;
        }

        Transform3D drawn = views.Drawn(ride.Id, alpha);
        Basis body = drawn.Basis.Orthonormalized();
        Vector3 forward = -body.Z, up = body.Y, right = body.X;
        System.Numerics.Vector3 at = ride.Params.Seats[_state.Seat].At;
        var seat = new Vector3(at.X, at.Y, -at.Z);
        _model!.GlobalTransform = new Transform3D(body, drawn * seat);
        poser.Forward = forward;
        poser.Right = right;
        poser.HipDrop = 0f;

        // The chest turns toward the look (the rest is the neck's), and the body sways out of the vehicle's turn.
        float vehicleYaw = Mathf.Atan2(-forward.X, -forward.Z);
        float look = Mathf.LerpAngle(_poseBefore.Yaw, _poseNow.Yaw, alpha);
        float turn = Mathf.Clamp(Mathf.AngleDifference(vehicleYaw, look), -1.6f, 1.6f);
        poser.SeatTwist = turn * 0.6f;
        poser.HeadYaw += turn * 0.4f;
        float dt = Mathf.Max((float)GetProcessDeltaTime(), 1e-4f);
        float yawRate = _seatYaw is { } last ? Mathf.AngleDifference(last, vehicleYaw) / dt : 0f;
        _seatYaw = vehicleYaw;
        _seatTurnRate = Mathf.Lerp(_seatTurnRate, yawRate, 1f - Mathf.Exp(-dt / 0.15f));
        poser.LeanRoll = Mathf.Clamp(-ride.Speed * _seatTurnRate * Mathf.DegToRad(views.Def.BodySway_degpmps2), -0.25f, 0.25f);

        float floor = ride.Params.Floor + 0.03f;
        poser.Seat = new CharacterPoser.SeatGrip(
            drawn * (seat + new Vector3(0f, 0.1f, 0.06f)),
            drawn * new Vector3(seat.X - 0.11f, floor, seat.Z - 0.5f),
            drawn * new Vector3(seat.X + 0.11f, floor, seat.Z - 0.5f),
            forward, up);

        // At the wheel: the support hand on it, the trigger hand too as far as the marker's on its sling.
        if (ride.Params.Seats[_state.Seat].Drives && views.Grips(ride.Id, alpha, out Vector3 left,
                out Vector3 rightGrip, out Vector3 column))
        {
            float sling = Mathf.SmoothStep(0f, 1f, Mathf.Lerp(_poseBefore.Sling, _poseNow.Sling, alpha));
            // Round the rim, thumbs up along it, from behind it.
            Vector3 across = (rightGrip - left).Normalized(), top = across.Cross(column);
            Hold onLeft = HoldOf(left, across * 0.5f + top * 0.85f, column, right: false);
            Hold onRight = HoldOf(rightGrip, across * -0.5f + top * 0.85f, column, right: true);
            (Hold triggerSide, Hold supportSide) = poser.RightHanded ? (onRight, onLeft) : (onLeft, onRight);
            poser.SupportHand = supportSide.Wrist;
            poser.SupportHold = (supportSide.Turn, 1f);
            poser.TriggerHand = poser.TriggerHand.Lerp(triggerSide.Wrist, sling);
            poser.TriggerHold = (poser.TriggerHold.Turn.Slerp(triggerSide.Turn, sling), 1f);
        }
    }

    /// <summary>A hand closed on something: where its wrist is and how it's turned (world space; <see cref="CharacterPoser.TriggerHold"/>).</summary>
    private readonly record struct Hold(Vector3 Wrist, Quaternion Turn);

    /// <summary>
    /// A closed hand round a bar at <paramref name="grip"/>, its thumb towards <paramref name="thumb"/> along the bar, coming at
    /// it along <paramref name="along"/>. Where the bar lies in the hand is the data's (characters.gripInHand_m).
    /// </summary>
    private Hold HoldOf(Vector3 grip, Vector3 thumb, Vector3 along, bool right)
    {
        Basis turn = Grasp.Turn(thumb, along, right);
        return new Hold(grip - turn.X * _look!.GripInHand_m[0] - turn.Y * _look.GripInHand_m[1], turn.GetRotationQuaternion());
    }

    private float? _seatYaw;
    private float _seatTurnRate;

    /// <summary>
    /// The breath this frame (rad): slow at rest, quicker and deeper just after running hard, easing back.
    /// </summary>
    private float Breathe(float delta)
    {
        CharactersDef look = _look!;
        float pace = new Vector2(_state.Velocity.X, _state.Velocity.Z).Length() / _sim.Config.Movement.SprintSpeed;
        float hard = _state.Sprinting ? 1f : Mathf.Clamp(pace, 0f, 1f) * 0.7f;
        _exertion = hard > _exertion
            ? Mathf.Lerp(_exertion, hard, 1f - Mathf.Exp(-delta / 3f))
            : Mathf.Lerp(_exertion, hard, 1f - Mathf.Exp(-delta / look.BreathRecover_s));
        _breathPhase = Mathf.PosMod(_breathPhase + Mathf.Lerp(look.BreathRest_hz, look.BreathHard_hz, _exertion) * delta, 1f);
        // In a little quicker than out.
        float wave = _breathPhase < 0.4f ? Mathf.Sin(Mathf.Pi * _breathPhase / 0.4f * 0.5f) : Mathf.Cos(Mathf.Pi * (_breathPhase - 0.4f) / 0.6f * 0.5f);
        return Mathf.DegToRad(look.Breath_deg) * (0.6f + 0.6f * _exertion) * (wave - 0.5f);
    }

    /// <summary>
    /// A ball hit the body, pushing along <paramref name="push"/> at <paramref name="speed"/> (m/s): the upper
    /// body flinches away from it, harder the faster the ball, and recovers in a fraction of a second.
    /// </summary>
    public void Flinch(Vector3 push, float speed)
    {
        var flat = new Vector3(push.X, 0f, push.Z);
        if (flat.LengthSquared() < 1e-4f || _look is null)
        {
            return;
        }

        _flinchPush = flat.Normalized();
        _flinchStrength = Mathf.Clamp(speed / 90f, 0.3f, 1f) * Mathf.DegToRad(_look.Flinch_deg);
        _flinchAge = 0f;
        _model?.Blender?.Hit(Mathf.Clamp(speed / 90f, 0.3f, 1f));
    }

    /// <summary>
    /// Refilling from a pod (in step with the sim's refill; run on to the end if it stops early): the support hand leaves
    /// <paramref name="grip"/> for the pods on the belt, pulls one out, brings it up beside the loader, tips it in from
    /// above, and goes back. The marker stays where its hitbox is; only the hand moves. With it, how far the hand's closed
    /// on what it holds (0: it hangs from the forearm).
    /// </summary>
    private (Hold Hand, float Held) Refill(Hold grip, Vector3 feet, float eye, CharacterPoser poser)
    {
        Pb.Sim.Gear.Marker marker = _state.Marker;
        float delta = (float)GetProcessDeltaTime();
        float before = _refillPhase;
        _refillPhase = marker.Refill.Active && _state.Alive ? marker.Refill.Progress(marker.Paint.Params) : Mathf.MoveToward(_refillPhase, 1f, delta * 2.5f);
        float f = _shadowOnly ? 1f : _refillPhase;
        if (before < 1f && _refillPhase < before)
        {
            _refillFrom = _refillHand;
            _refillEase = 1f;
        }

        _refillEase = Mathf.MoveToward(_refillEase, 0f, delta / _look!.RefillEase_s);
        (Hold hand, float held) = f >= 1f ? (grip, 1f) : RefillAt(f, grip, feet, eye, poser);
        if (f >= 1f && _pod is not null)
        {
            _pod.Visible = false;
        }

        var body = new Transform3D(new Basis(poser.Right, Vector3.Up, -poser.Forward), feet);
        if (_refillEase > 0f)
        {
            hand = hand with { Wrist = hand.Wrist.Lerp(body * _refillFrom, Mathf.SmoothStep(0f, 1f, _refillEase)) };
        }

        _refillHand = body.AffineInverse() * hand.Wrist;
        return (hand, held);
    }

    /// <summary>The support hand <paramref name="f"/> (0-1) of the way through a refill (<see cref="Refill"/>).</summary>
    private (Hold Hand, float Held) RefillAt(float f, Hold grip, Vector3 feet, float eye, CharacterPoser poser)
    {
        float side = poser.RightHanded ? -1f : 1f;
        int loaderIndex = _indexOfPart[(int)HitboxPart.Loader];
        Transform3D loader = _parts[loaderIndex].GlobalTransform;
        // The pod's mouth over the loader's top, tipped in from the support side; and the pods on the belt at the hip.
        Vector3 into = (Vector3.Down * 0.62f - poser.Right * (0.78f * side)).Normalized();
        Vector3 pod = loader * new Vector3(0f, _half[loaderIndex].Y, 0f) - into * 0.11f;
        Vector3 shoulder = feet + Vector3.Up * (eye - 0.2f) + poser.Right * (0.19f * side);
        Hold pour = HoldOf(pod, into, pod - shoulder, !poser.RightHanded);
        Vector3 hip = feet + Vector3.Up * (eye * 0.55f) + poser.Right * (0.2f * side) - poser.Forward * 0.04f;
        _pod ??= _model!.Pod(poser.RightHanded ? "LeftHand" : "RightHand", _paint, _look!.GripInHand_m);
        _pod.Visible = f is > 0.3f and < 0.88f;
        if (f < 0.6f)
        {
            float down = Mathf.SmoothStep(0f, 0.2f, f);
            Vector3 hand = grip.Wrist.Lerp(hip, down) + Vector3.Up * (f < 0.2f ? 0f : 0.02f * Mathf.Sin(f * 40f));
            return (new Hold(hand, grip.Turn), 1f - Mathf.SmoothStep(0f, 0.12f, f));
        }

        if (f < 0.85f)
        {
            float up = Mathf.SmoothStep(0.6f, 0.72f, f);
            Vector3 hand = hip.Lerp(pour.Wrist, up) + Vector3.Up * (f < 0.72f ? 0f : 0.01f * Mathf.Sin(f * 70f));
            return (new Hold(hand, pour.Turn), up);
        }

        float home = Mathf.SmoothStep(0.85f, 1f, f);
        return (new Hold(pour.Wrist.Lerp(grip.Wrist, home), pour.Turn.Slerp(grip.Turn, home)), 1f);
    }

    /// <summary>
    /// How close something solid is ahead of the body at <paramref name="height"/> over its feet (paint geometry): 0
    /// from <paramref name="reach"/> away or nothing, 1 at <paramref name="close"/> or nearer.
    /// </summary>
    private float Closeness(Vector3 feet, Vector3 forward, float height, float reach, float close)
    {
        System.Numerics.Vector3 from = (feet + Vector3.Up * height).ToSim();
        System.Numerics.Vector3 to = (feet + Vector3.Up * height + forward * reach).ToSim();
        if (!_sim.Collision.SweepSphere(from, to, 0.06f, out SweepHit hit))
        {
            return 0f;
        }

        float distance = hit.T * reach;
        return Mathf.Clamp((reach - distance) / Mathf.Max(reach - close, 0.01f), 0f, 1f);
    }

    /// <summary>The ground's height near <paramref name="at"/>: what a drop down from a little above it lands on (paint geometry, so the drawn stair treads).</summary>
    private bool Ground(Vector3 at, out float height)
    {
        System.Numerics.Vector3 from = at.ToSim() + new System.Numerics.Vector3(0f, 0.6f, 0f);
        System.Numerics.Vector3 to = at.ToSim() - new System.Numerics.Vector3(0f, 0.6f, 0f);
        if (_sim.Collision.SweepSphere(from, to, 0.02f, out SweepHit hit) && hit.Normal.Y > 0.6f)
        {
            height = hit.Point.Y - 0.02f * hit.Normal.Y;
            return true;
        }

        height = at.Y;
        return false;
    }

    private static bool IsGear(HitboxPart part) => part is HitboxPart.Marker or HitboxPart.Loader or HitboxPart.Tank;

    private static bool IsGearOrArms(HitboxPart part) => IsGear(part) || part == HitboxPart.Arms;

    /// <summary>How far through bringing the gear up and the hand up since going out (0–1; 1 while in, as nothing's raising).</summary>
    private float Raise()
    {
        if (_outAge < 0f || _look is null)
        {
            return _outAge < 0f ? 0f : 1f;
        }

        return Mathf.SmoothStep(0f, _look.OutRaise_s, _outAge);
    }

    /// <summary>Draws <paramref name="geometry"/> as the character is drawn: all of it, or only its shadow.</summary>
    private void Draw(GeometryInstance3D geometry)
    {
        if (geometry is ShadowShape)
        {
            return;
        }

        if (ShadowShape.Of(geometry) is { } shape)
        {
            shape.Alone = _shadowOnly;
            return;
        }

        if (!_drawn.TryGetValue(geometry, out var was))
        {
            _drawn[geometry] = was = (geometry.CastShadow, geometry.Visible);
        }

        bool casts = was.Cast != GeometryInstance3D.ShadowCastingSetting.Off;
        geometry.CastShadow = _shadowOnly && casts ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : was.Cast;
        geometry.Visible = was.Visible && (casts || !_shadowOnly);
    }

    private static Quaternion Quat(in PosedBox b)
    {
        System.Numerics.Quaternion q = b.Rotation;
        return new Quaternion(q.X, q.Y, q.Z, q.W).Normalized();
    }

    private static StandardMaterial3D MaterialFor(HitboxPart part, Color jersey)
    {
        (Color color, float roughness, float metallic) = part switch
        {
            HitboxPart.Torso => (jersey.Darkened(0.15f), 0.85f, 0f),
            HitboxPart.Arms => (jersey.Darkened(0.3f), 0.85f, 0f),
            HitboxPart.Legs => (new Color(0.17f, 0.18f, 0.19f), 0.9f, 0f),
            HitboxPart.Head => (new Color(0.22f, 0.22f, 0.23f), 0.9f, 0f),
            HitboxPart.Mask => (new Color(0.07f, 0.075f, 0.08f), 0.35f, 0.1f),
            HitboxPart.Marker => (new Color(0.12f, 0.13f, 0.14f), 0.45f, 0.5f),
            HitboxPart.Loader => (jersey.Lightened(0.1f), 0.4f, 0f),
            HitboxPart.Tank => (new Color(0.72f, 0.74f, 0.77f), 0.3f, 0.85f),
            _ => (Colors.Gray, 0.8f, 0f),
        };
        return new StandardMaterial3D { AlbedoColor = color, Roughness = roughness, Metallic = metallic };
    }
}
