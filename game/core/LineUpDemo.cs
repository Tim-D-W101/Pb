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
/// <c>-- --line-up</c> (with <c>--mode=teams --size=4</c>, or <c>--mode=ffa --size=8</c>): the players stood in pairs, one of
/// each side, 10, 30 and 60 m away down the longest clear line the level has, through a camera like yours, and then each of
/// the cast close up: from in front, behind and either side, and their hands on the marker. To see whether a side can be told
/// at a glance, and how the players look close to. Capture it with <c>--write-movie</c>; each picture is held for
/// <c>--line-up=N</c> frames (8 if you don't say) and printed as it comes up.
/// </summary>
public partial class LineUpDemo : Node
{
    /// <summary>How far off the pairs stand (m), and how far to each side of the line (m), so nobody hides anybody.</summary>
    private static readonly (float Away, float Aside)[] Pairs = { (10f, 1.1f), (30f, 1.6f), (60f, 2.4f) };

    /// <summary>The close-ups: how far round the player the camera is (deg, 0 in front, positive to their left), how far off, how high, and how high it looks (m).</summary>
    private static readonly (string Name, float Round_deg, float Away, float Eye, float At)[] Close =
    {
        ("front", 25f, 2.6f, 1.35f, 0.95f), ("back", 205f, 2.6f, 1.45f, 0.95f), ("head", 38f, 0.95f, 1.62f, 1.55f),
        ("hands left", 80f, 0.95f, 1.25f, 1.28f), ("hands right", -70f, 0.95f, 1.25f, 1.28f),
    };

    // Close up, only the one it's of is shown: the camera can be where another stands.
    private readonly List<(string Name, Vector3 Eye, Vector3 At, float Fov, OpponentPawn? Alone)> _views = new();
    private readonly List<(OpponentPawn Pawn, SVector3 At, float Yaw)> _lined = new();
    private readonly List<(OpponentPawn Pawn, SVector3 At, float Yaw)> _apart = new();
    private Camera3D _camera = null!;
    private int _hold = 8;
    private int _frame;
    private int _shown = -1;

    /// <summary>Someone standing still, looking one way.</summary>
    private sealed class Stand : ICommandSource
    {
        public float Yaw;

        public InputCommand Next(int tick, PlayerState me) => new() { Tick = tick, Yaw = Yaw };
    }

    private readonly Dictionary<OpponentPawn, Stand> _stands = new();

    /// <param name="fov">Your own camera's (vertical, deg).</param>
    /// <param name="cast">How many different characters there are.</param>
    public void Start(SimWorld sim, PlayerState you, IReadOnlyList<OpponentPawn> pawns, Hud hud, Node3D viewModel, float fov, float farClip, int cast)
    {
        _hold = Args.Ticks("--line-up", 8) ?? 8;
        hud.Visible = false;
        viewModel.Visible = false;
        List<OpponentPawn> in0 = pawns.Where(p => p.State.Alive && p.State.Team == you.Team).ToList(), in1 = pawns.Where(p => p.State.Alive && p.State.Team != you.Team).ToList();
        if (in0.Count < Pairs.Length)
        {
            // Everyone for themselves (or a small side): whoever's next.
            in0 = pawns.Where((p, i) => p.State.Alive && i % 2 == 0).ToList();
            in1 = pawns.Where((p, i) => p.State.Alive && i % 2 == 1).ToList();
        }

        if (in0.Count < Pairs.Length || in1.Count < Pairs.Length || !Line(sim, you.Position, out SVector3 from, out float yaw))
        {
            GD.PushError($"LINE UP needs {Pairs.Length * 2} other players (--mode=teams --size=4) and a clear 60 m; quitting");
            GetTree().QuitCleanly(1);
            return;
        }

        SVector3 ahead = ViewAngles.FlatForward(yaw), right = new(-ahead.Z, 0f, ahead.X);
        float toYou = yaw + Mathf.Pi;
        for (int i = 0; i < Pairs.Length; i++)
        {
            foreach ((OpponentPawn pawn, float side) in new[] { (in0[i], -1f), (in1[i], 1f) })
            {
                Ground(sim, from + ahead * Pairs[i].Away + right * (Pairs[i].Aside * side), out SVector3 at);
                _lined.Add((pawn, at, toYou + side * 0.35f));
            }
        }

        var eye = new Vector3(0f, sim.Config.Movement.StandEyeHeight, 0f);
        _views.Add(("10, 30 and 60 m", from.ToGodot() + eye, (from + ahead * 30f).ToGodot() + eye * 0.75f, fov, null));

        // Close up: one of each of the cast, well apart, nearer the light than the camera's line. The rest stay where they were.
        for (int k = 0; k < cast; k++)
        {
            OpponentPawn? one = pawns.FirstOrDefault(p => p.State.Alive && p.Visual.Cast == k);
            if (one is null || !Ground(sim, from + ahead * (4f + 6f * k), out SVector3 spot))
            {
                continue;
            }

            _apart.Add((one, spot, toYou));
            foreach ((string name, float round, float away, float up, float look) in Close)
            {
                Vector3 to = ViewAngles.FlatForward(toYou + Mathf.DegToRad(round)).ToGodot();
                _views.Add(($"{(char)('a' + k)} {name}", spot.ToGodot() + to * away + Vector3.Up * up, spot.ToGodot() + Vector3.Up * look, away < 1.5f ? 40f : 45f, one));
            }
        }

        foreach (OpponentPawn pawn in pawns)
        {
            _stands[pawn] = new Stand { Yaw = pawn.State.Yaw };
            pawn.Steer(_stands[pawn]);
        }

        _camera = new Camera3D { Name = "LineUpCamera", Far = farClip, Near = 0.05f };
        AddChild(_camera);
        _camera.MakeCurrent();
        Show(0);
    }

