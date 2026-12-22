using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;
using Pb.Game.Ui;
using Pb.Sim;
using Pb.Sim.Match;
using Pb.Sim.Players;

namespace Pb.Game.Core;

/// <summary>
/// <c>--circuit-tour</c>: both runs, from the yard to the farm, on the phone layouts the arguments name.
/// The menu opens the circuit and presses Start. Each level checks the briefing (it fits, and it names the stop),
/// presses Start, and ends the round at once: a loss withdraws your side, a win withdraws the opponents, which the
/// rules already count. The summary's Next, Again and Back are pressed, and the save is read back. The first stop of
/// each run is lost once, so Again must leave the list alone and start the round without its briefing, and its briefing Back is pressed before that, so leaving
/// before the round starts returns to the circuit. The plan is <c>user://circuit-tour.json</c>, because a scene change
/// can't change the arguments. <c>--circuit-shots=DIR</c> saves the list, the briefing, a loss, Next, the flag, both
/// finishes and the finished list.
/// </summary>
public partial class CircuitTour : Node
{
    private const string PlanPath = "user://circuit-tour.json";

    /// <summary>Fragments of a keyboard prompt. A phone has none of these keys.</summary>
    private static readonly string[] KeyBits = { "(Space)", "(Enter", "(Esc", "(Tab)", "Q/E", "WASD", "MMB", "LMB", "RMB", "press R", "press F", "F6 to", "F9" };

    private bool _menu;
    private bool _started;
    private bool _returned;
    private bool _over;
    private bool _leaving;
    private bool _asked;
    private int _wait;
    private int _phase;
    private double _time;
    private double _leaveTime;
    private SimWorld? _sim;
    private int _me;
    private string _where = "";
    private string _line = "";
    private JourneyBook? _book;

    /// <summary>The menu. <paramref name="returned"/> is a level's Back or Next having come back to the circuit; a fresh tour clears the save.</summary>
    public void StartMenu(bool returned)
    {
        ProcessMode = ProcessModeEnum.Always;
        _menu = true;
        _returned = returned;
        _started = true;
        _wait = 8;
        if (!returned)
        {
            Delete(PlanPath);
            JourneyProgress.Clear();
            Write(new Plan());
            GD.Print("CIRCUIT TOUR both runs, from a clear save");
        }
    }

    /// <summary>The level, once the briefing is up. The opponents are passive, so the round ends only when this tour says.</summary>
    public void StartLevel(SimWorld sim, int me, string where, string line, JourneyBook book)
    {
        ProcessMode = ProcessModeEnum.Always;
        _sim = sim;
        _me = me;
        _where = where;
        _line = line;
        _book = book;
        _started = true;
        _wait = 4;
        GD.Print($"CIRCUIT TOUR {GameSession.StopId} {(GameSession.JourneySolo ? "on your own" : "with a side")}: briefing");
    }

    public override void _Process(double delta)
    {
        if (!_started || _over)
        {
            return;
        }

        if (_leaving)
        {
            _leaveTime += delta;
            if (_leaveTime > 8)
            {
                Fail("the screen did not change");
            }

            return;
        }

        if (_wait > 0)
        {
            _wait--;
            return;
        }

        _time += delta;
        if (_time > 25)
        {
            Fail("timed out");
            return;
        }

        if (_menu)
        {
            Menu();
        }
        else
        {
            Level();
        }
    }

