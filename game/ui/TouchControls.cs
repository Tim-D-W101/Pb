using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Game.Player;
using Pb.Sim;
using Pb.Sim.Collision;
using Pb.Sim.Gear;
using Pb.Sim.Players;

namespace Pb.Game.Ui;

/// <summary>
/// The touch screen's controls (Phase 6), on a layer of their own over the HUD: a move stick that appears where the left
/// thumb lands, looking by dragging anywhere on the right that isn't a button (or on FIRE as you hold it), and buttons by
/// the right thumb. Which buttons, where and how they behave is a layout (presentation.jsonc <c>touch.layouts</c>,
/// Settings, Controls; Phase 7):
/// <list type="bullet">
/// <item><b>Minimal</b>, a phone's first: FIRE, AIM and JUMP are all that's always up. The stick shows only under your
/// thumb; USE shows when there's something to use and RELOAD once the loader's low (a tap on the ammo readout refills any
/// time); a finger drawn down from JUMP crouches; pause and MORE (the scores, crouch, reload and the chat) sit in the top
/// corner; at the wheel the stick is the pedals too, so the right thumb looks and fires. Buttons fade while they're left
/// alone.</item>
/// <item><b>Classic</b>, Phase 6's: FIRE, AIM, JUMP, CROUCH, RELOAD and USE on foot; GAS, BRAKE, HANDBRAKE, FIRE and GET OUT
/// at the wheel; pause, the scoreboard and the chat along the top.</item>
/// </list>
/// Up from the start on a phone or tablet, and on a computer from the first touch of its screen; a mouse click, a key or
/// a game pad puts them away again. The player reads the stick and the buttons from here each tick, as the same commands a
/// keyboard makes, and the look turns it as the fingers move. Sizes and places are millimetres on the screen inside its
/// safe area.
/// </summary>
public partial class TouchControls : CanvasLayer
{
    /// <summary>Over the HUD's layers and the cards over the round, under the pause menu (10).</summary>
    public const int ControlsLayer = 9;

    private enum Role
    {
        None,
        Stick,
        Look,
        Button,

        /// <summary>On the ammo readout: it asked for a refill as it landed.</summary>
        Ammo,
    }

    /// <summary>One finger on the screen: what it's doing, where it went down (the stick's middle) and where it is.</summary>
    private sealed class Finger
    {
        public Role Role;
        public Spot? Button;
        public Vector2 Origin;
        public Vector2 At;

        /// <summary>When it went down (the controls' clock), and the furthest it's been from there.</summary>
        public double DownAt;
        public float Travelled;

        /// <summary>On JUMP: the swipe has done its job, so lifting does nothing more.</summary>
        public bool Swiped;

        /// <summary>On a button: how long it's been held, in the sim's time (s); the trigger's pulls are timed by it.</summary>
        public float Held;
    }

    /// <summary>A button where it's drawn this frame.</summary>
    private sealed class Spot
    {
        public Spot(TouchButtonDef def) => Def = def;

        public TouchButtonDef Def { get; }

        public Vector2 Centre;
        public float Radius;
        public bool Shown;
        public bool WasShown;
        public string Label = "";
        public int FontSize = 16;
        public string SizedFor = "";
        public float SizedAt;

        /// <summary>When it was last touched or came up (the controls' clock): it fades from then.</summary>
        public double Woke;
    }

    /// <summary>Where the HUD's gear readout goes while the controls are up, and whether the HUD's drawn small.</summary>
    public readonly record struct HudPlace(Vector2 Corner, bool Compact);

    private TouchDef _def = null!;
    private TouchLayoutDef? _layout;
    private GameSettings _settings = null!;
    private PlayerController _player = null!;
    private SimWorld _sim = null!;
    private Action _pause = null!;
    private Action? _chat;
    private Control _canvas = null!;
    private Font _font = null!;
    private Spot[] _foot = Array.Empty<Spot>();
    private Spot[] _drive = Array.Empty<Spot>();
    private Spot[] _top = Array.Empty<Spot>();
    private Spot[] _more = Array.Empty<Spot>();
    private readonly Dictionary<int, Finger> _fingers = new();
    private Rect2 _safe;
    private float _mm = 4f;
    private float _lowPaint;
    private bool _active;
    private bool _suspended;
    private bool _aimOn;
    private bool _crouchOn;
    private bool _driving;
    private bool _riding;
    private bool _sprintWas;
    private bool _moreOpen;
    private double _moreUntil;
    private double _clock;
    private float _autoClock;
    private InputButtons _tapped;

    /// <summary>
    /// Up: on a phone from the start, on a computer since its screen was last touched (not clicked, typed on or played
    /// with a pad since).
    /// </summary>
    public bool Active => _active;

    /// <summary>
    /// Asked every frame (the pause menu stops the level, not this): whether something else has the screen, the pause
    /// menu, a card over the round, the chat being typed, a bot playing your slot. Then the controls hide and let go of
    /// every finger, and taps work the menus.
    /// </summary>
    public Func<bool>? Suspend { get; set; }

    /// <summary>Asked every frame: whether you're out (watching the rest of the round), when only the top row is left.</summary>
    public Func<bool>? Out { get; set; }

    /// <summary>
    /// Where the HUD draws the ammo readout (interface pixels; null: nowhere now). In a layout that shows RELOAD only when
    /// the loader's low, a tap on it refills.
    /// </summary>
    public Func<Rect2?>? AmmoRect { get; set; }

    /// <summary>VIEW's button: goes between first and third person (Phase 7; null: no such button).</summary>
    public Action? View { get; set; }

    /// <summary>Something else has the screen (<see cref="Suspend"/>).</summary>
    public bool Suspended => _suspended;

    /// <summary>You're out: only the top row is up.</summary>
    public bool OnlyTop { get; private set; }

