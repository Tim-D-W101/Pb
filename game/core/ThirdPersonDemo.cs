using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Player;
using Pb.Game.Ui;
using Pb.Sim;
using Pb.Sim.AI;
using Pb.Sim.Collision;
using Pb.Sim.Core;
using Pb.Sim.Events;
using Pb.Sim.Players;
using Pb.Sim.Vehicles;
using SVector3 = System.Numerics.Vector3;

namespace Pb.Game.Core;

/// <summary>
/// <c>-- --third-person-demo</c> (Phase 7): the third-person view, through its own controls. A scripted hand at the
/// controls (not an autopilot: the commands are made as a player's are, so the aim goes through the crosshair) goes out
/// to third person, walks, sprints, crouches and aims; fires at a wall from each shoulder and checks the ball breaks
/// under the crosshair; refills from a pod; stands with its back to a wall, where the camera must stop short; stands behind cover the
/// camera sees past and the marker doesn't, where the shot's mark must show and the ball must break on the cover; and,
/// on a level with a buggy, gets in, drives, fires from the wheel and gets out under the chase camera. Every frame it
/// checks nothing of the level stands between your head and the camera. It ends with SMOKE PASS or SMOKE FAIL and the
/// steps that failed; it runs headless too (CI), and drawn it saves a picture of each step (<c>--demo-shots=DIR</c>).
/// </summary>
public partial class ThirdPersonDemo : Node, ISimEventListener
{
    private sealed class Step
    {
        public required string Name { get; init; }
        public float Seconds { get; init; }
        public Action? Begin { get; init; }
        public Action<float>? During { get; init; }
        public Action? End { get; init; }
        public Func<string?>? Check { get; init; }

        /// <summary>Ends early once this holds (the step's time is then the most it waits).</summary>
        public Func<bool>? Until { get; init; }
    }

    private SimWorld _sim = null!;
    private PlayerController _player = null!;
    private Hud _hud = null!;
    private GameSettings _settings = null!;
    private ThirdPersonDef _def = null!;
    private IReadOnlyList<CoverPoint> _cover = Array.Empty<CoverPoint>();
    private readonly List<Step> _steps = new();
    private readonly List<string> _failed = new();
    private readonly List<string> _passed = new();
    private int _at = -1;
    private float _clock;
    private bool _begun;

    // What the scripted hand holds.
    private System.Numerics.Vector2 _move;
    private InputButtons _held;
    private bool _aim;

    // What's measured.
    private int _frames, _through;
    private float _worstThrough;
    private int _shots, _wheelShots, _refills, _loaderBefore;
    private SVector3 _crossAtFire, _markAtFire, _brokeAt;
    private bool _marked, _broke;
    private SVector3 _from;
    private float _yawAtStart, _standingCameraY, _fovBefore, _speedSeen;
    private SVector3 _wallPoint, _wallNormal;
    private bool _wallFound, _coverFound, _coverCrouched;
    private SVector3 _coverAt;
    private float _coverYaw, _coverPitch;
    private int _vehicle = -1;

    public void Start(SimWorld sim, PlayerController player, Hud hud, GameSettings settings, ThirdPersonDef def, IReadOnlyList<CoverPoint> cover)
    {
        _sim = sim;
        _player = player;
        _hud = hud;
        _settings = settings;
        _def = def;
        _cover = cover;
        _player.Script = () => new PlayerController.ScriptedInput(_move, _held | Pressed(), _aim);
        _settings.ThirdPerson = true;
        Script();
        GD.Print($"THIRD PERSON DEMO: {_steps.Count} steps; the camera {def.Back_m:0.0#} m back, {def.Side_m:0.0#} m to the marker's side and {def.Up_m:0.0#} m up");
    }

    public void OnSimEvent(in SimEvent e)
    {
        if (e.PlayerId != _player.State.Id)
        {
            return;
        }

        if (e.Type == SimEventType.ShotFired)
        {
            _shots++;
            _wheelShots += _player.State.Vehicle >= 0 ? 1 : 0;
            _crossAtFire = _player.CrosshairPoint.ToSim();
            _marked = _player.ShotMark is not null;
            _markAtFire = (_player.ShotMark ?? Vector3.Zero).ToSim();
            _broke = false;
        }
        else if (e.Type is SimEventType.BallBroke or SimEventType.BallBounced && !_broke)
        {
            _broke = true;
            _brokeAt = e.Position;
        }
        else if (e.Type == SimEventType.RefillStarted)
        {
            _refills++;
        }
    }

