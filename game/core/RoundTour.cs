using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Ui;

namespace Pb.Game.Core;

/// <summary>
/// <c>-- --round-tour</c>: a round's screens in order, for checking them by eye or capturing them with
/// <c>--write-movie</c>: the briefing card, the round going live, the pause menu and its settings, a
/// short duel (you eliminate an opponent, then a ball from another gets you), the spectator view, and,
/// in a mode where the round goes on without you, a while watching the others before skipping to the
/// summary. Frames are counted, so the result is the same at any rendering speed. Drawn, <c>--demo-shots=DIR</c> saves
/// each screen at the window's own size (a phone's shape with <c>--touch</c>, which a film can't have).
/// <para>Each screen is checked as the tour leaves it (Phase 7; <see cref="ScreenFit"/>), and the tour ends with SMOKE
/// PASS or SMOKE FAIL and what was wrong: its buttons have to be on the screen (the settings' may be in the page that
/// scrolls to them), nothing may reach past the right edge, and on a phone no words may name a key. CI runs it headless
/// at a phone's shapes (<c>--touch --screen=WxH --dpi=N</c>), where a card laid out for a computer doesn't fit: the
/// summary's buttons were below the screen's edge, and the buttons for watching the others said Space and Enter.</para>
/// </summary>
public partial class RoundTour : Node
{
    private const int BriefingFrames = 60;
    private const int PauseAt = BriefingFrames + 20;
    private const int SettingsAt = PauseAt + 22;
    private const int ResumeAt = SettingsAt + 22;
    private const int SummaryFrames = 75;
    private const int FollowFrames = 75;
    private const int GiveUpAt = 1200;

    private Action _begin = null!;
    private Func<bool> _summaryShowing = null!;
    private PauseMenu _pause = null!;
    private Func<bool> _following = () => false;
    private Action _skip = () => { };
    private Func<IEnumerable<Node?>> _screens = () => Array.Empty<Node?>();
    private readonly List<string> _faults = new();
    private readonly List<string> _checked = new();
    private int _frame;
    private int _summaryAt = -1;
    private int _followAt = -1;
    private int _shots;

    /// <param name="begin">Presses Start on the briefing card (and sets up the duel).</param>
    /// <param name="summaryShowing">Whether the summary screen is up.</param>
    /// <param name="following">Whether the spectator view is following the players still in.</param>
    /// <param name="skip">Skips to the summary.</param>
    /// <param name="screens">What holds the round's own screens, to check each: its cards, the pause menu, the spectator's bar (as they are now; null for one that isn't there).</param>
    public void Start(Action begin, Func<bool> summaryShowing, PauseMenu pause, Func<bool> following, Action skip, Func<IEnumerable<Node?>> screens)
    {
        _begin = begin;
        _summaryShowing = summaryShowing;
        _pause = pause;
        _following = following;
        _skip = skip;
        _screens = screens;
        // Keeps counting while the pause menu has the tree paused.
        ProcessMode = ProcessModeEnum.Always;
        GD.Print("ROUND TOUR briefing, live, pause menu, settings, duel, spectator view, summary");
    }

    public override void _Process(double delta)
    {
        if (_begin is null)
        {
            return;
        }

        // --demo-shots=DIR: each screen as it stands, just before the tour moves on from it.
        string? shot = _frame == BriefingFrames - 1 ? "briefing"
            : _frame == SettingsAt - 1 ? "pause menu"
            : _frame == ResumeAt - 1 ? "settings"
            : _followAt >= 0 && _summaryAt < 0 && _frame == _followAt + FollowFrames - 1 ? "watching the others"
            : _summaryAt >= 0 && _frame == _summaryAt + SummaryFrames - 1 ? "summary"
            : null;
        if (shot is not null)
        {
            StepShots.Take(this, "--demo-shots", _shots++, shot);
            Check(shot);
        }

        switch (_frame)
        {
            case BriefingFrames:
                GD.Print($"ROUND TOUR frame {_frame}: start");
                _begin();
                break;
            case PauseAt:
                GD.Print($"ROUND TOUR frame {_frame}: pause menu");
                _pause.Toggle();
                break;
            case SettingsAt:
                GD.Print($"ROUND TOUR frame {_frame}: settings");
                _pause.ShowSettings(true);
                break;
            case ResumeAt:
                GD.Print($"ROUND TOUR frame {_frame}: resume");
                _pause.Close();
                break;
        }

        if (_followAt < 0 && _following())
        {
            _followAt = _frame;
            GD.Print($"ROUND TOUR frame {_frame}: watching the others");
        }
        else if (_followAt >= 0 && _summaryAt < 0 && _frame == _followAt + FollowFrames)
        {
            GD.Print($"ROUND TOUR frame {_frame}: skip to the summary");
            _skip();
        }

        if (_summaryAt < 0 && _summaryShowing())
        {
            _summaryAt = _frame;
            GD.Print($"ROUND TOUR frame {_frame}: summary");
        }

        if ((_summaryAt >= 0 && _frame >= _summaryAt + SummaryFrames) || _frame >= GiveUpAt)
        {
            GD.Print(_summaryAt >= 0 ? $"ROUND TOUR done after {_frame} frames" : "ROUND TOUR gave up waiting for the summary");
            if (_summaryAt < 0)
            {
                _faults.Add("the summary never came");
            }

            GD.Print(_faults.Count == 0 ? $"SMOKE PASS: the round's screens fit ({string.Join(", ", _checked)})" : $"SMOKE FAIL: {string.Join("; ", _faults)}");
            GetTree().QuitCleanly(_faults.Count == 0 ? 0 : 1);
        }

        _frame++;
    }

    /// <summary>
    /// A screen's faults, as the tour leaves it: a button off the screen (but the settings' may be in the page that
    /// scrolls to them: a round's other screens are its ways on, and nobody should have to go looking for Start, Resume,
    /// the next player or Retry); anything past the right edge, which nothing scrolls to; and on a phone, words anywhere
    /// on show that name a key.
    /// </summary>
    private void Check(string screen)
    {
        _checked.Add(screen);
        var faults = new List<string>();
        foreach (Node? holder in _screens())
        {
            if (holder is null || !IsInstanceValid(holder))
            {
                continue;
            }

            if (ScreenFit.OffScreen(holder, strict: screen != "settings") is { } off)
            {
                faults.Add(off);
            }

            if (ScreenFit.TooWide(holder) is { } wide)
            {
                faults.Add(wide);
            }
        }

        if (TouchUi.Phone && ScreenFit.KeysNamed(GetTree().Root) is { } keys)
        {
            faults.Add(keys);
        }

        if (faults.Count > 0)
        {
            _faults.Add($"{screen}: {string.Join(", ", faults)}");
            GD.Print($"ROUND TOUR {screen}: FAILED, {string.Join(", ", faults)}");
        }
        else
        {
            GD.Print($"ROUND TOUR {screen}: fits");
        }
    }
}
