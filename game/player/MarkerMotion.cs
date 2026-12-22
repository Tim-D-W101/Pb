using System;
using System.Numerics;

namespace Pb.Game.Player;

/// <summary>
/// How your marker moves in your hands in first person (presentation.jsonc "viewModel" → "motion"): it trails a turn a
/// little, bobs with your steps, floats and dips when you jump and land, and kicks when you fire. It only moves the drawn
/// marker: where you look, and where the ball goes, never change. Plain arithmetic, the same at any frame rate; tested.
/// </summary>
public sealed class MarkerMotion
{
    /// <param name="Trail_s">Turning, the marker is this far behind the look...</param>
    /// <param name="TrailMost_deg">... but never more than this...</param>
    /// <param name="TrailSettle_s">... and it comes back in about this long.</param>
    /// <param name="TrailShift_mpdeg">It shifts across the view this much for each degree it trails by.</param>
    /// <param name="Step_m">One step: the marker rises and falls once a step, and goes side to side once every two.</param>
    /// <param name="StepFull_mps">The bob is whole from this speed (less, slower; up to a quarter more, faster).</param>
    /// <param name="Float_mpmps">In the air it lags behind your rise and fall by this much for each m/s...</param>
    /// <param name="FloatMost_m">... up to this.</param>
    /// <param name="Dip_m">Landing at <paramref name="DipFull_mps"/> or faster, it dips by this much.</param>
    /// <param name="Settle_s">How quickly it comes back from those.</param>
    /// <param name="KickBack_m">Each ball kicks it back by this, its nose up and over by the angles, and it's back within the time.</param>
    public readonly record struct Rules(
        float Trail_s, float TrailMost_deg, float TrailSettle_s, float TrailShift_mpdeg,
        float Step_m, float StepFull_mps, float BobSide_m, float BobUp_m, float BobRoll_deg,
        float Float_mpmps, float FloatMost_m, float Dip_m, float DipFull_mps, float Settle_s,
        float KickBack_m, float KickUp_deg, float KickRoll_deg, float KickRecover_s);

    private readonly Rules _rules;
    private Vector2 _trail;
    private float _steps;
    private float _stepping;
    private float _up;
    private float _upSpeed;
    private float _kick;
    private float _kickSide = 1f;
    private bool _grounded = true;
    private float _falling;

    public MarkerMotion(Rules rules) => _rules = rules;

    /// <summary>How far the marker is from where it rests (m: right, up, back).</summary>
    public Vector3 Offset { get; private set; }

    /// <summary>How far it's turned from its rest (deg: nose up, nose left, rolled left).</summary>
    public Vector3 Turn_deg { get; private set; }

    /// <summary>You fired.</summary>
    public void Fire()
    {
        _kick = 1f;
        _kickSide = -_kickSide;
    }

    /// <param name="turned_degps">How fast the look is turning (left, up; deg/s).</param>
    /// <param name="speed">Along the ground (m/s).</param>
    /// <param name="rising">Up (m/s; negative falling).</param>
    /// <param name="steady">Hold it still but for the kick (the head bob's setting is off).</param>
    public void Update(float dt, Vector2 turned_degps, float speed, float rising, bool grounded, bool steady)
    {
        if (dt <= 0f)
        {
            return;
        }

        Vector2 trail = steady ? Vector2.Zero : -turned_degps * _rules.Trail_s;
        if (trail.Length() > _rules.TrailMost_deg)
        {
            trail *= _rules.TrailMost_deg / trail.Length();
        }

        _trail += (trail - _trail) * Toward(dt, _rules.TrailSettle_s);

        float stepping = steady || !grounded || speed < 0.4f ? 0f : MathF.Min(speed / _rules.StepFull_mps, 1.25f);
        _stepping += (stepping - _stepping) * Toward(dt, 0.12f);
        _steps = (_steps + speed * dt / _rules.Step_m) % 2f;
        float step = MathF.Sin(MathF.PI * _steps) * _stepping, lift = MathF.Cos(2f * MathF.PI * _steps) * _stepping;

        // In the air it's drawn after you, and landing it carries on down: a push that takes it Dip_m below before it's back.
        if (grounded && !_grounded && !steady)
        {
            _upSpeed -= _rules.Dip_m * Math.Clamp(_falling / _rules.DipFull_mps, 0f, 1f) * MathF.E / _rules.Settle_s;
        }

        _grounded = grounded;
        _falling = grounded ? 0f : MathF.Max(-rising, 0f);
        float rest = grounded || steady ? 0f : Math.Clamp(-rising * _rules.Float_mpmps, -_rules.FloatMost_m, _rules.FloatMost_m);
        // A spring that settles without swinging past, worked exactly, so it's the same whatever the frame rate.
        float off = _up - rest, push = _upSpeed + off / _rules.Settle_s, fade = MathF.Exp(-dt / _rules.Settle_s);
        _up = rest + (off + push * dt) * fade;
        _upSpeed = (_upSpeed - push * dt / _rules.Settle_s) * fade;

        _kick = MathF.Max(0f, _kick - dt / _rules.KickRecover_s);
        float kick = _kick * _kick;

        Offset = new Vector3(
            _trail.X * -_rules.TrailShift_mpdeg + step * _rules.BobSide_m,
            _trail.Y * _rules.TrailShift_mpdeg + lift * _rules.BobUp_m + _up,
            kick * _rules.KickBack_m);
        Turn_deg = new Vector3(_trail.Y + kick * _rules.KickUp_deg, _trail.X, step * _rules.BobRoll_deg + kick * _kickSide * _rules.KickRoll_deg);
    }

    private static float Toward(float dt, float settle) => 1f - MathF.Exp(-dt / settle);
}