    public override void _Process(double delta)
    {
        if (_at >= _steps.Count)
        {
            return;
        }

        Watch();
        _clock += (float)delta;
        if (_sim.Vehicles.Of(_player.State) is { } ride)
        {
            _speedSeen = Math.Max(_speedSeen, MathF.Abs(ride.Speed));
        }

        if (_at < 0 || !_begun)
        {
            _at = Math.Max(_at, 0);
            _clock = 0f;
            _begun = true;
            _steps[_at].Begin?.Invoke();
            return;
        }

        Step step = _steps[_at];
        float share = step.Seconds > 0f ? Math.Clamp(_clock / step.Seconds, 0f, 1f) : 1f;
        step.During?.Invoke(share);
        if (_clock < step.Seconds && step.Until?.Invoke() != true)
        {
            return;
        }

        StepShots.Take(this, "--demo-shots", _at, step.Name);
        step.End?.Invoke();
        string? problem = step.Check?.Invoke();
        if (problem is null)
        {
            _passed.Add(step.Name);
            GD.Print($"THIRD PERSON DEMO {step.Name}: ok");
        }
        else
        {
            _failed.Add($"{step.Name} ({problem})");
            GD.Print($"THIRD PERSON DEMO {step.Name}: FAILED, {problem}");
        }

        _at++;
        _clock = 0f;
        if (_at < _steps.Count)
        {
            _steps[_at].Begin?.Invoke();
        }
        else
        {
            Finish();
        }
    }

    /// <summary>
    /// Every frame out in third person: nothing of the level may stand between where the camera's line starts (your head;
    /// over a vehicle's middle) and the camera. A frame that fails is counted, with how far through it was.
    /// </summary>
    private void Watch()
    {
        if (_player.ThirdShare < 0.999f)
        {
            return;
        }

        _frames++;
        SVector3 from = _player.ViewFrom.ToSim(), camera = _player.Camera.GlobalPosition.ToSim();
        float length = SVector3.Distance(from, camera);
        if (length > 0.05f && _sim.Collision.SweepSphere(from, camera, 0.02f, out SweepHit hit, includeDynamic: _player.State.Vehicle < 0) && hit.T < 0.98f)
        {
            _through++;
            _worstThrough = Math.Max(_worstThrough, (1f - hit.T) * length);
        }
    }

    private void Finish()
    {
        _move = default;
        _held = InputButtons.None;
        _aim = false;
        string clear = $"{_frames} frames in third person, {_through} with something between the head and the camera";
        if (_through > 0)
        {
            _failed.Add($"the camera was through the level in {_through} of {_frames} frames (by up to {_worstThrough:0.00} m)");
        }

        bool ok = _failed.Count == 0;
        GD.Print(ok
            ? $"SMOKE PASS third-person demo: {_passed.Count} steps ({string.Join(", ", _passed)}); {clear}"
            : $"SMOKE FAIL third-person demo: {string.Join("; ", _failed)}");
        GetTree().QuitCleanly(ok ? 0 : 1);
    }

    // ---- The script