    /// <summary>Your settings, as the controls read them (size, opacity, side, look speed, layout).</summary>
    public GameSettings Settings => _settings;

    /// <summary>The layout in use (Settings, Controls).</summary>
    public TouchLayoutDef LayoutInUse => _layout ?? _def.LayoutOf(_settings.TouchLayout);

    /// <summary>The touch controls' data (presentation.jsonc's touch), for the demo.</summary>
    public TouchDef Def => _def;

    /// <summary>Playing by touch now: the player takes its moves, buttons and look from here.</summary>
    public bool InControl => _active && !_suspended && !OnlyTop;

    /// <summary>
    /// The stick (x right, y forward, at most 1 long); at the wheel x steers and y is the pedal: the stick's own where
    /// the layout's stick drives, else GAS less BRAKE.
    /// </summary>
    public Vector2 Move
    {
        get
        {
            Vector2 stick = Stick(out _);
            if (!_driving || LayoutInUse.StickDrives)
            {
                return stick;
            }

            float throttle = (HeldDown("throttle") ? 1f : 0f) - (HeldDown("brake") ? 1f : 0f);
            return new Vector2(stick.X, throttle);
        }
    }

    /// <summary>AIM is on (on foot): the view narrows and the look slows.</summary>
    public bool Aiming => InControl && _aimOn && !_driving;

    /// <summary>SCORES is held: the scoreboard's up.</summary>
    public bool ScoresHeld => _active && !_suspended && HeldDown("scores");

    /// <summary>MORE's buttons are up.</summary>
    public bool MoreOpen => _moreOpen;

    /// <summary>For the touch demo: where a button is up now and what it says (null: it isn't up).</summary>
    public (Vector2 At, string Label)? Button(string id)
    {
        Layout();
        foreach (Spot[] group in Groups())
        {
            foreach (Spot spot in group)
            {
                if (spot.Def.Id == id && spot.Shown)
                {
                    return (spot.Centre, spot.Label);
                }
            }
        }

        return null;
    }

    /// <summary>For the touch demo: how solid a button's drawn now, 0 to 1 of the setting's (null: it isn't up).</summary>
    public float? Solidity(string id)
    {
        Layout();
        foreach (Spot[] group in Groups())
        {
            foreach (Spot spot in group)
            {
                if (spot.Def.Id == id && spot.Shown)
                {
                    return Fade(spot);
                }
            }
        }

        return null;
    }

    /// <summary>For the touch demo: how many buttons are up now (the stick's not one).</summary>
    public int ButtonsUp
    {
        get
        {
            Layout();
            int count = 0;
            foreach (Spot[] group in Groups())
            {
                foreach (Spot spot in group)
                {
                    count += spot.Shown ? 1 : 0;
                }
            }

            return count;
        }
    }

    /// <summary>For the touch demo: whether the stick is drawn now (under a thumb, or its ring where it waits).</summary>
    public bool StickDrawn => !OnlyTop && (Has(Role.Stick) || LayoutInUse.StickRing);

    /// <summary>
    /// For the touch demo: the buttons up now (and the stick's ring) that reach outside the safe area or the screen, or
    /// overlap each other; empty when every one is clear.
    /// </summary>
    public string Misplaced()
    {
        Layout();
        var wrong = new List<string>();
        var shown = new List<Spot>();
        foreach (Spot[] group in Groups())
        {
            foreach (Spot spot in group)
            {
                if (!spot.Shown)
                {
                    continue;
                }

                if (!Inside(spot.Centre, spot.Radius))
                {
                    wrong.Add($"{spot.Def.Id} outside the safe area");
                }

                foreach (Spot other in shown)
                {
                    if (other.Centre.DistanceTo(spot.Centre) < other.Radius + spot.Radius)
                    {
                        wrong.Add($"{spot.Def.Id} over {other.Def.Id}");
                    }
                }

                shown.Add(spot);
            }
        }

        if (!OnlyTop && !Inside(StickRest(), StickRadius))
        {
            wrong.Add("the stick outside the safe area");
        }

        return string.Join(", ", wrong);
    }

    private bool Inside(Vector2 centre, float radius) =>
        centre.X - radius >= _safe.Position.X - 0.5f && centre.X + radius <= _safe.End.X + 0.5f &&
        centre.Y - radius >= _safe.Position.Y - 0.5f && centre.Y + radius <= _safe.End.Y + 0.5f;

    /// <summary>For the touch demo: where the stick waits, and how far its ring reaches (interface pixels).</summary>
    public Vector2 StickPoint => StickRest();

    public float StickReach => StickRadius;

    /// <summary>For the touch demo: a place on the look side clear of every button.</summary>
    public Vector2 LookPoint
    {
        get
        {
            Layout();
            Vector2[] tries = { new(0.6f, 0.3f), new(0.55f, 0.5f), new(0.7f, 0.22f), new(0.62f, 0.62f), new(0.5f, 0.2f) };
            foreach (Vector2 t in tries)
            {
                Vector2 p = _safe.Position + _safe.Size * new Vector2(_settings.TouchLeftHanded ? 1f - t.X : t.X, t.Y);
                if (!InStickZone(p) && Clear(p))
                {
                    return p;
                }
            }

            return _safe.Position + _safe.Size * new Vector2(_settings.TouchLeftHanded ? 0.4f : 0.6f, 0.3f);
        }
    }

