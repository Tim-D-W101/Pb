using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;
using Pb.Sim.Match;
using Pb.Sim.Players;

namespace Pb.Game.Ui;

/// <summary>What a round is: the level (for the place in it), its difficulty tier, the mode, the size and the objective.</summary>
public sealed record RoundInfo(LevelLayout Level, TierDef Tier, GameMode Mode, int Size, ObjectiveChoice Objective)
{
    /// <summary>"Free-for-all · 8 players · Normal", "Teams · 3 v 3 · Retrieve · Hard".</summary>
    public string Line => Objective.Kind == ObjectiveKind.Eliminate
        ? $"{Mode.DisplayName} · {ModeText.Size(Mode, Size)} · {Tier.DisplayName}"
        : $"{Mode.DisplayName} · {ModeText.Size(Mode, Size)} · {Objective.DisplayName} · {Tier.DisplayName}";

    /// <summary>The part of the area the round is in, or null for the whole of it.</summary>
    public PlaceSpec? Place => Level.Place is { Whole: false } place ? place : null;

    /// <summary>"Oxbarrow Works" or "Oxbarrow Works: the warehouse".</summary>
    public string Where => Place is { } place ? $"{Level.DisplayName}: {place.DisplayName}" : Level.DisplayName;
}

/// <summary>How the round stands for the summary, worked out by the level from the sim.</summary>
public sealed record SummaryFacts
{
    /// <summary>The round is over (false when you skip ahead to the summary while the others play on).</summary>
    public required bool Over { get; init; }

    /// <summary>How it ended for your side (<see cref="MatchState.OutcomeFor"/>).</summary>
    public required RoundOutcome Outcome { get; init; }

    public required bool YouAreOut { get; init; }

    /// <summary>Who got you, if anyone did: "Magpie got you: mask, 25 m."</summary>
    public string? HitBy { get; init; }

    /// <summary>Everyone against you (or, in free-for-all, everyone else): how many you could put out.</summary>
    public required int Opponents { get; init; }

    /// <summary>Your team (you included) and the others still in.</summary>
    public required int OursLeft { get; init; }

    public required int OthersLeft { get; init; }

    /// <summary>Free-for-all: where you finished, out of how many, and who won if the round is over.</summary>
    public int Placing { get; init; }

    public int Players { get; init; }

    public string? Winner { get; init; }

    /// <summary>How the objective went, in a sentence (for the headline's line), if the round had one.</summary>
    public string? ObjectiveLine { get; init; }

    /// <summary>The objective's row in the numbers: "Case" or "Held", and how it ended.</summary>
    public (string Name, string Value)? ObjectiveRow { get; init; }
}

