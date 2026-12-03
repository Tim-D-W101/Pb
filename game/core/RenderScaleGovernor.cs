#nullable enable
using System;

namespace Pb.Game.Core;

/// <summary>
/// The 3D view's scale, lowered while the frame rate can't be held and tried higher again once it can (Phase 7): a phone
/// that can't draw a place at its screen's full resolution, or has grown hot and slowed down, draws it at a little less
/// rather than juddering. Plain C#, so <c>dotnet test</c> checks it: fed each drawn frame's real length, it says what
/// share of the screen's resolution to draw the 3D view at.
/// <para>
/// Frames are slow while their smoothed length is over <see cref="Rules.Slow"/> of the frame's target length (the frame
/// cap's, or the screen's), fine at <see cref="Rules.Fine"/> of it or under. Slow for <see cref="Rules.DropAfter_s"/>:
/// one step down, to no less than <see cref="Rules.Least"/>. Fine for <see cref="Rules.RaiseAfter_s"/>: one step up, to
/// no more than the player's own scale. Held at a frame cap, frames are fine with or without room to spare, so going up
/// is a try: if it turns slow again before it has stood as long as the wait it took, the wait before the next try is
/// multiplied by <see cref="Rules.RaiseBackoff"/> (to at most <see cref="Rules.RaiseAfterMost_s"/>), and the tries
/// thin out.
/// </para>
/// <para>
/// And going down has to pay. If at the least scale frames are still slow, and less than <see cref="Rules.Gain"/>
/// shorter than they were at the player's own scale, the picture's size isn't what's slow (the processor is, say): the
/// scale goes back to the player's and stays there for <see cref="Rules.RaiseAfterMost_s"/> before it's tried again.
/// It's judged only at the bottom: with v-sync, frames come in whole refreshes, and one step may not shorten them
/// where three do.
/// </para>
/// </summary>
public sealed class RenderScaleGovernor
{
    /// <summary>The numbers it goes by (presentation.jsonc's graphics.autoScale).</summary>
    public readonly record struct Rules(
        float Least, float Step, float Slow, float Fine, float DropAfter_s, float RaiseAfter_s, float RaiseBackoff, float RaiseAfterMost_s, float Smooth_s,
        float Gain);

    /// <summary>A stall (a load, a hitch, the game put in the background) counts as this many frames at most: it's one long frame, not a slow place.</summary>
    private const float StallFrames = 4f;

    /// <summary>A frame longer than this (s) is left out of <see cref="Length"/> altogether: nothing plays at under a frame every two seconds.</summary>
    private const float StallSeconds = 2f;

    private readonly Rules _rules;
    private float _slowFor, _fineFor, _raiseAfter, _sinceRaise;
    private bool _trying;

    // The frames' smoothed length when it first gave ground from the player's scale (0: it hasn't), and how much longer
    // it's leaving the scale alone after finding that smaller didn't help.
    private float _slowAtMost, _resting;

    public RenderScaleGovernor(Rules rules, float most)
    {
        _rules = rules;
        _raiseAfter = rules.RaiseAfter_s;
        Reset(most);
    }

    /// <summary>The player's own scale (Settings): the view is never drawn at more.</summary>
    public float Most { get; private set; }

    /// <summary>The scale to draw the 3D view at now.</summary>
    public float Scale { get; private set; }

    /// <summary>
    /// The frames' smoothed length as it's judged slow or fine by (s; 0 before the first, and just after a change): each
    /// frame counted as a few target frames at most, so one stall isn't a slow spell.
    /// </summary>
    public float Average { get; private set; }

    /// <summary>
    /// The frames' real smoothed length (s; 0 before the first, and just after a change), stalls left out: what going
    /// smaller is judged to have gained by, since <see cref="Average"/> can't tell 300 ms from 800.
    /// </summary>
    public float Length { get; private set; }

    /// <summary>How long frames must be fine before the next try at a higher scale (s).</summary>
    public float RaiseAfter => _raiseAfter;

    /// <summary>Whether it's leaving the scale alone for now, having found that drawing smaller didn't make frames shorter.</summary>
    public bool Resting => _resting > 0f;

    /// <summary>The player's own scale has changed (or the place has): from the top again.</summary>
    public void Reset(float most)
    {
        Most = Scale = most;
        Average = Length = _slowFor = _fineFor = _sinceRaise = _slowAtMost = _resting = 0f;
        _raiseAfter = _rules.RaiseAfter_s;
        _trying = false;
    }

    /// <summary>
    /// A frame was drawn, <paramref name="seconds"/> long by the clock, where one should take <paramref name="target"/>.
    /// True if <see cref="Scale"/> changed.
    /// </summary>
    public bool Frame(float seconds, float target)
    {
        if (!(seconds > 0f) || !(target > 0f))
        {
            return false;
        }

        float counted = MathF.Min(seconds, target * StallFrames);
        float smooth = MathF.Max(_rules.Smooth_s, 1e-3f);
        Average = Average <= 0f ? counted : Average + (counted - Average) * (1f - MathF.Exp(-counted / smooth));
        if (seconds <= StallSeconds)
        {
            Length = Length <= 0f ? seconds : Length + (seconds - Length) * (1f - MathF.Exp(-seconds / smooth));
        }
        _sinceRaise += counted;
        if (Average > target * _rules.Slow)
        {
            _slowFor += counted;
            _fineFor = 0f;
        }
        else if (Average <= target * _rules.Fine)
        {
            _fineFor += counted;
            _slowFor = 0f;
        }
        else
        {
            // Neither: not slow enough to give ground, not fine enough to try for more.
            _slowFor = _fineFor = 0f;
        }

        // A try that has stood as long as the wait that led to it has held.
        if (_trying && _sinceRaise >= _raiseAfter)
        {
            _trying = false;
            _raiseAfter = _rules.RaiseAfter_s;
        }

        float least = MathF.Min(_rules.Least, Most);
        if (_resting > 0f)
        {
            // Smaller didn't help: left at the player's scale for now, slow or not.
            _resting -= counted;
            _slowFor = 0f;
            return false;
        }

        if (_slowFor >= _rules.DropAfter_s && Scale > least + 1e-4f)
        {
            if (_trying)
            {
                // The step up didn't hold: longer before the next.
                _raiseAfter = MathF.Min(_raiseAfter * MathF.Max(_rules.RaiseBackoff, 1f), MathF.Max(_rules.RaiseAfterMost_s, _rules.RaiseAfter_s));
                _trying = false;
            }

            if (Scale >= Most - 1e-4f)
            {
                _slowAtMost = Length;
            }

            Change(MathF.Max(least, Scale - _rules.Step));
            return true;
        }

        if (_slowFor >= _rules.DropAfter_s && Scale < Most - 1e-4f && _slowAtMost > 0f)
        {
            // At the bottom and still slow. If it's no better than it was at the top, the size isn't what's slow.
            _slowFor = 0f;
            if (Length > _slowAtMost * (1f - _rules.Gain))
            {
                _resting = _rules.RaiseAfterMost_s;
                _slowAtMost = 0f;
                Change(Most);
                return true;
            }
        }

        if (_fineFor >= _raiseAfter && Scale < Most - 1e-4f)
        {
            Change(MathF.Min(Most, Scale + _rules.Step));
            _trying = true;
            _sinceRaise = 0f;
            return true;
        }

        return false;
    }

    /// <summary>The new scale, measured afresh: the frames so far were drawn at the old one.</summary>
    private void Change(float scale)
    {
        Scale = MathF.Round(scale, 3);
        Average = Length = _slowFor = _fineFor = 0f;
    }
}
