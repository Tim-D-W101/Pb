using System;
using System.Collections.Generic;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;

namespace Pb.Game.Ui;

/// <summary>
/// The circuit: the two runs, then the ten stops. A cleared stop offers Again. The open stop's Start is pinned
/// under the list, inside the safe area, so it stays on screen while the list scrolls. The same line as the row
/// sits with Start, and only while that row is scrolled off the list, so it isn't on the screen twice.
/// The list ends on a whole row: a stop's button is never left cut in half above Start. A later stop shows its
/// place, what you would do there and the difficulty, and does not start. A run with nothing left to open says
/// the circuit is complete. Free play is a different screen.
/// </summary>
public partial class CircuitScreen : Control
{
    private GameData _data = null!;
    private JourneySave _save = null!;
    private Action<JourneyStop, bool> _start = null!;
    private bool _solo = true;
    private bool _filling;
    private MarginContainer _margin = null!;
    private VBoxContainer _column = null!;
    private VBoxContainer _list = null!;
    private VBoxContainer _pinned = null!;
    private Label? _openLine;
    private int _lineFrames;
    private int _restSeparation = 10;
    private int _restBottom;
    private int _fitWait;
    private Button _runSolo = null!;
    private Button _runTeams = null!;

    /// <summary>Builds the screen for <paramref name="save"/>, showing the solo run when <paramref name="solo"/>.</summary>
    public void Build(GameData data, JourneySave save, bool solo, Action<JourneyStop, bool> start, Action back)
    {
        _data = data;
        _save = save;
        _start = start;
        _solo = solo;
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _margin = new MarginContainer();
        _margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_margin);

        _restSeparation = TouchUi.Phone ? 10 : 14;
        VBoxContainer column = UiKit.Column(_restSeparation);
        _column = column;
        column.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.SizeFlagsHorizontal = TouchUi.Phone ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin;
        if (!TouchUi.Phone)
        {
            column.CustomMinimumSize = new Vector2(680, 0);
        }

        HBoxContainer header = UiKit.Row(12);
        Label title = UiKit.Title("The circuit", TouchUi.Phone ? 32 : 40);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        Button backButton = UiKit.Button("Back", back, TouchUi.Phone ? 140 : 200);
        backButton.Name = "Back";
        backButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(backButton);
        column.AddChild(header);

        Label lead = UiKit.Body("Win the open stop and the next one opens. The other run stays where it is. Free play stays open.",
            TouchUi.Phone ? 16 : 18, UiKit.Dim, wrap: true);
        lead.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        PassTouches(lead);
        column.AddChild(lead);

        var group = new ButtonGroup { AllowUnpress = false };
        HBoxContainer runs = UiKit.Row(8);
        _runSolo = RunButton("On your own", true, group);
        _runSolo.Name = "RunSolo";
        _runTeams = RunButton("With a side", false, group);
        _runTeams.Name = "RunTeams";
        runs.AddChild(_runSolo);
        runs.AddChild(_runTeams);
        column.AddChild(runs);

        var scroll = new ScrollContainer
        {
            Name = "Stops",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _list = UiKit.Column(6);
        _list.Name = "Rows";
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        PassTouches(_list);
        scroll.AddChild(_list);
        column.AddChild(scroll);
        // The list's last row can end against Start's line. A rule makes the pinned part its own.
        column.AddChild(new HSeparator());

        _pinned = UiKit.Column(8);
        _pinned.Name = "Pinned";
        _pinned.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        column.AddChild(_pinned);

        if (TouchUi.Phone)
        {
            _margin.AddChild(column);
        }
        else
        {
            var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
            left.AddChild(column);
            _margin.AddChild(left);
        }

        _filling = true;
        (_solo ? _runSolo : _runTeams).ButtonPressed = true;
        _filling = false;
        Fill();
        if (IsInsideTree())
        {
            ApplyMargins();
            WatchScroll();
            ArmLine();
        }
    }

