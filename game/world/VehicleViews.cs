using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Ballistics;
using Pb.Game.Core;
using Pb.Sim;
using Pb.Sim.Collision;
using Pb.Sim.Level;
using Pb.Sim.Vehicles;

namespace Pb.Game.World;

/// <summary>
/// The vehicles as you see and walk into them (Phase 5; M5.7 their handling): each a buggy — the model built by
/// tools/art/vehicles (Phase 8), in a paint colour and with a number of its own, its headlamps lit while someone's aboard
/// and its tail lamps as it brakes; or, without the art, one built in code: a tub of panels on a tube frame, a roll cage,
/// two seats, a steering wheel and four wheels on dampers — posed from the sim's <see cref="VehicleSet"/> smoothly between
/// ticks, leaning and pitching as the sim has it. Each wheel rides the ground under it on its spring (found from the drawn
/// pose, so they never float or sink), turns as far as the sim steers it and rolls (or spins, or locks) as the sim has it;
/// the steering wheel turns with the front wheels; the back tyres throw up what they run on (dust, grass, mud, rubber
/// smoke) as they roll and scrub. An <see cref="AnimatableBody3D"/> box moves with each, for walking into. A buggy is drawn
/// on a render layer of its own, so paint that hits it stays on it as it drives off, and paint on the ground never lands on
/// it.
/// </summary>
public partial class VehicleViews : Node3D
{
    /// <summary>The render layer vehicles are drawn on.</summary>
    public const uint RenderLayer = 1u << 5;

    private const float WheelWidth = 0.26f;

    /// <summary>The steering wheel's rim: its radius (m), and the hands' grips on it (rad round from its top, to the right).</summary>
    private const float RimRadius = 0.185f;

    private const float GripAngle = 1.05f;

    /// <summary>The model's hands reach this far round the rim either way (rad) before the wheel slips through them.</summary>
    private const float HandsTurn = 0.8f;

    private readonly List<View> _views = new();
    private VehicleSet? _vehicles;
    private SimWorld? _sim;
    private VehicleViewDef _def = new();
    private Color _dust, _grass, _mud, _smoke;

    /// <summary>The level's vehicle views (one level at a time): the seat camera and the drivers' hands look here.</summary>
    public static VehicleViews? Current { get; private set; }

    /// <summary>On a joining copy driving one: how far off the vehicle it drives is drawn (the last correction, easing out).</summary>
    public Func<int, System.Numerics.Vector3>? DrawnOffset { get; set; }

    public int Count => _views.Count;

    public VehicleViewDef Def => _def;

    private sealed class View
    {
        public required MeshInstance3D Body;

        /// <summary>
        /// Its four wheels drawn at once, and its four dampers (Phase 7). Each used to be a node and a mesh of its own:
        /// sixteen draws a buggy for its wheels alone (two materials, four wheels, and again for their shadows) and as
        /// many for its dampers, which with five buggies in a place was a fifth of everything a phone was asked to draw.
        /// </summary>
        public required MultiMesh Wheels, Dampers;

        /// <summary>The model's suspension arms, an upper and a lower to each wheel; null for the one built in code.</summary>
        public MultiMesh? Arms;

        /// <summary>The model's own material (its paint, number and lamps), and how its lamps were last lit.</summary>
        public ShaderMaterial? Look;
        public float Head = -1f, Tail = -1f;

        /// <summary>Your own hands on the steering wheel, seen from the driver's seat: the left, the right; null without the model.</summary>
        public MeshInstance3D? LeftHand, RightHand;

        /// <summary>How long each back tyre has thrown nothing up (s): its sprays aren't drawn once what they threw has gone.</summary>
        public readonly float[] Quiet = { 60f, 60f };
        public required AnimatableBody3D Wall;
        public required Node3D Steering;
        public readonly GpuParticles3D[] Dust = new GpuParticles3D[2];
        public readonly GpuParticles3D[] Bits = new GpuParticles3D[2];
        public readonly string[] Spray = { "-", "-" };
        public readonly float[] Spin = new float[VehicleState.WheelCount];
        public readonly float[] PreviousSpin = new float[VehicleState.WheelCount];
        public Transform3D Previous, Current;
    }

