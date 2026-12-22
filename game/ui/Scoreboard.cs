using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pb.Sim;
using Pb.Sim.Data;
using Pb.Sim.Players;

namespace Pb.Game.Ui;

/// <summary>
/// Held on Tab: everyone in the round, side by side (or, in free-for-all, one list by eliminations): who's still in,
/// their eliminations and hits so far, and for people their ping (bots are marked so).
/// </summary>
public partial class Scoreboard : PanelContainer
{
    private SimWorld _sim = null!;
    private Func<int, Color> _teamColor = null!;
    private Func<PlayerState, int?> _ping = null!;
    private Func<PlayerState, bool> _person = null!;
    private MatchModeKind _mode;
    private int _you;
    private VBoxContainer _rows = null!;
    private Label _title = null!;
    private double _sinceRefresh = 1.0;
    private bool _phone;
    private float _inner;

    /// <param name="ping">A person's ping (ms), or null for a bot (or nobody known).</param>
    /// <param name="person">Whether a player is a person (else a bot).</param>
    public void Initialize(SimWorld sim, MatchModeKind mode, int you, Func<int, Color> teamColor, Func<PlayerState, int?> ping, Func<PlayerState, bool> person,
        string title)
    {
        _sim = sim;
        _mode = mode;
        _you = you;
        _teamColor = teamColor;
        _ping = ping;
        _person = person;
        MouseFilter = MouseFilterEnum.Ignore;
        // A phone centres this panel, so it has to clear a notch on both sides and still leave a 5 v 5 inside the
        // screen. The desktop's 760 is a floor; the columns below are what actually set its width.
        _phone = TouchUi.Phone;
        _inner = _phone ? Math.Max(240f, TouchUi.CardWidth(10_000f) - TouchUi.PanelPadding) : 0f;
        if (!_phone)
        {
            CustomMinimumSize = new Vector2(760, 0);
        }

        VBoxContainer column = UiKit.Column(_phone ? 4 : 8);
        _title = UiKit.Title(title, _phone ? 22 : 28);
        if (_phone)
        {
            _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _title.CustomMinimumSize = new Vector2(_inner, 0);
        }

        column.AddChild(_title);
        _rows = UiKit.Column(4);
        column.AddChild(_rows);
        AddChild(column);
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            _sinceRefresh = 1.0;
            return;
        }

        _sinceRefresh += delta;
        if (_sinceRefresh >= 0.25)
        {
            _sinceRefresh = 0;
            Refresh();
        }
    }

    private void Refresh()
    {
        foreach (Node child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        // A front line counts points for a side, and for each player the trips back too (a phone's column takes one short word).
        Pb.Sim.Match.FrontLineState? front = _sim.Match?.FrontLine;
        _rows.AddChild(Row("", "Put out", "Hits", front is null ? "" : _phone ? "Trips" : "Trips back", "Ping", UiKit.Dim, header: true));
        IEnumerable<IGrouping<int, PlayerState>> sides = _mode == MatchModeKind.FreeForAll
            ? new[] { _sim.Players.GroupBy(_ => 0).First() }
            : _sim.Players.GroupBy(p => (int)p.Team).OrderBy(g => g.Key);
        PlayerState? me = _sim.FindPlayer(_you);
        foreach (IGrouping<int, PlayerState> side in sides)
        {
            if (_mode != MatchModeKind.FreeForAll)
            {
                string name = me is not null && side.Key == me.Team ? "Your side" : "Their side";
                string stands = front is null ? $"{side.Count(p => p.Alive)} of {side.Count()} still in"
                    : $"{front.SideOf(side.Key).Points} point{(front.SideOf(side.Key).Points == 1 ? "" : "s")}, {front.SideOf(side.Key).Hits} hits";
                Label sideName = UiKit.Body($"{name}  ·  {stands}", _phone ? 16 : 20, _teamColor(side.Key), wrap: _phone);
                if (_phone)
                {
                    sideName.CustomMinimumSize = new Vector2(_inner, 0);
                }

                _rows.AddChild(sideName);
            }

            foreach (PlayerState p in side.OrderByDescending(p => p.Eliminations).ThenByDescending(p => p.Hits).ThenBy(p => p.Id))
            {
                string ping = _person(p) ? _ping(p) is { } ms ? $"{ms} ms" : "" : "bot";
                string status = p.Left ? "left" : front is not null ? p.TimesOut.ToString() : p.Alive ? "in" : "out";
                Color colour = p.Id == _you ? UiKit.Accent : p.Alive ? _teamColor(p.Team) : UiKit.Dim;
                string name = p.Id == _you && p.Name != "You" ? p.Name + " (you)" : p.Name;
                _rows.AddChild(Row(name, p.Eliminations.ToString(), p.Hits.ToString(), status, ping, colour, header: false));
            }

            _rows.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        }
    }

    private HBoxContainer Row(string name, string eliminations, string hits, string status, string ping, Color colour, bool header)
    {
        // Phone columns share the card's inner width (four gaps). A long name is cut rather than pushing the panel
        // under a notch. The desktop's widths are the ones the 760-wide board was drawn with.
        float gap = _phone ? 8f : 12f;
        float elim = _phone ? 52f : 80f;
        float hitsW = _phone ? 48f : 80f;
        float statusW = _phone ? 52f : 90f;
        float pingW = _phone ? 64f : 100f;
        float nameW = _phone ? Math.Max(120f, _inner - 4f * gap - elim - hitsW - statusW - pingW) : 330f;
        HBoxContainer row = UiKit.Row((int)gap);
        int size = header ? (_phone ? 14 : 16) : (_phone ? 16 : 20);
        Color text = header ? UiKit.Dim : colour;
        void Cell(string value, float width, HorizontalAlignment align, bool trim)
        {
            Label label = UiKit.Body(value, size, text);
            label.CustomMinimumSize = new Vector2(width, 0);
            label.HorizontalAlignment = align;
            if (trim)
            {
                label.ClipText = true;
                label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            }

            row.AddChild(label);
        }

        Cell(name, nameW, HorizontalAlignment.Left, trim: _phone);
        Cell(eliminations, elim, HorizontalAlignment.Right, trim: false);
        Cell(hits, hitsW, HorizontalAlignment.Right, trim: false);
        Cell(status, statusW, HorizontalAlignment.Right, trim: false);
        Cell(ping, pingW, HorizontalAlignment.Right, trim: false);
        return row;
    }
}
