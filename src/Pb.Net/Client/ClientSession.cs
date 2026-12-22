using System.Numerics;
using Pb.Net.Protocol;
using Pb.Net.Server;
using Pb.Sim;
using Pb.Sim.Events;
using Pb.Sim.Players;
using Pb.Sim.Vehicles;

namespace Pb.Net.Client;

/// <summary>A joining copy's own body: put back where the server says, and moved one tick by the movement rules.</summary>
public interface IPredictedBody
{
    /// <summary>Puts the body where the state says (the server's, after a correction): position, velocity, on the ground.</summary>
    void Reset(in PredictedState state);

    /// <summary>Moves the body one tick by the movement rules, as the host does before each step.</summary>
    void Move(in InputCommand command, float dt);
}

/// <summary>
/// A round on a joining copy, without the engine. Each tick the host calls <see cref="BeginTick"/> (takes in what has
/// arrived, corrects its own player if the server disagrees, poses everyone else between two snapshots), then moves its
/// own body with <see cref="Predict"/>'s command and steps the sim (in <see cref="SimRole.Client"/>), then calls
/// <see cref="EndTick"/> (keeps the prediction, sends the command, and puts the server's events that are due into the
/// sim's events, after its own, for sound, splats and the HUD).
/// </summary>
public sealed class ClientSession
{
    private const int History = 256;
    private const int OwnHits = 64;

    /// <summary>Front line: further than this in one tick is no correction but being put back behind the barrier (m).</summary>
    private const float BackInJump = 3f;

    private readonly IPredictedBody? _body;
    private readonly InputCommand[] _commands = new InputCommand[History];
    private readonly double[] _t0 = new double[History];
    private readonly PredictedState[] _states = new PredictedState[History];
    private readonly int[] _seqs = new int[History];
    private readonly VehicleMotion[] _vehicleStates = new VehicleMotion[History];
    private readonly int[] _vehicleOf = new int[History];
    private readonly int[] _causes = new int[Enum.GetValues<PredictionDifference>().Length];
    private readonly (uint Seq, int Target)[] _ownHits = new (uint, int)[OwnHits];
    private int _ownHitNext;
    private InputCommand _pending;
    private bool _predicted;
    private uint _predictedShots;
    private double _tickStart;
    private int _frontTick = -1;

    public ClientSession(NetClient client, SimWorld sim, int round, int localPlayerId, IPredictedBody? body)
    {
        Client = client;
        Sim = sim;
        _body = body;
        sim.Role = SimRole.Client;
        sim.LocalPlayerId = localPlayerId;
        Local = sim.FindPlayer(localPlayerId);
        Fields = new WorldFields(sim.Players.Count, sim.Doors.Count, NetServer.Grid(sim), sim.Vehicles.All);
        Array.Fill(_seqs, -1);
        Array.Fill(_vehicleOf, -1);
        client.BeginRound(round, Fields);
    }

    public NetClient Client { get; }

    public SimWorld Sim { get; }

    public WorldFields Fields { get; }

    /// <summary>This copy's own player (null when only watching).</summary>
    public PlayerState? Local { get; }

    /// <summary>Times the server's state was put back and the presses since replayed.</summary>
    public int Corrections { get; private set; }

    /// <summary>How far the last correction moved this copy's own player (m).</summary>
    public float LastCorrection { get; private set; }

    /// <summary>The corrections by what differed first (indexed by <see cref="PredictionDifference"/>).</summary>
    public ReadOnlySpan<int> CorrectionCauses => _causes;

    /// <summary>Ticks replayed after corrections, and the time that took (s), the body's moves included.</summary>
    public int ReplayedTicks { get; private set; }

    public double ReplayTime { get; private set; }

    /// <summary>This copy's own player is out: it's shown where the server walks it, no longer predicted.</summary>
    public bool Following { get; private set; }

    /// <summary>
    /// This copy's own player is in a vehicle (as the server last had them): they sit in their seat, moving with it. A
    /// passenger's vehicle is drawn where the server has it; the driver's, this copy moves itself by their controls
    /// (<see cref="SimWorld.PredictedVehicle"/>), and puts right when the server's differs.
    /// </summary>
    public bool Riding => Local is { Vehicle: >= 0 };

    /// <summary>Times the server's motion for the vehicle this copy drives was put back and the driving since replayed.</summary>
    public int VehicleCorrections { get; private set; }

    /// <summary>How far the last of those moved it (m).</summary>
    public float LastVehicleCorrection { get; private set; }

