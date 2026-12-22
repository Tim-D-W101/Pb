using Godot;
using Pb.Game.Core;
using Pb.Sim;
using Pb.Sim.Players;

namespace Pb.Game.Player;

/// <summary>
/// An opponent on the field: a <see cref="PawnBody"/> driven by a pilot (a bot's brain, through
/// <c>BotPilot</c>), drawn by a <see cref="CharacterVisual"/>. When hit it calls "Hit!" and, once it has
/// walked off, stops colliding.
/// </summary>
public partial class OpponentPawn : PawnBody, IPlayerDriver
{
    private ICommandSource _pilot = null!;
    private Label3D _callout = null!;
    private float _calloutLeft;
    private Label3D? _name;
    private float _nameAbove;
    private float _nameRange;

    public CharacterVisual Visual { get; private set; } = null!;

    /// <summary>Who's at their controls. (The speed test takes them for its fight, and gives them back.)</summary>
    public ICommandSource Pilot
    {
        get => _pilot;
        set => _pilot = value;
    }

    /// <summary>
    /// On a joining copy: someone posed from the server's snapshots, not moved by the rules here. The body only follows
    /// them (so you walk into them where they're drawn).
    /// </summary>
    public bool Puppet { get; set; }

    /// <param name="characters">How opponents look (models and tints); null draws the hitbox boxes.</param>
    /// <param name="look">Which model and tint this opponent gets, dealt in turn.</param>
    /// <param name="marker">The marker model in their hands; null draws the coded marker's shapes.</param>
    public void Initialize(SimWorld sim, PlayerState state, Color jersey, ICommandSource pilot, CharactersDef? characters = null, int look = 0,
        MarkerModelDef? marker = null)
    {
        InitializeBody(sim, state);
        _pilot = pilot;
        Visual = new CharacterVisual { Name = "Visual" };
        AddChild(Visual);
        Visual.Build(sim, state, jersey, characters, look, marker);
        _callout = new Label3D
        {
            Name = "Callout",
            Text = "HIT!",
            FontSize = 96,
            PixelSize = 0.004f,
            OutlineSize = 18,
            Modulate = new Color(1f, 0.95f, 0.85f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Visible = false,
            TopLevel = true,
        };
        AddChild(_callout);
    }

    /// <summary>
    /// Playing with others (and with bot teammates): the name over their head, in their side's colour, while they're
    /// still in and within <paramref name="range"/> of the camera.
    /// </summary>
    public void ShowName(string name, Color colour, float above, float range)
    {
        _nameAbove = above;
        _nameRange = range;
        _name ??= new Label3D
        {
            Name = "Name", FontSize = 40, PixelSize = 0.0011f, OutlineSize = 10, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true, FixedSize = true, TopLevel = true,
        };
        _name.Text = name;
        _name.Modulate = colour;
        if (_name.GetParent() is null)
        {
            AddChild(_name);
        }
    }

    /// <summary>Front line: back behind their barrier, clean: no paint on them and nothing called over their head.</summary>
    public override void PutBack(float yaw)
    {
        base.PutBack(yaw);
        Visual.StartAfresh();
        _calloutLeft = 0f;
        _callout.Visible = false;
    }

    /// <summary>Hands the opponent to another pilot (a scripted scene's).</summary>
    public void Steer(ICommandSource pilot) => _pilot = pilot;

    /// <summary>
    /// While this says so (your own HIT! is up, <see cref="Pb.Game.Ui.HitMoment.Words"/>), the "HIT!" call over the
    /// head is hidden, so HIT! is never drawn twice at once.
    /// </summary>
    public System.Func<bool>? HushCall { get; set; }

    /// <summary>Whether the "HIT!" call is showing over the head.</summary>
    public bool CallingHit => _callout.Visible;

    /// <summary>Shows the "Hit!" call above the head for a couple of seconds.</summary>
    public void CallHit()
    {
        _calloutLeft = 2f;
        RefreshCall();
    }

    /// <summary>Shows or hides the call by the time it has left and whether it's hushed (at once when HIT! comes up).</summary>
    public void RefreshCall() => _callout.Visible = _calloutLeft > 0f && State.Present && HushCall?.Invoke() != true;

    public InputCommand Step(int tick, float dt)
    {
        InputCommand cmd = new() { Tick = tick, Yaw = State.Yaw };
        if (Puppet)
        {
            if (State.Present)
            {
                FollowState();
            }
            else
            {
                TakeOff();
            }

            Visual.Capture();
            return cmd;
        }

        if (State.Present)
        {
            cmd = _pilot.Next(tick, State);
            ApplyCommand(cmd, dt);
        }
        else
        {
            // Walked off: out of everyone's way.
            TakeOff();
            if (_pilot.EveryTick)
            {
                _pilot.Next(tick, State);
            }
        }

        Visual.Capture();
        return cmd;
    }

    public override void _Process(double delta)
    {
        if (_name is not null)
        {
            Vector3 head = (State.Position + new System.Numerics.Vector3(0f, State.EyeHeight + _nameAbove, 0f)).ToGodot();
            Camera3D? camera = GetViewport().GetCamera3D();
            _name.Visible = State.Alive && State.Present && camera is not null && camera.GlobalPosition.DistanceTo(head) <= _nameRange;
            _name.GlobalPosition = head;
        }

        if (_calloutLeft > 0f)
        {
            _calloutLeft -= (float)delta;
            RefreshCall();
            _callout.GlobalPosition = (State.Position + new System.Numerics.Vector3(0f, State.EyeHeight + 0.75f, 0f)).ToGodot();
        }
    }
}
