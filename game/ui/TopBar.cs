using System;
using Godot;
using Pb.Sim;
using Pb.Sim.Players;

namespace Pb.Game.Ui;

/// <summary>
/// The top of the match HUD (spec §6): the round clock in the middle, your team's players to its left
/// and the opponents to its right, one icon each, filled in the team colour while they're in and greyed
/// out with a cross once they're out.
/// </summary>
public partial class TopBar : Control
{
    private const float FullClockHalfWidth = 64f;
    private const float FullSpacing = 6f;
    private const float FullTop = 16f;
    private const int FullClockFont = 30;

    /// <summary>How much smaller it's all drawn when it's compact, and how near the top edge (px).</summary>
    private const float CompactScale = 0.68f;
    private const float CompactTop = 4f;

    private bool _compact;

    private float Shrink => _compact ? CompactScale : 1f;

    private float ClockHalfWidth => FullClockHalfWidth * Shrink;

    private float Spacing => FullSpacing * Shrink;

    private float Top => _compact ? CompactTop : FullTop;

    private float IconSize => _icon * Shrink;

    /// <summary>
    /// Drawn thinner (Phase 7, a phone's Minimal layout): the clock and the icons about two thirds the size, hard against
    /// the top edge.
    /// </summary>
    public bool Compact
    {
        get => _compact;
        set
        {
            if (_compact != value)
            {
                _compact = value;
                PlaceClock();
                QueueRedraw();
            }
        }
    }

    /// <summary>Where the bar ends (px from the top), for what's laid out under it.</summary>
    public float Bottom => Top + IconSize + 12f * Shrink;

    private SimWorld _sim = null!;
    private int _heroTeam;
    private Color[] _teams = Array.Empty<Color>();
    private float _icon;
    private Func<string> _clock = () => "";
    private Label _label = null!;

    public void Initialize(SimWorld sim, PlayerState hero, Color[] teamColors, float iconSize, Func<string> clock)
    {
        _sim = sim;
        _heroTeam = hero.Team;
        _teams = teamColors;
        _icon = iconSize;
        _clock = clock;
        MouseFilter = MouseFilterEnum.Ignore;
        // Already in the tree: anchors and offsets both, or it keeps its current (empty) rect.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _label = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            LabelSettings = new LabelSettings { FontSize = FullClockFont, OutlineSize = 8, OutlineColor = new Color(0, 0, 0, 0.85f) },
        };
        AddChild(_label);
        _label.SetAnchorsPreset(LayoutPreset.CenterTop, keepOffsets: true);
        PlaceClock();
    }

    /// <summary>The clock between the two sides' icons, level with them, at the bar's size.</summary>
    private void PlaceClock()
    {
        if (_label is null)
        {
            return;
        }

        _label.LabelSettings.FontSize = Mathf.RoundToInt(FullClockFont * Shrink);
        _label.LabelSettings.OutlineSize = Mathf.RoundToInt(8 * Shrink);
        _label.OffsetLeft = -ClockHalfWidth;
        _label.OffsetRight = ClockHalfWidth;
        if (!_compact)
        {
            _label.VerticalAlignment = VerticalAlignment.Top;
            _label.OffsetTop = Top - 12f;
            _label.OffsetBottom = Top + 28f;
            return;
        }

        // Compact: centred on the icons' own middle, whatever the font's size.
        float middle = Top + IconSize * 0.5f + 6f * Shrink;
        _label.VerticalAlignment = VerticalAlignment.Center;
        _label.OffsetTop = middle - 16f;
        _label.OffsetBottom = middle + 16f;
    }

    public override void _Process(double delta)
    {
        if (_sim is null)
        {
            return;
        }

        _label.Text = _clock();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_sim is null)
        {
            return;
        }

        float centre = Size.X * 0.5f;
        float y = Top + IconSize * 0.5f + 6f * Shrink;
        int left = 0;
        int right = 0;
        foreach (PlayerState p in _sim.Players)
        {
            bool ours = p.Team == _heroTeam;
            int index = ours ? left++ : right++;
            float offset = ClockHalfWidth + IconSize * 0.5f + index * (IconSize + Spacing);
            float x = ours ? centre - offset : centre + offset;
            Icon(new Vector2(x, y), _teams[p.Team % _teams.Length], p.Alive);
        }
    }

    private void Icon(Vector2 at, Color colour, bool alive)
    {
        float r = IconSize * 0.5f;
        DrawCircle(at, r + 1.5f, new Color(0, 0, 0, 0.75f));
        if (alive)
        {
            DrawCircle(at, r, colour);
            return;
        }

        DrawCircle(at, r, new Color(0.18f, 0.18f, 0.18f, 0.9f));
        float k = r * 0.55f;
        var mark = new Color(0.85f, 0.85f, 0.85f, 0.9f);
        DrawLine(at + new Vector2(-k, -k), at + new Vector2(k, k), mark, 2f);
        DrawLine(at + new Vector2(-k, k), at + new Vector2(k, -k), mark, 2f);
    }
}
