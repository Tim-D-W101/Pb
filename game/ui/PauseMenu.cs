using System;
using Godot;
using Pb.Game.Core;

namespace Pb.Game.Ui;

/// <summary>
/// Esc (or Start on a pad): pauses the game tree and offers Resume, Settings, Restart and Quit to the
/// menu. It keeps processing while the tree is paused.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    private Control _root = null!;
    private Control _main = null!;
    private Control _settings = null!;
    private SettingsMenu _menu = null!;
    private Action? _restart;

    /// <summary>A phone: the round as it stood when it was paused, kept as a picture under the menu while nothing of it is drawn.</summary>
    private TextureRect? _still;

    // A phone's paused round: the frames drawn when the pause was asked for (the menu comes up over the picture once
    // one more has been drawn, without the touch controls; -1: not waiting), and how many frames it has waited.
    private int _stillAfter = -1;
    private int _waited;

    /// <summary>
    /// Called as a phone's round is paused, before its picture is taken: whatever shouldn't be in the picture goes
    /// (the touch controls, which are gone while the menu's up).
    /// </summary>
    public Action? BeforeStill { get; set; }

    /// <summary>Whether the game is at the pause menu (true from the moment it's asked for; on a phone the menu itself comes up a frame later, over the round's picture).</summary>
    public bool Open { get; private set; }

    /// <param name="graphicsChanged">Applies a change to the graphics (preset, its parts, render scale).</param>
    /// <param name="hudChanged">Applies a change to the HUD (crosshair, its size).</param>
    /// <param name="quit">Playing with others: leaves the game (instead of only going back to the menu). A circuit round: back to the circuit.</param>
    /// <param name="quitText">The leave button's words, when <paramref name="quit"/> is set and "Leave the game" isn't right.</param>
    public void Build(GameSettings settings, PresentationDef view, Action<GameSettings> graphicsChanged, Action? restart, Action<GameSettings>? hudChanged = null,
        Action? quit = null, string? quitText = null)
    {
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
        _restart = restart;

        VBoxContainer main = UiKit.Column(12);
        main.AddChild(UiKit.Title("Paused", 44));
        main.AddChild(UiKit.Button("Resume", Close));
        main.AddChild(UiKit.Button("Settings", () => ShowSettings(true)));
        if (restart is not null)
        {
            main.AddChild(UiKit.Button("Restart", () =>
            {
                Close();
                _restart?.Invoke();
            }));
        }

        main.AddChild(UiKit.Button(quitText ?? (quit is null ? "Quit to menu" : "Leave the game"), () =>
        {
            GetTree().Paused = false;
            if (quit is not null)
            {
                quit();
                return;
            }

            GetTree().ChangeSceneToFile(GameSession.MainScene);
        }));
        _main = main;

        VBoxContainer settingsColumn = UiKit.Column(14);
        _menu = new SettingsMenu { Name = "SettingsMenu" };
        _menu.Build(settings, view, graphicsChanged, hudChanged);
        settingsColumn.AddChild(_menu);
        settingsColumn.AddChild(UiKit.Button("Back", () => ShowSettings(false), 200));
        _settings = settingsColumn;

        VBoxContainer holder = UiKit.Column(0);
        holder.AddChild(_main);
        holder.AddChild(_settings);
        PanelContainer card = UiKit.Panel(holder, TouchUi.Phone ? Math.Min(560f, TouchUi.CardWidth(560f)) : 560f);
        card.Name = "PauseCard";
        _root = UiKit.Overlay(card, dim: 0.5f);
        AddChild(_root);
        _root.Visible = false;
        ShowSettings(false);
    }

    /// <summary>
    /// A phone's paused round becomes a picture (<see cref="IdleDrawing"/>): the screen as it was last drawn is kept
    /// under the menu, and the 3D pass is turned off until the round goes on. Drawing a still screen only when it
    /// changes isn't enough by itself for a round: a 3D pass asks to be drawn again every frame (the sky, the wind in
    /// the weeds), paused or not. With it off, a paused round costs nothing; and a tap in the menu redraws the menu over
    /// a picture, not the whole place. If the screen can't be read back, the round is left drawn as it was.
    /// </summary>
    private void Freeze()
    {
        if (!IdleDrawing.Idle || _still is not null)
        {
            return;
        }

        Image? screen = GetViewport().GetTexture()?.GetImage();
        if (screen is null || screen.IsEmpty())
        {
            return;
        }

        _still = new TextureRect
        {
            Name = "Still", Texture = ImageTexture.CreateFromImage(screen), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _still.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_still);
        MoveChild(_still, 0); // under the menu, over everything of the round's
        GetViewport().Disable3D = true;
    }

    /// <summary>The round goes on (or is left): drawn again, the picture gone.</summary>
    private void Thaw()
    {
        if (_still is null)
        {
            return;
        }

        _still.QueueFree();
        _still = null;
        GetViewport().Disable3D = false;
    }

    /// <summary>(Left with the menu up, for the main menu or a restart: the next scene is drawn.)</summary>
    public override void _ExitTree() => Thaw();

    /// <summary>Whether a paused round is being kept as a picture, nothing of it drawn (a phone's).</summary>
    public bool Frozen => _still is not null;

    /// <summary>Whether opening the menu stops the game (not when playing with others: their round goes on).</summary>
    public bool PausesGame { get; set; } = true;

    /// <summary>Whether you're playing by touch (Phase 6): then closing the menu doesn't take the mouse, there's none to take.</summary>
    public Func<bool>? Touching { get; set; }

    public void Toggle()
    {
        if (Open)
        {
            Close();
            return;
        }

        Open = true;
        GetTree().Paused = PausesGame;
        // A stopped round is a still picture: a phone doesn't keep drawing it (one with others goes on behind the menu).
        IdleDrawing.Idle = PausesGame;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (IdleDrawing.Idle && DisplayServer.GetName() != "headless")
        {
            // The menu comes up over a picture of the round as it stands with the touch controls gone: they go now, a
            // frame is drawn without them, and then the picture is taken and the menu shown (_Process).
            BeforeStill?.Invoke();
            _stillAfter = Engine.GetFramesDrawn();
            _waited = 0;
            return;
        }

        ShowMenu();
    }

    private void ShowMenu()
    {
        _root.Visible = true;
        ShowSettings(false);
        _main.GetChild<Button>(1).GrabFocus();
    }

    public override void _Process(double delta)
    {
        if (_stillAfter < 0)
        {
            return;
        }

        // A frame has been drawn since the round stopped (or none is going to be: the game isn't on the screen).
        if (Engine.GetFramesDrawn() > _stillAfter || ++_waited > 3)
        {
            _stillAfter = -1;
            Freeze();
            ShowMenu();
        }
    }

    public void Close()
    {
        Open = false;
        _stillAfter = -1;
        _root.Visible = false;
        GetTree().Paused = false;
        IdleDrawing.Idle = false;
        Thaw();
        if (Touching?.Invoke() != true)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    /// <summary>A step back (a phone's back button): from the settings to the menu, from the menu back to the round.</summary>
    public void Back()
    {
        if (_settings.Visible)
        {
            ShowSettings(false);
        }
        else
        {
            Close();
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Open && e.IsActionPressed("pause") && !_menu.Capturing)
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    public void ShowSettings(bool show)
    {
        _main.Visible = !show;
        _settings.Visible = show;
    }
}
