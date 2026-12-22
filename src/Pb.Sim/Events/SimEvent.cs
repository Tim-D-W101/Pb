using System.Numerics;
using Pb.Sim.Collision;

namespace Pb.Sim.Events;

public enum SimEventType : byte
{
    /// <summary>A ball left a muzzle. Position = origin, Velocity = launch velocity.</summary>
    ShotFired,
    /// <summary>A ball broke. Position = surface point, Normal = surface normal, Value = impact speed.</summary>
    BallBroke,
    /// <summary>A ball bounced. Position = contact point, Velocity = outgoing velocity, Value = impact speed.</summary>
    BallBounced,
    /// <summary>A ball was removed without breaking. Extra = <see cref="DespawnReason"/>.</summary>
    BallDespawned,
    /// <summary>A lethal (unbounced) break on a hit receiver. TargetId = receiver, Extra = hitbox part.</summary>
    TargetHit,
    /// <summary>Trigger pulled with an empty loader or empty tank.</summary>
    DryFire,
    FireModeChanged,
    RefillStarted,
    RefillCompleted,
    RefillCancelled,
    /// <summary>Refill requested but impossible (loader full or pods empty).</summary>
    RefillDenied,
    /// <summary>Tank pressure dropped below the regulator output; velocity now falls off. Value = pressure (Pa).</summary>
    AirLow,
    GearReset,
    /// <summary>Movement noise. Position = feet, Surface = underfoot, Value = hearing radius (m), Extra = <see cref="FootstepKind"/>.</summary>
    Footstep,
    /// <summary>A player is out. PlayerId = shooter, TargetId = eliminated player, Extra = hitbox part, Position = break point.</summary>
    PlayerEliminated,
    /// <summary>Paint sprayed a player's mask. TargetId = player, Team = paint, Position = break point, Value = strength 0..1.</summary>
    MaskSprayed,
    /// <summary>The round moved on (briefing → live). Extra = <see cref="Match.MatchPhase"/>.</summary>
    MatchPhaseChanged,
    /// <summary>The round is decided. Extra = <see cref="Match.RoundOutcome"/>.</summary>
    RoundEnded,
    /// <summary>A player took a pickup. TargetId = pickup index, Extra = <see cref="Data.PickupKind"/>, Position = where it was.</summary>
    PickupTaken,
    /// <summary>
    /// A door started opening or closing, or shut. PlayerId = who worked it (−1: nobody), TargetId = leaf, ColliderId = its
    /// collider, Position = the leaf's middle, Surface = what it's made of, Value = how far it carries (m),
    /// Extra = <see cref="Level.DoorMotion"/>.
    /// </summary>
    DoorMoved,
    /// <summary>Retrieve: someone picked the case up. PlayerId = the carrier, Team = their team, Position = where it lay.</summary>
    CaseTaken,
    /// <summary>Retrieve: the carrier went out and the case fell. PlayerId = who carried it, Position = where it lies.</summary>
    CaseDropped,
    /// <summary>Retrieve: the case went out through a way out. PlayerId = the carrier, Extra = the way out's index.</summary>
    CaseExtracted,
    /// <summary>
    /// Hold: who holds the room changed. Extra = <see cref="Match.HoldStatus"/>, Value = seconds held so far, Team = the
    /// attacking side.
    /// </summary>
    HoldChanged,

    /// <summary>
    /// A person's callout key: <see cref="SimEvent.PlayerId"/> who called, <see cref="SimEvent.TargetId"/> the opponent
    /// called out (−1: none in sight), <see cref="SimEvent.Position"/> where they are (or where the caller is looking).
    /// </summary>
    CalledOut,