    private void Menu()
    {
        Plan? plan = Read();
        if (plan is null)
        {
            Fail("the tour's plan is missing");
            return;
        }

        Node host = GetParent();
        if (_phase == 2)
        {
            // With a side, still on the yard: the solo run is finished and this one has not started.
            if (!OpenStop(host, plan.Stop, solo: false, otherFull: true))
            {
                return;
            }

            Shot(plan, "teams");
            GD.Print("CIRCUIT TOUR with a side, from the yard");
            Press(host, "Start", leaves: true);
            return;
        }

        if (_phase == 3)
        {
            if (!Complete(host, solo: true, otherComplete: true))
            {
                return;
            }

            Shot(plan, "done");
            Pass();
            return;
        }

        if (!CircuitVisible(host))
        {
            if (_asked)
            {
                Fail("The circuit did not open");
                return;
            }

            _asked = true;
            if (FindText(host, "The circuit") is not Button open)
            {
                Fail("the title has no circuit button");
                return;
            }

            Click(open, leaves: false);
            _wait = 8;
            return;
        }

        if (plan.Run == "done")
        {
            if (!Complete(host, solo: false, otherComplete: true))
            {
                return;
            }

            if (!PressRun(host, solo: true))
            {
                Fail("the circuit has no On your own");
                return;
            }

            _phase = 3;
            _wait = 8;
            return;
        }

        if (plan.Run == "teams")
        {
            // Back from the solo farm. The list is still that run, which has nothing left to open.
            if (!Complete(host, solo: true, otherComplete: false))
            {
                return;
            }

            if (!PressRun(host, solo: false))
            {
                Fail("the circuit has no With a side");
                return;
            }

            _phase = 2;
            _wait = 8;
            return;
        }

        if (plan.Stop != "yard" || (plan.Intent != "back" && plan.Intent != "lose"))
        {
            Fail($"back on the menu at {plan.Run} {plan.Stop} {plan.Intent}");
            return;
        }

        if (!OpenStop(host, plan.Stop, solo: true, otherFull: false))
        {
            return;
        }

        if (plan.Shot == 0)
        {
            Shot(plan, "list");
        }

        GD.Print(plan.Intent == "back" ? "CIRCUIT TOUR the yard: Start, then Back" : "CIRCUIT TOUR the yard: Start, and lose it");
        Press(host, "Start", leaves: true);
    }

    private void Level()
    {
        Plan? plan = Read();
        JourneyBook? book = _book;
        SimWorld? sim = _sim;
        if (plan is null || book is null || sim is null)
        {
            Fail("the level has no plan");
            return;
        }

        if (GameSession.StopId != plan.Stop || GameSession.JourneySolo != (plan.Run == "solo"))
        {
            Fail($"on {(GameSession.JourneySolo ? "solo" : "teams")} {GameSession.StopId}, the plan says {plan.Run} {plan.Stop}");
            return;
        }

        Node host = GetParent();
        if (_phase == 0 && plan.Again)
        {
            // Again was pressed: the same round, straight in. Its briefing was read the first time.
            if (host.FindChild("Briefing", true, false) is Control { Visible: true } || !sim.IsLive)
            {
                Fail($"Again brought the briefing back (the round is {(sim.IsLive ? "" : "not ")}live)");
                return;
            }

            plan.Again = false;
            Write(plan);
            EndRound(sim, win: plan.Intent == "win");
            _phase = 1;
            _time = 0;
            return;
        }

        if (_phase == 0)
        {
            if (!BriefingOk(host, plan))
            {
                return;
            }

            if (plan.Intent == "back")
            {
                Shot(plan, "briefing");
                plan.Intent = "lose";
                Write(plan);
                GD.Print("CIRCUIT TOUR briefing Back");
                PressText(host, "Back", leaves: true);
                return;
            }

            if (plan.Intent is not ("lose" or "win"))
            {
                Fail($"unexpected {plan.Intent}");
                return;
            }

            if (plan.Stop == "their_flag" && plan.Run == "teams")
            {
                Shot(plan, "flag");
            }

            if (FindText(host, "Start") is not Button start)
            {
                Fail("the briefing has no Start");
                return;
            }

            Click(start, leaves: false);
            EndRound(sim, win: plan.Intent == "win");
            _phase = 1;
            _time = 0;
            return;
        }

        if (_phase == 1)
        {
            if (host.FindChild("Summary", true, false) is not Control summary || !summary.IsVisibleInTree())
            {
                return;
            }

            _phase = 2;
            _wait = 2;
            return;
        }

        if (host.FindChild("Summary", true, false) is not Control card || !card.IsVisibleInTree())
        {
            Fail("the summary went away");
            return;
        }

        Summary(host, card, plan, book);
    }

    private bool BriefingOk(Node host, Plan plan)
    {
        if (host.FindChild("Briefing", true, false) is not Control briefing || !briefing.IsVisibleInTree())
        {
            Fail("no briefing");
            return false;
        }

        string words = Words(briefing);
        foreach (string part in _where.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!words.Contains(part, StringComparison.Ordinal))
            {
                Fail($"the briefing doesn't name \"{part}\"");
                return false;
            }
        }

        if (!words.Contains(_line, StringComparison.Ordinal))
        {
            Fail($"the briefing doesn't say \"{_line}\"");
            return false;
        }

        bool flag = words.Contains("flag", StringComparison.OrdinalIgnoreCase);
        if (plan.Stop == "their_flag" && plan.Run == "teams" && !flag)
        {
            Fail("with a side, their flag's briefing never says flag");
            return false;
        }

