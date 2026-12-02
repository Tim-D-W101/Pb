using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Player;
using Pb.Game.Ui;
using Pb.Sim;
using Pb.Sim.Events;
using Pb.Sim.Players;
using Pb.Sim.Vehicles;
using SVector3 = System.Numerics.Vector3;

namespace Pb.Game.Core;

/// <summary>
/// <c>-- --touch-demo</c> (Phase 6; on a level with a buggy, Thornwick Woods): plays a round by simulated fingers, the
/// touches a phone would send, through the touch controls alone. It taps Start on the briefing card, looks round by
/// dragging, walks and sprints on the stick, jumps, crouches, aims, fires (looking as it does), reloads, gets into the
/// buggy, drives it with the stick and GAS, pulls the handbrake, fires from the wheel, brakes, gets out, holds up the
/// scores, and opens and closes the pause menu by its button and by the phone's back button. Each step checks what the
/// sim did with it; the run ends with SMOKE PASS or SMOKE FAIL and the steps that failed. It runs headless too (CI),
/// with <c>--touch</c>'s phone-sized screen (<c>--dpi</c>, <c>--safe-area</c>).
/// </summary>
public partial class TouchDemo : Node, ISimEventListener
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
    private TouchControls _touch = null!;
    private PauseMenu _pause = null!;
    private CanvasLayer _cards = null!;
    private Func<bool> _scoreboard = null!;
    private Func<Rect2?> _ammo = null!;
    private readonly List<Step> _steps = new();
    private readonly List<string> _failed = new();
    private readonly List<string> _passed = new();
    private readonly Dictionary<int, Vector2> _down = new();
    private int _at = -1;
    private float _clock;
    private bool _begun;
    private int _shots, _wheelShots;
    private bool _airborne, _handbrakeSeen;
    private float _yawBefore, _fovBefore, _walkSpeed, _speedSeen;
    private Vector2 _fireAt;
    private SVector3 _from;
    private int _vehicle = -1;

    public void Start(SimWorld sim, PlayerController player, TouchControls touch, PauseMenu pause, CanvasLayer cards, Func<bool> scoreboard, Func<Rect2?> ammo)
    {
        _ammo = ammo;
        _sim = sim;
        _player = player;
        _touch = touch;
        _pause = pause;
        _cards = cards;
        _scoreboard = scoreboard;
        // The pause menu stops the tree; the demo carries on to close it.
        ProcessMode = ProcessModeEnum.Always;
        Script();
        GD.Print($"TOUCH DEMO: {_steps.Count} steps on a screen of {TouchUi.Screen.X:0} × {TouchUi.Screen.Y:0} px, " +
                 $"{TouchUi.PxPerMm(GetTreeRoot()):0.0} px a millimetre, safe area {TouchUi.SafeArea(GetTreeRoot())}");
    }

    private Window GetTreeRoot() => ((SceneTree)Engine.GetMainLoop()).Root;

    /// <summary>SCORES is up, and the board sits inside the safe area (it is centred, so a notch is given up on both sides).</summary>
    private string? ScoresFit()
    {
        if (!_scoreboard() || GetTree().Root.FindChild("Scoreboard", true, false) is not Control board || !board.IsVisibleInTree())
        {
            return "no scoreboard";
        }

        Rect2 safe = TouchUi.SafeArea(GetTreeRoot());
        Rect2 at = board.GetGlobalRect();
        GD.Print($"TOUCH DEMO: scoreboard {at.Size.X:0}×{at.Size.Y:0} at {at.Position.X:0},{at.Position.Y:0}");
        if (at.Size.X < 8f || at.Size.Y < 8f)
        {
            return "the scoreboard has no size";
        }

        return at.Position.X >= safe.Position.X - 1f && at.Position.Y >= safe.Position.Y - 1f && at.End.X <= safe.End.X + 1f && at.End.Y <= safe.End.Y + 1f
            ? null
            : $"the scoreboard sits outside the screen ({at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0})";
    }

    public void OnSimEvent(in SimEvent e)
    {
        if (e.Type == SimEventType.ShotFired && e.PlayerId == _player.State.Id)
        {
            _shots++;
            if (_player.State.Vehicle >= 0)
            {
                _wheelShots++;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_at >= _steps.Count)
        {
            return;
        }

        _clock += (float)delta;
        PlayerState you = _player.State;
        _airborne |= !you.Grounded;
        if (_sim.Vehicles.Of(you) is { } ride)
        {
            _handbrakeSeen |= ride.Handbrake;
            _speedSeen = Math.Max(_speedSeen, MathF.Abs(ride.Speed));
        }

        if (_at < 0 || !_begun)
        {
            if (_at < 0)
            {
                _at = 0;
            }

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

        Shot(step.Name);
        step.End?.Invoke();
        string? problem = step.Check?.Invoke();
        if (problem is null)
        {
            _passed.Add(step.Name);
            GD.Print($"TOUCH DEMO {step.Name}: ok");
        }
        else
        {
            _failed.Add($"{step.Name} ({problem})");
            GD.Print($"TOUCH DEMO {step.Name}: FAILED, {problem}");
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

    /// <summary><c>--touch-shots=DIR</c> (drawn runs): the screen as each step ends, with the fingers still down (<see cref="StepShots"/>).</summary>
    private void Shot(string step) => StepShots.Take(this, "--touch-shots", _at, step);

    private void Finish()
    {
        foreach (int finger in _down.Keys.ToArray())
        {
            Lift(finger);
        }

        bool ok = _failed.Count == 0;
        GD.Print(ok
            ? $"SMOKE PASS touch demo: {_passed.Count} steps by touch ({string.Join(", ", _passed)})"
            : $"SMOKE FAIL touch demo: {string.Join("; ", _failed)}");
        GetTree().Paused = false;
        GetTree().QuitCleanly(ok ? 0 : 1);
    }

    // ---- The script

    private void Script()
    {
        bool minimal = Layout.Id != "classic";
        Briefing();
        Looking();
        Walking();
        if (minimal)
        {
            Essentials();
            JumpAndSwipe();
        }
        else
        {
            JumpAndCrouch();
        }

        AimAndFire();
        if (minimal)
        {
            ReloadWhenLow();
        }
        else
        {
            _steps.Add(new Step
            {
                Name = "tap RELOAD",
                Seconds = 0.6f,
                Begin = () => TapButton("reload"),
                Until = () => _player.State.Marker.Refill.Active,
                Check = () => _player.State.Marker.Refill.Active ? null : "no refill started",
            });
        }

        GetIn();
        if (Layout.StickDrives)
        {
            DriveOnTheStick();
        }
        else
        {
            DriveOnThePedals();
        }

        _steps.Add(new Step
        {
            Name = "tap GET OUT",
            Seconds = 1.5f,
            Begin = () => TapButton("use"),
            Until = () => _player.State.Vehicle < 0,
            Check = () => _player.State.Vehicle < 0 ? null : "still in the buggy",
        });
        if (minimal)
        {
            Fading();
            More();
        }
        else
        {
            _steps.Add(new Step
            {
                Name = "hold SCORES",
                Seconds = 0.4f,
                Begin = () => PutOn(1, "scores"),
                End = () => Lift(1),
                Check = ScoresFit,
            });
            _steps.Add(new Step { Name = "scores go", Seconds = 0.3f, Check = () => !_scoreboard() ? null : "the scoreboard stayed up" });
            ViewButton();
            ModeButton();
        }

        PauseAndBack();
        AimHelp();
        TapToFire();
        AutoFire();
    }

    /// <summary>The briefing card's Start, tapped (a tap is a click on the cards); then onto open track by the buggy.</summary>
    private void Briefing()
    {
        // (Left before the round has begun, there's nothing to pause: the briefing waits as it is.)
        _steps.Add(new Step
        {
            Name = "the app is left on the briefing: it waits as it is",
            Seconds = 0.2f,
            Begin = () => GetTreeRoot().PropagateNotification((int)NotificationApplicationPaused),
            Check = () => !_pause.Open && !GetTree().Paused && FindButton(_cards, "Start") is not null ? null : "the pause menu came up over the briefing",
        });
        _steps.Add(new Step
        {
            Name = "tap Start on the briefing",
            Seconds = 1.5f,
            Begin = () =>
            {
                if (FindButton(_cards, "Start") is { } start)
                {
                    Tap(9, start.GetGlobalRect().GetCenter());
                }
                else
                {
                    GD.Print("TOUCH DEMO: no Start on the briefing card");
                }
            },
            Until = () => _sim.IsLive && _touch.InControl,
            Check = () => !_sim.IsLive ? "the round didn't start" : !_touch.InControl ? "the touch controls didn't take over" : null,
        });
        _steps.Add(new Step
        {
            Name = "stand on the track",
            Seconds = 0.4f,
            Begin = StandOnTheTrack,
            Check = () => _sim.Vehicles.Count == 0 ? "no vehicle on this level (use --level=thornwick_woods)" : null,
        });
        _steps.Add(new Step
        {
            Name = "buttons clear of each other and the notch",
            Check = () => _touch.Misplaced() is { Length: > 0 } wrong ? wrong : null,
        });
    }

    /// <summary>A finger dragged 2 cm right turns you right by the look speed; dragged back, back again.</summary>
    private void Looking()
    {
        float cm = 2f;
        _steps.Add(new Step
        {
            Name = "drag to look",
            Seconds = 0.5f,
            Begin = () =>
            {
                _yawBefore = _player.Yaw;
                Put(1, _touch.LookPoint);
            },
            During = share => DragTo(1, _touch.LookPoint + new Vector2(cm * 10f * Mm * share, 0f)),
            End = () => Lift(1),
            Check = () =>
            {
                float turned = Mathf.RadToDeg(Mathf.AngleDifference(_player.Yaw, _yawBefore));
                float expected = cm * Settings.TouchLookDegPerCm;
                GD.Print($"TOUCH DEMO: a {cm:0} cm drag turned {turned:0.0}° ({expected:0}° asked)");
                return turned > expected * 0.6f && turned < expected * 1.4f ? null : $"turned {turned:0}° for {expected:0}°";
            },
        });
        _steps.Add(new Step
        {
            Name = "drag back",
            Seconds = 0.5f,
            Begin = () => Put(1, _touch.LookPoint),
            During = share => DragTo(1, _touch.LookPoint - new Vector2(cm * 10f * Mm * share, 0f)),
            End = () => Lift(1),
            Check = () => Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(_player.Yaw, _yawBefore))) < 15f ? null : "didn't turn back",
        });
    }

    /// <summary>The stick: pushed up, you walk forward; pushed out past its ring, you sprint.</summary>
    private void Walking()
    {
        _steps.Add(new Step
        {
            Name = "walk on the stick",
            Seconds = 1.2f,
            Begin = () =>
            {
                _from = _player.State.Position;
                Put(0, _touch.StickPoint);
            },
            During = share => DragTo(0, _touch.StickPoint + new Vector2(0f, -_touch.StickReach * Math.Min(1f, share * 6f) * 0.95f)),
            End = () =>
            {
                _walkSpeed = _player.State.HorizontalSpeed;
                GD.Print($"TOUCH DEMO: walking at {_walkSpeed:0.0} m/s on the stick");
            },
            Check = () => !_touch.StickDrawn ? "the stick isn't drawn under the thumb"
                : Flat(_player.State.Position - _from) > 1f && _walkSpeed > 1.5f && !_player.State.Sprinting ? null
                : $"went {Flat(_player.State.Position - _from):0.0} m at {_walkSpeed:0.0} m/s{(_player.State.Sprinting ? ", sprinting" : "")}",
        });
        _steps.Add(new Step
        {
            Name = "sprint past the ring",
            Seconds = 1.2f,
            During = share => DragTo(0, _touch.StickPoint + new Vector2(0f, -_touch.StickReach * 1.7f)),
            End = () =>
            {
                _speedSeen = _player.State.HorizontalSpeed;
                GD.Print($"TOUCH DEMO: sprinting at {_speedSeen:0.0} m/s past the ring");
            },
            Check = () => _player.State.Sprinting && _speedSeen > _walkSpeed + 0.3f ? null : $"sprinting {_player.State.Sprinting}, {_speedSeen:0.0} m/s",
        });
        _steps.Add(new Step { Name = "let go of the stick", Seconds = 0.6f, Begin = () => Lift(0), Check = () => _player.State.HorizontalSpeed < 1f ? null : "still moving" });
    }

    /// <summary>
    /// Minimal: with nothing to use and a full loader, FIRE, AIM and JUMP are all that's up by the right thumb, pause and
    /// MORE in the corner, and no stick until a thumb lands.
    /// </summary>
    private void Essentials()
    {
        _steps.Add(new Step
        {
            Name = "only the essentials are up",
            Seconds = 0.2f,
            Check = () =>
            {
                string[] up = { "fire", "aim", "jump", "pause", "more" }, away = { "reload", "use", "crouch", "scores", "chat" };
                string? missing = up.FirstOrDefault(id => _touch.Button(id) is null), extra = away.FirstOrDefault(id => _touch.Button(id) is not null);
                GD.Print($"TOUCH DEMO: {_touch.ButtonsUp} buttons up, the stick {(_touch.StickDrawn ? "drawn" : "away until a thumb lands")}");
                return missing is not null ? $"{missing} isn't up" : extra is not null ? $"{extra} is up" : _touch.ButtonsUp != up.Length ? $"{_touch.ButtonsUp} buttons up"
                    : _touch.StickDrawn ? "the stick is drawn with no thumb on it" : null;
            },
        });
    }

    /// <summary>
    /// Minimal: a tap on JUMP jumps (as the finger lifts); a finger drawn down from it crouches, and a tap then stands you
    /// up without a jump; drawn down while you sprint, you slide and end crouched.
    /// </summary>
    private void JumpAndSwipe()
    {
        float swipe = (Layout.CrouchSwipe_mm + 2.5f) * Settings.TouchButtonScale;
        _steps.Add(new Step
        {
            Name = "tap JUMP",
            Seconds = 0.8f,
            Begin = () =>
            {
                _airborne = false;
                TapButton("jump");
            },
            Check = () => _airborne ? null : "never left the ground",
        });
        _steps.Add(new Step
        {
            Name = "swipe down from JUMP to crouch",
            Seconds = 0.6f,
            Begin = () =>
            {
                _airborne = false;
                _jumpAt = _touch.Button("jump")?.At ?? Vector2.Zero;
                PutOn(1, "jump");
            },
            During = share => DragTo(1, _jumpAt + new Vector2(0f, swipe * Mm * Math.Min(1f, share * 3f))),
            End = () => Lift(1),
            Check = () => _player.State.Stance != Stance.Crouching ? $"stance {_player.State.Stance}" : _airborne ? "it jumped as well"
                : _touch.Button("jump") is { Label: "STAND" } ? null : "JUMP doesn't say STAND",
        });
        _steps.Add(new Step
        {
            Name = "tap STAND",
            Seconds = 0.6f,
            Begin = () =>
            {
                _airborne = false;
                TapButton("jump");
            },
            Check = () => _player.State.Stance != Stance.Standing ? $"stance {_player.State.Stance}" : _airborne ? "it jumped instead of standing" : null,
        });
        _steps.Add(new Step
        {
            Name = "sprint, then swipe down to slide",
            Seconds = 2.6f,
            Begin = () =>
            {
                _slid = false;
                Put(0, _touch.StickPoint);
                DragTo(0, _touch.StickPoint + new Vector2(0f, -_touch.StickReach * 1.7f));
            },
            During = share =>
            {
                _slid |= _player.State.Stance == Stance.Sliding;
                // Once it's sprinting, a second finger draws down from JUMP.
                if (share > 0.45f && !_down.ContainsKey(1) && !_swiped)
                {
                    _swiped = true;
                    _jumpAt = _touch.Button("jump")?.At ?? Vector2.Zero;
                    PutOn(1, "jump");
                }
                else if (_down.ContainsKey(1))
                {
                    DragTo(1, _jumpAt + new Vector2(0f, swipe * Mm * Math.Clamp((share - 0.45f) * 12f, 0f, 1f)));
                    if (share > 0.6f)
                    {
                        Lift(1);
                    }
                }
            },
            End = () => Lift(0),
            Check = () => !_slid ? "never slid" : _player.State.Stance != Stance.Crouching ? $"ended {_player.State.Stance}, not crouched" : null,
        });
        _steps.Add(new Step
        {
            Name = "tap STAND after the slide",
            Seconds = 0.6f,
            Begin = () => TapButton("jump"),
            Check = () => _player.State.Stance == Stance.Standing ? null : $"stance {_player.State.Stance}",
        });
    }

    /// <summary>Classic: JUMP jumps at the touch, and CROUCH is a tap down, a tap up.</summary>
    private void JumpAndCrouch()
    {
        _steps.Add(new Step
        {
            Name = "tap JUMP",
            Seconds = 0.8f,
            Begin = () =>
            {
                _airborne = false;
                TapButton("jump");
            },
            Check = () => _airborne ? null : "never left the ground",
        });
        _steps.Add(new Step
        {
            Name = "tap CROUCH",
            Seconds = 0.5f,
            Begin = () => TapButton("crouch"),
            Check = () => _player.State.Stance == Stance.Crouching ? null : $"stance {_player.State.Stance}",
        });
        _steps.Add(new Step
        {
            Name = "tap CROUCH again",
            Seconds = 0.5f,
            Begin = () => TapButton("crouch"),
            Check = () => _player.State.Stance == Stance.Standing ? null : $"stance {_player.State.Stance}",
        });
    }

    private void AimAndFire()
    {
        _steps.Add(new Step
        {
            Name = "tap AIM",
            Seconds = 0.5f,
            Begin = () =>
            {
                _fovBefore = _player.Camera.Fov;
                TapButton("aim");
            },
            Check = () => _touch.Aiming && _player.Camera.Fov < _fovBefore * 0.93f ? null : $"view {_player.Camera.Fov:0.0}° from {_fovBefore:0.0}°",
        });
        _steps.Add(new Step
        {
            Name = "tap AIM off",
            Seconds = 0.5f,
            Begin = () => TapButton("aim"),
            Check = () => !_touch.Aiming && _player.Camera.Fov > _fovBefore * 0.98f ? null : $"view {_player.Camera.Fov:0.0}°",
        });
        _steps.Add(new Step
        {
            Name = "hold FIRE and drag",
            Seconds = 0.7f,
            Begin = () =>
            {
                _shots = 0;
                _yawBefore = _player.Yaw;
                _fireAt = _touch.Button("fire")?.At ?? Vector2.Zero;
                PutOn(1, "fire");
            },
            During = share => DragTo(1, _fireAt + new Vector2(4f * Mm * share, 0f)),
            End = () => Lift(1),
            Check = () => _shots < 1 ? "no shots" : Math.Abs(Mathf.AngleDifference(_player.Yaw, _yawBefore)) < 1e-3f ? "dragging on FIRE didn't look"
                : _touch.Solidity("fire") is not (null or >= 0.99f) ? "FIRE isn't solid while it's held" : null,
        });

        // A held FIRE keeps firing (Settings, on at first): the trigger pulled at the data's rate, so a second's hold is
        // most of that many balls (the first as the finger lands). Turned off, a hold is one pull: one ball.
        _steps.Add(new Step
        {
            Name = "hold FIRE: it keeps firing",
            Seconds = 1.0f,
            Begin = () =>
            {
                _shots = 0;
                PutOn(1, "fire");
            },
            End = () => Lift(1),
            Check = () =>
            {
                int most = Mathf.CeilToInt(_touch.Def.HoldFire.Pulls_hz) + 1;
                GD.Print($"TOUCH DEMO: a second's hold on FIRE sent {_shots} balls (the trigger's pulled {_touch.Def.HoldFire.Pulls_hz:0.#} times a second)");
                return !Settings.TouchHoldFire ? "holding FIRE doesn't keep firing from the start"
                    : _shots < _touch.Def.HoldFire.Pulls_hz * 0.7f ? $"only {_shots} balls from a second's hold"
                    : _shots > most ? $"{_shots} balls from a second's hold, more than the trigger's pulls" : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "with hold to fire off, a held FIRE is one ball",
            Seconds = 0.8f,
            Begin = () =>
            {
                Settings.TouchHoldFire = false;
                _shots = 0;
                PutOn(1, "fire");
            },
            End = () =>
            {
                Lift(1);
                Settings.TouchHoldFire = true;
            },
            Check = () => _shots == 1 ? null : $"{_shots} balls from one held touch",
        });
    }

    /// <summary>
    /// Minimal: RELOAD keeps away while the loader's well filled, when a tap on the ammo readout refills all the same; it
    /// comes up once the loader's low, and a tap on it refills.
    /// </summary>
    private void ReloadWhenLow()
    {
        _steps.Add(new Step
        {
            Name = "tap the ammo readout to refill",
            Seconds = 0.8f,
            Begin = () =>
            {
                LoaderAt(0.6f);
                _reloadUp = _touch.Button("reload") is not null;
                if (_ammo() is { } rect)
                {
                    Tap(8, rect.GetCenter());
                }
                else
                {
                    GD.Print("TOUCH DEMO: no ammo readout to tap");
                }
            },
            Until = () => _player.State.Marker.Refill.Active,
            Check = () => _reloadUp ? "RELOAD is up with the loader well filled" : _player.State.Marker.Refill.Active ? null : "no refill started",
        });
        _steps.Add(new Step
        {
            Name = "RELOAD comes up when the loader's low",
            Seconds = 0.5f,
            Begin = () =>
            {
                // A tap of FIRE stops the refill (a ball goes); then the loader's run down.
                TapButton("fire");
                GetTree().CreateTimer(0.25, processAlways: true).Timeout += () => LoaderAt(0.1f);
            },
            Check = () => _player.State.Marker.Refill.Active ? "the refill went on"
                : _touch.Button("reload") is null ? "no RELOAD with the loader low"
                : _touch.Solidity("reload") is < 0.99f ? "RELOAD came up already faded" : null,
        });
        _steps.Add(new Step
        {
            Name = "tap RELOAD",
            Seconds = 0.6f,
            Begin = () => TapButton("reload"),
            Until = () => _player.State.Marker.Refill.Active,
            Check = () => _player.State.Marker.Refill.Active ? null : "no refill started",
        });
    }

    /// <summary>The buggy: USE says GET IN at its door, and in you go.</summary>
    private void GetIn()
    {
        _steps.Add(new Step
        {
            Name = "USE says GET IN",
            Seconds = 0.5f,
            Begin = StandAtTheDoor,
            Check = () => _touch.Button("use") is { Label: "GET IN" } ? null : $"USE is {(_touch.Button("use") is { } b ? b.Label : "not up")}",
        });
        _steps.Add(new Step
        {
            Name = "tap GET IN",
            Seconds = 1.5f,
            Begin = () => TapButton("use"),
            Until = () => Driving,
            Check = () => Driving ? null : $"not at the wheel (vehicle {_player.State.Vehicle})",
        });
        _steps.Add(new Step
        {
            Name = "the wheel's buttons clear too",
            Check = () => _touch.Misplaced() is { Length: > 0 } wrong ? wrong : null,
        });
    }

    /// <summary>
    /// Minimal: the stick is the pedals and the wheel, which leaves the other thumb to look round and fire: forward and to
    /// one side drives and turns, FIRE fires as it drives on, HANDBRAKE goes on, and the stick drawn back stops it.
    /// </summary>
    private void DriveOnTheStick()
    {
        _steps.Add(new Step
        {
            Name = "drive on the stick",
            Seconds = 2.5f,
            Begin = () =>
            {
                _yawBefore = Ride?.Yaw ?? 0f;
                _speedSeen = 0f;
                Put(0, _touch.StickPoint);
            },
            During = share => DragTo(0, _touch.StickPoint + new Vector2(_touch.StickReach * 0.6f * Math.Min(1f, share * 4f), -_touch.StickReach * 0.9f * Math.Min(1f, share * 6f))),
            Check = () =>
            {
                float turned = Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Ride?.Yaw ?? 0f, _yawBefore)));
                GD.Print($"TOUCH DEMO: driven up to {_speedSeen * 3.6f:0} km/h on the stick, turned {turned:0}°");
                return _touch.Button("throttle") is not null ? "GAS is up though the stick drives" : _speedSeen > 3f && turned > 8f ? null : $"{_speedSeen:0.0} m/s, turned {turned:0}°";
            },
        });
        _steps.Add(new Step
        {
            Name = "FIRE from the wheel, driving on",
            Seconds = 0.9f,
            Begin = () =>
            {
                _wheelShots = 0;
                _speedSeen = 0f;
                PutOn(1, "fire");
            },
            End = () => Lift(1),
            Check = () => _wheelShots < 1 ? "no shots from the wheel" : MathF.Abs(Ride?.Speed ?? 0f) > 2f ? null : "it stopped while firing",
        });
        _steps.Add(new Step
        {
            Name = "HANDBRAKE",
            Seconds = 0.5f,
            Begin = () =>
            {
                _handbrakeSeen = false;
                PutOn(1, "handbrake");
            },
            End = () => Lift(1),
            Check = () => _handbrakeSeen ? null : "the handbrake never went on",
        });
        _steps.Add(new Step
        {
            Name = "stick back to stop",
            Seconds = 6f,
            During = share => DragTo(0, _touch.StickPoint + new Vector2(0f, _touch.StickReach * 0.95f)),
            Until = () => Ride is { } ride && MathF.Abs(ride.Speed) <= ride.Params.ExitBelow * 0.5f,
            End = () => Lift(0),
            Check = () => Ride is { } ride && MathF.Abs(ride.Speed) <= ride.Params.ExitBelow ? null : $"still at {Ride?.Speed:0.0} m/s",
        });
    }

    /// <summary>Classic: the stick steers, and GAS, BRAKE, HANDBRAKE and FIRE are buttons.</summary>
    private void DriveOnThePedals()
    {
        _steps.Add(new Step
        {
            Name = "GAS and steer",
            Seconds = 2.5f,
            Begin = () =>
            {
                _yawBefore = Ride?.Yaw ?? 0f;
                _speedSeen = 0f;
                PutOn(1, "throttle");
                Put(0, _touch.StickPoint);
            },
            During = share => DragTo(0, _touch.StickPoint + new Vector2(_touch.StickReach * 0.7f * Math.Min(1f, share * 4f), 0f)),
            Check = () =>
            {
                float turned = Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Ride?.Yaw ?? 0f, _yawBefore)));
                GD.Print($"TOUCH DEMO: driven up to {_speedSeen * 3.6f:0} km/h, turned {turned:0}°");
                return _speedSeen > 3f && turned > 8f ? null : $"{_speedSeen:0.0} m/s, turned {turned:0}°";
            },
        });
        _steps.Add(new Step
        {
            Name = "HANDBRAKE",
            Seconds = 0.5f,
            Begin = () =>
            {
                _handbrakeSeen = false;
                PutOn(2, "handbrake");
            },
            End = () => Lift(2),
            Check = () => _handbrakeSeen ? null : "the handbrake never went on",
        });
        _steps.Add(new Step
        {
            Name = "FIRE from the wheel",
            Seconds = 0.6f,
            Begin = () =>
            {
                _wheelShots = 0;
                PutOn(2, "fire");
            },
            End = () => Lift(2),
            Check = () => _wheelShots > 0 ? null : "no shots from the wheel",
        });
        _steps.Add(new Step
        {
            Name = "BRAKE",
            Seconds = 6f,
            Begin = () =>
            {
                Lift(0);
                Lift(1);
                PutOn(1, "brake");
            },
            Until = () => Ride is { } ride && MathF.Abs(ride.Speed) <= ride.Params.ExitBelow * 0.5f,
            End = () => Lift(1),
            Check = () => Ride is { } ride && MathF.Abs(ride.Speed) <= ride.Params.ExitBelow ? null : $"still at {Ride?.Speed:0.0} m/s",
        });
    }

    /// <summary>Minimal: buttons left alone fade to the layout's share of their opacity, and a touch brings one back.</summary>
    private void Fading()
    {
        _steps.Add(new Step
        {
            Name = "buttons left alone have faded",
            Seconds = Layout.Fade.After_s + Layout.Fade.Over_s + 0.3f,
            Check = () =>
            {
                float aim = _touch.Solidity("aim") ?? -1f, to = Layout.Fade.To;
                GD.Print($"TOUCH DEMO: AIM, left alone, is drawn at {aim * 100f:0}% of its opacity (the layout fades to {to * 100f:0}%)");
                return Math.Abs(aim - to) < 0.02f ? null : $"AIM at {aim:0.00}, not {to:0.00}";
            },
        });
        _steps.Add(new Step
        {
            Name = "a touch brings a button back",
            Seconds = 0.3f,
            Begin = () => TapButton("aim"),
            End = () => TapButton("aim"),
            Check = () => _touch.Solidity("aim") is >= 0.99f ? null : $"AIM at {_touch.Solidity("aim"):0.00} after a tap",
        });
    }

    /// <summary>
    /// Minimal: MORE opens the scores (held), crouch, reload and (with others) the chat, clear of everything else; it
    /// shuts at a second tap, and by itself once it's left alone.
    /// </summary>
    private void More()
    {
        _steps.Add(new Step
        {
            Name = "tap MORE",
            Seconds = 0.4f,
            Begin = () => TapButton("more"),
            Check = () => !_touch.MoreOpen ? "MORE didn't open"
                : new[] { "scores", "view", "swap", "mode", "crouch", "reload" }.FirstOrDefault(id => _touch.Button(id) is null) is { } missing ? $"{missing} isn't up"
                : _touch.Misplaced() is { Length: > 0 } wrong ? wrong : null,
        });
        _steps.Add(new Step
        {
            Name = "hold SCORES",
            Seconds = 0.4f,
            Begin = () => PutOn(1, "scores"),
            End = () => Lift(1),
            Check = ScoresFit,
        });
        _steps.Add(new Step { Name = "scores go", Seconds = 0.3f, Check = () => !_scoreboard() ? null : "the scoreboard stayed up" });
        _steps.Add(new Step
        {
            Name = "tap CROUCH in MORE",
            Seconds = 0.5f,
            Begin = () => TapButton("crouch"),
            Check = () => _player.State.Stance == Stance.Crouching ? null : $"stance {_player.State.Stance}",
        });
        _steps.Add(new Step
        {
            Name = "tap CROUCH again",
            Seconds = 0.5f,
            Begin = () => TapButton("crouch"),
            Check = () => _player.State.Stance == Stance.Standing ? null : $"stance {_player.State.Stance}",
        });
        _steps.Add(new Step
        {
            Name = "tap SWAP: the marker changes shoulders",
            Seconds = 0.9f,
            Begin = () => TapButton("swap"),
            Check = () => _player.State.Shoulder < -0.5f ? null : $"the marker's still on the right ({_player.State.Shoulder:0.0})",
        });
        _steps.Add(new Step
        {
            Name = "tap SWAP again",
            Seconds = 0.9f,
            Begin = () => TapButton("swap"),
            Check = () => _player.State.Shoulder > 0.5f ? null : $"the marker's still on the left ({_player.State.Shoulder:0.0})",
        });
        ViewButton();
        ModeButton();
        _steps.Add(new Step
        {
            Name = "tap MORE to shut it",
            Seconds = 0.3f,
            Begin = () => TapButton("more"),
            Check = () => _touch.MoreOpen || _touch.Button("scores") is not null ? "MORE stayed open" : null,
        });
        _steps.Add(new Step
        {
            Name = "MORE shuts itself, left alone",
            Seconds = Layout.MoreClose_s + 0.6f,
            Begin = () => TapButton("more"),
            Check = () => _touch.MoreOpen ? "MORE is still open" : null,
        });
    }

    /// <summary>
    /// MODE (behind MORE in Minimal, a small button in Classic): a tap puts the marker in ramping mode and the button says
    /// so; a held FIRE's pulls are then fast enough for the marker to ramp, more balls than pulls; another tap is semi again.
    /// </summary>
    private void ModeButton()
    {
        Pb.Sim.Gear.Marker marker = _player.State.Marker;
        bool ramped = false;
        _steps.Add(new Step
        {
            Name = "tap MODE: ramping",
            Seconds = 0.4f,
            Begin = () =>
            {
                LoaderAt(0.9f);
                TapButton("mode");
            },
            Check = () => marker.Fire.Mode != Pb.Sim.Gear.FireMode.Ramping ? "still in semi"
                : _touch.Button("mode") is not { Label: "RAMP" } ? "the button doesn't say RAMP" : null,
        });
        _steps.Add(new Step
        {
            Name = "hold FIRE in ramping mode: more balls than pulls",
            Seconds = 1.6f,
            Begin = () =>
            {
                _shots = 0;
                ramped = false;
                PutOn(1, "fire");
            },
            During = _ => ramped |= marker.Fire.IsRamping,
            End = () => Lift(1),
            Check = () =>
            {
                float pulls = _touch.Def.HoldFire.Pulls_hz * 1.6f;
                GD.Print($"TOUCH DEMO: in ramping mode a 1.6 s hold on FIRE sent {_shots} balls for about {pulls:0} pulls of the trigger");
                return !ramped ? "the marker never ramped" : _shots <= pulls + 1f ? $"only {_shots} balls for {pulls:0} pulls" : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "tap MODE again: semi",
            Seconds = 0.4f,
            Begin = () => TapButton("mode"),
            Check = () => marker.Fire.Mode != Pb.Sim.Gear.FireMode.Semi ? "still ramping"
                : _touch.Button("mode") is not { Label: "SEMI" } ? "the button doesn't say SEMI" : null,
        });
    }

    /// <summary>
    /// VIEW (behind MORE in Minimal, in the top row in Classic): a tap takes the camera out behind you, over your shoulder,
    /// with the first-person marker put away; another brings it back into your eyes.
    /// </summary>
    private void ViewButton()
    {
        bool before = false;
        // The camera where the view says: out behind you in third person, in your eyes in first.
        string? Camera() => Settings.ThirdPerson
            ? (_player.ThirdShare < 0.99f || _player.CameraDistance < 0.5f ? $"third person, but the camera is {_player.CameraDistance:0.00} m from your eyes" : null)
            : (_player.ThirdShare > 0f ? "first person, but the camera hasn't come back into your eyes" : null);
        _steps.Add(new Step
        {
            Name = "tap VIEW: the other view",
            Seconds = 0.9f,
            Begin = () =>
            {
                before = Settings.ThirdPerson;
                TapButton("view");
            },
            Check = () => Settings.ThirdPerson == before ? "the view didn't change" : Camera(),
        });
        _steps.Add(new Step
        {
            Name = "tap VIEW again: back as it was",
            Seconds = 0.9f,
            Begin = () => TapButton("view"),
            Check = () => Settings.ThirdPerson != before ? "the view didn't change back" : Camera(),
        });
    }

    /// <summary>Pause by its button, the phone's back button, Resume, and left-handed.</summary>
    private void PauseAndBack()
    {
        _steps.Add(new Step
        {
            Name = "tap pause",
            Seconds = 0.4f,
            Begin = () => TapButton("pause"),
            Check = () => !IdleDrawing.Idle ? "a paused round is still drawn every frame"
                : _pause.Open && _touch.Suspended && Input.EmulateMouseFromTouch ? null : $"pause open {_pause.Open}, taps as clicks {Input.EmulateMouseFromTouch}",
        });
        _steps.Add(new Step
        {
            Name = "back button closes it",
            Seconds = 0.4f,
            Begin = Back,
            Check = () => !_pause.Open && !GetTree().Paused ? null : "the pause menu stayed",
        });
        _steps.Add(new Step
        {
            Name = "back button opens it",
            Seconds = 0.4f,
            Begin = Back,
            Check = () => _pause.Open ? null : "no pause menu",
        });
        _steps.Add(new Step
        {
            Name = "tap Resume",
            Seconds = 0.5f,
            Begin = () =>
            {
                if (FindButton(_pause, "Resume") is { } resume)
                {
                    Tap(9, resume.GetGlobalRect().GetCenter());
                }
            },
            Check = () => !_pause.Open && _touch.InControl ? null : "still paused",
        });
        // A call comes in (the app's sent to the background): your round is paused, and waits at the pause menu.
        _steps.Add(new Step
        {
            Name = "the app is left: the round is paused",
            Seconds = 0.4f,
            Begin = () => GetTreeRoot().PropagateNotification((int)NotificationApplicationPaused),
            Check = () => _pause.Open && GetTree().Paused && _touch.Suspended ? null : $"pause menu up {_pause.Open}, the round stopped {GetTree().Paused}",
        });
        // Paused, the round is a picture: on a phone it isn't drawn again while it stands (drawn runs count the frames).
        int drawn = 0;
        bool onScreen = DisplayServer.GetName() != "headless";
        _steps.Add(new Step
        {
            Name = "a paused round isn't drawn again",
            Seconds = 1.2f,
            During = share =>
            {
                if (share < 0.15f)
                {
                    drawn = Engine.GetFramesDrawn(); // (counted from once the menu's up and has been drawn)
                }
            },
            Check = () =>
            {
                int frames = Engine.GetFramesDrawn() - drawn;
                if (onScreen)
                {
                    GD.Print($"TOUCH DEMO: the round stood paused for a second and was drawn {frames} times");
                }

                return !IdleDrawing.Idle ? "a paused round is still drawn every frame"
                    : onScreen && !_pause.Frozen ? "the paused round isn't kept as a picture"
                    : onScreen && frames > 6 ? $"drawn {frames} times in a second with nothing changing" : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "back in it, tap Resume",
            Seconds = 0.5f,
            Begin = () =>
            {
                if (FindButton(_pause, "Resume") is { } resume)
                {
                    Tap(9, resume.GetGlobalRect().GetCenter());
                }
            },
            Check = () => IdleDrawing.Idle || _pause.Frozen ? "back in the round, and it isn't drawn every frame"
                : !_pause.Open && !GetTree().Paused && _touch.InControl ? null : "still paused",
        });
        _steps.Add(new Step
        {
            Name = "left-handed swaps the sides",
            Seconds = 0.1f,
            Begin = () => Settings.TouchLeftHanded = true,
            End = () =>
            {
                _leftFire = _touch.Button("fire")?.At.X ?? -1f;
                _leftStick = _touch.StickPoint.X;
                Settings.TouchLeftHanded = false;
            },
            Check = () => _leftFire >= 0f && _leftFire < TouchUi.Screen.X * 0.5f && _leftStick > TouchUi.Screen.X * 0.5f ? null
                : $"FIRE at {_leftFire:0}, the stick at {_leftStick:0} of {TouchUi.Screen.X:0}",
        });
    }

    /// <summary>
    /// Aim help (Settings, on at first): the same small drag turns you less with the crosshair on an opponent than with
    /// it off them, by the data's share; and turned off, as much on them as off.
    /// </summary>
    private void AimHelp()
    {
        const float Drag_mm = 0.5f;
        Vector2 from = default;
        float before = 0f;
        // How far the drag turned you, as a share of what it turns with nothing slowing it.
        float Share()
        {
            float full = Drag_mm / 10f * Settings.TouchLookDegPerCm * (_touch.Aiming ? _touch.Def.Aim.LookScale : 1f);
            return Mathf.RadToDeg(Math.Abs(Mathf.AngleDifference(before, _player.Yaw))) / full;
        }

        void Start()
        {
            before = _player.Yaw;
            from = _touch.LookPoint;
            Put(1, from);
        }

        // The drag itself, over the middle of the step: begun once a tick has taken the aim to where you've been turned
        // (the help goes by the aim), and done a few frames before the step measures it (a drag is felt a frame after
        // it's made), whatever the frame rate.
        void Drag(float share) => DragTo(1, from + new Vector2(Drag_mm * Mm * Mathf.Clamp((share - 0.25f) / 0.4f, 0f, 1f), 0f));

        float scale = _touch.Def.AimHelp.LookScale;
        _steps.Add(new Step
        {
            Name = "on an opponent a drag turns you slower",
            Seconds = 0.6f,
            Begin = () =>
            {
                _faced = FaceAnOpponent();
                Start();
            },
            During = Drag,
            End = () => Lift(1),
            Check = () =>
            {
                float turned = Share();
                GD.Print($"TOUCH DEMO: with the crosshair on an opponent a drag turned {turned * 100f:0} % of what it does elsewhere (aim help: {scale * 100f:0} %)");
                return !_faced ? "no opponent to stand in front of" : !Settings.TouchAimHelp ? "aim help is off from the start"
                    : Math.Abs(turned - scale) > 0.12f ? $"the drag turned {turned * 100f:0} % as far, not {scale * 100f:0} %" : null;
            },
        });
        _steps.Add(new Step
        {
            Name = "off them it turns at its full speed",
            Seconds = 0.6f,
            Begin = () =>
            {
                _player.Turn(Mathf.DegToRad(70f), Mathf.DegToRad(25f));
                Start();
            },
            During = Drag,
            End = () => Lift(1),
            Check = () => Math.Abs(Share() - 1f) > 0.12f ? $"the drag turned {Share() * 100f:0} % as far as it should" : null,
        });
        _steps.Add(new Step
        {
            Name = "with aim help off, on them it's full speed too",
            Seconds = 0.6f,
            Begin = () =>
            {
                Settings.TouchAimHelp = false;
                _faced = FaceAnOpponent();
                Start();
            },
            During = Drag,
            End = () =>
            {
                Lift(1);
                Settings.TouchAimHelp = true;
            },
            Check = () => !_faced ? "no opponent to stand in front of" : Math.Abs(Share() - 1f) > 0.12f ? $"the drag turned {Share() * 100f:0} % as far as it should" : null,
        });
        // (Looking away again, so the taps that follow fire at nobody.)
        _steps.Add(new Step { Name = "look away", Seconds = 0.2f, Begin = () => _player.Turn(Mathf.DegToRad(70f), Mathf.DegToRad(25f)) });
    }

    /// <summary>Tap to fire (Settings, off at first): a quick tap on the looking side fires a ball only once it's on.</summary>
    private void TapToFire()
    {
        _steps.Add(new Step
        {
            Name = "a tap on the looking side fires nothing",
            Seconds = 0.4f,
            Begin = () =>
            {
                _shots = 0;
                Tap(1, _touch.LookPoint);
            },
            Check = () => Settings.TouchTapFire ? "tap to fire is on from the start" : _shots == 0 ? null : $"{_shots} shots from a tap with tap to fire off",
        });
        _steps.Add(new Step
        {
            Name = "with tap to fire on, a tap fires",
            Seconds = 0.4f,
            Begin = () =>
            {
                _shots = 0;
                Settings.TouchTapFire = true;
                Tap(1, _touch.LookPoint);
            },
            End = () => Settings.TouchTapFire = false,
            Check = () => _shots == 1 ? null : $"{_shots} shots from a tap",
        });
    }

    /// <summary>
    /// Auto-fire (Settings, off at first): facing an opponent in sight nothing fires by itself; once it's on, the trigger's
    /// pulled while the crosshair's on them.
    /// </summary>
    private void AutoFire()
    {
        _steps.Add(new Step
        {
            Name = "crosshair on an opponent: nothing fires by itself",
            Seconds = 0.6f,
            Begin = () =>
            {
                _faced = FaceAnOpponent();
                _shots = 0;
            },
            Check = () => !_faced ? "no opponent to stand in front of" : Settings.TouchAutoFire ? "auto-fire is on from the start" : _shots == 0 ? null : $"{_shots} shots with auto-fire off",
        });
        _steps.Add(new Step
        {
            Name = "with auto-fire on, it fires",
            Seconds = 0.8f,
            Begin = () =>
            {
                _shots = 0;
                Settings.TouchAutoFire = true;
            },
            End = () => Settings.TouchAutoFire = false,
            Check = () =>
            {
                // It stops by itself once they're out (a ball at seven metres usually does that at once).
                GD.Print($"TOUCH DEMO: auto-fire sent {_shots} ball{(_shots == 1 ? "" : "s")} with the crosshair on an opponent");
                return _shots >= 1 ? null : "no shots with the crosshair on an opponent";
            },
        });
        _steps.Add(new Step
        {
            Name = "looking away, it stops",
            Seconds = 0.6f,
            Begin = () =>
            {
                // In front of one still in (the last may be out), then round and up, off them.
                Settings.TouchAutoFire = false;
                FaceAnOpponent();
                Settings.TouchAutoFire = true;
                _player.Turn(Mathf.DegToRad(70f), Mathf.DegToRad(25f));
                // The balls already asked for are away within a tick or two; count from then.
                GetTree().CreateTimer(0.2, processAlways: true).Timeout += () => _shots = 0;
            },
            End = () => Settings.TouchAutoFire = false,
            Check = () => _shots == 0 ? null : $"{_shots} shots looking away",
        });
    }

    private bool _reloadUp, _slid, _swiped, _faced;
    private Vector2 _jumpAt;

    private TouchLayoutDef Layout => _touch.LayoutInUse;

    /// <summary>The loader at <paramref name="share"/> of full (the marker's own state put back with that count), to try RELOAD.</summary>
    private void LoaderAt(float share)
    {
        Pb.Sim.Gear.Marker marker = _player.State.Marker;
        Pb.Sim.Gear.MarkerState state = marker.Capture(_sim.Time);
        state.Loader = (int)(marker.Paint.Params.Capacity * share);
        marker.Restore(state, _sim.Time);
    }

    /// <summary>
    /// Stands you a few metres from an opponent still in, with a clear line to them, the crosshair on their chest; false
    /// if there's none to be found.
    /// </summary>
    private bool FaceAnOpponent()
    {
        PlayerState you = _player.State;
        float eye = _sim.Config.Movement.StandEyeHeight;
        foreach (PlayerState other in _sim.Players.Where(p => p.Alive && p.Team != you.Team).OrderBy(p => Flat(p.Position - you.Position)))
        {
            SVector3 chest = other.Position + new SVector3(0f, 1.15f, 0f);
            for (int k = 0; k < 12; k++)
            {
                float angle = other.Yaw + k * MathF.Tau / 12f;
                SVector3 at = other.Position + new SVector3(-MathF.Sin(angle), 0f, -MathF.Cos(angle)) * 7f;
                at.Y = (_sim.Level?.GroundAt(at.X, at.Z) ?? at.Y) + 0.02f;
                SVector3 from = at + new SVector3(0f, eye, 0f);
                if (MathF.Abs(at.Y - other.Position.Y) > 0.6f || _sim.Collision.SweepSphere(from, chest, 0.05f, out _) ||
                    _sim.Collision.SweepSphere(at + new SVector3(0f, 0.9f, 0f), at + new SVector3(0f, 1.0f, 0f), 0.35f, out _))
                {
                    continue;
                }

                SVector3 to = chest - from;
                _player.Teleport(at, MathF.Atan2(-to.X, -to.Z));
                _player.Turn(0f, MathF.Atan2(to.Y, Flat(to)) * (Settings.InvertY ? -1f : 1f));
                GD.Print($"TOUCH DEMO: facing {other.Name} from {Flat(to):0.0} m");
                return true;
            }
        }

        return false;
    }

    private float _leftFire, _leftStick;

    private GameSettings Settings => _touch.Settings;

    private float Mm => TouchUi.PxPerMm(GetTreeRoot());

    private VehicleState? Ride => _sim.Vehicles.Of(_player.State);

    private bool Driving => Ride is { } ride && ride.Driver == _player.State.Id;

    /// <summary>A few metres ahead of the buggy along its heading, facing that way: open track to walk on.</summary>
    private void StandOnTheTrack()
    {
        if (_sim.Vehicles.Count == 0)
        {
            return;
        }

        _vehicle = Nearest();
        VehicleState v = _sim.Vehicles[_vehicle];
        var ahead = new SVector3(-MathF.Sin(v.Yaw), 0f, -MathF.Cos(v.Yaw));
        SVector3 at = v.Position + ahead * 7f;
        at.Y = (_sim.Level?.GroundAt(at.X, at.Z) ?? at.Y) + 0.02f;
        _player.Teleport(at, v.Yaw);
    }

    /// <summary>At the buggy's driver's door, facing it.</summary>
    private void StandAtTheDoor()
    {
        if (_vehicle < 0)
        {
            return;
        }

        VehicleState v = _sim.Vehicles[_vehicle];
        SVector3 door = VehicleSet.Door(v, v.Params.DriverSeat);
        _player.Teleport(door, MathF.Atan2(-(v.Position.X - door.X), -(v.Position.Z - door.Z)));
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

    private static float Flat(SVector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);

    // ---- Fingers: touches as a phone sends them, in the window's pixels (the interface's, through its stretch)

    private void TapButton(string id)
    {
        if (_touch.Button(id) is { } button)
        {
            Tap(8, button.At);
        }
        else
        {
            GD.Print($"TOUCH DEMO: no {id} button up to tap");
        }
    }

    private void PutOn(int finger, string id)
    {
        if (_touch.Button(id) is { } button)
        {
            Put(finger, button.At);
        }
        else
        {
            GD.Print($"TOUCH DEMO: no {id} button up to hold");
        }
    }

    private void Tap(int finger, Vector2 at)
    {
        Put(finger, at);
        // Lifted a frame later, as a quick tap is (a press and release in one frame would never be held for a tick).
        GetTree().CreateTimer(0.08, processAlways: true).Timeout += () => Lift(finger);
    }

    private void Put(int finger, Vector2 at)
    {
        _down[finger] = at;
        Input.ParseInputEvent(new InputEventScreenTouch { Index = finger, Position = ToWindow(at), Pressed = true });
    }

    private void DragTo(int finger, Vector2 at)
    {
        if (!_down.TryGetValue(finger, out Vector2 was) || was == at)
        {
            return;
        }

        _down[finger] = at;
        Transform2D t = GetTreeRoot().GetFinalTransform();
        Input.ParseInputEvent(new InputEventScreenDrag { Index = finger, Position = t * at, Relative = t.BasisXform(at - was), ScreenRelative = t.BasisXform(at - was) });
    }

    private void Lift(int finger)
    {
        if (_down.Remove(finger, out Vector2 at))
        {
            Input.ParseInputEvent(new InputEventScreenTouch { Index = finger, Position = ToWindow(at), Pressed = false });
        }
    }

    private Vector2 ToWindow(Vector2 at) => GetTreeRoot().GetFinalTransform() * at;

    /// <summary>The phone's back button: Godot's go-back request, as Android sends it.</summary>
    private void Back() => GetTreeRoot().PropagateNotification((int)NotificationWMGoBackRequest);

    private static Button? FindButton(Node under, string text) =>
        under.FindChildren("*", nameof(Godot.Button), owned: false).OfType<Button>().FirstOrDefault(b => b.Text == text && b.IsVisibleInTree());
}