/// <summary>Builds the round's overlays: the briefing card before it starts and the summary after it ends.</summary>
public static class RoundScreens
{
    /// <summary>
    /// The briefing card (the sim waits in its briefing phase meanwhile): level, mode, size, objective, difficulty,
    /// what to do, and Start (Enter, Space or a click begins the round) or Back to level select; with a
    /// plan of the level beside it if one is given.
    /// </summary>
    /// <param name="waiting">
    /// Playing with others: instead of Start, this line (a label named "Status" the level keeps up to date: who it's
    /// waiting for, the countdown), and Back becomes Leave.
    /// </param>
    /// <param name="you">Your player (for an objective that depends on your side: whose VIP it is, or that it's you).</param>
    public static Control Briefing(RoundInfo round, Action start, Action back, Control? map = null, ObjectiveState? objective = null,
        string? waiting = null, PlayerState? you = null, Func<int, string?>? nameOf = null)
    {
        TierDef tier = round.Tier;
        VBoxContainer column = UiKit.Column(12);
        column.AddChild(UiKit.Body("BRIEFING", 18, UiKit.Accent));
        column.AddChild(UiKit.Title(round.Level.DisplayName, 44));
        if (round.Place is { } place)
        {
            column.AddChild(UiKit.Title(place.DisplayName, 30, UiKit.Accent));
        }

        column.AddChild(UiKit.Body($"{round.Line} · {Clock(tier.TimeLimit_s)} on the clock", 22, UiKit.Dim));
        int buttonsAt = column.GetChildCount();
        // On a phone the text is as wide as the screen leaves it, with the plan below.
        float text = Math.Min(720f, TouchUi.Room(800f, TouchUi.PanelPadding));
        Label description = UiKit.Body(round.Place?.Description ?? round.Level.Description, 19, UiKit.Text, wrap: true);
        description.CustomMinimumSize = new Vector2(text, 0);
        column.AddChild(description);
        column.AddChild(new HSeparator());
        var lines = new List<string>(objective is null ? Goal(round) : Goal(round.Mode, objective, you, nameOf))
        {
            "One hit and you're out, them too. A bounce doesn't count.",
            $"You start with a full loader and {tier.StartPods} pod{(tier.StartPods == 1 ? "" : "s")}. " + Pickups(round),
            TouchUi.Phone ? "Crouch to move quietly, and AIM for a careful shot: the view narrows and the look slows."
                : "Crouch to move quietly, lean (Q/E) round corners, and swap shoulders (X) for left-hand edges.",
        };
        if (round.Place is not null)
        {
            lines.Insert(lines.Count - 1, "The round stays inside the boundary tape: you can't walk out, but paint flies over it.");
        }
        foreach (string line in lines)
        {
            Label l = UiKit.Body("·  " + line, 18, UiKit.Text, wrap: true);
            l.CustomMinimumSize = new Vector2(text, 0);
            column.AddChild(l);
        }

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        HBoxContainer buttons = UiKit.Row(12);
        Button? go = null;
        if (waiting is null)
        {
            go = UiKit.Button("Start", start, 240);
            go.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            buttons.AddChild(go);
        }
        else
        {
            Label status = UiKit.Body(waiting, 20, UiKit.Accent);
            status.Name = "Status";
            status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            buttons.AddChild(status);
        }

        Button leave = UiKit.Button(waiting is null ? "Back" : "Leave", back, 200);
        buttons.AddChild(leave);
        column.AddChild(buttons);
        if (TouchUi.Phone)
        {
            // A phone's screen is shorter than the card: Start and Back come first, where they're seen without scrolling.
            column.MoveChild(buttons, buttonsAt);
        }

        Control content = column;
        float width = TouchUi.Room(800f);
        if (map is not null && TouchUi.Phone)
        {
            column.AddChild(map);
            map.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        }
        else if (map is not null)
        {
            HBoxContainer row = UiKit.Row(24);
            row.AddChild(column);
            map.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(map);
            content = row;
            width += map.CustomMinimumSize.X + 24f;
        }

        Control overlay = UiKit.Overlay(UiKit.Panel(content, width), dim: 0.35f);
        // Waiting for others, nothing has the focus: a press of Space or Enter mustn't leave the game.
        go?.CallDeferred(Control.MethodName.GrabFocus);
        return overlay;
    }

    /// <summary>What's lying around to pick up where the round is.</summary>
    private static string Pickups(RoundInfo round)
    {
        bool pods = round.Tier.Pickups && round.Level.Pickups.Any(p => p.Kind == PickupKind.Pod);
        bool air = round.Tier.Pickups && round.Level.Pickups.Any(p => p.Kind == PickupKind.Air);
        return (pods, air) switch
        {
            (true, true) => "Paint pods and air are lying around.",
            (true, false) => "Paint pods are lying around, but no air.",
            (false, true) => "There's air lying around, but no paint pods.",
            _ => "There are no pickups.",
        };
    }

    private static string[] Goal(RoundInfo round) => round.Mode.Kind switch
    {
        MatchModeKind.FreeForAll => new[]
        {
            "Everyone is against everyone, each in their own paint colour: be the last one standing.",
            "The bots fight each other too. When you're out you can watch the rest, or skip to the summary.",
        },
        MatchModeKind.Teams => new[]
        {
            "Your team against theirs: the last team standing wins. Your teammates start beside you and wear your colour.",
            "A teammate's paint puts you out too, so watch your fire. When you're out you can watch your team play on.",
        },
        _ => new[]
        {
            $"Clear {(round.Place is { } place ? char.ToLowerInvariant(place.DisplayName[0]) + place.DisplayName[1..] : "the compound")}: " +
            "eliminate every opponent before the time runs out.",
        },
    };