    /// <summary>
    /// Scrolls <paramref name="stopId"/> to the top of the list. The last rows can't sit at the top: the scroll
    /// stops at the end, so that stop stays whole, and only moves up to a row's start when the stop is still
    /// fully on screen. Start stays pinned.
    /// </summary>
    public void Reveal(string stopId)
    {
        if (_list?.GetParent() is not ScrollContainer scroll)
        {
            return;
        }

        if (scroll.FindChild($"Stop_{stopId}", recursive: true, owned: false) is not Control row)
        {
            return;
        }

        float max = Math.Max(0f, _list.Size.Y - scroll.Size.Y);
        float want = Math.Min(row.Position.Y, max);
        if (want >= max - 1f)
        {
            // The row the top edge would cut. Snapping up to its start is only worth it when the stop still fits.
            float aligned = max;
            foreach (Node child in _list.GetChildren())
            {
                if (child is Control line && line.Position.Y <= max + 1f)
                {
                    aligned = line.Position.Y;
                }
            }

            if (aligned + scroll.Size.Y >= row.Position.Y + row.Size.Y - 1f)
            {
                want = aligned;
            }
        }

        scroll.ScrollVertical = (int)Math.Round(want);
        ArmLine();
    }

    /// <summary>The other run. The list and Start change; the header stays.</summary>
    public void ShowRun(bool solo)
    {
        if (_runSolo is null)
        {
            return;
        }

        _solo = solo;
        _filling = true;
        (_solo ? _runSolo : _runTeams).ButtonPressed = true;
        _filling = false;
        Fill();
    }

    public override void _Ready()
    {
        ApplyMargins();
        WatchScroll();
        ArmLine();
    }

    public override void _Process(double delta)
    {
        KeepRowsWhole();
        UpdateOpenLine();
        if (--_lineFrames <= 0)
        {
            SetProcess(false);
        }
    }

    /// <summary>The list's height settles over a few frames, and a scroll moves the open row. Then this stops.</summary>
    private void ArmLine()
    {
        _lineFrames = 8;
        SetProcess(true);
    }

    /// <summary>
    /// A short screen ends the list through a stop's Again. A hair of the next row is covered. A button's worth is
    /// given room from the margin and the gaps, and a frame later, so Again stays whole. What still can't fit is
    /// covered, rather than left as half a button.
    /// </summary>
    private void KeepRowsWhole()
    {
        if (_column is null || _margin is null || _list?.GetParent() is not ScrollContainer scroll || !IsInsideTree())
        {
            return;
        }

        if (scroll.Size.Y < 40f || !ClippedRow(scroll, out float overflow, out float stub) || stub > scroll.Size.Y - 40f)
        {
            _fitWait = 0;
            return;
        }

        int bottom = _margin.GetThemeConstant("margin_bottom");
        if (bottom - _restBottom > 160)
        {
            return;
        }

        // Only a hair of the next row is showing (its rule). Cover that, and leave the row above whole.
        // Twice at most: the layout catches up a frame later, and a second cover mustn't run away.
        if (stub <= 14f)
        {
            if (_fitWait < 2)
            {
                _margin.AddThemeConstantOverride("margin_bottom", bottom + (int)Math.Ceiling(stub));
                _fitWait++;
            }

            return;
        }

        if (_fitWait == 0 && GiveRoom(overflow))
        {
            _fitWait = 1; // the gaps apply on the next layout, and this runs again once they have
            return;
        }

        if (_fitWait == 1)
        {
            _fitWait = 2;
            return;
        }

        _margin.AddThemeConstantOverride("margin_bottom", bottom + (int)Math.Ceiling(stub));
        _fitWait = 0;
    }

    /// <summary>The row the list's bottom edge cuts. <paramref name="overflow"/> sticks out; <paramref name="stub"/> is the part still shown.</summary>
    private bool ClippedRow(ScrollContainer scroll, out float overflow, out float stub)
    {
        overflow = 0f;
        stub = 0f;
        Rect2 view = scroll.GetGlobalRect();
        foreach (Node child in _list.GetChildren())
        {
            if (child is not Control row || row.Size.Y < 8f)
            {
                continue;
            }

            Rect2 at = row.GetGlobalRect();
            if (at.Position.Y >= view.Position.Y - 1f && at.Position.Y < view.End.Y - 1f && at.End.Y > view.End.Y + 2f)
            {
                overflow = at.End.Y - view.End.Y;
                stub = view.End.Y - at.Position.Y;
                return stub > 2f;
            }
        }

        return false;
    }

    /// <summary>Shrinks the margin and the column's gaps, down to a floor, to make <paramref name="need"/> px. False when there's none left.</summary>
    private bool GiveRoom(float need)
    {
        int left = (int)Math.Ceiling(need);
        int bottom = _margin.GetThemeConstant("margin_bottom");
        int fromMargin = Math.Min(left, Math.Max(0, bottom - 8));
        if (fromMargin > 0)
        {
            _margin.AddThemeConstantOverride("margin_bottom", bottom - fromMargin);
            left -= fromMargin;
        }

        int gaps = Math.Max(1, _column.GetChildCount() - 1);
        int separation = _column.GetThemeConstant("separation");
        int fromGaps = Math.Min(left, Math.Max(0, (separation - 4) * gaps));
        if (fromGaps > 0)
        {
            _column.AddThemeConstantOverride("separation", separation - (fromGaps + gaps - 1) / gaps);
        }

        return fromMargin > 0 || fromGaps > 0;
    }

