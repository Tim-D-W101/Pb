#nullable enable
using System;
using Godot;
using Pb.Game.Core;
using Pb.Sim.Data;
using Pb.Sim.Level;

namespace Pb.Game.Ui;

/// <summary>
/// The card up while a place is built (Phase 7): its picture and name, the round in a line, a bar of how far the
/// building has got and a word on what's being built now. The menu puts one up as it starts a round, and the level puts
/// its own up in its place and moves the bar as it builds (<see cref="Pb.Game.Core.LevelMain"/> builds a place a part at
/// a time with a frame drawn between the parts; it used to build it in one go behind a still screen, ten seconds and
/// more with nothing to say the game hadn't stopped).
/// </summary>
public partial class LoadingCard : CanvasLayer
{
    /// <summary>What's being loaded: the place's name, the round in a line, and the place's picture if it has one.</summary>
    public readonly record struct What(string Name, string Line, Texture2D? Picture)
    {
        /// <summary>
        /// A round's: the area's name, then the place in it (unless that's the whole of it) and the round in a line
        /// (<see cref="RoundInfo.Line"/>), with the menu's picture of the place. Whoever starts a level says this, and
        /// the level says it again once it has read the round, so the words are made here and nowhere else.
        /// </summary>
        public static What Of(AreaEntryDef area, PlaceSpec place, string round) =>
            new(area.DisplayName, (place.Whole ? "" : place.DisplayName + " · ") + round, PlaceStills.For(area.Id, place.Id));
    }

    /// <summary>
    /// What the next level to start is loading, said by whoever started it (the menu, a round started again), so its
    /// card says so from its first frame, before it has read which round it is. Taken once.
    /// </summary>
    public static What? Next { get; set; }

    /// <summary>The card's width, and the picture's height at it (the pictures are 720 × 320), in the interface's pixels.</summary>
    private const float Width = 520f, PictureHeight = Width * 320f / 720f;

    /// <summary>
    /// What the card takes of the screen's height without its picture, with a margin above and below: on a short screen
    /// the picture gets what's left, and under <see cref="LeastPicture"/> of it isn't shown.
    /// </summary>
    private const float RestHeight = 270f, LeastPicture = 80f;

    private Control _root = null!;
    private TextureRect _picture = null!;
    private Label _name = null!, _line = null!, _stage = null!;
    private ColorRect _fill = null!;

    /// <summary>Puts a card up over everything under <paramref name="parent"/>, with a bar or (the training ground, built in one go) without.</summary>
    public static LoadingCard Over(Node parent, What what, bool bar = true)
    {
        var card = new LoadingCard { Name = "Loading", Layer = 100, ProcessMode = ProcessModeEnum.Always };
        card.Build(what, bar);
        parent.AddChild(card);
        return card;
    }

    private void Build(What what, bool bar)
    {
        // Over the whole screen, and nothing under it takes a click or a tap meanwhile.
        Control root = _root = new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Stop, Theme = UiKit.Theme };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        root.AddChild(UiKit.Backdrop());

        VBoxContainer column = UiKit.Column(10);
        _picture = new TextureRect
        {
            Name = "Picture",
            CustomMinimumSize = new Vector2(Width, PictureHeight),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Visible = false,
        };
        column.AddChild(_picture);
        column.AddChild(UiKit.Body("LOADING", 18, UiKit.Accent));
        _name = UiKit.Title("", 40);
        column.AddChild(_name);
        _line = UiKit.Body("", 20, UiKit.Dim);
        column.AddChild(_line);

        var track = new ColorRect { Name = "Bar", Color = new Color(1f, 1f, 1f, 0.12f), CustomMinimumSize = new Vector2(0f, 8f), Visible = bar };
        _fill = new ColorRect { Name = "Fill", Color = UiKit.Accent };
        _fill.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _fill.AnchorRight = 0f;
        track.AddChild(_fill);
        column.AddChild(track);
        _stage = UiKit.Body("", 16, UiKit.Dim);
        _stage.Visible = bar;
        column.AddChild(_stage);

        var centre = new CenterContainer();
        centre.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        centre.AddChild(UiKit.Panel(column, Width));
        root.AddChild(centre);
        // The screen's size in the interface's pixels is known once the card is laid out, and changes if the interface
        // is drawn bigger meanwhile (a level started without the menu scales it for a phone after its data is read).
        root.Resized += Fit;
        Say(what);
    }

    /// <summary>The picture as tall as the screen has room for, or left off a screen too short for it and the words.</summary>
    private void Fit()
    {
        float room = _root.Size.Y > 0f ? _root.Size.Y - RestHeight : PictureHeight;
        _picture.CustomMinimumSize = new Vector2(Width, Math.Clamp(room, 0f, PictureHeight));
        _picture.Visible = _picture.Texture is not null && room >= LeastPicture;
    }

    /// <summary>What's loading (the level says so itself once it has read which round it is).</summary>
    public void Say(What what)
    {
        _name.Text = what.Name;
        _line.Text = what.Line;
        _picture.Texture = what.Picture;
        Fit();
    }

    /// <summary>The bar at <paramref name="share"/> of its length (0 to 1), and what's being built now.</summary>
    public void Stage(float share, string words)
    {
        _fill.AnchorRight = Math.Clamp(share, 0f, 1f);
        _stage.Text = words;
    }
}