    /// <summary>What to do in a round with an objective, with where it is (and, where it matters, which side of it you're on).</summary>
    private static string[] Goal(GameMode mode, ObjectiveState objective, PlayerState? you = null, Func<int, string?>? nameOf = null)
    {
        string team = mode.Kind == MatchModeKind.Teams
            ? " Your teammates start beside you in your colour, and a teammate's paint puts you out too."
            : "";
        if (objective.Kind == ObjectiveKind.Flag)
        {
            // Capture the flag (rules.jsonc "flag"): what sends a fallen flag home, and whether yours must be there to capture.
            FlagRules flag = objective.FlagRules;
            string home = flag.ReturnOnTouch && flag.ReturnAfter > 0f ? $"Touch your own flag where it lies to send it home; left lying, a flag goes home by itself after {flag.ReturnAfter:0} s."
                : flag.ReturnOnTouch ? "Touch your own flag where it lies to send it home."
                : flag.ReturnAfter > 0f ? $"Left lying, a flag goes home by itself after {flag.ReturnAfter:0} s."
                : "A fallen flag lies where it fell until someone picks it up.";
            return new[]
            {
                "Each side's flag stands at its base (both are marked). Walk over theirs to take it and carry it back to your own base" +
                (flag.NeedOwnFlagHome ? ": it only counts while your own flag is at home." : "."),
                $"Whoever carries a flag {(flag.CarrierCanSprint ? "can still sprint" : "can't sprint")}, and if they're hit it falls where they were. {home}",
                "Putting them all out wins too. If the time runs out, nobody wins." + team,
            };
        }

        if (objective.Kind == ObjectiveKind.Escort)
        {
            // VIP escort (rules.jsonc "escort"): your side brings its VIP out, or keeps theirs in. The ways out that count
            // are the far ones (marked on the plan and on your screen).
            string ways = string.Join(" or ", objective.CountingExits.Select(i => objective.Level.Exits[i].Name).Distinct());
            string through = ways.Length > 0 ? $"through {ways}" : "through a marked way out";
            bool attacking = you is null || you.Team == objective.Attackers;
            if (!attacking)
            {
                return new[]
                {
                    $"Their side has a VIP to bring out {through}. The VIP carries no marker and can't sprint.",
                    "Put the VIP out, or keep them in until the time runs out, and you win. Putting every one of them out wins too." + team,
                };
            }

            if (you is not null && you.Id == objective.Vip)
            {
                return new[]
                {
                    $"You're the VIP: you carry no marker and can't sprint. Get out {through} (marked on your screen).",
                    "Let your side go ahead and clear the way. If you're hit, or the time runs out, they win." + team,
                };
            }

            string vip = objective.Vip >= 0 ? nameOf?.Invoke(objective.Vip) : null;
            return new[]
            {
                $"{(vip is null ? "One of your side" : vip)} is your VIP (marked): no marker, slower than you, and can't sprint. Bring them out {through}.",
                "Go ahead of them and clear the way. If the VIP is hit, or the time runs out, they win. Putting them all out wins too." + team,
            };
        }

        if (objective.Kind == ObjectiveKind.Retrieve)
        {
            // Only the ways out far enough from where the case lies count (rules.jsonc retrieve "minExitDistance_m").
            string ways = string.Join(" or ", objective.CountingExits.Select(i => objective.Level.Exits[i].Name).Distinct());
            return new[]
            {
                $"The case is somewhere in {ModeText.The(objective.Spot.Area)} (marked on your screen). Walk over it to pick it up and carry it out: {ways}.",
                "Whoever carries it can't sprint, and if they're hit it falls where they were, for a teammate to pick up.",
                "Its holders guard it, and once it's gone they know where it is. Putting them all out wins too." + team,
            };
        }

        return new[]
        {
            $"Take {ModeText.The(objective.Room!.Name)} (marked) and hold it for {Clock(objective.HoldRules.HoldTime)} in all. The clock runs only while your side is in it and theirs isn't, and never runs back.",
            "They start in and round it, and come for it once you're in. Putting them all out wins too." + team,
        };
    }

    /// <summary>
    /// What the summary takes of the screen's height in one column, with a margin (the interface's pixels): the placing's
    /// row and a line of note in it, it's some 660 tall. A phone's screen is 480 to 560 of them, so there the numbers go
    /// beside the verdict (<see cref="Summary"/>).
    /// </summary>
    private const float SummaryNeeds = 700f;