    private void Script()
    {
        _steps.Add(new Step
        {
            Name = "the camera goes out behind you",
            Seconds = 1.0f,
            Begin = StandInTheOpen,
            Check = () =>
            {
                (float back, float side, float up) = Offset();
                _standingCameraY = _player.Camera.GlobalPosition.Y;
                GD.Print($"THIRD PERSON DEMO: the camera is {back:0.00} m behind your eyes, {side:0.00} m to the right and {up:0.00} m above");
                return _player.ThirdShare < 0.999f ? "still easing out"
                    : back < _def.Back_m * 0.8f ? $"only {back:0.00} m behind"
                    : side < _def.Side_m * 0.6f ? $"only {side:0.00} m to the marker's side"
                    : _player.ViewModel.Visible ? "the first-person marker is still drawn"
                    : _player.Body is { HasModel: true, ShadowOnly: true } ? "your body isn't drawn"
                    : _player.Body is { HasModel: false, Hidden: true } ? "your body (its boxes) isn't drawn"
                    : BareMetal() is { } part ? $"your body's {part} is drawn as bare metal, which goes black indoors"
                    : WithoutSide() ? "your clothes don't show your side's colour"
                    : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "walk away from the camera",
            Seconds = 1.4f,
            Begin = () =>
            {
                _from = _player.State.Position;
                _yawAtStart = _player.Yaw;
                _move = new System.Numerics.Vector2(0f, 1f);
            },
            Check = () =>
            {
                SVector3 went = _player.State.Position - _from;
                float off = Mathf.RadToDeg(Mathf.AngleDifference(_yawAtStart, MathF.Atan2(-went.X, -went.Z)));
                return Flat(went) < 2f ? $"went {Flat(went):0.0} m" : MathF.Abs(off) > 8f ? $"went {off:0}° off the camera's heading" : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "sprint",
            Seconds = 1.2f,
            Begin = () => _held = InputButtons.Sprint,
            Check = () => _player.State.Sprinting ? null : "not sprinting",
        });
        // (Stopped first: a crouch at a sprint is a slide.)
        _steps.Add(new Step
        {
            Name = "stop",
            Seconds = 0.6f,
            Begin = () =>
            {
                _move = default;
                _held = InputButtons.None;
            },
            Check = () => _player.State.HorizontalSpeed < 1f ? null : "still moving",
        });
        _steps.Add(new Step
        {
            Name = "crouch: the camera comes down with you",
            Seconds = 1.0f,
            Begin = () =>
            {
                _standingCameraY = _player.Camera.GlobalPosition.Y;
                _held = InputButtons.Crouch;
            },
            Check = () => _player.State.Stance != Stance.Crouching ? $"stance {_player.State.Stance}"
                : _standingCameraY - _player.Camera.GlobalPosition.Y < 0.25f ? "the camera didn't come down" : null,
        });
        _steps.Add(new Step { Name = "stand", Seconds = 0.7f, Begin = () => _held = InputButtons.None, Check = () => _player.State.Stance == Stance.Standing ? null : $"stance {_player.State.Stance}" });
        _steps.Add(new Step
        {
            Name = "aim: the camera comes in over the shoulder",
            Seconds = 0.8f,
            Begin = () =>
            {
                _fovBefore = _player.Camera.Fov;
                _aim = true;
            },
            Check = () =>
            {
                (float back, _, _) = Offset();
                GD.Print($"THIRD PERSON DEMO: aiming, the camera is {back:0.00} m behind and the view {_player.Camera.Fov:0.0}° (it was {_fovBefore:0.0}°)");
                return back > Mathf.Lerp(_def.AimBack_m, _def.Back_m, 0.3f) ? $"still {back:0.00} m behind" : _player.Camera.Fov > _fovBefore * 0.95f ? "the view didn't narrow" : null;
            },
        });
        _steps.Add(new Step { Name = "let go of aim", Seconds = 0.6f, Begin = () => _aim = false });

        // A wall some metres off: the ball goes where the crosshair is, from either shoulder.
        ShotAtAWall("a shot lands under the crosshair", findWall: true);
        _steps.Add(new Step
        {
            Name = "swap shoulders: the camera crosses with the marker",
            Seconds = 1.2f,
            Begin = () => Press(InputButtons.SwapShoulder),
            Check = () =>
            {
                // Over the left shoulder now; unless something stands there, when it must have stopped short instead.
                (_, float side, _) = Offset();
                return side < -_def.Side_m * 0.6f ? null
                    : !PlaceClear(-1f) && _player.CameraDistance < _def.Back_m * 0.9f ? null
                    : $"the camera is {side:0.00} m to the right";
            },
        });
        ShotAtAWall("a shot from the left shoulder lands under it too", findWall: false);
        _steps.Add(new Step { Name = "swap back", Seconds = 1.2f, Begin = () => Press(InputButtons.SwapShoulder) });

        // A refill, seen from behind: the support hand goes to the pods and tips one in beside the loader (the picture
        // is of the pour).
        Pb.Sim.Gear.Marker marker = _player.State.Marker;
        _steps.Add(new Step
        {
            Name = "refill from a pod: your hand tips it in",
            Seconds = marker.Paint.Params.RefillTime + 1f,
            Begin = () =>
            {
                _refills = 0;
                _loaderBefore = marker.Paint.Loader;
                Press(InputButtons.Refill);
            },
            Until = () => marker.Refill.Progress(marker.Paint.Params) >= 0.78f,
            Check = () => _refills == 0 ? "no refill started"
                : !marker.Refill.Active ? "the refill stopped"
                : _player.Body is { HasModel: true, ShadowOnly: true } ? "your body isn't drawn, so nor is the refill" : null,
        });
        _steps.Add(new Step
        {
            Name = "the pod's in",
            Seconds = marker.Paint.Params.RefillTime + 1f,
            Until = () => !marker.Refill.Active,
            Check = () => marker.Refill.Active ? "still refilling" : marker.Paint.Loader <= _loaderBefore ? $"the loader has {marker.Paint.Loader}, as before" : null,
        });

        // Your back to that wall: the camera can't be where it wants (inside it).
        _steps.Add(new Step
        {
            Name = "back to a wall: the camera stops short",
            Seconds = 1.0f,
            Begin = BackToTheWall,
            Check = () =>
            {
                (float back, float side, _) = Offset();
                float head = HeadFromCentre();
                GD.Print($"THIRD PERSON DEMO: your back to the wall, the camera is {back:0.00} m behind your eyes and {side:0.00} m to the side; your head is {head:0}° from the middle of the view");
                return !_wallFound ? "no wall to stand against"
                    : _player.CameraDistance > _def.Back_m * 0.6f ? $"the camera is {_player.CameraDistance:0.00} m out, through the wall behind you"
                    : _player.CameraDistance <= _def.HideWithin_m && _player.Body is { HasModel: true, ShadowOnly: false } ? "the camera's in your body, and it's drawn"
                    : _player.CameraDistance > _def.HideWithin_m && head < 6f ? $"your head is in the middle of the view ({head:0}° off it)"
                    : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "step away: the camera eases back out",
            Seconds = 2.0f,
            Begin = () => _move = new System.Numerics.Vector2(0f, 1f),
            End = () => _move = default,
            Check = () => _player.CameraDistance > _def.Back_m * 0.8f ? null : $"the camera is still {_player.CameraDistance:0.00} m out",
        });

        // Cover the camera sees past and the marker doesn't: the mark, and the ball breaking where it says.
        _steps.Add(new Step
        {
            Name = "cover in the marker's way is marked",
            Seconds = 1.2f,
            Begin = BehindCover,
            Check = () => !_coverFound ? "no cover near here that the camera sees past and your eyes don't"
                : _player.ShotMark is null ? "no mark, with cover between the marker and the crosshair's point"
                : !_hud.ShotMarked ? "the mark isn't on the screen" : null,
        });
        _steps.Add(new Step
        {
            Name = "and the ball breaks where the mark is",
            Seconds = 1.2f,
            Begin = () =>
            {
                _broke = false;
                Press(InputButtons.Fire);
            },
            Until = () => _broke,
            End = () => _held = InputButtons.None,
            Check = () =>
            {
                if (!_coverFound)
                {
                    return "no cover to try";
                }

                float toMark = SVector3.Distance(_brokeAt, _markAtFire), toCross = SVector3.Distance(_brokeAt, _crossAtFire);
                GD.Print($"THIRD PERSON DEMO: behind cover the ball broke {toMark:0.00} m from the mark, {toCross:0.0} m short of the crosshair's point");
                return !_broke ? "the ball never broke" : !_marked ? "no mark as it fired" : toMark > 0.6f ? $"it broke {toMark:0.00} m from the mark" : toCross < 1f ? "it broke at the crosshair after all" : null;
            },
        });

        if (_sim.Vehicles.Count > 0)
        {
            Driving();
        }

        _steps.Add(new Step
        {
            Name = "back to first person",
            Seconds = 0.8f,
            Begin = () => _settings.ThirdPerson = false,
            Check = () => _player.ThirdShare > 0f ? "still easing in"
                : _player.ViewModel.ThirdPerson ? "the first-person marker is still away"
                : _player.Body is { HasModel: true, ShadowOnly: false } ? "your body is still drawn"
                : _player.Camera.GlobalPosition.DistanceTo(_player.State.EyePosition.ToGodot()) > 0.2f ? "the camera isn't back in your eyes" : null,
        });
    }

    /// <summary>
    /// Faces the wall (looked for the first time), waits for the aim to settle, fires one ball and checks it broke within a
    /// spread's width (and a few metres' drop) of the point that was under the crosshair as it left.
    /// </summary>
    private void ShotAtAWall(string name, bool findWall)
    {
        _steps.Add(new Step
        {
            Name = name,
            Seconds = 1.6f,
            Begin = () =>
            {
                if (findWall)
                {
                    FaceAWall();
                }

                _broke = false;
                _shots = 0;
                GetTree().CreateTimer(0.5).Timeout += () => Press(InputButtons.Fire);
            },
            Until = () => _broke,
            Check = () =>
            {
                if (!_wallFound)
                {
                    return "no wall in sight to fire at";
                }

                // Where a ball aimed at the crosshair's point lands: that point, less its drop over the range; within the
                // marker's spread of it (and a hand's width).
                float range = SVector3.Distance(_player.State.EyePosition, _crossAtFire);
                Pb.Sim.Ballistics.ProjectileParams ball = _sim.Config.Projectile;
                float drop = Pb.Sim.Ballistics.FlatFire.Drop(ball.DragFactor, ball.Gravity, _sim.Config.Shot.MuzzleVelocity, range);
                float miss = SVector3.Distance(_brokeAt, _crossAtFire - new SVector3(0f, drop, 0f));
                float allowed = 0.12f + range * MathF.Tan(_sim.Config.Shot.DispersionHalfAngle);
                GD.Print($"THIRD PERSON DEMO: the ball broke {miss:0.00} m from where a ball aimed at the crosshair's point lands ({range:0.0} m off, {drop:0.00} m of drop; {allowed:0.00} m allowed){(_marked ? " (the mark was up)" : "")}");
                return _shots == 0 ? "no shot" : !_broke ? "the ball never broke" : miss > allowed ? $"it broke {miss:0.00} m off, {allowed:0.00} m allowed" : _marked ? "the mark was up with nothing in the way" : null;
            },
        });
    }

    /// <summary>On a level with a buggy: in at the driver's door, the chase camera behind and above it, a drive, a shot from the wheel, and out.</summary>
    private void Driving()
    {
        _steps.Add(new Step
        {
            Name = "get in a buggy",
            Seconds = 2.0f,
            Begin = () =>
            {
                _vehicle = Nearest();
                VehicleState v = _sim.Vehicles[_vehicle];
                SVector3 door = VehicleSet.Door(v, v.Params.DriverSeat);
                _player.Teleport(door, ScenePositions.Facing(door, v.Position));
                GetTree().CreateTimer(0.3).Timeout += () => Press(InputButtons.Interact);
            },
            Until = () => Driver,
            Check = () => Driver ? null : "not at the wheel",
        });
        _steps.Add(new Step
        {
            Name = "the chase camera sits behind and above it",
            Seconds = 1.2f,
            Begin = () =>
            {
                // Looking the way it points, a little down, as a chase view does.
                _player.Look(_sim.Vehicles[_vehicle].Yaw, Mathf.DegToRad(-8f));
            },
            Check = () =>
            {
                (float back, float up) = Chase();
                GD.Print($"THIRD PERSON DEMO: in the buggy the camera is {back:0.0} m behind its middle and {up:0.0} m above its floor");
                return back < _def.VehicleBack_m * 0.6f ? $"only {back:0.0} m behind it" : up < 1.2f ? $"only {up:0.0} m above it"
                    : _player.Body is { HasModel: true, ShadowOnly: true } ? "you aren't drawn at the wheel"
                    : !_hud.PromptUp ? "the speed's line is still under the crosshair, over the buggy" : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "drive: it stays behind",
            Seconds = 3.0f,
            Begin = () =>
            {
                _speedSeen = 0f;
                _move = new System.Numerics.Vector2(0.25f, 1f);
            },
            Check = () =>
            {
                (float back, _) = Chase();
                GD.Print($"THIRD PERSON DEMO: driven up to {_speedSeen * 3.6f:0} km/h, the camera {back:0.0} m behind");
                return _speedSeen < 3f ? $"only {_speedSeen:0.0} m/s" : back < _def.VehicleBack_m * 0.5f ? $"the camera is {back:0.0} m behind it" : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "fire from the wheel",
            Seconds = 1.0f,
            Begin = () =>
            {
                _wheelShots = 0;
                Press(InputButtons.Fire, 0.6f);
            },
            Check = () => _wheelShots > 0 ? null : "no shot from the wheel",
        });
        _steps.Add(new Step
        {
            Name = "stop and get out",
            Seconds = 8f,
            Begin = () => _move = new System.Numerics.Vector2(0f, -1f),
            During = _ =>
            {
                if (Ride is { } ride && MathF.Abs(ride.Speed) <= ride.Params.ExitBelow * 0.5f && _move.Y != 0f)
                {
                    _move = default;
                    Press(InputButtons.Interact);
                }
            },
            Until = () => _player.State.Vehicle < 0,
            End = () => _move = default,
            Check = () => _player.State.Vehicle < 0 ? null : "still in the buggy",
        });
        _steps.Add(new Step
        {
            Name = "on foot again, over the shoulder",
            Seconds = 1.0f,
            Check = () =>
            {
                (float back, float side, _) = Offset();
                return back > 6f ? $"the camera is still {back:0.0} m back" : MathF.Abs(side) < 0.2f ? "the camera isn't over a shoulder" : null;
            },
        });
    }

    // ---- Where things are

    private VehicleState? Ride => _sim.Vehicles.Of(_player.State);

    private bool Driver => Ride is { } ride && ride.Driver == _player.State.Id;

    /// <summary>The camera from your eyes, in your look's flat frame: behind, to the right, above (m).</summary>
    private (float Back, float Side, float Up) Offset()
    {
        SVector3 off = _player.Camera.GlobalPosition.ToSim() - _player.State.EyePosition;
        SVector3 forward = ViewAngles.FlatForward(_player.Yaw), right = ViewAngles.Right(_player.Yaw);
        return (-SVector3.Dot(off, forward), SVector3.Dot(off, right), off.Y);
    }

    /// <summary>
    /// A skinned part of your body (the character, not the gear in its hands) whose surface is metal with no metallic
    /// map: a model that came without a metallic value, which reads as fully metallic and is drawn black wherever
    /// there's nothing to reflect. Null when there's none (or no model).
    /// </summary>
    private string? BareMetal()
    {
        if (_player.Body is not { HasModel: true } body)
        {
            return null;
        }

        foreach (Node node in body.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false))
        {
            var mesh = (MeshInstance3D)node;
            if (mesh.Skin is null)
            {
                continue;
            }

            for (int i = 0; i < mesh.GetSurfaceOverrideMaterialCount(); i++)
            {
                if (mesh.GetActiveMaterial(i) is BaseMaterial3D { Metallic: > 0.5f, MetallicTexture: null })
                {
                    return mesh.Name;
                }
            }
        }

        return null;
    }

    /// <summary>A modelled body whose clothes aren't drawn with the side's colour in them. False with no model (the boxes are that colour).</summary>
    private bool WithoutSide()
    {
        if (_player.Body is not { HasModel: true, Model: { } model })
        {
            return false;
        }

        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false))
        {
            if (node is MeshInstance3D mesh && mesh.GetSurfaceOverrideMaterialCount() > 0 && mesh.GetActiveMaterial(0) is ShaderMaterial dressed
                && dressed.GetShaderParameter("team").VariantType == Variant.Type.Color)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// How far your head is from the middle of the view: degrees from the view's centre line to the near edge of your
    /// head (a ball at your eyes); 180 with your head beside or behind the camera.
    /// </summary>
    private float HeadFromCentre()
    {
        SVector3 to = _player.State.EyePosition - _player.Camera.GlobalPosition.ToSim();
        float along = SVector3.Dot(to, ViewAngles.Forward(_player.Yaw, _player.Pitch)), distance = to.Length();
        if (along <= 0f || distance < 1e-3f)
        {
            return 180f;
        }

        return Mathf.RadToDeg(MathF.Acos(Math.Clamp(along / distance, -1f, 1f)) - MathF.Atan2(0.13f, distance));
    }

    /// <summary>The camera from the buggy you're in: behind its middle along its heading, and above its floor (m).</summary>
    private (float Back, float Up) Chase()
    {
        if (Ride is not { } ride)
        {
            return (0f, 0f);
        }

        SVector3 off = _player.Camera.GlobalPosition.ToSim() - ride.Position;
        return (-SVector3.Dot(off, ViewAngles.FlatForward(ride.Yaw)), off.Y);
    }

    /// <summary>
    /// Somewhere with room behind you for the camera: by the nearest buggy's track where there is one (open ground, and
    /// walls about), else where you start; turned to face away from the most open side.
    /// </summary>
    private void StandInTheOpen()
    {
        if (_sim.Vehicles.Count > 0)
        {
            VehicleState v = _sim.Vehicles[Nearest()];
            SVector3 at = v.Position + ViewAngles.FlatForward(v.Yaw) * 7f;
            at.Y = (_sim.Level?.GroundAt(at.X, at.Z) ?? at.Y) + 0.02f;
            _player.Teleport(at, v.Yaw);
        }

        // Face the way that leaves the most room behind and ahead.
        SVector3 eye = _player.State.EyePosition;
        float best = -1f, yaw = _player.Yaw;
        for (int i = 0; i < 24; i++)
        {
            float a = i * MathF.Tau / 24f;
            SVector3 f = ViewAngles.FlatForward(a);
            float behind = Reach(eye, -f, 6f), ahead = Reach(eye, f, 12f);
            float room = Math.Min(behind, 4f) + ahead * 0.5f;
            if (room > best)
            {
                (best, yaw) = (room, a);
            }
        }

        _player.Look(yaw, 0f);
    }

    /// <summary>Whether the camera's place over that shoulder (1 right, −1 left), looking level along <paramref name="yaw"/> (your own by default), is clear of the level.</summary>
    private bool PlaceClear(float shoulder, float? yaw = null)
    {
        float a = yaw ?? _player.Yaw;
        SVector3 eye = _player.State.EyePosition;
        SVector3 beside = eye + ViewAngles.Right(a) * (_def.Side_m * shoulder) + new SVector3(0f, _def.Up_m, 0f);
        return WayClear(eye, beside, beside - ViewAngles.FlatForward(a) * _def.Back_m);
    }

    /// <summary>
    /// Whether the camera gets all the way out: its ball from your eyes out to the side (<paramref name="shoulder"/>),
    /// back from there to its <paramref name="place"/>, and along the straight line from your eyes to it.
    /// </summary>
    private bool WayClear(SVector3 eye, SVector3 shoulder, SVector3 place) =>
        !_sim.Collision.SweepSphere(eye, shoulder, _def.Radius_m, out _) && !_sim.Collision.SweepSphere(shoulder, place, _def.Radius_m, out _) &&
        !_sim.Collision.SweepSphere(eye, place, _def.Radius_m, out _);

    private float Reach(SVector3 from, SVector3 dir, float most) =>
        _sim.Collision.SweepSphere(from, from + dir * most, 0.2f, out SweepHit hit) ? hit.T * most : most;

    /// <summary>
    /// Finds an upright face in sight (the nearest that will do), stands you some metres off it, square on, and looks level
    /// at it; and remembers it, for standing against later. A face that will do is wide enough for the camera's line, off
    /// over either shoulder, to meet it too (not a post or a trunk), with room to stand before it and, if there's one,
    /// room for the camera over both shoulders.
    /// </summary>
    private void FaceAWall()
    {
        SVector3 eye = _player.State.EyePosition;
        float best = float.MaxValue;
        SVector3 stand = default;
        for (int i = 0; i < 72; i++)
        {
            SVector3 f = ViewAngles.FlatForward(i * MathF.Tau / 72f);
            if (!_sim.Collision.SweepSphere(eye, eye + f * 40f, 0f, out SweepHit hit) || MathF.Abs(hit.Normal.Y) > 0.2f)
            {
                continue;
            }

            SVector3 normal = SVector3.Normalize(hit.Normal with { Y = 0f });
            float facing = ScenePositions.Facing(hit.Point + normal, hit.Point);
            SVector3 right = ViewAngles.Right(facing);
            foreach (float off in new[] { 10f, 8f, 12f, 7f })
            {
                SVector3 at = hit.Point + normal * off;
                at.Y = _player.State.Position.Y;
                SVector3 from = at + new SVector3(0f, _sim.Config.Movement.StandEyeHeight, 0f);
                // Somewhere to stand, on your own level, in sight of where you are; and the face wide and flat before it.
                bool good = ScenePositions.IsSpot(_sim, _player.State, at) &&
                            _sim.Collision.SweepSphere(from, from - normal * (off + 2f), 0f, out SweepHit ahead) && MathF.Abs(ahead.T * (off + 2f) - off) < 0.5f;
                foreach (float side in new[] { -1.2f, 1.2f })
                {
                    good = good && _sim.Collision.SweepSphere(from + right * side, from + right * side - normal * (off + 2f), 0f, out SweepHit beside) &&
                           MathF.Abs(beside.T * (off + 2f) - off) < 0.5f && SVector3.Dot(beside.Normal, hit.Normal) > 0.95f;
                }

                if (!good)
                {
                    continue;
                }

                // Nearer is better; room for the camera over both shoulders better still.
                float score = hit.T * 40f;
                foreach (float shoulder in new[] { 1f, -1f })
                {
                    SVector3 beside = from + right * (_def.Side_m * shoulder) + new SVector3(0f, _def.Up_m, 0f);
                    score += WayClear(from, beside, beside + normal * _def.Back_m) ? 0f : 60f;
                }

                if (score < best)
                {
                    best = score;
                    (_wallPoint, _wallNormal, _wallFound, stand) = (hit.Point, normal, true, at);
                }

                break;
            }
        }

        if (_wallFound)
        {
            _player.Teleport(stand, ScenePositions.Facing(stand, _wallPoint));
            GD.Print($"THIRD PERSON DEMO: facing a wall {Flat(_wallPoint - stand):0.0} m off");
        }
    }

    /// <summary>Stands a stride in front of the wall just fired at, facing away from it.</summary>
    private void BackToTheWall()
    {
        if (!_wallFound)
        {
            return;
        }

        SVector3 at = _wallPoint + _wallNormal * 0.75f;
        at.Y = _player.State.Position.Y;
        _player.Teleport(at, ScenePositions.Facing(at, at + _wallNormal));
    }

    /// <summary>
    /// Stands at one of the level's cover points, turned so the camera's line (over your shoulder, a little above you)
    /// gets well past the cover while your eyes' line to the same point meets the cover close by: crouched behind low
    /// cover, or standing at a wall's end.
    /// </summary>
    private void BehindCover()
    {
        MovementParams move = _sim.Config.Movement;
        SVector3 here = _player.State.Position;
        float pitch = Mathf.DegToRad(-3f);
        foreach (CoverPoint c in _cover.Where(c => Flat(c.Position - here) < 70f).OrderBy(c => Flat(c.Position - here)))
        {
            bool crouched = c.Height == CoverHeight.Half;
            SVector3 eye = c.Position + new SVector3(0f, crouched ? move.CrouchEyeHeight : move.StandEyeHeight, 0f);
            if (_sim.Collision.SweepSphere(c.Position + new SVector3(0f, 0.45f, 0f), c.Position + new SVector3(0f, crouched ? 0.9f : 1.6f, 0f), 0.3f, out _))
            {
                continue; // no room to stand there
            }

            float toward = MathF.Atan2(c.Normal.X, c.Normal.Z); // facing against the cover's normal
            foreach (float turn in new[] { 0f, 0.3f, -0.3f, 0.6f, -0.6f, MathF.PI, MathF.PI + 0.3f, MathF.PI - 0.3f })
            {
                float yaw = toward + turn;
                SVector3 forward = ViewAngles.Forward(yaw, pitch), right = ViewAngles.Right(yaw), up = ViewAngles.Up(yaw, pitch);
                SVector3 shoulder = eye + right * _def.Side_m + up * _def.Up_m, camera = shoulder - forward * _def.Back_m;
                if (!WayClear(eye, shoulder, camera))
                {
                    continue; // the camera wouldn't be at its place
                }

                SVector3 start = camera + forward * MathF.Max(0f, SVector3.Dot(eye - camera, forward));
                SVector3 point = _sim.Collision.SweepSphere(start, start + forward * 60f, 0f, out SweepHit far) ? start + forward * (60f * far.T) : start + forward * 60f;
                float range = SVector3.Distance(eye, point);
                if (range < 6f || !_sim.Collision.SweepSphere(eye, point, 0f, out SweepHit near) || near.T * range > 2.5f || near.T * range < 0.3f)
                {
                    continue;
                }

                (_coverFound, _coverAt, _coverYaw, _coverPitch, _coverCrouched) = (true, c.Position, yaw, pitch, crouched);
                _player.Teleport(c.Position, yaw);
                _player.Look(yaw, pitch);
                _held = crouched ? InputButtons.Crouch : InputButtons.None;
                GD.Print($"THIRD PERSON DEMO: behind {(crouched ? "low cover, crouched" : "a wall's end")} at {c.Position}: the camera sees {range:0} m on, your eyes {near.T * range:0.0} m");
                return;
            }
        }
    }

    private int Nearest()
    {
        int best = 0;
        for (int i = 1; i < _sim.Vehicles.Count; i++)
        {
            if (Flat(_sim.Vehicles[i].Position - _player.State.Position) < Flat(_sim.Vehicles[best].Position - _player.State.Position))
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>
    /// Holds <paramref name="buttons"/> for a moment (a tap; longer for a held trigger), then lets go. Counted in the
    /// sim's ticks from the next one, so the sim sees the press however long a drawn frame is (a timer of a tenth of a
    /// second is over within one frame of a film at ten frames a second, before any tick has read it).
    /// </summary>
    private void Press(InputButtons buttons, float seconds = 0.1f)
    {
        int ticks = Math.Max(2, Mathf.RoundToInt(seconds * Engine.PhysicsTicksPerSecond));
        _presses.Add((buttons, _sim.Tick + 1 + ticks));
    }

    private readonly List<(InputButtons Buttons, int Until)> _presses = new();

    /// <summary>The buttons the taps under way hold down this tick.</summary>
    private InputButtons Pressed()
    {
        InputButtons down = InputButtons.None;
        for (int i = _presses.Count - 1; i >= 0; i--)
        {
            if (_sim.Tick >= _presses[i].Until)
            {
                _presses.RemoveAt(i);
            }
            else
            {
                down |= _presses[i].Buttons;
            }
        }

        return down;
    }

    private static float Flat(SVector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);
}