    /// <summary>
    /// Where the last small correction moved this copy's own player from, less where it moved it to: the camera and body
    /// are drawn this far off and eased back, so a small correction never shows as a jump. Zero after a big one.
    /// </summary>
    public Vector3 CorrectionOffset { get; private set; }

    /// <summary>Before anyone moves this tick.</summary>
    public void BeginTick(float dt)
    {
        Client.Poll();
        Client.AdvanceClock(dt);
        SeatLocal();
        Sim.PredictedVehicle = Local is { Vehicle: >= 0, Alive: true } driver && driver.Vehicle < Sim.Vehicles.Count &&
                               driver.Seat == Sim.Vehicles[driver.Vehicle].Params.DriverSeat
            ? driver.Vehicle
            : -1;
        Reconcile(dt);
        PoseOthers();
        _tickStart = Sim.Time;
    }

    /// <summary>
    /// This tick's command as the server will read it (quantised, numbered by this copy's tick): move the body with it and
    /// give it to the step.
    /// </summary>
    public InputCommand Predict(in InputCommand raw)
    {
        InputCommand cmd = CommandCodec.Quantize(raw);
        cmd.Tick = Sim.Tick;
        cmd.Rewind = 0;
        if (!Sim.IsLive && Local is { Alive: true })
        {
            // Before the round goes live nobody moves or acts: the command says so, so the server runs it the same way
            // even once it has gone live there.
            cmd.Move = Vector2.Zero;
            cmd.Buttons = InputButtons.None;
        }

        _pending = cmd;
        _predicted = true;
        return cmd;
    }

    /// <summary>After the step, before its events go to sound, splats and the HUD.</summary>
    public void EndTick(float dt)
    {
        int seq = Sim.Tick - 1;
        if (Local is not null && _predicted)
        {
            int slot = seq & (History - 1);
            _commands[slot] = _pending;
            _t0[slot] = _tickStart;
            _states[slot] = PredictedState.Capture(Local, Sim.Time);
            _seqs[slot] = seq;
            _vehicleOf[slot] = Sim.PredictedVehicle;
            if (Sim.PredictedVehicle >= 0)
            {
                _vehicleStates[slot] = Sim.Vehicles[Sim.PredictedVehicle].Capture();
            }
            Client.SendCommand(seq, _pending, (int)Math.Floor(Client.RenderTick));
            _predictedShots = Math.Max(_predictedShots, Local.Marker.ShotSequence);
            NoteOwnHits();
        }

        _predicted = false;
        DeliverEvents();
        float ease = Client.Settings.CorrectionEase;
        CorrectionOffset = ease <= 0f ? Vector3.Zero : CorrectionOffset * MathF.Max(0f, 1f - dt / ease);
    }

    /// <summary>This copy's own player in the vehicle and seat the newest snapshot has them in, or out of it.</summary>
    private void SeatLocal()
    {
        if (Local is not null && Fields.Vehicles > 0 && Client.Newest is { } newest)
        {
            (int vehicle, int seat) = Fields.SeatOf(newest.World, Local.Id);
            Sim.Vehicles.SeatFromServer(Local, vehicle, seat);
        }
    }

    private void Reconcile(float dt)
    {
        if (Local is null || !Client.TakeOwn(out int lastRun, out ReadOnlySpan<uint> fields))
        {
            return;
        }

        if (Riding)
        {
            // In a vehicle: the one this copy drives is checked against the server's; a passenger has nothing of this
            // copy's to check. Getting out, the server's state (beside the seat) differs from the seat this copy had, and is
            // put back here as any correction is.
            ReconcileVehicle(lastRun, fields);
            return;
        }

        PredictedState server = OwnFields.Read(fields);
        if (!server.Alive)
        {
            // Out: the server walks this copy's player off the field, so it's shown where the server has it, not predicted.
            Following = true;
            CorrectionOffset = Vector3.Zero;
            server.Restore(Local, Sim.Time);
            _body?.Reset(server);
            return;
        }

        // Front line: back behind the barrier, after being sent back or (from where this copy had them after the same
        // command) because a point was scored. It's predicted from where the server put it: what was pressed before is no
        // part of that, so none of it is replayed.
        int slot = lastRun & (History - 1);
        bool known = lastRun >= 0 && _seqs[slot] == lastRun;
        if (Following || (known && Sim.Match?.FrontLine is not null && Vector3.Distance(_states[slot].Position, server.Position) > BackInJump))
        {
            Following = false;
            CorrectionOffset = Vector3.Zero;
            Array.Fill(_seqs, -1);
            server.Restore(Local, Sim.Time);
            _body?.Reset(server);
            return;
        }

        if (!known)
        {
            return;
        }

        if (_states[slot].Matches(server, Client.Settings.CorrectionTolerance))
        {
            return;
        }

        _causes[(int)_states[slot].DifferenceFrom(server, Client.Settings.CorrectionTolerance)]++;

        // The server saw it differently: its state back, then this copy's presses since, again.
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        Vector3 was = Local.Position;
        server.Restore(Local, _t0[slot] + dt);
        _states[slot] = server;
        _body?.Reset(server);
        for (int seq = lastRun + 1; ; seq++)
        {
            int s = seq & (History - 1);
            if (_seqs[s] != seq)
            {
                break;
            }

            _body?.Move(_commands[s], dt);
            Sim.ReplayLocal(Local, _commands[s], _t0[s]);
            _states[s] = PredictedState.Capture(Local, _t0[s] + dt);
            ReplayedTicks++;
        }

        ReplayTime += System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds;
        Corrections++;
        Vector3 moved = was - Local.Position;
        LastCorrection = moved.Length();
        CorrectionOffset = LastCorrection < Client.Settings.CorrectionSnap ? CorrectionOffset + moved : Vector3.Zero;
    }