    private bool Clear(Vector2 p)
    {
        foreach (Spot[] group in Groups())
        {
            foreach (Spot spot in group)
            {
                if (spot.Shown && spot.Centre.DistanceTo(p) < spot.Radius * 1.6f)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>The bottom of the top row (interface pixels).</summary>
    public float TopRowBottom { get; private set; }

    /// <summary>
    /// Where the HUD's gear readout goes while the controls are up, out of the buttons' way: drawn small, beside the top
    /// row's buttons and level with them; else (Classic) the whole panel under the top row.
    /// </summary>
    public HudPlace HudSpot
    {
        get
        {
            // From where the buttons were last laid out (every frame they're up), not laid out again for this.
            if (!LayoutInUse.CompactHud)
            {
                return new HudPlace(new Vector2(_safe.Position.X + 3f * _mm, TopRowBottom + 2f * _mm), false);
            }

            float right = _safe.Position.X, middle = _safe.Position.Y + 5.5f * _mm;
            foreach (Spot spot in _top)
            {
                if (spot.Shown)
                {
                    right = Math.Max(right, spot.Centre.X + spot.Radius);
                    middle = spot.Centre.Y;
                }
            }

            return new HudPlace(new Vector2(right + 1.5f * _mm, middle), true);
        }
    }

    /// <param name="lowPaint">Below this share of the loader it's low (hud.lowPaint): RELOAD comes up in a layout that waits for that.</param>
    /// <param name="pause">Pause's button: opens the pause menu.</param>
    /// <param name="chat">Playing with others, the chat's button: starts typing (null: no chat, no button).</param>
    public void Build(TouchDef def, GameSettings settings, PlayerController player, SimWorld sim, float lowPaint, Action pause, Action? chat)
    {
        Layer = ControlsLayer;
        // Paused, it still notices it's been suspended, so taps work the pause menu.
        ProcessMode = ProcessModeEnum.Always;
        _def = def;
        _settings = settings;
        _player = player;
        _sim = sim;
        _lowPaint = lowPaint;
        _pause = pause;
        _chat = chat;
        _font = ThemeDB.FallbackFont;
        UseLayout(def.LayoutOf(settings.TouchLayout));
        _canvas = new Control { Name = "Canvas", MouseFilter = Control.MouseFilterEnum.Ignore };
        _canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _canvas.Draw += DrawControls;
        AddChild(_canvas);
        _active = TouchUi.Phone;
        Visible = false;
    }

    /// <summary>The layout's buttons, in place of the last one's; every finger let go.</summary>
    private void UseLayout(TouchLayoutDef layout)
    {
        _layout = layout;
        _foot = Spots(layout.Buttons);
        _drive = Spots(layout.Driving);
        _top = Spots(layout.Top);
        _more = Spots(layout.More);
        _moreOpen = false;
        ReleaseAll();
    }

    private Spot[] Spots(TouchButtonDef[] defs)
    {
        var spots = new Spot[defs.Length];
        for (int i = 0; i < defs.Length; i++)
        {
            spots[i] = new Spot(defs[i]) { Label = defs[i].Label, Woke = _clock };
        }

        return spots;
    }

    public override void _Ready() => Layout();

    /// <summary>
    /// Off the screen at once, every finger let go: the pause menu takes a picture of the round without them. (They're
    /// gone while it's up anyway, from their next frame; this is for the frame before.)
    /// </summary>
    public void PutAway()
    {
        ReleaseAll();
        Visible = false;
    }

    public override void _ExitTree() => Input.EmulateMouseFromTouch = true;

    public override void _Notification(int what)
    {
        // The phone rang, or you switched away: nothing stays held.
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationPaused)
        {
            ReleaseAll();
        }
    }

    /// <summary>Whether something else has the screen now, and whether you're out (letting go of every finger as it's suspended).</summary>
    private void Refresh()
    {
        bool suspended = Suspend?.Invoke() == true;
        if (suspended && !_suspended)
        {
            ReleaseAll();
            _moreOpen = false;
        }
        else if (!suspended && _suspended)
        {
            WakeAll(); // back from a menu or a card: every button solid again, to be found
        }

        _suspended = suspended;
        OnlyTop = Out?.Invoke() == true;
    }

    public override void _Input(InputEvent e)
    {
        Refresh();
        switch (e)
        {
            case InputEventScreenTouch touch:
                if (!_active)
                {
                    Activate(true);
                }

                if (_suspended)
                {
                    return; // the menus have it, as a click
                }

                if (touch.Pressed && !touch.Canceled)
                {
                    Down(touch.Index, touch.Position);
                }
                else
                {
                    Up(touch.Index, touch.Canceled);
                }

                GetViewport().SetInputAsHandled();
                break;
            case InputEventScreenDrag drag:
                if (_active && !_suspended)
                {
                    Dragged(drag.Index, drag.Position, drag.Relative);
                    GetViewport().SetInputAsHandled();
                }

                break;
            case InputEventMouseButton { Pressed: true } mouse:
                // A real mouse's click (not one made from a touch) puts the controls away.
                if (_active && mouse.Device != InputEvent.DeviceIdEmulation)
                {
                    Activate(false);
                }

                break;
            case InputEventKey { Pressed: true, Echo: false }:
                // On a phone its own keys (the volume) aren't a keyboard to play with.
                if (_active && !TouchUi.Phone)
                {
                    Activate(false);
                }

                break;
            case InputEventJoypadButton { Pressed: true }:
                if (_active)
                {
                    Activate(false);
                }

                break;
            case InputEventJoypadMotion motion:
                if (_active && Math.Abs(motion.AxisValue) > 0.5f)
                {
                    Activate(false);
                }

                break;
        }
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        Refresh();
        // Playing by touch, fingers are the controls' alone: made into mouse clicks too, the first one would fire (the
        // left button fires) and capture the mouse. Everywhere else a tap is a click, for the menus and cards.
        bool emulate = !InControl;
        if (Input.EmulateMouseFromTouch != emulate)
        {
            Input.EmulateMouseFromTouch = emulate;
        }

        Visible = _active && !_suspended;
        if (!Visible)
        {
            return;
        }

        // MORE's buttons go again once they've been left alone (not while one's held: the scores).
        if (_moreOpen && _clock > _moreUntil)
        {
            if (HeldIn(_more))
            {
                _moreUntil = _clock + LayoutInUse.MoreClose_s;
            }
            else
            {
                _moreOpen = false;
            }
        }

        Layout();
        _canvas.QueueRedraw();
    }

    /// <summary>
    /// The buttons the player holds this tick: those held down, CROUCH while it's on, sprint while the stick's pushed out
    /// past its ring, the trigger's pulls while auto-fire has an opponent under the crosshair, and any pressed since the
    /// last tick (a tap shorter than a tick still counts).
    /// </summary>
    public InputButtons TakeButtons()
    {
        InputButtons held = InputButtons.None;
        foreach (Finger f in _fingers.Values)
        {
            // JUMP with a swipe acts as it's swiped or let go, not while it's held.
            if (f.Role == Role.Button && f.Button is { } spot && !(spot.Def.Id == "jump" && SwipeToCrouch))
            {
                InputButtons button = ButtonFor(spot.Def.Id);
                // A held FIRE (Settings; on at first) is the trigger pulled and let go at the data's rate, the first pull
                // as the finger lands: the marker's semi-automatic fires once a pull, and its ramping wants pulls too.
                if (button == InputButtons.Fire && _settings.TouchHoldFire)
                {
                    float period = 1f / _def.HoldFire.Pulls_hz;
                    bool pulled = f.Held % period < period * 0.5f;
                    f.Held += _sim.Dt;
                    if (!pulled)
                    {
                        continue;
                    }
                }

                held |= button;
            }
        }

        Stick(out bool sprint);
        if (!_driving && !_riding)
        {
            if (sprint)
            {
                // Setting off at a sprint stands you up, and sprinting lowers the marker, as from the keys. Crouching
                // once you're sprinting is a slide (the sim's rule), which ends crouched: you stay down until you stand.
                _aimOn = false;
                if (!_sprintWas)
                {
                    _crouchOn = false;
                }

                held |= InputButtons.Sprint;
            }

            if (_crouchOn)
            {
                held |= InputButtons.Crouch;
            }
        }

        _sprintWas = sprint;
        held |= AutoFire();
        InputButtons buttons = held | _tapped;
        _tapped = InputButtons.None;
        return buttons;
    }

    /// <summary>
    /// Auto-fire (Settings; off at first): while the crosshair's on an opponent in sight and in range, the trigger pulled
    /// and let go at the data's rate, the first pull at once. Pulls like a finger's, so the marker's rules hold.
    /// </summary>
    private InputButtons AutoFire()
    {
        if (!_settings.TouchAutoFire || !OnOpponent())
        {
            _autoClock = 0f;
            return InputButtons.None;
        }

        float period = 1f / _def.AutoFire.Pulls_hz;
        bool pulled = _autoClock % period < period * 0.5f;
        _autoClock += _sim.Dt;
        return pulled ? InputButtons.Fire : InputButtons.None;
    }

    /// <summary>Whether the crosshair is on an opponent still in, in sight (nothing of the level nearer) and within auto-fire's range.</summary>
    private bool OnOpponent()
    {
        PlayerState you = _player.State;
        if (!you.Alive || !_sim.IsLive || you.OnLadder)
        {
            return false;
        }

        System.Numerics.Vector3 eye = you.EyePosition;
        System.Numerics.Vector3 far = eye + Pb.Sim.Core.ViewAngles.Forward(_player.AimYaw, _player.AimPitch) * _def.AutoFire.Range_m;
        if (!_sim.Receivers.SweepSphere(eye, far, 0f, _sim.Tick, you.Id, out HitboxHit hit) || !PlayerHitboxes.IsPlayer(hit.ReceiverId) ||
            _sim.FindPlayer(PlayerHitboxes.PlayerIdOf(hit.ReceiverId)) is not { Alive: true } other || other.Team == you.Team)
        {
            return false;
        }

        return !_sim.Collision.SweepSphere(eye, far, 0f, out SweepHit wall) || wall.T >= hit.T;
    }

    /// <summary>What a button holds down in the command: at the wheel the handbrake is the jump button, as on the keys.</summary>
    private static InputButtons ButtonFor(string id) => id switch
    {
        "fire" => InputButtons.Fire,
        "jump" => InputButtons.Jump,
        "handbrake" => InputButtons.Jump,
        "reload" => InputButtons.Refill,
        "use" => InputButtons.Interact,
        _ => InputButtons.None,
    };

    /// <summary>Whether JUMP takes a swipe down to crouch in this layout (then it jumps as the finger lifts, not as it lands).</summary>
    private bool SwipeToCrouch => LayoutInUse.CrouchSwipe_mm > 0f;

    private void Activate(bool on)
    {
        _active = on;
        ReleaseAll();
        if (on && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }

        WakeAll();
        Layout();
    }

    private void ReleaseAll()
    {
        _fingers.Clear();
        _tapped = InputButtons.None;
    }

    /// <summary>Every button solid again, fading from now.</summary>
    private void WakeAll()
    {
        Wake(_foot);
        Wake(_drive);
        Wake(_top);
        Wake(_more);
    }

    private void Wake(Spot[] group)
    {
        foreach (Spot spot in group)
        {
            spot.Woke = _clock;
        }
    }

    private void Down(int index, Vector2 at)
    {
        Layout();
        var finger = new Finger { At = at, Origin = at, DownAt = _clock };
        if (Hit(at) is { } spot)
        {
            finger.Role = Role.Button;
            finger.Button = spot;
            Press(spot);
        }
        else if (OnlyTop)
        {
            finger.Role = Role.None;
        }
        else if (OnAmmo(at))
        {
            // The ammo readout is the refill's other button: any time, not just when RELOAD's up.
            finger.Role = Role.Ammo;
            _tapped |= InputButtons.Refill;
        }
        else if (InStickZone(at))
        {
            if (!Has(Role.Stick))
            {
                finger.Role = Role.Stick;
                finger.Origin = StickOrigin(at);
            }
        }
        else if (!Has(Role.Look))
        {
            finger.Role = Role.Look;
        }

        _fingers[index] = finger;
    }

    private void Up(int index, bool cancelled)
    {
        if (!_fingers.Remove(index, out Finger? finger) || cancelled)
        {
            return;
        }

        if (finger.Role == Role.Button && finger.Button?.Def.Id == "jump" && SwipeToCrouch && !finger.Swiped)
        {
            // A tap on JUMP: up from a crouch, else a jump.
            StandOrJump();
        }
        else if (finger.Role == Role.Look && _settings.TouchTapFire && InControl &&
                 _clock - finger.DownAt <= _def.TapFire.Within_s && finger.Travelled <= _def.TapFire.Slop_mm * _mm)
        {
            _tapped |= InputButtons.Fire;
        }
    }

    private void Dragged(int index, Vector2 at, Vector2 relative)
    {
        if (!_fingers.TryGetValue(index, out Finger? finger))
        {
            return;
        }

        finger.At = at;
        finger.Travelled = Math.Max(finger.Travelled, at.DistanceTo(finger.Origin));
        if (finger.Role == Role.Look || finger.Role == Role.Button && finger.Button?.Def.Id == "fire")
        {
            Look(relative);
        }
        else if (finger.Role == Role.Button && finger.Button?.Def.Id == "jump" && SwipeToCrouch && !finger.Swiped)
        {
            // Drawn down from JUMP you crouch (sprinting, the sim makes that a slide); drawn up you stand, or jump.
            float need = LayoutInUse.CrouchSwipe_mm * _settings.TouchButtonScale * _mm;
            float down = at.Y - finger.Origin.Y;
            if (down >= need)
            {
                _crouchOn = true;
                finger.Swiped = true;
            }
            else if (down <= -need)
            {
                StandOrJump();
                finger.Swiped = true;
            }
        }
    }

    private void StandOrJump()
    {
        if (_crouchOn)
        {
            _crouchOn = false;
        }
        else
        {
            _tapped |= InputButtons.Jump;
        }
    }

    private void Press(Spot spot)
    {
        spot.Woke = _clock;
        if (Array.IndexOf(_more, spot) >= 0)
        {
            _moreUntil = _clock + LayoutInUse.MoreClose_s;
        }

        switch (spot.Def.Id)
        {
            case "aim":
                _aimOn = !_aimOn;
                break;
            case "crouch":
                _crouchOn = !_crouchOn;
                break;
            case "pause":
                _pause();
                break;
            case "chat":
                _moreOpen = false;
                _chat?.Invoke();
                break;
            case "more":
                _moreOpen = !_moreOpen;
                _moreUntil = _clock + LayoutInUse.MoreClose_s;
                Wake(_more);
                break;
            case "view":
                View?.Invoke();
                break;
            case "swap":
                _tapped |= InputButtons.SwapShoulder;
                break;
            case "mode":
                _tapped |= InputButtons.ToggleFireMode;
                break;
            case "jump" when SwipeToCrouch:
                break; // as it's swiped or let go
            default:
                _tapped |= ButtonFor(spot.Def.Id);
                break;
        }
    }

    /// <summary>A finger's move turns you: degrees for each centimetre, slower while aiming, at most a step's worth at once.</summary>
    private void Look(Vector2 relative)
    {
        if (!InControl || _mm <= 0f)
        {
            return;
        }

        float perCm = _settings.TouchLookDegPerCm * (Aiming ? _def.Aim.LookScale : 1f) * AimHelp();
        Vector2 degrees = (relative / (_mm * 10f) * perCm).LimitLength(_def.MaxStep_deg);
        // Dragging right turns you right (yaw goes down), dragging up looks up.
        _player.Turn(-Mathf.DegToRad(degrees.X), -Mathf.DegToRad(degrees.Y));
    }

    /// <summary>
    /// Aim help (Settings; on at first): how much slower a drag turns you just now. While the crosshair's on an opponent
    /// still in, or within the data's radius of one, in range and in sight (nothing of the level between your eyes and
    /// where the widened line met them), the data's share of the look's speed; anywhere else, all of it. Your own drag
    /// is slowed and nothing more: no pull, and the ball goes where you've aimed it.
    /// </summary>
    private float AimHelp()
    {
        TouchAimHelpDef help = _def.AimHelp;
        PlayerState you = _player.State;
        if (!_settings.TouchAimHelp || !you.Alive || !_sim.IsLive || you.OnLadder)
        {
            return 1f;
        }

        System.Numerics.Vector3 eye = you.EyePosition;
        System.Numerics.Vector3 far = eye + Pb.Sim.Core.ViewAngles.Forward(_player.AimYaw, _player.AimPitch) * help.Range_m;
        if (!_sim.Receivers.SweepSphere(eye, far, help.Radius_m, _sim.Tick, you.Id, out HitboxHit hit) || !PlayerHitboxes.IsPlayer(hit.ReceiverId) ||
            _sim.FindPlayer(PlayerHitboxes.PlayerIdOf(hit.ReceiverId)) is not { Alive: true } other || other.Team == you.Team)
        {
            return 1f;
        }

        return _sim.Collision.SweepSphere(eye, hit.Point, 0f, out SweepHit wall) && wall.T < 0.98f ? 1f : help.LookScale;
    }

    /// <summary>The stick's push (x right, y forward), and whether it's out past its ring (sprinting).</summary>
    private Vector2 Stick(out bool sprint)
    {
        sprint = false;
        Finger? finger = With(Role.Stick);
        float radius = StickRadius;
        if (finger is null || radius <= 0f)
        {
            return Vector2.Zero;
        }

        Vector2 offset = (finger.At - finger.Origin) / radius;
        float length = offset.Length();
        sprint = length > _def.Stick.SprintBeyond;
        float dead = _def.Stick.Deadzone;
        if (length <= dead)
        {
            return Vector2.Zero;
        }

        float k = Math.Min(1f, (length - dead) / (1f - dead)) / length;
        return new Vector2(offset.X * k, -offset.Y * k);
    }

    private float StickRadius => _def.Stick.Radius_mm * _settings.TouchButtonScale * _mm;

    /// <summary>Where the stick goes for a thumb landing at <paramref name="at"/>: its ring kept inside the safe area.</summary>
    private Vector2 StickOrigin(Vector2 at)
    {
        float r = StickRadius;
        return new Vector2(Math.Clamp(at.X, _safe.Position.X + r, _safe.End.X - r), Math.Clamp(at.Y, _safe.Position.Y + r, _safe.End.Y - r));
    }

    /// <summary>Where the stick waits (drawn faintly there, in a layout with its ring) until a thumb lands.</summary>
    private Vector2 StickRest()
    {
        float x = _def.Stick.RestAt_mm[0] * _settings.TouchButtonScale * _mm;
        float y = _def.Stick.RestAt_mm[1] * _settings.TouchButtonScale * _mm;
        return new Vector2(_settings.TouchLeftHanded ? _safe.End.X - x : _safe.Position.X + x, _safe.End.Y - y);
    }

    private bool InStickZone(Vector2 at)
    {
        float edge = _def.Stick.Zone * _safe.Size.X;
        return _settings.TouchLeftHanded ? at.X > _safe.End.X - edge : at.X < _safe.Position.X + edge;
    }

    /// <summary>Whether <paramref name="at"/> is on the ammo readout, in a layout where a tap there refills.</summary>
    private bool OnAmmo(Vector2 at) =>
        LayoutInUse.ReloadWhenLow && _player.State.Alive && AmmoRect?.Invoke() is { } rect && rect.Grow(1.5f * _mm).HasPoint(at);

    private bool Has(Role role) => With(role) is not null;

    private Finger? With(Role role)
    {
        foreach (Finger f in _fingers.Values)
        {
            if (f.Role == role)
            {
                return f;
            }
        }

        return null;
    }

    private bool HeldDown(string id)
    {
        foreach (Finger f in _fingers.Values)
        {
            if (f.Role == Role.Button && f.Button?.Def.Id == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a finger holds any of <paramref name="spots"/>.</summary>
    private bool HeldIn(Spot[] spots)
    {
        foreach (Finger f in _fingers.Values)
        {
            if (f.Role == Role.Button && f.Button is { } spot && Array.IndexOf(spots, spot) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The shown button nearest <paramref name="at"/> within a little more than its size (fingers are blunt).</summary>
    private Spot? Hit(Vector2 at)
    {
        Spot? best = null;
        float bestDistance = float.MaxValue;
        foreach (Spot[] group in Groups())
        {
            foreach (Spot spot in group)
            {
                float d = spot.Centre.DistanceTo(at);
                if (spot.Shown && d <= spot.Radius * 1.15f && d < bestDistance)
                {
                    best = spot;
                    bestDistance = d;
                }
            }
        }

        return best;
    }

    /// <summary>The groups up now: the top row and what MORE opens, and on foot or at the wheel the buttons for it (none once you're out).</summary>
    private IEnumerable<Spot[]> Groups()
    {
        yield return _top;
        yield return _more;
        if (!OnlyTop)
        {
            yield return _driving ? _drive : _foot;
        }
    }

    /// <summary>Where everything is this frame (the layout, the safe area, the density, your size and side), and which buttons are up.</summary>
    private void Layout()
    {
        TouchLayoutDef layout = _def.LayoutOf(_settings.TouchLayout);
        if (!ReferenceEquals(layout, _layout))
        {
            UseLayout(layout);
        }

        Window root = GetTree().Root;
        _safe = TouchUi.SafeArea(root);
        _mm = TouchUi.PxPerMm(root);
        float scale = _settings.TouchButtonScale;
        bool left = _settings.TouchLeftHanded;
        foreach (Spot spot in _foot)
        {
            PlaceBottom(spot, scale, left);
        }

        foreach (Spot spot in _drive)
        {
            PlaceBottom(spot, scale, left);
        }

        PlayerState you = _player.State;
        Pb.Sim.Vehicles.VehicleState? ride = _sim.Vehicles.Of(you);
        _driving = ride is not null && ride.Driver == you.Id;
        _riding = ride is not null && !_driving;
        if (ride is not null)
        {
            _crouchOn = false; // you get out standing
        }

        TopRowBottom = _safe.Position.Y;
        foreach (Spot spot in _top)
        {
            PlaceTop(spot, scale);
            spot.Shown = spot.Def.Id switch
            {
                "chat" => _chat is not null,
                "view" => View is not null && !OnlyTop,
                "mode" => !OnlyTop,
                _ => true,
            };
            ModeLabel(spot, you);
            TopRowBottom = Math.Max(TopRowBottom, spot.Centre.Y + spot.Radius);
        }

        foreach (Spot spot in _more)
        {
            PlaceTop(spot, scale);
            spot.Shown = _moreOpen && spot.Def.Id switch
            {
                "chat" => _chat is not null,
                // Once you're out, or riding, there's no crouching; out, no refilling, view or shoulder either.
                "crouch" => !OnlyTop && ride is null,
                "reload" => !OnlyTop,
                "view" => View is not null && !OnlyTop,
                "swap" or "mode" => !OnlyTop,
                _ => true,
            };
            ModeLabel(spot, you);
        }

        bool slow = ride is not null && MathF.Abs(ride.Speed) <= ride.Params.ExitBelow;
        string? use = ride is not null ? (slow ? "GET OUT" : null) : UseVerb(you);
        bool reload = !layout.ReloadWhenLow || LoaderLow(you);
        foreach (Spot spot in _foot)
        {
            spot.Shown = spot.Def.Id switch
            {
                "use" => use is not null || HeldDown("use"),
                "jump" or "crouch" => ride is null,
                "reload" => reload || HeldDown("reload"),
                _ => true,
            };
            if (spot.Def.Id == "use" && use is not null)
            {
                spot.Label = use;
            }
            else if (spot.Def.Id == "jump")
            {
                // With the swipe, a tap while you're down stands you up: the button says so.
                spot.Label = SwipeToCrouch && _crouchOn ? "STAND" : spot.Def.Label;
            }

            ModeLabel(spot, you);
        }

        foreach (Spot spot in _drive)
        {
            spot.Shown = spot.Def.Id != "use" || slow || HeldDown("use");
        }

        // A button that's just come up starts solid, however long it's been away.
        NoteShown(_top, true);
        NoteShown(_more, true);
        NoteShown(_foot, !OnlyTop && !_driving);
        NoteShown(_drive, !OnlyTop && _driving);
    }

    /// <summary>The fire mode's button says the mode the marker's in.</summary>
    private static void ModeLabel(Spot spot, PlayerState you)
    {
        if (spot.Def.Id == "mode")
        {
            spot.Label = you.Marker.Fire.Mode == Pb.Sim.Gear.FireMode.Ramping ? "RAMP" : "SEMI";
        }
    }

    /// <summary>Remembers which of a group's buttons are up (<paramref name="up"/>: the group itself is), waking the ones that have just come up.</summary>
    private void NoteShown(Spot[] group, bool up)
    {
        foreach (Spot spot in group)
        {
            bool shown = spot.Shown && up;
            if (shown && !spot.WasShown)
            {
                spot.Woke = _clock;
            }

            spot.WasShown = shown;
        }
    }

    /// <summary>The loader's low (below hud.lowPaint, or empty) with paint left in a pod to refill it from, and no refill under way.</summary>
    private bool LoaderLow(PlayerState you)
    {
        Marker marker = you.Marker;
        PaintSupply paint = marker.Paint;
        return you.Alive && !marker.Refill.Active && paint.PodsRemaining > 0 && paint.Loader < _lowPaint * paint.Params.Capacity;
    }

    private void PlaceBottom(Spot spot, float scale, bool left)
    {
        float x = spot.Def.At_mm[0] * scale * _mm;
        float y = spot.Def.At_mm[1] * scale * _mm;
        spot.Radius = spot.Def.Size_mm * 0.5f * scale * _mm;
        spot.Centre = new Vector2(left ? _safe.Position.X + x : _safe.End.X - x, _safe.End.Y - y);
    }

    private void PlaceTop(Spot spot, float scale)
    {
        spot.Radius = spot.Def.Size_mm * 0.5f * scale * _mm;
        spot.Centre = new Vector2(_safe.Position.X + spot.Def.At_mm[0] * scale * _mm, _safe.Position.Y + spot.Def.At_mm[1] * scale * _mm);
    }

    /// <summary>What USE would do on foot, as its label (null: nothing in reach). The same reach the HUD's prompts use.</summary>
    private string? UseVerb(PlayerState you)
    {
        if (!you.Alive || !_sim.IsLive)
        {
            return null;
        }

        if (_sim.Vehicles.FreeSeatNear(you.Position).Vehicle >= 0)
        {
            return "GET IN";
        }

        if (you.OnLadder)
        {
            return null; // JUMP lets go
        }

        if (_sim.Ladders.FindGrab(you.Position, _player.Yaw, _sim.Config.Movement.Climbing, out bool fromTop) >= 0)
        {
            return fromTop ? "CLIMB DOWN" : "CLIMB";
        }

        int door = you.InteractDoor >= 0 ? you.InteractDoor : _sim.Doors.FindTarget(you.EyePosition, Pb.Sim.Core.ViewAngles.Forward(_player.AimYaw, _player.AimPitch));
        return door < 0 ? null : _sim.Doors.Target(door) < 0.5f ? "OPEN" : "SHUT";
    }

    /// <summary>
    /// How solid a button's drawn, 0 to 1 of its opacity: all of it while it's held or on, and for a while after it was
    /// touched or came up; then it fades to the layout's share, out of the game's way.
    /// </summary>
    private float Fade(Spot spot)
    {
        TouchFadeDef fade = LayoutInUse.Fade;
        if (fade.To >= 1f || IsHeldSpot(spot) || IsOn(spot))
        {
            return 1f;
        }

        double idle = _clock - spot.Woke - fade.After_s;
        if (idle <= 0)
        {
            return 1f;
        }

        float t = fade.Over_s > 0f ? (float)Math.Min(1.0, idle / fade.Over_s) : 1f;
        return Mathf.Lerp(1f, fade.To, t * t * (3f - 2f * t));
    }

    /// <summary>A button that stays lit: AIM or CROUCH while it's on (JUMP too, while its swipe has you down), MORE while it's open.</summary>
    private bool IsOn(Spot spot) => spot.Def.Id switch
    {
        "aim" => _aimOn,
        "crouch" => _crouchOn,
        "jump" => SwipeToCrouch && _crouchOn,
        "more" => _moreOpen,
        "view" => _settings.ThirdPerson,
        "mode" => _player.State.Marker.Fire.Mode == Pb.Sim.Gear.FireMode.Ramping,
        _ => false,
    };

    private void DrawControls()
    {
        float alpha = _settings.TouchOpacity * LayoutInUse.OpacityScale;
        if (!OnlyTop)
        {
            DrawStick(_settings.TouchOpacity);
            foreach (Spot spot in _driving ? _drive : _foot)
            {
                DrawSpot(spot, alpha);
            }
        }

        foreach (Spot spot in _top)
        {
            DrawSpot(spot, alpha);
        }

        foreach (Spot spot in _more)
        {
            DrawSpot(spot, alpha);
        }
    }

    private void DrawStick(float alpha)
    {
        Finger? finger = With(Role.Stick);
        if (finger is null && !LayoutInUse.StickRing)
        {
            return; // only under your thumb
        }

        float r = StickRadius;
        Stick(out bool sprint);
        Vector2 middle = finger?.Origin ?? StickRest();
        Vector2 push = finger is null ? Vector2.Zero : (finger.At - finger.Origin).LimitLength(r);
        if (_driving && !LayoutInUse.StickDrives)
        {
            push.Y = 0f; // at the wheel it only steers
        }

        float a = finger is null ? alpha * 0.5f : alpha;
        float width = Math.Max(1.5f, r * 0.05f);
        _canvas.DrawCircle(middle, r, new Color(0.06f, 0.06f, 0.07f, 0.3f * a));
        _canvas.DrawArc(middle, r, 0f, Mathf.Tau, 48, new Color(1f, 1f, 1f, 0.7f * a), width, antialiased: true);
        bool sprinting = sprint && !_driving && !_riding;
        if (sprinting)
        {
            _canvas.DrawArc(middle, r * _def.Stick.SprintBeyond, 0f, Mathf.Tau, 48, new Color(UiKit.Accent, 0.8f * a), width, antialiased: true);
        }

        Color knob = sprinting ? new Color(UiKit.Accent, 0.85f * a) : new Color(1f, 1f, 1f, 0.55f * a);
        _canvas.DrawCircle(middle + push, r * 0.42f, knob);
    }

    private void DrawSpot(Spot spot, float alpha)
    {
        if (!spot.Shown)
        {
            return;
        }

        alpha *= Fade(spot);
        bool lit = IsHeldSpot(spot) || IsOn(spot);
        Color fill = lit ? new Color(UiKit.Accent, 0.6f * alpha) : new Color(0.06f, 0.06f, 0.07f, 0.45f * alpha);
        var ink = new Color(1f, 1f, 1f, Math.Min(1f, 0.4f + alpha));
        _canvas.DrawCircle(spot.Centre, spot.Radius, fill);
        _canvas.DrawArc(spot.Centre, spot.Radius, 0f, Mathf.Tau, 48, new Color(1f, 1f, 1f, 0.8f * alpha), Math.Max(1.5f, spot.Radius * 0.06f), antialiased: true);
        switch (spot.Def.Id)
        {
            case "pause":
                // Two bars, drawn: a letter pair reads as text at this size.
                float bar = spot.Radius * 0.16f, tall = spot.Radius * 0.42f, gap = spot.Radius * 0.2f;
                _canvas.DrawRect(new Rect2(spot.Centre.X - gap - bar, spot.Centre.Y - tall, bar, tall * 2f), ink);
                _canvas.DrawRect(new Rect2(spot.Centre.X + gap, spot.Centre.Y - tall, bar, tall * 2f), ink);
                return;
            case "more":
                for (int i = -1; i <= 1; i++)
                {
                    _canvas.DrawCircle(spot.Centre + new Vector2(i * spot.Radius * 0.42f, 0f), spot.Radius * 0.12f, ink);
                }

                return;
        }

        FitLabel(spot);
        float width = spot.Radius * 1.8f;
        Vector2 size = _font.GetMultilineStringSize(spot.Label, HorizontalAlignment.Center, width, spot.FontSize);
        var at = new Vector2(spot.Centre.X - width * 0.5f, spot.Centre.Y - size.Y * 0.5f + _font.GetAscent(spot.FontSize));
        _canvas.DrawMultilineString(_font, at, spot.Label, HorizontalAlignment.Center, width, spot.FontSize, -1, ink);
        if (spot.Def.Id == "jump" && SwipeToCrouch && !_crouchOn)
        {
            // A chevron under JUMP: draw a finger down from it to crouch.
            float w = spot.Radius * 0.3f, y = spot.Centre.Y + spot.Radius * 1.28f;
            var hint = new Color(ink, ink.A * 0.8f);
            float line = Math.Max(1.5f, spot.Radius * 0.08f);
            _canvas.DrawLine(new Vector2(spot.Centre.X - w, y - w * 0.6f), new Vector2(spot.Centre.X, y), hint, line, antialiased: true);
            _canvas.DrawLine(new Vector2(spot.Centre.X + w, y - w * 0.6f), new Vector2(spot.Centre.X, y), hint, line, antialiased: true);
        }
    }

    /// <summary>Whether a finger holds this very spot (the foot's FIRE and the wheel's FIRE are different spots).</summary>
    private bool IsHeldSpot(Spot spot)
    {
        foreach (Finger f in _fingers.Values)
        {
            if (f.Role == Role.Button && f.Button == spot)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The label's size: as big as fits the button across (worked out again only when the label or size changes).</summary>
    private void FitLabel(Spot spot)
    {
        if (spot.SizedFor == spot.Label && Math.Abs(spot.SizedAt - spot.Radius) < 0.5f)
        {
            return;
        }

        int size = (int)Math.Clamp(spot.Radius * 0.42f, 8f, 48f);
        while (size > 8 && _font.GetMultilineStringSize(spot.Label, HorizontalAlignment.Center, -1, size).X > spot.Radius * 1.6f)
        {
            size--;
        }

        spot.FontSize = size;
        spot.SizedFor = spot.Label;
        spot.SizedAt = spot.Radius;
    }
}
