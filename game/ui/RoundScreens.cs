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

/// <summary>
/// What a round is: the level (for the place in it), its difficulty tier, the mode, the size and the objective; for a front
/// line, how many paintballs each (<paramref name="Balls"/>).
/// </summary>
public sealed record RoundInfo(LevelLayout Level, TierDef Tier, GameMode Mode, int Size, ObjectiveChoice Objective, int Balls = 0)
{
    /// <summary>"Free-for-all · 8 players · Normal", "Teams · 3 v 3 · Retrieve · Hard".</summary>
    public string Line => Mode.IsFrontLine
        ? $"{Mode.DisplayName} · {ModeText.Size(Mode, Size)} · {Balls} paintballs each · {Tier.DisplayName}"
        : Objective.Kind == ObjectiveKind.Eliminate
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

    /// <summary>A front line's score, from your side (null in every other round).</summary>
    public FrontLineFacts? FrontLine { get; init; }

    /// <summary>
    /// The circuit run has no stop left to open: this win was the last one. The headline says the circuit is complete.
    /// </summary>
    public bool CircuitComplete { get; init; }

    /// <summary>Which of your bests here this round beat (none until the round is over and in your records).</summary>
    public BeatenBests Beaten { get; init; }
}

/// <summary>A front line's score for the summary: each side's points, and the opponents each sent back.</summary>
public sealed record FrontLineFacts(int Points, int TheirPoints, int Hits, int TheirHits);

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
    /// <param name="front">The front line, when that's what is being played: its rules in place of a round's.</param>
    public static Control Briefing(RoundInfo round, Action start, Action back, Control? map = null, ObjectiveState? objective = null,
        string? waiting = null, PlayerState? you = null, Func<int, string?>? nameOf = null, FrontLineState? front = null)
    {
        TierDef tier = round.Tier;
        bool phone = TouchUi.Phone;
        VBoxContainer column = UiKit.Column(phone ? 8 : 12);
        column.AddChild(UiKit.Body("BRIEFING", phone ? 16 : 18, UiKit.Accent));
        Label placeName = UiKit.Title(round.Level.DisplayName, phone ? 32 : 44);
        column.AddChild(placeName);
        Label? partName = null;
        if (round.Place is { } place)
        {
            partName = UiKit.Title(place.DisplayName, phone ? 24 : 30, UiKit.Accent);
            column.AddChild(partName);
        }

        Label clock = UiKit.Body($"{round.Line} · {Clock(front?.Rules.MatchTime ?? tier.TimeLimit_s)} on the clock", phone ? 18 : 22, UiKit.Dim, wrap: phone);
        column.AddChild(clock);
        int buttonsAt = column.GetChildCount();
        // On a phone the text is as wide as a card that clears a notch, with the plan below.
        float text = phone
            ? Math.Max(240f, TouchUi.CardWidth(760f) - TouchUi.PanelPadding)
            : Math.Min(720f, TouchUi.Room(800f, TouchUi.PanelPadding));
        if (phone)
        {
            placeName.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            placeName.CustomMinimumSize = new Vector2(text, 0);
            if (partName is not null)
            {
                partName.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                partName.CustomMinimumSize = new Vector2(text, 0);
            }

            clock.CustomMinimumSize = new Vector2(text, 0);
        }
        Label description = UiKit.Body(round.Place?.Description ?? round.Level.Description, 19, UiKit.Text, wrap: true);
        description.CustomMinimumSize = new Vector2(text, 0);
        column.AddChild(description);
        column.AddChild(new HSeparator());
        string moving = TouchUi.Phone ? "Crouch to move quietly, and AIM for a careful shot: the view narrows and the look slows."
            : "Crouch to move quietly, lean (Q/E) round corners, and swap shoulders (X) for left-hand edges.";
        List<string> lines = front is not null ? new List<string>(FrontLineGoal(front)) { moving }
            : new List<string>(objective is null ? Goal(round) : Goal(round.Mode, objective, you, nameOf))
            {
                "One hit and you're out, them too. A bounce doesn't count.",
                $"You start with a full loader and {tier.StartPods} pod{(tier.StartPods == 1 ? "" : "s")}. " + Pickups(round),
                moving,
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

        Button leave = UiKit.Button(waiting is null ? "Back" : "Leave", back, phone ? 0 : 200);
        if (phone)
        {
            // Share the card's width: a fixed 240 + 200 would push a notched screen's card into the camera hole.
            if (go is not null)
            {
                go.CustomMinimumSize = new Vector2(0f, 46f);
            }

            leave.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            leave.CustomMinimumSize = new Vector2(0f, 46f);
        }

        buttons.AddChild(leave);
        column.AddChild(buttons);
        if (TouchUi.Phone)
        {
            // A phone's screen is shorter than the card: Start and Back come first, where they're seen without scrolling.
            column.MoveChild(buttons, buttonsAt);
        }

        Control content = column;
        float width = phone ? text + TouchUi.PanelPadding : TouchUi.Room(800f);
        if (map is not null && phone)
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

        PanelContainer briefing = UiKit.Panel(content, width);
        briefing.Name = "Briefing";
        Control overlay = UiKit.Overlay(briefing, dim: 0.35f);
        // Waiting for others, nothing has the focus: a press of Space or Enter mustn't leave the game.
        go?.CallDeferred(Control.MethodName.GrabFocus);
        return overlay;
    }

    /// <summary>How a front line's played, with its own numbers.</summary>
    private static string[] FrontLineGoal(FrontLineState front)
    {
        FrontLineRules r = front.Rules;
        static string Secs(float s) => $"{s:0.#} second{(s == 1f ? "" : "s")}";
        return new[]
        {
            $"Both sides start behind their own barrier. Get someone behind theirs and hold it for {Secs(r.Hold)} with none of them there for a point: " +
            $"first to {r.PointsToWin} wins.",
            $"Hit, you're sent back: after {Secs(r.SendBack)}{(r.SendBackGrow > 0f ? " (longer the longer nobody scores)" : "")} you're behind your own barrier " +
            $"with a full load, and paint can't touch you for {Secs(r.Shield)}, till you fire or cross it.{(r.TeammateHitsCount ? "" : " A teammate's paint doesn't count.")}",
            $"You have {front.Balls} paintballs, all in the loader, and no pods. Run low and you're filled up after {Secs(r.Refill)} back behind your barrier.",
        };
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

    /// <summary>Said under the round's own result when this win finished a circuit run.</summary>
    public const string CompleteTitle = "CIRCUIT COMPLETE";

    /// <summary>The summary: how the round went from your side, your numbers, and what next.</summary>
    /// <param name="actions">Playing with others, or a circuit round: these buttons instead of Retry, Level select and Main menu.</param>
    /// <param name="note">Playing with others: a line under the numbers (what happens next).</param>
    public static Control Summary(RoundInfo round, float elapsed, PlayerStats you, SummaryFacts facts, Action retry, Action levelSelect,
        Action mainMenu, IReadOnlyList<(string Text, Action Act)>? actions = null, string? note = null)
    {
        (string title, Color colour, string line) = Verdict(round.Mode, facts.Outcome, facts);
        if (facts.CircuitComplete)
        {
            // The round still says how it was won. The headline is the run, which has nowhere left to go.
            title = CompleteTitle;
            colour = UiKit.Good;
            line = line.Length == 0 ? "That's the last stop." : $"{line} That's the last stop.";
        }

        // A phone's screen is about 480 of the interface's pixels tall once the interface is drawn big enough to tap, so
        // the desktop's 56-point headline and eight rows don't fit: the buttons sat below the fold. The phone's card is
        // shorter, and no wider than one centred clear of a notch.
        bool phone = TouchUi.Phone;
        float textWidth = phone ? Math.Max(240f, TouchUi.CardWidth(660f) - TouchUi.PanelPadding) : 580f;
        VBoxContainer column = UiKit.Column(phone ? 6 : 12);
        Label where = UiKit.Body($"{round.Where} · {round.Line}", phone ? 16 : 20, UiKit.Dim, wrap: phone);
        where.Name = "Where";
        if (phone)
        {
            where.CustomMinimumSize = new Vector2(textWidth, 0);
        }

        column.AddChild(where);
        Label heading = UiKit.Title(title, phone ? 32 : 56, colour);
        if (phone)
        {
            heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            heading.CustomMinimumSize = new Vector2(textWidth, 0);
        }

        heading.Name = "Verdict";
        column.AddChild(heading);
        Label said = UiKit.Body(line, phone ? 16 : 20, UiKit.Text, wrap: true);
        said.Name = "VerdictLine";
        said.CustomMinimumSize = new Vector2(textWidth, 0);
        column.AddChild(said);
        if (NewBest(facts.Beaten, elapsed, you) is { } best)
        {
            Label newBest = UiKit.Body(best, phone ? 16 : 22, UiKit.Accent, wrap: true);
            newBest.Name = "NewBest";
            newBest.CustomMinimumSize = new Vector2(textWidth, 0);
            column.AddChild(newBest);
        }

        column.AddChild(new HSeparator());

        var rows = new List<(string Name, string Value)>();
        if (round.Mode.Kind == MatchModeKind.FreeForAll && facts.Placing > 0)
        {
            rows.Add(("Placing", $"{ModeText.Ordinal(facts.Placing)} of {facts.Players}"));
        }

        rows.Add(("Time", Clock(elapsed)));
        if (facts.ObjectiveRow is { } objectiveRow)
        {
            rows.Add(objectiveRow);
        }

        if (facts.FrontLine is { } front)
        {
            rows.Add(("Points", $"{front.Points} : {front.TheirPoints}"));
            rows.Add(("Sides' hits", $"{front.Hits} : {front.TheirHits}"));
            rows.Add(("You sent back", you.Eliminations.ToString()));
            rows.Add(("Your trips back", you.TimesOut.ToString()));
        }
        else
        {
            rows.Add(("Eliminations", $"{you.Eliminations} of {facts.Opponents}"));
        }

        rows.Add(("Shots", you.Shots.ToString()));
        rows.Add(("Hits", you.Hits.ToString()));
        rows.Add(("Accuracy", you.Shots > 0 ? $"{you.Accuracy * 100:0}%" : "–"));
        if (facts.FrontLine is null)
        {
            rows.Add(("Pickups", you.Pickups.ToString()));
        }

        // The figures that beat your best are picked out in the line's colour.
        var picked = new HashSet<string>();
        if (facts.Beaten.Clear_s is not null)
        {
            picked.Add("Time");
        }

        if (facts.Beaten.Eliminations is not null)
        {
            picked.Add("Eliminations");
        }

        if (facts.Beaten.Accuracy is not null)
        {
            picked.Add("Accuracy");
        }

        column.AddChild(phone ? PhoneStats(rows, textWidth, picked) : DesktopStats(rows, picked));
        if (note is not null)
        {
            Label status = UiKit.Body(note, phone ? 15 : 18, UiKit.Dim, wrap: true);
            status.Name = "Status";
            status.CustomMinimumSize = new Vector2(textWidth, 0);
            column.AddChild(status);
        }

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, phone ? 4 : 8) });
        IReadOnlyList<(string Text, Action Act)> choices = actions ?? new (string, Action)[] { ("Retry", retry), ("Level select", levelSelect), ("Main menu", mainMenu) };
        HBoxContainer buttons = UiKit.Row(phone ? 8 : 12);
        Button? first = null;
        float buttonWidth = phone ? 0f : 200f;
        foreach ((string text, Action act) in choices)
        {
            // On a phone the buttons share the card's width and clip rather than widen it past the screen.
            Button b = UiKit.Button(text, act, (int)buttonWidth);
            if (phone)
            {
                b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                b.CustomMinimumSize = new Vector2(0f, 44f);
                b.AddThemeFontSizeOverride("font_size", 16);
                b.ClipText = true;
            }

            b.Name = text;
            first ??= b;
            buttons.AddChild(b);
        }

        column.AddChild(buttons);
        PanelContainer card = UiKit.Panel(column, phone ? textWidth + TouchUi.PanelPadding : 660f);
        card.Name = "Summary";
        Control overlay = UiKit.Overlay(card);
        first?.CallDeferred(Control.MethodName.GrabFocus);
        return overlay;
    }

    /// <summary>
    /// "New best: fastest win 4:12 (was 5:03), accuracy 34% (was 28%)", or null if the round beat none of yours. A best
    /// beaten by less than its figure shows doesn't say what it was, which would read the same.
    /// </summary>
    private static string? NewBest(BeatenBests beaten, float elapsed, PlayerStats you)
    {
        if (!beaten.Any)
        {
            return null;
        }

        static string Said(string what, string now, string was) => now == was ? $"{what} {now}" : $"{what} {now} (was {was})";
        var bests = new List<string>();
        if (beaten.Clear_s is { } clear)
        {
            bests.Add(Said("fastest win", Clock(elapsed), Clock(clear)));
        }

        if (beaten.Accuracy is { } accuracy)
        {
            bests.Add(Said("accuracy", $"{you.Accuracy * 100:0}%", $"{accuracy * 100:0}%"));
        }

        if (beaten.Eliminations is { } eliminations)
        {
            bests.Add(Said("eliminations", you.Eliminations.ToString(), eliminations.ToString()));
        }

        return $"New best: {string.Join(", ", bests)}";
    }

    /// <summary>The desktop's two columns: a name, then its figure (those in <paramref name="picked"/> picked out).</summary>
    private static GridContainer DesktopStats(List<(string Name, string Value)> rows, HashSet<string> picked)
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 40);
        grid.AddThemeConstantOverride("v_separation", 8);
        foreach ((string name, string value) in rows)
        {
            grid.AddChild(UiKit.Body(name, 22, UiKit.Dim));
            grid.AddChild(UiKit.Body(value, 22, picked.Contains(name) ? UiKit.Accent : null));
        }

        return grid;
    }

    /// <summary>Two pairs to a row, so eight figures take four lines instead of eight.</summary>
    private static GridContainer PhoneStats(List<(string Name, string Value)> rows, float width, HashSet<string> picked)
    {
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 2);
        float pair = (width - 10f) * 0.5f;
        float nameW = MathF.Round(pair * 0.46f);
        float valueW = pair - nameW - 10f;
        foreach ((string name, string value) in rows)
        {
            Label n = UiKit.Body(name, 16, UiKit.Dim);
            n.CustomMinimumSize = new Vector2(nameW, 0f);
            Label v = UiKit.Body(value, 16, picked.Contains(name) ? UiKit.Accent : null, wrap: true);
            v.CustomMinimumSize = new Vector2(valueW, 0f);
            grid.AddChild(n);
            grid.AddChild(v);
        }

        return grid;
    }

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

        switch (outcome)
        {
            case RoundOutcome.FrontLineWon:
                return ("YOUR SIDE WINS", UiKit.Good, f.ObjectiveLine ?? "");
            case RoundOutcome.FrontLineLost:
                return ("THEIR SIDE WINS", UiKit.Bad, f.ObjectiveLine ?? "");
            case RoundOutcome.FrontLineDrawn:
                return ("A DRAW", UiKit.Accent, f.ObjectiveLine ?? "");
            case RoundOutcome.Cleared when f.FrontLine is not null:
                return ("YOUR SIDE WINS", UiKit.Good, "There's nobody left on the other side.");
            case RoundOutcome.Eliminated when f.FrontLine is not null:
                return ("THEIR SIDE WINS", UiKit.Bad, "There's nobody left on your side.");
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