    public override void _Process(double delta)
    {
        if (_views.Count == 0)
        {
            return;
        }

        _frame++;
        if (_frame / _hold is int at && at != _shown)
        {
            if (at >= _views.Count)
            {
                GD.Print("LINE UP done");
                _views.Clear();
                GetTree().QuitCleanly();
                return;
            }

            Show(at);
        }
    }

    private void Show(int view)
    {
        (string name, Vector3 eye, Vector3 at, float fov, OpponentPawn? alone) = _views[view];
        if (_shown < 0 || (_views[_shown].Alone is null) != (alone is null))
        {
            foreach ((OpponentPawn pawn, SVector3 spot, float yaw) in alone is null ? _lined : _apart)
            {
                _stands[pawn].Yaw = yaw;
                pawn.Teleport(spot, yaw);
            }
        }

        foreach (OpponentPawn pawn in _stands.Keys)
        {
            pawn.Visual.Hidden = alone is not null && pawn != alone;
        }

        _shown = view;
        _camera.Fov = fov;
        _camera.GlobalPosition = eye;
        _camera.LookAt(at, Vector3.Up);
        GD.Print($"LINE UP frame {view * _hold}: {name}");
    }

    /// <summary>The clear line nearest <paramref name="near"/> down which both of each pair can be seen, on ground that's nearly level.</summary>
    private static bool Line(SimWorld sim, SVector3 near, out SVector3 from, out float yaw)
    {
        (from, yaw) = (near, 0f);
        for (int ring = 0; ring <= 30; ring++)
        {
            for (int x = -ring; x <= ring; x++)
            {
                for (int z = -ring; z <= ring; z += System.Math.Abs(x) == ring ? 1 : System.Math.Max(1, 2 * ring))
                {
                    if (!Ground(sim, near + new SVector3(x * 4f, 0f, z * 4f), out SVector3 at) || sim.Level?.Bounds.Contains(at + new SVector3(0f, 1f, 0f)) == false)
                    {
                        continue;
                    }

                    for (int i = 0; i < 16; i++)
                    {
                        if (Clear(sim, at, i * Mathf.Pi / 8f))
                        {
                            (from, yaw) = (at, i * Mathf.Pi / 8f);
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private static bool Clear(SimWorld sim, SVector3 from, float yaw)
    {
        SVector3 ahead = ViewAngles.FlatForward(yaw), right = new(-ahead.Z, 0f, ahead.X), eye = from + new SVector3(0f, sim.Config.Movement.StandEyeHeight, 0f);
        foreach ((float away, float aside) in Pairs)
        {
            foreach (float side in new[] { -aside, aside })
            {
                if (!Ground(sim, from + ahead * away + right * side, out SVector3 at) || System.MathF.Abs(at.Y - from.Y) > 0.04f * away ||
                    sim.Level?.Bounds.Contains(at + new SVector3(0f, 1f, 0f)) == false ||
                    sim.Collision.SweepSphere(at + new SVector3(0f, 0.5f, 0f), at + new SVector3(0f, 1.6f, 0f), 0.4f, out _) ||
                    sim.Collision.SweepSphere(eye, at + new SVector3(0f, 1.6f, 0f), 0.05f, out _) || sim.Collision.SweepSphere(eye, at + new SVector3(0f, 0.4f, 0f), 0.05f, out _))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool Ground(SimWorld sim, SVector3 near, out SVector3 at)
    {
        bool hit = sim.Collision.SweepSphere(near + new SVector3(0f, 2.5f, 0f), near - new SVector3(0f, 2.5f, 0f), 0f, out var floor);
        at = hit ? floor.Point : near;
        return hit;
    }
}