    /// <summary>
    /// Capture the flag: someone took a flag. PlayerId = who, Team = the flag's side, Position = where it was, Extra = 1 when
    /// it was at its base.
    /// </summary>
    FlagTaken,
    /// <summary>Capture the flag: the carrier went out and the flag fell. PlayerId = who carried it, Team = its side, Position = where it lies.</summary>
    FlagDropped,
    /// <summary>Capture the flag: a flag went home. PlayerId = who sent it (−1: it went by itself), Team = its side, Position = its base.</summary>
    FlagReturned,
    /// <summary>
    /// Capture the flag: a flag was carried home to the other side's base. PlayerId = the carrier, Team = the carrier's side
    /// (who won), Extra = the flag's side, Position = the base.
    /// </summary>
    FlagCaptured,
    /// <summary>VIP escort: the VIP went out through a way out. PlayerId = the VIP, Team = their side, Extra = the way out's index.</summary>
    VipEscaped,
    /// <summary>Someone got into a vehicle. PlayerId = who, TargetId = the vehicle, Extra = the seat, Position = where they sat.</summary>
    VehicleEntered,
    /// <summary>Someone got out of a vehicle (or was put out of it). PlayerId = who, TargetId = the vehicle, Extra = the seat, Position = where they stand.</summary>
    VehicleLeft,

    /// <summary>
    /// Front line: another second of the countdown to go. Extra = the whole seconds left (5, 4, … 1); the go itself is
    /// <see cref="MatchPhaseChanged"/> to live.
    /// </summary>
    CountdownTick,
    /// <summary>
    /// Front line: someone was hit and is on their way back behind their barrier (beside their <see cref="PlayerEliminated"/>).
    /// PlayerId = who hit them (−1: nobody), TargetId = who goes back, Team = their side, Value = how long until they're in
    /// again (s), Position = where they were.
    /// </summary>
    SentBack,
    /// <summary>
    /// Front line: someone's in again behind their barrier, after being sent back or (in a countdown) because a point was
    /// scored. PlayerId = who, Team = their side, Position = where, Value = the way they face (rad), Extra = the tick their
    /// shield runs out on (−1: none).
    /// </summary>
    PlayerBackIn,
    /// <summary>Front line: someone was filled up behind their barrier. PlayerId = who, Extra = the balls they have now.</summary>
    Refilled,
    /// <summary>Front line: someone's low on paint (told once a load). PlayerId = who, Extra = the balls they have left.</summary>
    PaintLow,
    /// <summary>
    /// Front line: a side is standing behind the other's barrier with none of them there. PlayerId = who's doing it, Team =
    /// their side, Value = how long they need (s), Position = the middle of that start area.
    /// </summary>
    HoldStarted,
    /// <summary>Front line: that side's hold was broken short of a point. Team = the side that had it, Value = how long it lasted (s).</summary>
    HoldStopped,
    /// <summary>Front line: a point. PlayerId = who held, Team = their side, Extra = their points now, Value = the other side's.</summary>
    PointScored,
}

public enum FootstepKind : byte
{
    Step,
    Slide,
    Jump,
    Land,
}

public enum DespawnReason : byte
{
    Lifetime,
    OutOfBounds,
    Rest,
    PoolFull,
}

/// <summary>
/// One flat struct for every event type so the queue is a single allocation-free list that can
/// later be serialised for replication. Unused fields keep their defaults.
/// </summary>
public struct SimEvent
{
    public SimEventType Type;
    public int Tick;
    /// <summary>Shooter / actor id. Stress cannons use negative ids.</summary>
    public int PlayerId;
    /// <summary>Hit receiver id (target or, later, player); -1 when none.</summary>
    public int TargetId;
    /// <summary>Static collider id for world hits; -1 when none.</summary>
    public int ColliderId;
    public uint ShotSequence;
    public byte Team;
    public SurfaceId Surface;
    public Vector3 Position;
    public Vector3 Normal;
    public Vector3 Velocity;
    public float Value;
    public int Extra;
    /// <summary>For BallBroke: true when the break counted as a hit on a receiver.</summary>
    public bool Lethal;
}