    /// <summary>Back to the spacing the screen was built with, so a run switch starts its own fit.</summary>
    private void ResetFit()
    {
        if (_column is not null)
        {
            _column.AddThemeConstantOverride("separation", _restSeparation);
        }

        if (_margin is not null && _restBottom > 0)
        {
            _margin.AddThemeConstantOverride("margin_bottom", _restBottom);
        }

        _fitWait = 0;
    }

    /// <summary>Build replaces the scroller, so each one gets its own watch.</summary>
    private void WatchScroll()
    {
        if (_list?.GetParent() is not ScrollContainer scroll)
        {
            return;
        }

        scroll.GetVScrollBar().ValueChanged += _ => UpdateOpenLine();
    }

    /// <summary>
    /// The open stop's line is already in its row. It is repeated with Start only when that row has been scrolled
    /// off the list, so the button still says what it starts.
    /// </summary>
    private void UpdateOpenLine()
    {
        if (_openLine is null || !IsInsideTree() || !GodotObject.IsInstanceValid(_openLine))
        {
            return;
        }

        bool seen = false;
        string name = _openLine.Name.ToString();
        if (name.StartsWith("Open_", StringComparison.Ordinal) && _list?.GetParent() is ScrollContainer scroll &&
            scroll.FindChild("Stop_" + name["Open_".Length..], true, false) is Control row)
        {
            Rect2 view = scroll.GetGlobalRect();
            Rect2 at = row.GetGlobalRect();
            seen = at.Size.Y > 2f && at.Position.Y >= view.Position.Y - 1f && at.End.Y <= view.End.Y + 1f;
        }

        _openLine.Visible = !seen;
    }

    /// <summary>Insets by the safe area where a notch or a gesture bar is wider than the menu's own margin.</summary>
    private void ApplyMargins()
    {
        if (_margin is null || !IsInsideTree())
        {
            return;
        }

        Window window = GetWindow();
        Rect2 visible = window.GetVisibleRect();
        Rect2 safe = TouchUi.SafeArea(window);
        bool phone = TouchUi.Phone;
        float left = Inset(safe.Position.X - visible.Position.X, phone ? TouchUi.PhoneMargin : 120f);
        float top = Inset(safe.Position.Y - visible.Position.Y, phone ? TouchUi.PhoneMargin * 0.75f : 80f);
        float right = Inset(visible.End.X - safe.End.X, phone ? TouchUi.PhoneMargin : 80f);
        float bottom = Inset(visible.End.Y - safe.End.Y, phone ? TouchUi.PhoneMargin * 0.5f : 60f);
        _margin.AddThemeConstantOverride("margin_left", (int)Math.Ceiling(left));
        _margin.AddThemeConstantOverride("margin_top", (int)Math.Ceiling(top));
        _margin.AddThemeConstantOverride("margin_right", (int)Math.Ceiling(right));
        _restBottom = (int)Math.Ceiling(bottom);
        _margin.AddThemeConstantOverride("margin_bottom", _restBottom);
    }

    /// <summary>The menu's margin, or the safe-area inset plus a little when the inset is the larger one.</summary>
    private static float Inset(float safeInset, float margin) => safeInset > margin ? safeInset + 8f : margin;

    private Button RunButton(string text, bool solo, ButtonGroup group)
    {
        var button = new Button
        {
            Text = text,
            ToggleMode = true,
            ButtonGroup = group,
            CustomMinimumSize = new Vector2(TouchUi.Phone ? 0 : 220, 46),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.All,
        };
        button.Toggled += pressed =>
        {
            if (_filling || !pressed || _solo == solo)
            {
                return;
            }

            _solo = solo;
            Fill();
        };
        button.MouseEntered += Pb.Game.Audio.UiSounds.Hover;
        return button;
    }