        if (plan.Stop == "their_flag" && plan.Run == "solo" && flag)
        {
            Fail("on your own, their flag's briefing talks about a flag");
            return false;
        }

        if (FindText(briefing, "Start") is not Button start)
        {
            Fail("the briefing has no Start");
            return false;
        }

        if (Outside(start, height: true) is { } startOff)
        {
            Fail($"Start is {startOff}");
            return false;
        }

        if (FindText(briefing, "Back") is not Button back)
        {
            Fail("the briefing has no Back");
            return false;
        }

        if (Outside(back, height: true) is { } backOff)
        {
            Fail($"Back is {backOff}");
            return false;
        }

        if (Outside(briefing, height: false) is { } wide)
        {
            Fail($"the briefing is {wide}");
            return false;
        }

        if (KeyName(briefing) is { } key)
        {
            Fail($"the briefing names a key: {key}");
            return false;
        }

        return true;
    }

    private void Summary(Node host, Control card, Plan plan, JourneyBook book)
    {
        bool solo = plan.Run == "solo";
        bool win = plan.Intent == "win";
        int at = IndexOf(book, plan.Stop);
        if (at < 0)
        {
            Fail($"{plan.Stop} is not a stop");
            return;
        }

        if (!Saved(solo, book, win ? at + 1 : at))
        {
            return;
        }

        JourneySave save = JourneyProgress.Load();
        IReadOnlyList<string> cleared = solo ? save.Runs.Solo.Cleared : save.Runs.Teams.Cleared;
        bool finish = win && book.Finishes(cleared, plan.Stop);
        string verdict = LabelText(card, "Verdict");
        string expect = finish ? "CIRCUIT COMPLETE" : win ? (solo ? "CLEARED" : "YOUR TEAM WINS") : (solo ? "ELIMINATED" : "YOUR TEAM IS OUT");
        if (verdict != expect)
        {
            Fail($"the verdict is \"{verdict}\", expected {expect}");
            return;
        }

        if (finish && !LabelText(card, "VerdictLine").Contains("That's the last stop.", StringComparison.Ordinal))
        {
            Fail("the last stop doesn't say so");
            return;
        }

        if (!finish && verdict == "CIRCUIT COMPLETE")
        {
            Fail("the circuit is complete before the last stop");
            return;
        }

        string where = LabelText(card, "Where");
        if (!where.Contains(_where, StringComparison.Ordinal) || !where.Contains(_line, StringComparison.Ordinal))
        {
            Fail($"the summary says \"{where}\"");
            return;
        }

        bool next = ButtonNamed(card, "Next") is not null;
        bool again = ButtonNamed(card, "Again") is not null;
        if (next == again || !next && !again || ButtonNamed(card, "Back") is null)
        {
            Fail($"the summary offers {(next ? "Next" : "")} {(again ? "Again" : "")}");
            return;
        }

        if (next != (win && !finish))
        {
            Fail(win && !finish ? "a win offers no Next" : "Next is offered");
            return;
        }

        foreach (string name in new[] { "Next", "Again", "Back" })
        {
            if (ButtonNamed(card, name) is Button button && Outside(button, height: true) is { } off)
            {
                Fail($"{name} is {off}");
                return;
            }
        }

        if (Outside(card, height: true) is { } cardOff)
        {
            Fail($"the summary is {cardOff}");
            return;
        }

        if (TouchUi.Phone)
        {
            float width = TouchUi.CardWidth(10_000f);
            float height = TouchUi.CardHeight();
            Vector2 min = card.GetCombinedMinimumSize();
            if (min.X > width + 1f || min.Y > height + 1f)
            {
                Fail($"the summary needs {min.X:0}×{min.Y:0}, the screen leaves {width:0}×{height:0}");
                return;
            }
        }

        if (KeyName(card) is { } key)
        {
            Fail($"the summary names a key: {key}");
            return;
        }

        GD.Print($"CIRCUIT TOUR {(solo ? "on your own" : "with a side")} {plan.Stop}: {verdict} [{string.Join(" ", cleared)}]");
        if (!win)
        {
            Shot(plan, "loss");
            plan.Intent = "win";
            plan.Again = true;
            Write(plan);
            Press(card, "Again", leaves: true);
            return;
        }

        if (!finish)
        {
            if (at == 0 && solo)
            {
                Shot(plan, "next");
            }

            plan.Stop = book.Stops[at + 1].Id;
            plan.Intent = "win";
            Write(plan);
            Press(card, "Next", leaves: true);
            return;
        }

        Shot(plan, solo ? "complete" : "complete-teams");
        if (solo)
        {
            plan.Run = "teams";
            plan.Stop = book.Stops[0].Id;
            plan.Intent = "lose";
        }
        else
        {
            plan.Run = "done";
        }

        Write(plan);
        Press(card, "Back", leaves: true);
    }

    private void EndRound(SimWorld sim, bool win)
    {
        byte mine = 0;
        foreach (PlayerState player in sim.Players)
        {
            if (player.Id == _me)
            {
                mine = player.Team;
                break;
            }
        }

        foreach (PlayerState player in sim.Players)
        {
            if (player.Alive && (win ? player.Team != mine : player.Team == mine))
            {
                sim.Withdraw(player.Id);
            }
        }
    }

    private bool OpenStop(Node host, string id, bool solo, bool otherFull)
    {
        if (!Showing(host, solo))
        {
            Fail(solo ? "the solo run isn't showing" : "the team run isn't showing");
            return false;
        }

        if (LabelOf(host, $"Open_{id}") is not Label open)
        {
            Fail($"the open stop is not {id}");
            return false;
        }

        if (LabelOf(host, $"What_{id}") is not Label rowLine || rowLine.Text != open.Text)
        {
            Fail($"{id}'s line doesn't match the one under Start");
            return false;
        }

        bool seen = RowOnScreen(host, id);
        if (seen == open.Visible)
        {
            Fail(seen ? $"{id} repeats its line under Start" : $"{id}'s line is missing from Start");
            return false;
        }

        if (open.Visible && Outside(open, height: true) is { } lineOff)
        {
            Fail($"the open stop's line is {lineOff}");
            return false;
        }

        if (ButtonNamed(host, "Start") is not Button start)
        {
            Fail("the circuit has no Start");
            return false;
        }

        if (Outside(start, height: true) is { } startOff)
        {
            Fail($"Start is {startOff}");
            return false;
        }

        for (Node? n = start.GetParent(); n is not null; n = n.GetParent())
        {
            if (n is ScrollContainer)
            {
                Fail("Start scrolls away with the list");
                return false;
            }
        }

        List<string> ids = RowIds(host);
        int at = ids.IndexOf(id);
        if (at < 0)
        {
            Fail($"{id} is not on the list");
            return false;
        }

        if (!Prefix(solo, ids, at) || !OtherRun(solo, ids, otherFull ? ids.Count : 0))
        {
            return false;
        }

        if (at + 1 < ids.Count && HasButton(host, $"Stop_{ids[at + 1]}"))
        {
            Fail($"{ids[at + 1]} can be started before it is open");
            return false;
        }

        if (at > 0 && ButtonNamed(host, $"Again_{ids[at - 1]}") is null)
        {
            Fail($"{ids[at - 1]} offers no Again");
            return false;
        }

        return true;
    }

    /// <summary>The run on screen has nothing left to open: no Start, the finished line, Again on every stop, and the save.</summary>
    private bool Complete(Node host, bool solo, bool otherComplete)
    {
        if (!Showing(host, solo))
        {
            Fail(solo ? "the finished solo run isn't showing" : "the finished team run isn't showing");
            return false;
        }

        if (ButtonNamed(host, "Start") is not null)
        {
            Fail("a finished run still has Start");
            return false;
        }

        if (LabelOf(host, "Cleared") is not Label title || title.Text != "Circuit complete")
        {
            Fail("a finished run doesn't say Circuit complete");
            return false;
        }

        if (Outside(title, height: true) is { } off)
        {
            Fail($"Circuit complete is {off}");
            return false;
        }

        if (LabelOf(host, "ClearedLine") is not Label line || !line.Text.Contains("other run", StringComparison.Ordinal))
        {
            Fail("the finished line doesn't mention the other run");
            return false;
        }

        if (Outside(line, height: true) is { } lineOff)
        {
            Fail($"the finished line is {lineOff}");
            return false;
        }

        List<string> ids = RowIds(host);
        if (ids.Count == 0)
        {
            Fail("the circuit has no stops");
            return false;
        }

        if (!Prefix(solo, ids, ids.Count))
        {
            return false;
        }

        foreach (string id in ids)
        {
            if (ButtonNamed(host, $"Again_{id}") is null)
            {
                Fail($"{id} offers no Again");
                return false;
            }
        }

        return OtherRun(solo, ids, otherComplete ? ids.Count : 0);
    }

    private bool Saved(bool solo, JourneyBook book, int count)
    {
        var ids = new List<string>(book.Stops.Count);
        foreach (JourneyStop stop in book.Stops)
        {
            ids.Add(stop.Id);
        }

        return Prefix(solo, ids, count) && OtherRun(solo, ids, solo ? 0 : ids.Count);
    }

    private bool Prefix(bool solo, List<string> ids, int count)
    {
        List<string> mine = solo ? JourneyProgress.Load().Runs.Solo.Cleared : JourneyProgress.Load().Runs.Teams.Cleared;
        if (mine.Count != count)
        {
            Fail($"{(solo ? "on your own" : "with a side")} has [{string.Join(" ", mine)}], expected {count}");
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            if (mine[i] != ids[i])
            {
                Fail($"{(solo ? "on your own" : "with a side")} has [{string.Join(" ", mine)}]");
                return false;
            }
        }

        return true;
    }

    private bool OtherRun(bool solo, List<string> ids, int count)
    {
        List<string> other = solo ? JourneyProgress.Load().Runs.Teams.Cleared : JourneyProgress.Load().Runs.Solo.Cleared;
        if (other.Count != count)
        {
            Fail($"the other run has {other.Count} stops, expected {count}");
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            if (other[i] != ids[i])
            {
                Fail($"the other run is [{string.Join(" ", other)}]");
                return false;
            }
        }

        return true;
    }

    private void Shot(Plan plan, string name)
    {
        plan.Shot++;
        Write(plan);
        StepShots.Take(this, "--circuit-shots", plan.Shot, name);
    }

    private void Pass()
    {
        _over = true;
        Delete(PlanPath);
        JourneyProgress.Clear();
        GD.Print("CIRCUIT TOUR SMOKE PASS");
        GetTree().QuitCleanly(0);
    }

    private void Fail(string why)
    {
        if (_over)
        {
            return;
        }

        _over = true;
        GD.Print($"CIRCUIT TOUR FAIL: {why}");
        GetTree().QuitCleanly(1);
    }

    private static bool CircuitVisible(Node host)
    {
        foreach (Node child in host.GetChildren())
        {
            if (child is CircuitScreen screen && screen.Visible)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The stop's row is fully inside the list, so its line is the one to read and Start's copy stays hidden.</summary>
    private static bool RowOnScreen(Node host, string id)
    {
        if (host.FindChild("Stops", true, false) is not Control list || host.FindChild($"Stop_{id}", true, false) is not Control row)
        {
            return false;
        }

        Rect2 view = list.GetGlobalRect();
        Rect2 at = row.GetGlobalRect();
        return at.Size.Y > 2f && at.Position.Y >= view.Position.Y - 1f && at.End.Y <= view.End.Y + 1f;
    }

    private static bool Showing(Node host, bool solo) =>
        host.FindChild(solo ? "RunSolo" : "RunTeams", true, false) is Button button && button.ButtonPressed;

    private static bool PressRun(Node host, bool solo)
    {
        if (host.FindChild(solo ? "RunSolo" : "RunTeams", true, false) is not Button button)
        {
            return false;
        }

        button.ButtonPressed = true;
        return button.ButtonPressed;
    }

    private void Press(Node host, string name, bool leaves)
    {
        if (ButtonNamed(host, name) is not Button button)
        {
            Fail($"no {name} button");
            return;
        }

        Click(button, leaves);
    }

    private void PressText(Node host, string text, bool leaves)
    {
        if (FindText(host, text) is not Button button)
        {
            Fail($"no {text} button");
            return;
        }

        Click(button, leaves);
    }

    private void Click(Button button, bool leaves)
    {
        if (leaves)
        {
            _leaving = true;
        }

        button.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private static List<string> RowIds(Node host)
    {
        var ids = new List<string>();
        if (host.FindChild("Rows", true, false) is not Node rows)
        {
            return ids;
        }

        foreach (Node child in rows.GetChildren())
        {
            string name = child.Name.ToString();
            if (name.StartsWith("Stop_", StringComparison.Ordinal))
            {
                ids.Add(name["Stop_".Length..]);
            }
        }

        return ids;
    }

    private static bool HasButton(Node host, string rowName)
    {
        if (host.FindChild(rowName, true, false) is not Node row)
        {
            return false;
        }

        foreach (Node node in row.FindChildren("*", nameof(Button), true, false))
        {
            if (node is Button && !node.IsQueuedForDeletion())
            {
                return true;
            }
        }

        return false;
    }

    private static Button? ButtonNamed(Node host, string name)
    {
        foreach (Node node in host.FindChildren(name, nameof(Button), true, false))
        {
            if (node is Button button && button.IsVisibleInTree() && !button.IsQueuedForDeletion())
            {
                return button;
            }
        }

        return null;
    }

    private static Button? FindText(Node host, string text)
    {
        foreach (Node node in host.FindChildren("*", nameof(Button), true, false))
        {
            if (node is Button button && button.Text == text && button.IsVisibleInTree() && !button.IsQueuedForDeletion())
            {
                return button;
            }
        }

        return null;
    }

    private static Label? LabelOf(Node host, string name) =>
        host.FindChild(name, true, false) is Label label && !label.IsQueuedForDeletion() ? label : null;

    private static string LabelText(Node host, string name) => LabelOf(host, name)?.Text ?? "";

    private static string Words(Node root)
    {
        var text = new System.Text.StringBuilder();
        foreach (Node node in root.FindChildren("*", nameof(Label), true, false))
        {
            if (node is Label label && label.IsVisibleInTree())
            {
                text.Append(' ').Append(label.Text);
            }
        }

        return text.ToString();
    }

    private static string? KeyName(Node root)
    {
        if (!TouchUi.Phone)
        {
            return null;
        }

        foreach (Node node in root.FindChildren("*", nameof(Label), true, false))
        {
            if (node is not Label label)
            {
                continue;
            }

            foreach (string bit in KeyBits)
            {
                if (label.Text.Contains(bit, StringComparison.Ordinal))
                {
                    return $"{bit} in \"{label.Text}\"";
                }
            }
        }

        return null;
    }

    /// <summary>Null when <paramref name="control"/> sits inside the safe area. Set <paramref name="height"/> for a control that must be fully on screen.</summary>
    private static string? Outside(Control control, bool height)
    {
        Rect2 safe = TouchUi.SafeArea(control.GetWindow());
        Rect2 at = control.GetGlobalRect();
        const float slop = 1.5f;
        if (at.Size.X < 8f || at.Size.Y < 8f)
        {
            return "has no size";
        }

        bool wide = at.Position.X < safe.Position.X - slop || at.End.X > safe.End.X + slop;
        bool tall = height && (at.Position.Y < safe.Position.Y - slop || at.End.Y > safe.End.Y + slop);
        return wide || tall
            ? $"at {at.Position.X:0},{at.Position.Y:0}–{at.End.X:0},{at.End.Y:0} outside {safe.Position.X:0},{safe.Position.Y:0}–{safe.End.X:0},{safe.End.Y:0}"
            : null;
    }

    private static int IndexOf(JourneyBook book, string id)
    {
        for (int i = 0; i < book.Stops.Count; i++)
        {
            if (book.Stops[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private static void Delete(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        }
    }

    private static Plan? Read()
    {
        if (!FileAccess.FileExists(PlanPath))
        {
            return null;
        }

        using FileAccess? file = FileAccess.Open(PlanPath, FileAccess.ModeFlags.Read);
        return file is null ? null : Plan.Parse(file.GetAsText());
    }

    private static void Write(Plan plan)
    {
        using FileAccess? file = FileAccess.Open(PlanPath, FileAccess.ModeFlags.Write);
        file?.StoreString(plan.ToJson());
    }

    /// <summary>What the next scene should do. The arguments can't change mid-run, and the scene can.</summary>
    private sealed class Plan
    {
        public string Run { get; set; } = "solo";

        public string Stop { get; set; } = "yard";

        /// <summary><c>back</c> leaves the briefing, <c>lose</c> withdraws your side, <c>win</c> withdraws the opponents.</summary>
        public string Intent { get; set; } = "back";

        /// <summary>The summary's Again was pressed: the next round comes without its briefing.</summary>
        public bool Again { get; set; }

        public int Shot { get; set; }

        public string ToJson() => $"{{\"run\":\"{Run}\",\"stop\":\"{Stop}\",\"intent\":\"{Intent}\",\"again\":{(Again ? "true" : "false")},\"shot\":{Shot}}}";

        public static Plan? Parse(string json)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;
                return new Plan
                {
                    Run = root.GetProperty("run").GetString() ?? "",
                    Stop = root.GetProperty("stop").GetString() ?? "",
                    Again = root.GetProperty("again").GetBoolean(),
                    Intent = root.GetProperty("intent").GetString() ?? "",
                    Shot = root.GetProperty("shot").GetInt32(),
                };
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