    /// <summary>
    /// The vehicle this copy drives, as the server had it after <paramref name="lastRun"/>: if this copy had it elsewhere
    /// (or hadn't been driving it), the server's motion back, then this copy's driving since, again.
    /// </summary>
    private void ReconcileVehicle(int lastRun, ReadOnlySpan<uint> fields)
    {
        int vehicle = OwnFields.ReadVehicle(fields, out VehicleMotion server);
        if (vehicle < 0 || vehicle != Sim.PredictedVehicle || Local is null)
        {
            CorrectionOffset = Vector3.Zero;
            return;
        }

        int slot = lastRun & (History - 1);
        bool ran = lastRun >= 0 && _seqs[slot] == lastRun;
        if (ran && _vehicleOf[slot] == vehicle &&
            _vehicleStates[slot].Matches(server, Client.Settings.CorrectionTolerance, Client.Settings.CorrectionTolerance * 4f))
        {
            return;
        }

        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        VehicleState v = Sim.Vehicles[vehicle];
        Vector3 was = v.Position;
        Sim.Vehicles.Restore(vehicle, server);
        if (ran)
        {
            _vehicleStates[slot] = server;
            _vehicleOf[slot] = vehicle;
        }

        for (int seq = lastRun + 1; lastRun >= 0; seq++)
        {
            int s = seq & (History - 1);
            if (_seqs[s] != seq)
            {
                break;
            }

            Sim.ReplayVehicle(Local, _commands[s]);
            _vehicleStates[s] = v.Capture();
            _vehicleOf[s] = vehicle;
            ReplayedTicks++;
        }

        ReplayTime += System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds;
        VehicleCorrections++;
        Vector3 moved = was - v.Position;
        LastVehicleCorrection = moved.Length();
        CorrectionOffset = LastVehicleCorrection < Client.Settings.CorrectionSnap ? CorrectionOffset + moved : Vector3.Zero;
        Sim.Vehicles.SeatFromServer(Local, vehicle, Local.Seat); // in their seat where it is now
    }

    private void PoseOthers()
    {
        if (!Client.Bracket(Client.RenderTick, out ReceivedSnapshot a, out ReceivedSnapshot b, out float t))
        {
            return;
        }

        IReadOnlyList<PlayerState> players = Sim.Players;
        MovementParams move = Sim.Config.Movement;
        for (int i = 0; i < players.Count && i < Fields.Players; i++)
        {
            if (players[i].Id != Sim.LocalPlayerId)
            {
                PuppetFields.Pose(players[i], Fields.Puppet(a.World, i), Fields.Puppet(b.World, i), t, Fields.Grid, move);
            }
            else if (Client.Newest is { } latest)
            {
                // This copy's own numbers come from the server too (it never decides a hit itself).
                PuppetFields.Scores(players[i], Fields.Puppet(latest.World, i));
            }
        }

        Fields.ApplyDoors(Sim, (t < 0.5f ? a : b).World);
        Fields.ApplyVehicles(Sim, a.World, b.World, t, Client.Newest is { } last ? last.World : default, Sim.PredictedVehicle);
        if (Client.Newest is { } newest)
        {
            Fields.ApplyRound(Sim, newest.World);
            if (Sim.Match?.FrontLine is { } front && newest.Tick != _frontTick)
            {
                // Once a snapshot: its ticks are put on this copy's clock as it comes, so what's left of them runs down.
                _frontTick = newest.Tick;
                for (int i = 0; i < players.Count && i < Fields.Players; i++)
                {
                    PuppetFields.FrontLine(players[i], Fields.Puppet(newest.World, i), front.Rules, Sim.Tick - newest.Tick, players[i] == Local);
                }
            }
        }
    }

