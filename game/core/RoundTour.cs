using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Ui;

namespace Pb.Game.Core;

/// <summary>
/// <c>-- --round-tour</c>: a round's screens in order, for checking them by eye or capturing them with
/// <c>--write-movie</c>: the briefing card, the round going live, the pause menu and its settings, a
/// short duel (you eliminate an opponent, then a ball from another gets you), the spectator view (left by a tap on a
/// phone and a key on a computer once its line says so, as a player may: it fails if that doesn't go on), and,
/// in a mode where the round goes on without you, a while watching the others before skipping to the
/// summary. Frames are counted, so the result is the same at any rendering speed.
/// </summary>
public partial class RoundTour : Node
{
    private const int BriefingFrames = 60;
    private const int PauseAt = BriefingFrames + 20;
    private const int SettingsAt = PauseAt + 22;
    private const int ResumeAt = SettingsAt + 22;
    private const int SummaryFrames = 75;
    private const int FollowFrames = 75;

    /// <summary>
    /// Frames before giving up on the summary. The duel and the spectator view run on the sim's clock, so at 120 fps
    /// (CI) they take more frames than a film at 30: a slow first hit still has to reach the summary.
    /// </summary>
    private const int GiveUpAt = 3600;

    /// <summary>Fragments of a keyboard prompt. A phone has none of these keys; a label that shows one is wrong.</summary>
    private static readonly string[] KeyBits = { "(Space)", "(Enter", "(Esc", "(Tab)", "Q/E", "WASD", "MMB", "LMB", "RMB", "press R", "press F", "F6 to", "F9" };

    private Action _begin = null!;
    private Func<bool> _summaryShowing = null!;
    private PauseMenu _pause = null!;
    private Func<bool> _following = () => false;

    /// <summary>A front line: hit, you're only sent back, and the round can be paused till you're in again.</summary>
    public bool ComesBack { get; init; }
    private Action _skip = () => { };
    private int _frame;
    private int _summaryAt = -1;
    private int _followAt = -1;
    private readonly List<string> _problems = new();
    private bool _checkedBriefing;
    private bool _checkedSettings;
    private bool _checkedFollow;
    private bool _checkedScores;
    private bool _checkedFeed;
    private int _feedAt = -1;
    private bool _checkedSummary;
    private int _skipLineAt = -1;
    private bool _checkedSkip;

    /// <summary>Frames the walk-off is watched with its line up before it's skipped, and what that may take.</summary>
    private const int SkipFrames = 8, SkipTakes = 4;

    /// <param name="begin">Presses Start on the briefing card (and sets up the duel).</param>
    /// <param name="summaryShowing">Whether the summary screen is up.</param>
    /// <param name="following">Whether the spectator view is following the players still in.</param>
    /// <param name="skip">Skips to the summary.</param>
    public void Start(Action begin, Func<bool> summaryShowing, PauseMenu pause, Func<bool> following, Action skip)
    {
        _begin = begin;
        _summaryShowing = summaryShowing;
        _pause = pause;
        _following = following;
        _skip = skip;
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

        if (TouchUi.Phone)
        {
            if (!_checkedBriefing && _frame == 30)
            {
                _checkedBriefing = true;
                NoteKeys("briefing");
                NoteBriefingFits();
                StepShots.Take(this, "--card-shots", 1, "briefing");
            }

            if (!_checkedSettings && _frame == SettingsAt + 4)
            {
                _checkedSettings = true;
                NoteKeys("settings");
                NotePauseFits();
            }

            // The board is held up with --show-scoreboard. Checked just after the round goes live, before the duel has
            // fired, so the picture is the board and not a hit banner over it. A 5 v 5 on the short phone is the tall one.
            if (!_checkedScores && _frame == BriefingFrames + 8 && Args.Has("--show-scoreboard"))
            {
                _checkedScores = true;
                NoteScoresFit();
                StepShots.Take(this, "--card-shots", 4, "scores");
            }

            // The elimination line comes up during the duel. A frame later it has its size, and its right end has to
            // clear a notch. The objective's line, where the round has one, is checked with it.
            if (!_checkedFeed)
            {
                if (_feedAt < 0 && GetTree().Root.FindChild("KillFeed", true, false) is VBoxContainer feed && feed.GetChildCount() > 0)
                {
                    _feedAt = _frame;
                }

                if (_feedAt >= 0 && _frame >= _feedAt + 2)
                {
                    _checkedFeed = true;
                    NoteFeedFits();
                    StepShots.Take(this, "--card-shots", 6, "feed");
                }
            }

            if (!_checkedFollow && _followAt >= 0 && _frame == _followAt + 5)
            {
                _checkedFollow = true;
                NoteKeys("watching");
                StepShots.Take(this, "--card-shots", 2, "watching");
            }
        }
        else if (_frame == 30)
        {
            StepShots.Take(this, "--card-shots", 1, "briefing");
        }

        SkipTheWalkOff();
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

        if (TouchUi.Phone && !_checkedSummary && _summaryAt >= 0 && _frame == _summaryAt + 3)
        {
            _checkedSummary = true;
            NoteKeys("summary");
            NoteSummaryFits();
            NoteChat();
            if (Args.Value("--mode") == "teams" && _followAt < 0)
            {
                _problems.Add("teams, and the spectator bar never came up");
            }

            StepShots.Take(this, "--card-shots", 3, "summary");
        }
        else if (!TouchUi.Phone && _summaryAt >= 0 && _frame == _summaryAt + 3)
        {
            StepShots.Take(this, "--card-shots", 3, "summary");
        }

        if (TouchUi.Phone && !_checkedFeed && ((_summaryAt >= 0 && _frame >= _summaryAt + SummaryFrames) || _frame >= GiveUpAt))
        {
            _problems.Add("the elimination line never came up");
        }

        if ((_summaryAt >= 0 && _frame >= _summaryAt + SummaryFrames) || _frame >= GiveUpAt)
        {
            bool showed = _summaryAt >= 0;
            if (!_checkedSkip)
            {
                _problems.Add("the walk-off never offered to be skipped");
            }

            bool ok = showed && _problems.Count == 0;
            if (!showed)
            {
                _problems.Add("the summary never came up");
            }

            GD.Print(ok
                ? $"SMOKE PASS round cards ({_frame} frames)"
                : "SMOKE FAIL round cards: " + string.Join("; ", _problems));
            GD.Print(showed ? $"ROUND TOUR done after {_frame} frames" : "ROUND TOUR gave up waiting for the summary");
            GetTree().QuitCleanly(ok ? 0 : 1);
        }

        _frame++;
    }