    /// <summary>
    /// The summary: how the round went from your side, your numbers, and what next. On a screen too short for it (a
    /// phone's: the card ran off the bottom, and Retry, Level select and Main menu with it, to be scrolled to), the
    /// numbers go beside the verdict instead of under it, so it's all on the screen at once.
    /// </summary>
    /// <param name="actions">Playing with others: these buttons instead of Retry, Level select and Main menu.</param>
    /// <param name="note">Playing with others: a line under the numbers (what happens next).</param>
    public static Control Summary(RoundInfo round, MatchState match, PlayerStats you, SummaryFacts facts, Action retry, Action levelSelect,
        Action mainMenu, IReadOnlyList<(string Text, Action Act)>? actions = null, string? note = null)
    {
        (string title, Color colour, string line) = Verdict(round.Mode, facts.Outcome, facts);
        var rows = new List<(string Name, string Value)>();
        if (round.Mode.Kind == MatchModeKind.FreeForAll && facts.Placing > 0)
        {
            rows.Add(("Placing", $"{ModeText.Ordinal(facts.Placing)} of {facts.Players}"));
        }

        rows.Add(("Time", Clock(match.Elapsed)));
        if (facts.ObjectiveRow is { } objectiveRow)
        {
            rows.Add(objectiveRow);
        }

        rows.Add(("Eliminations", $"{you.Eliminations} of {facts.Opponents}"));
        rows.Add(("Shots", you.Shots.ToString()));
        rows.Add(("Hits", you.Hits.ToString()));
        rows.Add(("Accuracy", you.Shots > 0 ? $"{you.Accuracy * 100:0}%" : "–"));
        rows.Add(("Pickups", you.Pickups.ToString()));
        actions ??= new (string, Action)[] { ("Retry", retry), ("Level select", levelSelect), ("Main menu", mainMenu) };
        string where = $"{round.Where} · {round.Line}";
        if (TouchUi.Phone && TouchUi.Screen.Y < SummaryNeeds)
        {
            return SummaryBeside(where, title, colour, line, rows, actions, note);
        }

        VBoxContainer column = UiKit.Column(12);
        column.AddChild(UiKit.Body(where, 20, UiKit.Dim));
        column.AddChild(UiKit.Title(title, 56, colour));
        Label said = UiKit.Body(line, 20, UiKit.Text, wrap: true);
        said.CustomMinimumSize = new Vector2(580, 0);
        column.AddChild(said);

        column.AddChild(new HSeparator());

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 40);
        grid.AddThemeConstantOverride("v_separation", 8);
        foreach ((string name, string value) in rows)
        {
            grid.AddChild(UiKit.Body(name, 22, UiKit.Dim));
            grid.AddChild(UiKit.Body(value, 22));
        }

        column.AddChild(grid);
        if (note is not null)
        {
            Label status = UiKit.Body(note, 18, UiKit.Dim, wrap: true);
            status.Name = "Status";
            status.CustomMinimumSize = new Vector2(580, 0);
            column.AddChild(status);
        }

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        HBoxContainer buttons = UiKit.Row(12);
        Button? first = null;
        foreach ((string text, Action act) in actions)
        {
            Button b = UiKit.Button(text, act, 200);
            first ??= b;
            buttons.AddChild(b);
        }