    /// <summary>The server's events whose time has come on the display (or that are about this copy's own player).</summary>
    private void DeliverEvents()
    {
        List<(uint Seq, SimEvent Event)> events = Client.Events;
        double render = Client.RenderTick;
        int kept = 0;
        for (int i = 0; i < events.Count; i++)
        {
            SimEvent e = events[i].Event;
            if (e.Tick <= render || AboutMe(e))
            {
                Apply(e);
            }
            else
            {
                events[kept++] = events[i];
            }
        }

        events.RemoveRange(kept, events.Count - kept);
    }

    private bool AboutMe(in SimEvent e) =>
        Local is not null && (e.Type == SimEventType.PlayerEliminated && e.TargetId == Local.Id || e.Type == SimEventType.MaskSprayed ||
                              e.Type is SimEventType.SentBack && e.TargetId == Local.Id ||
                              e.PlayerId == Local.Id && e.Type is SimEventType.PlayerBackIn or SimEventType.Refilled or SimEventType.PaintLow ||
                              e.PlayerId == Local.Id && e.Type is SimEventType.BallBroke or SimEventType.BallBounced or SimEventType.BallDespawned
                                  or SimEventType.ShotFired);

    private void Apply(in SimEvent e)
    {
        bool own = Local is not null && e.PlayerId == Local.Id;
        switch (e.Type)
        {
            case SimEventType.ShotFired:
                // Someone else's shot, or one of ours this copy didn't fire (its prediction was off): fly it for show.
                if (!own || e.ShotSequence > _predictedShots)
                {
                    Sim.SpawnRemoteShot(e.PlayerId, e.ShotSequence, e.Team, e.Position, e.Velocity, e.Value, e.Extra);
                }

                break;
            case SimEventType.BallBounced or SimEventType.BallBroke or SimEventType.BallDespawned:
                ResolveBall(e, own);
                break;
            default:
                Inject(e);
                break;
        }
    }

    private void ResolveBall(in SimEvent e, bool own)
    {
        int index = Sim.Ballistics.Pool.Find(e.PlayerId, e.ShotSequence);
        if (index >= 0)
        {
            if (e.Type == SimEventType.BallBounced)
            {
                Sim.Ballistics.Redirect(index, e.Position + e.Normal * (Sim.Config.Projectile.Radius + 1e-3f), e.Velocity);
                Inject(e);
            }
            else
            {
                Sim.Ballistics.Remove(index);
                if (e.Type == SimEventType.BallBroke)
                {
                    Inject(e);
                }
            }

            return;
        }

        // Gone here already. Our own ball ended where this copy flew it, but a player it didn't see hit is the server's to
        // show; someone else's this copy never had (it came before the round, or the air was full) shows where it broke.
        bool onPlayer = e.Type == SimEventType.BallBroke && PlayerHitboxes.IsPlayer(e.TargetId);
        if (own ? onPlayer && !HitHere(e.ShotSequence, e.TargetId) : e.Type == SimEventType.BallBroke)
        {
            Inject(e);
        }
    }

    private void Inject(in SimEvent e)
    {
        SimEvent copy = e;
        copy.Tick = Sim.Tick;
        if (e.Type == SimEventType.PlayerBackIn && e.Extra >= 0)
        {
            copy.Extra = Sim.Tick + Math.Max(0, e.Extra - e.Tick); // when their shield ends, on this copy's clock
        }

        Sim.Events.Add(copy);
    }

    /// <summary>Remembers which players this copy's own balls broke on, so the server's word on them isn't drawn twice.</summary>
    private void NoteOwnHits()
    {
        ReadOnlySpan<SimEvent> events = Sim.Events.Items;
        for (int i = 0; i < events.Length; i++)
        {
            ref readonly SimEvent e = ref events[i];
            if (e.Type == SimEventType.BallBroke && e.PlayerId == Local!.Id && PlayerHitboxes.IsPlayer(e.TargetId))
            {
                _ownHits[_ownHitNext] = (e.ShotSequence, e.TargetId);
                _ownHitNext = (_ownHitNext + 1) % OwnHits;
            }
        }
    }

    private bool HitHere(uint seq, int target)
    {
        foreach ((uint s, int t) in _ownHits)
        {
            if (s == seq && t == target)
            {
                return true;
            }
        }

        return false;
    }
}