    private void Fill()
    {
        ResetFit();
        Clear(_list);
        Clear(_pinned);
        _openLine = null;
        GameMode mode = _data.Config.Rules.FindMode(_solo ? JourneyBook.Solo : JourneyBook.Teams)
            ?? throw new InvalidOperationException("The circuit's mode is missing from the rules.");
        IReadOnlyList<string> cleared = _solo ? _save.Runs.Solo.Cleared : _save.Runs.Teams.Cleared;
        JourneyStop? open = _data.Journey.Open(cleared);
        for (int i = 0; i < _data.Journey.Stops.Count; i++)
        {
            JourneyStop stop = _data.Journey.Stops[i];
            _list.AddChild(Row(i, stop, mode, Won(cleared, stop.Id), open?.Id == stop.Id));
        }

        if (open is { } next)
        {
            Label line = UiKit.Body(Describe(next, mode), TouchUi.Phone ? 16 : 18, UiKit.Text, wrap: true);
            line.Name = $"Open_{next.Id}";
            line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            PassTouches(line);
            _openLine = line;
            _pinned.AddChild(line);
            int width = TouchUi.Phone ? 0 : 280;
            Button start = UiKit.Button("Start", () => _start(next, _solo), width);
            start.Name = "Start";
            if (TouchUi.Phone)
            {
                start.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                start.CustomMinimumSize = new Vector2(0, 46);
            }

            _pinned.AddChild(start);
        }
        else
        {
            Label done = UiKit.Title("Circuit complete", TouchUi.Phone ? 22 : 26, UiKit.Good);
            done.Name = "Cleared";
            done.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            done.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            PassTouches(done);
            _pinned.AddChild(done);
            Label rest = UiKit.Body("That's every stop on this run. The other run is where you left it.",
                TouchUi.Phone ? 16 : 18, UiKit.Text, wrap: true);
            rest.Name = "ClearedLine";
            rest.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            PassTouches(rest);
            _pinned.AddChild(rest);
        }

        // ShowRun fills again without rebuilding the screen. The line's visibility follows the new row.
        if (IsInsideTree())
        {
            ArmLine();
        }
    }

    private Control Row(int index, JourneyStop stop, GameMode mode, bool won, bool open)
    {
        VBoxContainer box = UiKit.Column(4);
        box.Name = $"Stop_{stop.Id}";
        box.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        PassTouches(box);
        Color color = open ? UiKit.Accent : won ? UiKit.Good : UiKit.Dim;
        Label name = UiKit.Title($"{index + 1}   {stop.Name}", TouchUi.Phone ? 22 : 26, color);
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        PassTouches(name);
        box.AddChild(name);
        Label what = UiKit.Body(Describe(stop, mode), TouchUi.Phone ? 16 : 18, UiKit.Dim, wrap: true);
        what.Name = $"What_{stop.Id}";
        what.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        PassTouches(what);
        box.AddChild(what);
        if (won)
        {
            Button again = UiKit.Button("Again", () => _start(stop, _solo), TouchUi.Phone ? 160 : 200);
            again.Name = $"Again_{stop.Id}";
            again.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            box.AddChild(again);
        }

        var rule = new HSeparator();
        PassTouches(rule);
        box.AddChild(rule);
        return box;
    }

    private string Describe(JourneyStop stop, GameMode mode)
    {
        ObjectiveKind kind = _solo ? stop.SoloObjective : stop.Objective;
        string what = _data.Config.Rules.Objectives.Find(kind)?.DisplayName ?? kind.ToString();
        PlaceSpec place = _data.Levels[stop.LevelId].PlaceOf(stop.PlaceId);
        int size = _solo ? stop.SoloSize : stop.TeamSize;
        string tier = TierName(stop);
        return $"{place.DisplayName} · {what} · {ModeText.Size(mode, size)} · {tier}";
    }

    /// <summary>The difficulty's name on the list, so the last stop reads as the hard one.</summary>
    private string TierName(JourneyStop stop)
    {
        foreach (AreaEntryDef area in _data.Areas.Areas)
        {
            if (area.Id != stop.LevelId)
            {
                continue;
            }

            foreach (TierDef tier in area.Tiers)
            {
                if (tier.Id == stop.TierId)
                {
                    return tier.DisplayName;
                }
            }

            break;
        }

        return stop.TierId;
    }

    private static bool Won(IReadOnlyList<string> cleared, string id)
    {
        for (int i = 0; i < cleared.Count; i++)
        {
            if (cleared[i] == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A drag on the words scrolls the list (a control that takes the touch would swallow it).</summary>
    private static void PassTouches(Control control)
    {
        if (TouchUi.Phone)
        {
            control.MouseFilter = MouseFilterEnum.Ignore;
        }
    }

    private static void Clear(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