        column.AddChild(buttons);
        Control overlay = UiKit.Overlay(UiKit.Panel(column, 660f));
        first?.CallDeferred(Control.MethodName.GrabFocus);
        return overlay;
    }

    /// <summary>
    /// The summary on a short, wide screen (a phone's): where and which round across the top, then the verdict on the
    /// left with the buttons under it and the numbers on the right. The verdict's side takes what the numbers leave of
    /// the screen's width, between <see cref="VerdictLeast"/> and <see cref="VerdictMost"/>: its words wrap, and its
    /// buttons go on to a second line, where it's narrow. A number's words too long for what's left wrap as well (a way
    /// out's name), so the card is never wider than the screen.
    /// </summary>
    private static Control SummaryBeside(string where, string title, Color colour, string line, List<(string Name, string Value)> rows,
        IReadOnlyList<(string Text, Action Act)> actions, string? note)
    {
        const int size = 22;
        // Across the card, inside its padding: the verdict, a rule with a gap either side, the names, a gap, the numbers.
        float inside = TouchUi.Room(1040f, TouchUi.PanelPadding);
        float names = rows.Max(r => UiKit.Width(r.Name, size));
        float natural = rows.Max(r => UiKit.Width(r.Value, size));
        float values = Math.Min(natural, Math.Max(NumberLeast, inside - VerdictLeast - BesideGap - names - NameGap));
        float verdictWidth = Math.Clamp(inside - BesideGap - names - NameGap - values, VerdictLeast, VerdictMost);

        VBoxContainer verdict = UiKit.Column(10);
        verdict.CustomMinimumSize = new Vector2(verdictWidth, 0);
        Label headline = UiKit.Title(title, 44, colour);
        headline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        verdict.AddChild(headline);
        verdict.AddChild(UiKit.Body(line, 20, UiKit.Text, wrap: true));
        if (note is not null)
        {
            Label status = UiKit.Body(note, 18, UiKit.Dim, wrap: true);
            status.Name = "Status";
            verdict.AddChild(status);
        }

        // The buttons at the card's foot, level with the last of the numbers.
        verdict.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4), SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        var buttons = new HFlowContainer();
        buttons.AddThemeConstantOverride("h_separation", 12);
        buttons.AddThemeConstantOverride("v_separation", 10);
        Button? first = null;
        foreach ((string text, Action act) in actions)
        {
            Button b = UiKit.Button(text, act, 150);
            first ??= b;
            buttons.AddChild(b);
        }

        verdict.AddChild(buttons);

        var grid = new GridContainer { Columns = 2, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
        grid.AddThemeConstantOverride("h_separation", (int)NameGap);
        grid.AddThemeConstantOverride("v_separation", 6);
        foreach ((string name, string value) in rows)
        {
            // (A name stays level with the first line of a number that wraps.)
            Label named = UiKit.Body(name, size, UiKit.Dim);
            named.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            grid.AddChild(named);
            Label number = UiKit.Body(value, size, wrap: natural > values);
            if (natural > values)
            {
                number.CustomMinimumSize = new Vector2(values, 0);
            }

            grid.AddChild(number);
        }

        HBoxContainer beside = UiKit.Row((int)((BesideGap - 4f) * 0.5f));
        beside.AddChild(verdict);
        beside.AddChild(new VSeparator());
        beside.AddChild(grid);

        VBoxContainer column = UiKit.Column(8);
        column.AddChild(UiKit.Body(where, 18, UiKit.Dim, wrap: true));
        column.AddChild(beside);
        Control overlay = UiKit.Overlay(UiKit.Panel(column));
        first?.CallDeferred(Control.MethodName.GrabFocus);
        return overlay;
    }

    /// <summary>
    /// The summary on a phone, in the interface's pixels: the verdict's side at its narrowest and its widest, the gap
    /// between it and the numbers (a rule in it), the gap between a number's name and the number, and the least a
    /// number's words are given before they wrap.
    /// </summary>
    private const float VerdictLeast = 380f, VerdictMost = 520f, BesideGap = 36f, NameGap = 24f, NumberLeast = 120f;

    /// <summary>The summary's headline, its colour, and a line saying what happened.</summary>
    private static (string Title, Color Colour, string Line) Verdict(GameMode mode, RoundOutcome outcome, SummaryFacts f)
    {
        string hit = f.HitBy is null ? "" : " " + f.HitBy;
        if (!f.Over)
        {
            // Skipped ahead while the others play on.
            return mode.Kind == MatchModeKind.FreeForAll
                ? ("ELIMINATED", UiKit.Bad, $"You placed {ModeText.Ordinal(f.Placing)} of {f.Players}; {f.OthersLeft} still in.{hit}")
                : ("YOU'RE OUT", UiKit.Bad, $"Your team fights on: {f.OursLeft} of yours against {f.OthersLeft}.{hit}");
        }

        if (outcome == RoundOutcome.Extracted)
        {
            return ("CASE RETRIEVED", UiKit.Good, f.ObjectiveLine ?? "The case is out.");
        }

        if (outcome == RoundOutcome.Held)
        {
            return ("ROOM HELD", UiKit.Good, f.ObjectiveLine ?? "The room is yours.");
        }

        switch (outcome)
        {
            case RoundOutcome.Captured:
                return ("FLAG CAPTURED", UiKit.Good, f.ObjectiveLine ?? "Your side carried their flag home.");
            case RoundOutcome.FlagLost:
                return ("FLAG LOST", UiKit.Bad, f.ObjectiveLine ?? "They carried your flag home.");
            case RoundOutcome.Escorted:
                return ("VIP OUT SAFE", UiKit.Good, f.ObjectiveLine ?? "The VIP got out.");
            case RoundOutcome.VipEscaped:
                return ("THEIR VIP GOT OUT", UiKit.Bad, f.ObjectiveLine ?? "The other side brought their VIP out.");
            case RoundOutcome.VipStopped:
                return ("VIP STOPPED", UiKit.Good, f.ObjectiveLine ?? "Your side put their VIP out.");
            case RoundOutcome.VipLost:
                return ("VIP DOWN", UiKit.Bad, f.ObjectiveLine ?? "Your VIP was put out.");
        }

        if (outcome == RoundOutcome.TimeUp && f.ObjectiveLine is { } how)
        {
            return ("TIME UP", UiKit.Bad, how);
        }

        // Defending an objective against people (online).
        switch (outcome)
        {
            case RoundOutcome.HeldOff:
                return ("HELD THEM OFF", UiKit.Good, "The clock ran out before the other side could do it.");
            case RoundOutcome.CaseLost:
                return ("CASE LOST", UiKit.Bad, f.ObjectiveLine ?? "The other side carried the case out.");
            case RoundOutcome.RoomLost:
                return ("ROOM LOST", UiKit.Bad, f.ObjectiveLine ?? "The other side held the room.");
        }

        return (mode.Kind, outcome) switch
        {
            (MatchModeKind.FreeForAll, RoundOutcome.Cleared) => ("LAST ONE STANDING", UiKit.Good, "Everyone else is out: you win."),
            (MatchModeKind.FreeForAll, RoundOutcome.Eliminated) =>
                ($"{(f.Winner ?? "SOMEONE ELSE").ToUpperInvariant()} WINS", UiKit.Bad, $"You placed {ModeText.Ordinal(f.Placing)} of {f.Players}.{hit}"),
            (MatchModeKind.FreeForAll, RoundOutcome.Traded) => ("TRADED", UiKit.Accent, "The last ones standing went out together."),
            (MatchModeKind.FreeForAll, RoundOutcome.TimeUp) =>
                ("TIME UP", UiKit.Bad, f.YouAreOut ? $"The clock ran out with {f.OthersLeft} still in. You placed {ModeText.Ordinal(f.Placing)} of {f.Players}."
                    : $"The clock ran out with {f.OthersLeft} others still in."),
            (MatchModeKind.Teams, RoundOutcome.Cleared) =>
                ("YOUR TEAM WINS", UiKit.Good, f.YouAreOut ? "Every opponent is out: your team finished the job without you." : "Every opponent is out."),
            (MatchModeKind.Teams, RoundOutcome.Eliminated) => ("YOUR TEAM IS OUT", UiKit.Bad, "The other team is the last one standing." + hit),
            (MatchModeKind.Teams, RoundOutcome.Traded) => ("TRADED", UiKit.Accent, "The last players of both teams went out together."),
            (MatchModeKind.Teams, RoundOutcome.TimeUp) =>
                ("TIME UP", UiKit.Bad, $"The clock ran out with {f.OursLeft} of yours and {f.OthersLeft} of theirs still in."),
            (_, RoundOutcome.Cleared) => ("CLEARED", UiKit.Good, "Every opponent is out."),
            (_, RoundOutcome.Eliminated) => ("ELIMINATED", UiKit.Bad, f.HitBy ?? "You were hit."),
            (_, RoundOutcome.Traded) => ("TRADED", UiKit.Accent, "You and the last opponent went out together."),
            (_, RoundOutcome.TimeUp) => ("TIME UP", UiKit.Bad, "The clock ran out."),
            _ => ("ROUND OVER", UiKit.Text, ""),
        };
    }

    public static string Clock(float seconds)
    {
        int s = (int)MathF.Ceiling(MathF.Max(0f, seconds));
        return $"{s / 60}:{s % 60:00}";
    }
}