    /// <summary>You're out and the line says a tap (or a key) goes on: it's given one, and what comes next has to come.</summary>
    private void SkipTheWalkOff()
    {
        if (GetTree().Paused)
        {
            _skipLineAt = _checkedSkip ? _skipLineAt : -1; // (filmed slowly, the hit comes before the pause menu: after it, then)
            return;
        }

        if (_skipLineAt < 0 && GetTree().Root.FindChild("SkipLine", true, false) is Label { Visible: true })
        {
            _skipLineAt = _frame;
        }

        if (_skipLineAt < 0 || _checkedSkip)
        {
            return;
        }

        if (_frame == _skipLineAt + SkipFrames)
        {
            StepShots.Take(this, "--card-shots", 5, "walking off");
            if (_summaryShowing() || _following())
            {
                _problems.Add("the walk-off ended before it was skipped");
            }

            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(TouchUi.Phone
                    ? new InputEventScreenTouch { Index = 0, Pressed = down, Position = GetTree().Root.Size / 2 }
                    : new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Pressed = down });
            }
        }
        else if (_frame == _skipLineAt + SkipFrames + SkipTakes)
        {
            _checkedSkip = true;
            bool on = _summaryShowing() || _following();
            GD.Print($"ROUND TOUR frame {_frame}: the walk-off {(on ? "skipped" : "not skipped")}");
            if (!on)
            {
                _problems.Add($"a {(TouchUi.Phone ? "tap" : "key")} didn't skip the walk-off");
            }
            else if (ComesBack && !_summaryShowing())
            {
                GetParent().Notification((int)NotificationWMGoBackRequest); // a phone's back button, as Esc is on a computer
                GD.Print($"ROUND TOUR frame {_frame}: sent back, the round {(_pause.Open ? "paused" : "not paused")}");
                if (!_pause.Open)
                {
                    _problems.Add("a front line couldn't be paused while you were sent back");
                }
                else
                {
                    _pause.Close();
                }
            }
        }
    }

    /// <summary>A visible label, button or text box that names a keyboard key.</summary>
    private void NoteKeys(string where)
    {
        foreach (Node node in GetTree().Root.FindChildren("*", nameof(Label), true, false))
        {
            if (node is Label label && label.IsVisibleInTree() && NamesAKey(label.Text))
            {
                Blame(where, label.Text);
            }
        }

        foreach (Node node in GetTree().Root.FindChildren("*", nameof(Button), true, false))
        {
            if (node is Button button && button.IsVisibleInTree() && NamesAKey(button.Text))
            {
                Blame(where, button.Text);
            }
        }

        foreach (Node node in GetTree().Root.FindChildren("*", nameof(LineEdit), true, false))
        {
            if (node is LineEdit edit && edit.IsVisibleInTree() && NamesAKey(edit.PlaceholderText))
            {
                Blame(where, edit.PlaceholderText);
            }
        }
    }

    /// <summary>The chat's placeholders, which name Enter and Esc on a computer and must not on a phone.</summary>
    private void NoteChat()
    {
        var chat = new ChatBox();
        AddChild(chat);
        chat.Build(400f, 3, teams: true);
        if (chat.FindChild("Say", true, false) is LineEdit entry)
        {
            if (NamesAKey(entry.PlaceholderText))
            {
                Blame("chat", entry.PlaceholderText);
            }

            chat.Open(teamOnly: true);
            if (NamesAKey(entry.PlaceholderText))
            {
                Blame("chat", entry.PlaceholderText);
            }

            chat.Open(teamOnly: false);
            if (NamesAKey(entry.PlaceholderText))
            {
                Blame("chat", entry.PlaceholderText);
            }
        }

        chat.Free();
    }

    /// <summary>Start is on screen, and the briefing card isn't wider than one centred clear of a notch.</summary>
    private void NoteBriefingFits()
    {
        if (GetTree().Root.FindChild("Briefing", true, false) is not Control card || !card.IsVisibleInTree())
        {
            _problems.Add("briefing card wasn't on screen");
            return;
        }

        float width = TouchUi.CardWidth(10_000f);
        Vector2 min = card.GetCombinedMinimumSize();
        if (min.X > width + 1f)
        {
            _problems.Add($"briefing card needs {min.X:0} px across, and {width:0} clears the notch");
        }

        Button? start = null;
        foreach (Node node in card.FindChildren("*", nameof(Button), true, false))
        {
            if (node is Button button && button.Text == "Start")
            {
                start = button;
                break;
            }
        }

        if (start is null || !OnCard(start))
        {
            _problems.Add("Start isn't on screen");
        }

        GD.Print($"ROUND CARDS briefing {min.X:0}×{min.Y:0}, room across {width:0}");
    }

    /// <summary>The pause menu's card, with settings open, stays inside the safe area. It may be taller than the screen: that one scrolls.</summary>
    private void NotePauseFits()
    {
        if (GetTree().Root.FindChild("PauseCard", true, false) is not Control card || !card.IsVisibleInTree())
        {
            _problems.Add("pause card wasn't on screen");
            return;
        }

        float width = TouchUi.CardWidth(10_000f);
        Vector2 min = card.GetCombinedMinimumSize();
        if (min.X > width + 1f)
        {
            _problems.Add($"pause card needs {min.X:0} px across, and {width:0} clears the notch");
        }

        Rect2 safe = TouchUi.SafeArea(GetWindow());
        Rect2 at = card.GetGlobalRect();
        if (at.Size.X > 8f && (at.Position.X < safe.Position.X - 1f || at.End.X > safe.End.X + 1f))
        {
            _problems.Add($"pause card at {at.Position.X:0}–{at.End.X:0} outside the safe area");
        }

        GD.Print($"ROUND CARDS pause {min.X:0}×{min.Y:0} at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0}; room across {width:0}");
    }

    /// <summary>The scoreboard, centred, sits inside the safe area, the same rule as the summary card.</summary>
    private void NoteScoresFit()
    {
        if (GetTree().Root.FindChild("Scoreboard", true, false) is not Control board || !board.IsVisibleInTree())
        {
            _problems.Add("scoreboard wasn't on screen");
            return;
        }

        float width = TouchUi.CardWidth(10_000f);
        float height = TouchUi.CardHeight();
        Vector2 min = board.GetCombinedMinimumSize();
        if (min.X > width + 1f || min.Y > height + 1f)
        {
            _problems.Add($"scoreboard needs {min.X:0}×{min.Y:0}, the screen leaves {width:0}×{height:0}");
        }

        Rect2 safe = TouchUi.SafeArea(GetWindow());
        Rect2 at = board.GetGlobalRect();
        if (at.Size.X < 8f || at.Position.X < safe.Position.X - 1f || at.Position.Y < safe.Position.Y - 1f || at.End.X > safe.End.X + 1f || at.End.Y > safe.End.Y + 1f)
        {
            _problems.Add($"scoreboard at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0} outside the safe area");
        }

        GD.Print($"ROUND CARDS scoreboard {min.X:0}×{min.Y:0} at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0}; room {width:0}×{height:0}");
    }

    /// <summary>The elimination line, and the objective's line when there is one, sit inside the safe area.</summary>
    private void NoteFeedFits()
    {
        if (GetTree().Root.FindChild("KillFeed", true, false) is not Control feed)
        {
            _problems.Add("no elimination line");
            return;
        }

        Rect2 safe = TouchUi.SafeArea(GetWindow());
        Rect2 at = feed.GetGlobalRect();
        foreach (Node child in feed.GetChildren())
        {
            if (child is Control row && row.GetGlobalRect() is Rect2 rowAt && rowAt.Size.X > 1f)
            {
                at = at.Size.X < 1f ? rowAt : at.Merge(rowAt);
            }
        }

        if (at.Size.X < 8f || at.Position.X < safe.Position.X - 1f || at.End.X > safe.End.X + 1f || at.Position.Y < safe.Position.Y - 1f)
        {
            _problems.Add($"elimination line at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0} outside the safe area");
        }

        string line = "";
        if (GetTree().Root.FindChild("ObjectiveLine", true, false) is Control objective && objective.IsVisibleInTree())
        {
            Rect2 words = objective.GetGlobalRect();
            line = $", objective line {words.Size.X:0} wide at {words.Position.X:0}–{words.End.X:0}";
            if (words.Size.X > 8f && (words.Position.X < safe.Position.X - 1f || words.End.X > safe.End.X + 1f))
            {
                _problems.Add($"objective line at {words.Position.X:0}–{words.End.X:0} outside the safe area");
            }
        }

        // One put-out, one line: the corner feed. The copy under the crosshair gives way to the subtitles, and both
        // stay off the scoreboard (it's translucent, so they used to read through the card).
        bool board = GetTree().Root.FindChild("Scoreboard", true, false) is CanvasItem scores && scores.IsVisibleInTree();
        bool putOut = GetTree().Root.FindChild("PutOutLine", true, false) is CanvasItem put && put.IsVisibleInTree();
        bool talking = GetTree().Root.FindChild("Subtitles", true, false) is CanvasItem sub && sub.IsVisibleInTree() && sub.GetChildCount() > 0;
        if (board && (putOut || talking))
        {
            _problems.Add("the put-out line or the subtitles are drawn through the scoreboard");
        }
        else if (!board && putOut && talking &&
                 GetTree().Root.FindChild("PutOutLine", true, false) is Control putAt &&
                 GetTree().Root.FindChild("Subtitles", true, false) is Control subAt &&
                 putAt.GetGlobalRect().Intersects(subAt.GetGlobalRect()))
        {
            _problems.Add("the put-out line crosses the subtitles");
        }

        GD.Print($"ROUND CARDS elimination line {at.Size.X:0}×{at.Size.Y:0} at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0}{line}; safe to {safe.End.X:0}");
    }

    /// <summary>The summary's card, centred, sits inside the safe area: nothing to scroll to, and not under a notch.</summary>
    private void NoteSummaryFits()
    {
        if (GetTree().Root.FindChild("Summary", true, false) is not Control card || !card.IsVisibleInTree())
        {
            _problems.Add("summary card wasn't on screen");
            return;
        }

        float width = TouchUi.CardWidth(10_000f);
        float height = TouchUi.CardHeight();
        Vector2 min = card.GetCombinedMinimumSize();
        if (min.X > width + 1f || min.Y > height + 1f)
        {
            _problems.Add($"summary card needs {min.X:0}×{min.Y:0}, the screen leaves {width:0}×{height:0}");
        }

        Rect2 safe = TouchUi.SafeArea(GetWindow());
        Rect2 at = card.GetGlobalRect();
        if (at.Position.X < safe.Position.X - 1f || at.Position.Y < safe.Position.Y - 1f || at.End.X > safe.End.X + 1f || at.End.Y > safe.End.Y + 1f)
        {
            _problems.Add($"summary card at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0} outside the safe area");
        }

        GD.Print($"ROUND CARDS summary {min.X:0}×{min.Y:0} at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0}; " +
                 $"room {width:0}×{height:0}, safe {safe.Size.X:0}×{safe.Size.Y:0}");
    }

    private static bool OnCard(Control control)
    {
        Rect2 safe = TouchUi.SafeArea(control.GetWindow());
        Rect2 at = control.GetGlobalRect();
        return at.Size.Y > 1f && at.Position.Y >= safe.Position.Y - 1f && at.End.Y <= safe.End.Y + 1f && at.Position.X >= safe.Position.X - 1f && at.End.X <= safe.End.X + 1f;
    }

    private void Blame(string where, string text)
    {
        if (_problems.Count >= 6)
        {
            return;
        }

        string one = text.Replace('\n', ' ').Trim();
        if (one.Length > 80)
        {
            one = one[..80];
        }

        _problems.Add($"{where}: \"{one}\"");
    }

    private static bool NamesAKey(string text)
    {
        foreach (string bit in KeyBits)
        {
            if (text.Contains(bit, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