    public void Build(SimWorld sim, LevelLayout level, MaterialLibrary materials, VehicleViewDef? def = null)
    {
        Current = this;
        _sim = sim;
        _vehicles = sim.Vehicles;
        _def = def ?? new VehicleViewDef { SteeringRatio = 4.5f, SprayAmount = 32, SprayLifetime_s = 1f, DustFull_mps = 10f, ScrubFull_mps = 5f };
        _dust = Color.FromHtml(_def.DustColor);
        _grass = Color.FromHtml(_def.GrassColor);
        _mud = Color.FromHtml(_def.MudColor);
        _smoke = Color.FromHtml(_def.SmokeColor);
        int Material(string id, string fallback)
        {
            foreach (KitMaterial m in level.Materials)
            {
                if (m.Id == id)
                {
                    return m.Index;
                }
            }

            return id == fallback ? level.GroundMaterial.Index : Material(fallback, fallback);
        }

        int paint = Material("steel_yellow", "steel_painted"), frame = Material("steel_painted", "steel_painted");
        int rubber = Material("tyre_rubber", "steel_painted"), hub = Material("steel_galvanised", "steel_painted");
        int seat = Material("plastic_black", "steel_painted"), floor = Material("car_body", "steel_painted");
        var meshes = new Dictionary<string, (Mesh Body, Mesh Wheel, Mesh Steering, Mesh Damper)>(StringComparer.Ordinal);
        VehicleModel? model = VehicleModel.Load(_def.Model, "body", "wheel", "steering", "damper", "arm", "hand");
        // What isn't painted a colour of its own (the wheels, arms and dampers) is one material for them all.
        ShaderMaterial? plain = model?.Material(Colors.White);
        Texture2D soft = SoftDot();
        for (int i = 0; i < _vehicles.Count; i++)
        {
            VehicleParams p = _vehicles[i].Params;
            if (!meshes.TryGetValue(p.Id, out var mesh))
            {
                mesh = model is not null
                    ? (model.Part("body")!, model.Part("wheel")!, model.Part("steering")!, model.Part("damper")!)
                    : (BuildBody(p, materials, paint, frame, seat, floor), BuildWheel(p, materials, rubber, hub), BuildSteering(materials, frame, seat),
                        BuildDamper(materials, frame, hub));
                meshes[p.Id] = mesh;
            }

            ShaderMaterial? look = model?.Material(_def.PaintColors.Count > 0 ? Color.FromHtml(_def.PaintColors[i % _def.PaintColors.Count]) : Colors.White, i % 16);
            var body = new MeshInstance3D { Name = $"Vehicle{i}", Mesh = mesh.Body, Layers = RenderLayer, MaterialOverride = look };
            AddChild(body);
            float bottom = 0.15f;
            var wall = new AnimatableBody3D { Name = $"VehicleBody{i}", SyncToPhysics = false, TopLevel = true };
            wall.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(p.Width, p.SideHeight - bottom, p.Length) },
                Position = new Vector3(0f, (p.SideHeight + bottom) * 0.5f, 0f),
            });
            AddChild(wall);
            var steering = new Node3D { Name = "Steering", Transform = SteeringFrame(p) };
            // (The steering wheel is inside the cage, over the floor pan: no shadow of its own.)
            steering.AddChild(new MeshInstance3D
            {
                Name = "Wheel", Mesh = mesh.Steering, Layers = RenderLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = plain,
            });
            body.AddChild(steering);
            // Its wheels and its dampers, each four placed in the body's frame and drawn at once. Their box is where the
            // wheels can be on their springs, so it needn't be worked out again every frame they turn.
            var reach = new Godot.Aabb(new Vector3(-p.Width * 0.5f - 0.3f, -0.3f, -p.Wheelbase * 0.5f - p.WheelRadius - 0.2f),
                new Vector3(p.Width + 0.6f, p.MountHeight + 0.9f, p.Wheelbase + 2f * p.WheelRadius + 0.4f));
            var wheels = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh.Wheel, InstanceCount = VehicleState.WheelCount, CustomAabb = reach,
            };
            var dampers = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh.Damper, InstanceCount = VehicleState.WheelCount, CustomAabb = reach,
            };
            body.AddChild(new MultiMeshInstance3D { Name = "Wheels", Multimesh = wheels, Layers = RenderLayer, MaterialOverride = plain });
            // (A damper is a thin strut up under the arch: its shadow was never seen.)
            body.AddChild(new MultiMeshInstance3D
            {
                Name = "Dampers", Multimesh = dampers, Layers = RenderLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = plain,
            });
            var view = new View { Body = body, Wall = wall, Steering = steering, Wheels = wheels, Dampers = dampers, Look = look };
            if (model is not null)
            {
                view.Arms = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = model.Part("arm"), InstanceCount = 2 * VehicleState.WheelCount, CustomAabb = reach,
                };
                body.AddChild(new MultiMeshInstance3D
                {
                    Name = "Arms", Multimesh = view.Arms, Layers = RenderLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = plain,
                });
                view.LeftHand = Hand("LeftHand", model, plain!);
                view.RightHand = Hand("RightHand", model, plain!);
                body.AddChild(view.LeftHand);
                body.AddChild(view.RightHand);
            }

            for (int k = 0; k < 2; k++)
            {
                view.Dust[k] = Spray(soft, bits: false);
                view.Bits[k] = Spray(soft, bits: true);
                AddChild(view.Dust[k]);
                AddChild(view.Bits[k]);
            }

            _views.Add(view);
        }

        Capture();
        Capture();
        Place(1f, 0f);
    }

    public override void _ExitTree()
    {
        if (Current == this)
        {
            Current = null;
        }
    }

    /// <summary>After each sim step: the poses to draw between, the wheels' turn, and the walking boxes where the vehicles now are.</summary>
    public void Capture()
    {
        if (_vehicles is null || _sim is null)
        {
            return;
        }

        float dt = _sim.Dt;
        for (int i = 0; i < _views.Count; i++)
        {
            VehicleState v = _vehicles[i];
            View view = _views[i];
            view.Previous = view.Current;
            view.Current = Pose(v);
            bool remote = _sim.Role == SimRole.Client && _sim.PredictedVehicle != i;
            for (int w = 0; w < VehicleState.WheelCount; w++)
            {
                view.PreviousSpin[w] = view.Spin[w];
                // Where the sim steps it, its own wheels' turn; one drawn from the server's, rolling with the ground (and
                // the back ones spinning faster as the engine pushes and they slide).
                float rate = remote
                    ? v.Speed / v.Params.WheelRadius + (w >= 2 && v.Drive > 0.05f ? v.Slide[w] * MathF.Sign(v.Speed + 0.01f) / v.Params.WheelRadius : 0f)
                    : v.SpinRate[w];
                view.Spin[w] += rate * dt;
            }

            view.Wall.GlobalTransform = view.Current;
        }
    }

    /// <summary>The node a splat on this paint collider should stick to (a vehicle's body), or null for anything else.</summary>
    public SplatAnchor? AnchorOf(int colliderId)
    {
        if (_sim is null || colliderId < 0 || colliderId >= _sim.Collision.Colliders.Count)
        {
            return null;
        }

        string name = _sim.Collision.Colliders[colliderId].Name;
        if (!name.StartsWith("vehicle#", StringComparison.Ordinal))
        {
            return null;
        }

        int end = name.IndexOf(':');
        return int.TryParse(name.AsSpan(8, (end < 0 ? name.Length : end) - 8), out int i) && i >= 0 && i < _views.Count
            ? new SplatAnchor(_views[i].Body, _views[i].Look is null ? 0f : _def.SplatReach_m, RenderLayer)
            : null;
    }

    /// <summary>How much vehicle <paramref name="i"/>'s tyres are throwing up this frame (the most of any spray, 0 … 1).</summary>
    public float Spraying(int i)
    {
        if (i < 0 || i >= _views.Count)
        {
            return 0f;
        }

        float most = 0f;
        foreach (GpuParticles3D spray in _views[i].Dust)
        {
            most = MathF.Max(most, spray.AmountRatio);
        }

        foreach (GpuParticles3D spray in _views[i].Bits)
        {
            most = MathF.Max(most, spray.AmountRatio);
        }

        return most;
    }

    /// <summary>Where vehicle <paramref name="i"/> is drawn this frame.</summary>
    public Transform3D Drawn(int i) => i >= 0 && i < _views.Count ? _views[i].Body.GlobalTransform : Transform3D.Identity;

    /// <summary>
    /// Where vehicle <paramref name="i"/> is drawn <paramref name="alpha"/> of the way from the last tick to this one: the
    /// same as <see cref="Drawn"/> once this frame's been placed, whichever of them is asked first (a seat's view, a
    /// driver's body).
    /// </summary>
    public Transform3D Drawn(int i, float alpha)
    {
        if (i < 0 || i >= _views.Count)
        {
            return Transform3D.Identity;
        }

        View view = _views[i];
        Transform3D drawn = view.Previous.IsEqualApprox(view.Current) ? view.Current : view.Previous.InterpolateWith(view.Current, alpha);
        if (DrawnOffset is { } offset)
        {
            drawn.Origin += offset(i).ToGodot();
        }

        return drawn;
    }

    /// <summary>
    /// Where the driver's hands hold vehicle <paramref name="i"/>'s steering wheel this frame (at ten to two, turning with
    /// it), and which way its column points (down and ahead, away from the driver).
    /// </summary>
    public bool Grips(int i, float alpha, out Vector3 left, out Vector3 right, out Vector3 column)
    {
        left = right = column = Vector3.Zero;
        if (i < 0 || i >= _views.Count || _vehicles is null)
        {
            return false;
        }

        VehicleState v = _vehicles[i];
        // The rim lies in the wheel's x-z plane; its top is toward −z (up and ahead, the column tilted back). The hands go
        // round with it so far, then let it slip through: a full lock would have them crossed over and upside down.
        Transform3D wheel = Drawn(i, alpha) * SteeringFrame(v.Params) * new Transform3D(new Basis(Vector3.Up, HandsRound(v)), Vector3.Zero);
        left = wheel * OnRim(-1f);
        right = wheel * OnRim(1f);
        column = -wheel.Basis.Y.Normalized();
        return true;
    }

    /// <summary>How far round the rim the hands have gone with the wheel (rad, positive to the left).</summary>
    private float HandsRound(VehicleState v) => HandsTurn * MathF.Tanh(v.Steer * _def.SteeringRatio / HandsTurn);

    /// <summary>A hand's grip on the rim in the wheel's frame: <paramref name="side"/> −1 the left, 1 the right.</summary>
    private static Vector3 OnRim(float side) => new(side * MathF.Sin(GripAngle) * RimRadius, 0f, -MathF.Cos(GripAngle) * RimRadius);

    /// <summary>
    /// Your own hands on vehicle <paramref name="i"/>'s steering wheel as you see them from the driver's seat: the left
    /// while you drive, the right too while the marker's on its sling. −1 for no vehicle. Nothing without the model.
    /// </summary>
    public void ShowHands(int i, bool left, bool right)
    {
        for (int k = 0; k < _views.Count; k++)
        {
            View view = _views[k];
            if (view.LeftHand is null || view.RightHand is null || _vehicles is null)
            {
                continue;
            }

            view.LeftHand.Visible = k == i && left;
            view.RightHand.Visible = k == i && right;
            if (k == i)
            {
                view.LeftHand.Transform = HandFrame(_vehicles[k], -1f);
                view.RightHand.Transform = HandFrame(_vehicles[k], 1f);
            }
        }
    }

    /// <summary>
    /// A hand on the rim in the body's frame (the model's right hand, mirrored for the left): closed round the rim where
    /// it holds it, rolled about it so the forearm comes back toward the driver's elbow.
    /// </summary>
    private Transform3D HandFrame(VehicleState v, float side)
    {
        VehicleParams p = v.Params;
        Transform3D wheel = SteeringFrame(p) * new Transform3D(new Basis(Vector3.Up, HandsRound(v)), Vector3.Zero);
        Vector3 grip = wheel * OnRim(side);
        // The hand's frame: x along the rim, −z out from the wheel's middle, y up the column to the driver.
        Vector3 outward = (grip - wheel.Origin).Normalized(), up = wheel.Basis.Y.Normalized();
        Vector3 rim = outward.Cross(up);
        var hand = new Basis(rim, up, -outward);
        SeatParams seat = p.Seats[p.DriverSeat];
        var elbow = new Vector3(seat.At.X + side * _def.Elbow_m[0], seat.At.Y + _def.Elbow_m[1], -seat.At.Z + _def.Elbow_m[2]);
        // Where the elbow is about the rim (from up the column round toward the wheel's middle), and where the model's is.
        Vector3 to = hand.Inverse() * (elbow - grip);
        float roll = Mathf.Clamp(Mathf.Atan2(to.Z, to.Y) - ModelForearm, -HandsRoll, HandsRoll);
        return new Transform3D(new Basis(rim, roll) * hand * Basis.FromScale(new Vector3(side, 1f, 1f)), grip);
    }

    /// <summary>The way the model's forearm leaves the rim (rad from up the column toward the wheel's middle), and the most a hand rolls about the rim.</summary>
    private const float ModelForearm = 0.81f, HandsRoll = 0.6f;

    private static MeshInstance3D Hand(string name, VehicleModel model, Material look) => new()
    {
        Name = name, Mesh = model.Part("hand"), MaterialOverride = look, Layers = RenderLayer, Visible = false,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    public override void _Process(double delta) => Place((float)Engine.GetPhysicsInterpolationFraction(), (float)delta);

    private void Place(float alpha, float dt)
    {
        if (_vehicles is null || _sim is null)
        {
            return;
        }

        for (int i = 0; i < _views.Count; i++)
        {
            View view = _views[i];
            VehicleState v = _vehicles[i];
            VehicleParams p = v.Params;
            Transform3D drawn = Drawn(i, alpha);
            view.Body.GlobalTransform = drawn;
            Vector3 up = drawn.Basis.Y.Normalized();
            float reach = p.RestLength + p.WheelRadius, most = p.StaticCompression + p.BumpTravel;
            for (int w = 0; w < VehicleState.WheelCount; w++)
            {
                // The wheel on its spring, where the ground under it is as drawn (hanging, off the ground).
                Vector3 mount = drawn * new Vector3((w % 2 == 0 ? -0.5f : 0.5f) * p.Track, p.MountHeight, (w < 2 ? -0.5f : 0.5f) * p.Wheelbase);
                float pressed = 0f;
                SurfaceId surface = default;
                Vector3 contact = mount - up * reach;
                bool touching = _sim.Collision.SweepSphere(mount.ToSim(), (mount - up * reach).ToSim(), 0f, out SweepHit hit, includeDynamic: false);
                if (touching)
                {
                    pressed = Mathf.Clamp(p.RestLength - (hit.T * reach - p.WheelRadius), 0f, most);
                    surface = hit.Surface;
                    contact = hit.Point.ToGodot();
                }

                // The wheel at its hub, steered if it's a front one, and turned: rolling forward (−Z) turns the top of the
                // wheel ahead, a negative turn about +X.
                Vector3 hubAt = WheelAt(p, w, pressed);
                float spin = Mathf.Lerp(view.PreviousSpin[w], view.Spin[w], alpha);
                Basis turned = new Basis(Vector3.Up, w < 2 ? v.Steer : 0f) * new Basis(Vector3.Right, -spin);
                if (view.Arms is { } arms)
                {
                    // The model's wheel has its face to the right: turned about for the left side.
                    turned = w % 2 == 0 ? turned * new Basis(Vector3.Up, Mathf.Pi) : turned;
                    arms.SetInstanceTransform(2 * w, ArmFrame(w, hubAt, -1f));
                    arms.SetInstanceTransform(2 * w + 1, ArmFrame(w, hubAt, 1f));
                }

                view.Wheels.SetInstanceTransform(w, new Transform3D(turned, hubAt));
                if (DamperFrame(p, w, hubAt) is { } strut)
                {
                    view.Dampers.SetInstanceTransform(w, strut);
                }

                if (w >= 2)
                {
                    Spray(view, w - 2, v, surface, contact, drawn.Basis, touching, dt);
                }
            }

            // The steering wheel turns with the front wheels (positive steer, to the left: anticlockwise to the driver).
            view.Steering.Transform = SteeringFrame(p) * new Transform3D(new Basis(Vector3.Up, v.Steer * _def.SteeringRatio), Vector3.Zero);
            Light(view, v);
        }
    }

    /// <summary>The model's lamps: the headlamps and a low tail lamp while there's anyone aboard, the tail lamps up as it brakes.</summary>
    private void Light(View view, VehicleState v)
    {
        if (view.Look is null)
        {
            return;
        }

        bool aboard = false;
        foreach (int who in v.Occupants)
        {
            aboard |= who >= 0;
        }

        float head = aboard ? _def.HeadLampGlow : 0f;
        float tail = !aboard ? 0f : v.Braking > 0.05f || v.Handbrake ? _def.BrakeLampGlow : _def.TailLampGlow;
        if (head != view.Head || tail != view.Tail)
        {
            view.Look.SetShaderParameter("head_lamps", view.Head = head);
            view.Look.SetShaderParameter("tail_lamps", view.Tail = tail);
        }
    }

    /// <summary>
    /// A suspension arm of the model in the body's frame, from its pivots on the frame out to the wheel's hub, the upper
    /// (<paramref name="level"/> 1) or the lower (−1), drawn out to reach it as the wheel rides up and down.
    /// </summary>
    private Transform3D ArmFrame(int w, Vector3 hub, float level)
    {
        float side = w % 2 == 0 ? -1f : 1f, lift = level * _def.ArmSpread_m;
        var pivot = new Vector3(side * _def.ArmPivot_m[0], _def.ArmPivot_m[1] + lift, hub.Z);
        Vector3 along = hub + new Vector3(-side * _def.ArmPivot_m[2], lift, 0f) - pivot;
        float length = along.Length();
        Vector3 x = along / length, z = x.Cross(Vector3.Up).Normalized();
        return new Transform3D(new Basis(x * (length / _def.ArmLength_m), z.Cross(x), z), pivot);
    }

    /// <summary>Wheel <paramref name="w"/>'s middle in the body's frame with its spring pressed <paramref name="pressed"/> m.</summary>
    private static Vector3 WheelAt(VehicleParams p, int w, float pressed)
    {
        float side = w % 2 == 0 ? -1f : 1f;
        return new Vector3(side * (p.Width * 0.5f - WheelWidth * 0.5f + 0.02f), p.MountHeight - (p.RestLength - pressed), (w < 2 ? -0.5f : 0.5f) * p.Wheelbase);
    }

    /// <summary>
    /// A damper's place in the body's frame, from under the wheel's arch down to its hub (a strut, stretched as the
    /// wheel drops); null if the two meet.
    /// </summary>
    private static Transform3D? DamperFrame(VehicleParams p, int w, Vector3 hub)
    {
        float side = w % 2 == 0 ? -1f : 1f;
        var top = new Vector3(side * (p.Width * 0.5f - 0.36f), p.MountHeight + 0.24f, hub.Z + (w < 2 ? 0.06f : -0.06f));
        Vector3 bottom = hub + new Vector3(-side * 0.1f, 0f, 0f);
        Vector3 along = top - bottom;
        float length = along.Length();
        if (length < 1e-3f)
        {
            return null;
        }

        Vector3 y = along / length;
        Vector3 x = Mathf.Abs(y.Dot(Vector3.Forward)) < 0.9f ? y.Cross(Vector3.Forward).Normalized() : y.Cross(Vector3.Right).Normalized();
        Vector3 z = x.Cross(y);
        return new Transform3D(new Basis(x, y * length, z), (top + bottom) * 0.5f);
    }

    /// <summary>
    /// What back tyre <paramref name="k"/> throws up this frame: dust off dry loose ground as it rolls, and whatever the
    /// ground is (dust, grass, mud, rubber smoke) as it scrubs.
    /// </summary>
    private void Spray(View view, int k, VehicleState v, SurfaceId surface, Vector3 contact, Basis basis, bool touching, float dt)
    {
        GpuParticles3D dust = view.Dust[k], bits = view.Bits[k];
        string name = touching && surface.Value < _sim!.Config.Surfaces.Count ? _sim.Config.Surfaces.Names[surface.Value] : "";
        string kind = _def.Spray.TryGetValue(name, out string? s) ? s : "";
        if (kind != view.Spray[k])
        {
            view.Spray[k] = kind;
            Color color = kind switch { "grass" => _grass, "mud" => _mud, "smoke" => _smoke, _ => _dust };
            ((ParticleProcessMaterial)dust.ProcessMaterial).Color = color with { A = kind == "smoke" ? 0.5f : 0.55f };
            ((ParticleProcessMaterial)bits.ProcessMaterial).Color = color;
        }

        float speed = MathF.Abs(v.Speed);
        float rolling = Mathf.SmoothStep(_def.DustFrom_mps, _def.DustFull_mps, speed);
        float scrub = Mathf.SmoothStep(_def.ScrubFrom_mps, _def.ScrubFull_mps, v.Slide[k + 2]);
        (float d, float b) = kind switch
        {
            "dust" => (0.6f * rolling + scrub, 0.6f * scrub),
            "grass" => (0f, scrub),
            "mud" => (0f, scrub + 0.3f * rolling),
            "smoke" => (scrub, 0f),
            _ => (0f, 0f),
        };

        var at = new Transform3D(basis.Orthonormalized(), contact + basis.Y.Normalized() * 0.1f);
        dust.GlobalTransform = at;
        bits.GlobalTransform = at;
        dust.AmountRatio = Mathf.Clamp(d, 0f, 1f);
        bits.AmountRatio = Mathf.Clamp(b, 0f, 1f);
        // A tyre that has thrown nothing up for as long as a puff lasts has nothing in the air: its sprays aren't drawn
        // (a parked buggy's four were, each a draw of nothing).
        view.Quiet[k] = d > 0f || b > 0f ? 0f : view.Quiet[k] + dt;
        dust.Visible = bits.Visible = view.Quiet[k] <= _def.SprayLifetime_s + 0.25f;
    }

    /// <summary>A spray of soft puffs (dust, smoke) or small bits (stones, grass, mud) thrown up and back off a tyre.</summary>
    private GpuParticles3D Spray(Texture2D soft, bool bits)
    {
        var grow = new Curve();
        grow.AddPoint(new Vector2(0f, bits ? 1f : 0.35f));
        grow.AddPoint(new Vector2(1f, bits ? 0.8f : 1.6f));
        var fade = new Gradient();
        fade.SetColor(0, new Color(1f, 1f, 1f, 1f));
        fade.SetColor(1, new Color(1f, 1f, 1f, 0f));
        var process = new ParticleProcessMaterial
        {
            // Up and back off the tyre (the body's +Z is behind it).
            Direction = new Vector3(0f, bits ? 0.8f : 0.5f, 1f),
            Spread = bits ? 28f : 45f,
            InitialVelocityMin = bits ? 2.2f : 0.5f,
            InitialVelocityMax = bits ? 4.8f : 1.6f,
            Gravity = bits ? new Vector3(0f, -9.8f, 0f) : new Vector3(0f, 0.25f, 0f),
            DampingMin = bits ? 0.1f : 1.4f,
            DampingMax = bits ? 0.4f : 2.4f,
            ScaleMin = bits ? 0.5f : 0.7f,
            ScaleMax = bits ? 1.2f : 1.3f,
            ScaleCurve = new CurveTexture { Curve = grow },
            ColorRamp = new GradientTexture1D { Gradient = fade },
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.12f,
            Color = _dust,
        };
        var look = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            VertexColorUseAsAlbedo = true,
            AlbedoTexture = soft,
            ShadingMode = bits ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
            DisableReceiveShadows = true,
        };
        float size = bits ? 0.07f : 0.7f;
        return new GpuParticles3D
        {
            Name = bits ? "Bits" : "Dust",
            Amount = _def.SprayAmount,
            Lifetime = bits ? _def.SprayLifetime_s * 0.6f : _def.SprayLifetime_s,
            Randomness = 0.5f,
            LocalCoords = false,
            ProcessMaterial = process,
            DrawPass1 = new QuadMesh { Size = new Vector2(size, size), Material = look },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Godot.Aabb(new Vector3(-12f, -4f, -12f), new Vector3(24f, 10f, 24f)),
            AmountRatio = 0f,
            Emitting = true,
        };
    }

    /// <summary>A round, soft-edged dot for the spray.</summary>
    private static Texture2D SoftDot()
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(1f, 1f, 1f, 1f));
        gradient.SetColor(1, new Color(1f, 1f, 1f, 0f));
        return new GradientTexture2D
        {
            Gradient = gradient, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
            Width = 64, Height = 64,
        };
    }

    private static Transform3D Pose(VehicleState v)
    {
        System.Numerics.Quaternion q = v.Orientation;
        return new Transform3D(new Basis(new Quaternion(q.X, q.Y, q.Z, q.W)), v.Position.ToGodot());
    }

    /// <summary>The steering wheel's frame in the body's: before the driver's seat, its column tilted back toward them.</summary>
    private static Transform3D SteeringFrame(VehicleParams p)
    {
        SeatParams driver = p.Seats[p.DriverSeat];
        var at = new Vector3(driver.At.X, driver.At.Y, -driver.At.Z) + new Vector3(0f, 0.42f, -0.48f);
        return new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(62f)), at);
    }

    /// <summary>
    /// The buggy in its own frame (x right, y up, ahead −Z, its point on the ground under its middle): a floor pan and a
    /// tub of panels up the sides, a nose and an engine deck, a tube frame and a roll cage, two seats where the sim
    /// has them and a column up to the steering wheel before the driver's.
    /// </summary>
    private static ArrayMesh BuildBody(VehicleParams p, MaterialLibrary materials, int paint, int frame, int seat, int floor)
    {
        var shape = new ShapeMesh();
        shape.Place(Transform3D.Identity, p.SideHeight + 0.7f);
        float w = p.Width, l = p.Length, h = p.SideHeight, f = p.Floor, r = p.WheelRadius;
        float halfW = w * 0.5f, halfL = l * 0.5f;
        // The tub: a floor pan, panels up each side between the wheels, a nose and a deck over the engine at the back.
        shape.Box(floor, new Vector3(0f, f, 0f), new Vector3(w - 0.32f, 0.05f, l - 0.4f));
        foreach (float side in new[] { -1f, 1f })
        {
            shape.Box(paint, new Vector3(side * (halfW - 0.2f), (f + h) * 0.5f + 0.02f, 0.05f), new Vector3(0.05f, h - f, p.Wheelbase - 0.85f));
            // Sills under the doors' gap and arches over the wheels (clear of them at full bump).
            shape.Box(paint, new Vector3(side * (halfW - 0.2f), f + 0.08f, 0f), new Vector3(0.12f, 0.16f, l - 0.6f));
            foreach (float end in new[] { -1f, 1f })
            {
                var arch = new Vector3(side * (halfW - WheelWidth * 0.5f + 0.02f), r * 2f + 0.06f + p.BumpTravel * 0.5f, end * p.Wheelbase * 0.5f);
                shape.Box(paint, arch, new Vector3(WheelWidth + 0.1f, 0.04f, r * 2.2f));
            }
        }

        shape.Box(paint, new Vector3(0f, f + 0.32f, -halfL + 0.36f), new Vector3(w - 0.5f, 0.5f, 0.72f));
        shape.Box(paint, new Vector3(0f, f + 0.42f, -halfL + 0.85f), new Vector3(w - 0.46f, 0.08f, 0.5f), new Basis(Vector3.Right, -0.35f));
        shape.Box(paint, new Vector3(0f, f + 0.4f, halfL - 0.42f), new Vector3(w - 0.42f, 0.62f, 0.84f));
        shape.Box(frame, new Vector3(0f, f + 0.74f, halfL - 0.42f), new Vector3(w - 0.6f, 0.06f, 0.7f));
        // Bumpers, front and back.
        shape.Bar(frame, new Vector3(-halfW + 0.25f, 0.42f, -halfL - 0.02f), new Vector3(halfW - 0.25f, 0.42f, -halfL - 0.02f), 0.08f, 0.08f);
        shape.Bar(frame, new Vector3(-halfW + 0.25f, 0.42f, halfL + 0.02f), new Vector3(halfW - 0.25f, 0.42f, halfL + 0.02f), 0.08f, 0.08f);

        // The roll cage: a hoop behind the seats, two bars up from the nose, rails over the top and along each side.
        float top = h + 0.68f, behind = 0.5f, ahead = -0.55f;
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * (halfW - 0.24f);
            shape.Rod(frame, new Vector3(x, f, behind), new Vector3(x * 0.92f, top, behind), 0.03f);
            shape.Rod(frame, new Vector3(x, f + 0.45f, ahead - 0.3f), new Vector3(x * 0.92f, top, ahead), 0.03f);
            shape.Rod(frame, new Vector3(x * 0.92f, top, ahead), new Vector3(x * 0.92f, top, behind), 0.03f);
            shape.Rod(frame, new Vector3(x, h - 0.05f, ahead - 0.2f), new Vector3(x, h - 0.05f, behind), 0.025f);
            // Bracing from the hoop down to the engine deck.
            shape.Rod(frame, new Vector3(x * 0.92f, top, behind), new Vector3(x * 0.8f, f + 0.7f, halfL - 0.2f), 0.025f);
        }

        shape.Rod(frame, new Vector3(-(halfW - 0.24f) * 0.92f, top, behind), new Vector3((halfW - 0.24f) * 0.92f, top, behind), 0.03f);
        shape.Rod(frame, new Vector3(-(halfW - 0.24f) * 0.92f, top, ahead), new Vector3((halfW - 0.24f) * 0.92f, top, ahead), 0.03f);

        // The seats, where the sim seats people (x right, z ahead → −Z here), and the column before the driver's.
        foreach (SeatParams s in p.Seats)
        {
            var at = new Vector3(s.At.X, s.At.Y, -s.At.Z);
            shape.Pillow(seat, at + new Vector3(0f, -0.04f, 0.02f), new Vector3(0.5f, 0.12f, 0.5f), Basis.Identity, 6f);
            shape.Pillow(seat, at + new Vector3(0f, 0.3f, 0.27f), new Vector3(0.5f, 0.62f, 0.12f), new Basis(Vector3.Right, -0.18f), 6f);
            if (s.Drives)
            {
                Vector3 hubAt = at + new Vector3(0f, 0.42f, -0.48f);
                shape.Rod(frame, hubAt + new Vector3(0f, -0.03f, -0.04f), hubAt + new Vector3(0f, -0.32f, -0.42f), 0.022f);
            }
        }

        var mesh = new ArrayMesh();
        shape.Commit(mesh, m => materials[m]);
        return mesh;
    }

    /// <summary>The steering wheel about its column (along y): a rim, a padded hub and three spokes.</summary>
    private static ArrayMesh BuildSteering(MaterialLibrary materials, int frame, int grip)
    {
        var shape = new ShapeMesh();
        shape.Place(Transform3D.Identity, 0.4f);
        shape.Lathe(grip, Vector3.Zero, Basis.Identity, new[]
        {
            new Vector2(RimRadius - 0.018f, -0.015f), new Vector2(RimRadius + 0.016f, 0f), new Vector2(RimRadius - 0.018f, 0.015f),
            new Vector2(RimRadius - 0.03f, 0f), new Vector2(RimRadius - 0.018f, -0.015f),
        }, 18);
        shape.Cylinder(grip, new Vector3(0f, 0.01f, 0f), Basis.Identity, 0.045f, 0.04f, 10);
        for (int k = 0; k < 3; k++)
        {
            float a = Mathf.Pi + k * Mathf.Tau / 3f; // one down, two up to the sides
            shape.Rod(frame, Vector3.Zero, new Vector3(Mathf.Sin(a) * (RimRadius - 0.02f), 0f, -Mathf.Cos(a) * (RimRadius - 0.02f)), 0.012f);
        }

        var mesh = new ArrayMesh();
        shape.Commit(mesh, m => materials[m]);
        return mesh;
    }

    /// <summary>A damper one metre long along y about its middle (stretched to fit): a fat body over a thin rod.</summary>
    private static ArrayMesh BuildDamper(MaterialLibrary materials, int body, int rod)
    {
        var shape = new ShapeMesh();
        shape.Place(Transform3D.Identity, 1f);
        shape.Cylinder(body, new Vector3(0f, 0.2f, 0f), Basis.Identity, 0.04f, 0.6f, 8);
        shape.Cylinder(rod, new Vector3(0f, -0.25f, 0f), Basis.Identity, 0.016f, 0.5f, 6);
        var mesh = new ArrayMesh();
        shape.Commit(mesh, m => materials[m]);
        return mesh;
    }

    /// <summary>A wheel about its own axle (along X): a tyre with a tread, a hub, at its middle.</summary>
    private static ArrayMesh BuildWheel(VehicleParams p, MaterialLibrary materials, int rubber, int hub)
    {
        var shape = new ShapeMesh();
        float r = p.WheelRadius, half = WheelWidth * 0.5f;
        shape.Place(Transform3D.Identity, r * 2f);
        var axle = new Basis(Vector3.Forward, Mathf.Pi * 0.5f);
        shape.Lathe(rubber, Vector3.Zero, axle, new[]
        {
            new Vector2(r * 0.55f, -half), new Vector2(r * 0.9f, -half), new Vector2(r, -half * 0.7f), new Vector2(r, half * 0.7f),
            new Vector2(r * 0.9f, half), new Vector2(r * 0.55f, half),
        }, 18);
        shape.Cylinder(hub, Vector3.Zero, axle, r * 0.56f, WheelWidth * 0.8f, 12);
        // Tread blocks across the tyre, so you see it roll.
        for (int k = 0; k < 12; k++)
        {
            float a = Mathf.Tau * k / 12f;
            var at = new Vector3(0f, Mathf.Sin(a) * r, Mathf.Cos(a) * r);
            shape.Box(rubber, at, new Vector3(WheelWidth * 0.9f, 0.035f, 0.07f), new Basis(Vector3.Right, -a));
        }

        var mesh = new ArrayMesh();
        shape.Commit(mesh, m => materials[m]);
        return mesh;
    }
}
