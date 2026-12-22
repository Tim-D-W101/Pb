using System;
using Godot;

namespace Pb.Game.Ui;

/// <summary>
/// The shared look of menus and overlays, built in code: dark translucent panels, a paint-orange
/// accent, and large type that reads from across a room.
/// </summary>
public static class UiKit
{
    public static readonly Color Accent = new(1f, 0.52f, 0.16f);
    public static readonly Color Text = new(0.94f, 0.93f, 0.9f);
    public static readonly Color Dim = new(0.64f, 0.63f, 0.6f);
    public static readonly Color Good = new(0.45f, 0.85f, 0.45f);
    public static readonly Color Bad = new(0.95f, 0.38f, 0.32f);

    private static Theme? _theme;

    public static Theme Theme => _theme ??= BuildTheme();

    public static Label Title(string text, int size = 46, Color? color = null)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Left };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Text);
        return label;
    }

    public static Label Body(string text, int size = 20, Color? color = null, bool wrap = false)
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Text);
        return label;
    }

    public static Button Button(string text, Action pressed, int minWidth = 280, bool enabled = true)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(minWidth, 46),
            Disabled = !enabled,
            FocusMode = Control.FocusModeEnum.All,
        };
        bool back = text.StartsWith("Back", StringComparison.Ordinal) || text.StartsWith("Cancel", StringComparison.Ordinal);
        button.Pressed += back ? Pb.Game.Audio.UiSounds.Back : Pb.Game.Audio.UiSounds.Click;
        button.Pressed += pressed;
        button.MouseEntered += Pb.Game.Audio.UiSounds.Hover;
        return button;
    }

    public static VBoxContainer Column(int separation = 12)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", separation);
        return column;
    }

    public static HBoxContainer Row(int separation = 12)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", separation);
        return row;
    }

    /// <summary>
    /// A padded panel around <paramref name="content"/>. On a phone it lets touches through to what holds it, so a drag
    /// on it scrolls the page it's on (a panel stops them otherwise).
    /// </summary>
    public static PanelContainer Panel(Control content, float minWidth = 0f)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(minWidth, 0f) };
        if (TouchUi.Phone)
        {
            panel.MouseFilter = Control.MouseFilterEnum.Pass;
        }

        panel.AddChild(content);
        return panel;
    }

    /// <summary>The plain backdrop behind the menus and the loading card: a warm-to-cold overcast wash with a darker floor.</summary>
    public static TextureRect Backdrop()
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(0.16f, 0.15f, 0.14f));
        gradient.SetColor(1, new Color(0.05f, 0.055f, 0.06f));
        var texture = new GradientTexture2D
        {
            Gradient = gradient, FillFrom = new Vector2(0.2f, 0f), FillTo = new Vector2(0.8f, 1f), Width = 256, Height = 256,
        };
        var rect = new TextureRect { Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    /// <summary>
    /// A full-screen layer that centres its child, over an optional dimmed backdrop. On a phone a card taller (or wider)
    /// than the screen scrolls by dragging, so nothing on it is out of reach.
    /// </summary>
    public static Control Overlay(Control child, float dim = 0.55f)
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.Theme = Theme;
        var backdrop = new ColorRect { Color = new Color(0f, 0f, 0f, dim), MouseFilter = Control.MouseFilterEnum.Ignore };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(backdrop);
        var centre = new CenterContainer();
        centre.AddChild(child);
        if (TouchUi.Phone)
        {
            // The bars themselves sit on the screen's edge, under a notch, and a drag scrolls without them.
            var scroll = new ScrollContainer
            {
                Name = "Scroll",
                HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever,
                VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            };
            scroll.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            centre.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            centre.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            scroll.AddChild(centre);
            root.AddChild(scroll);
        }
        else
        {
            centre.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            root.AddChild(centre);
        }

        return root;
    }

    /// <summary>"Label ……… value" with a slider; <paramref name="format"/> shows the value.</summary>
    public static HBoxContainer SliderRow(string name, double min, double max, double step, double value, Action<double> changed,
        Func<double, string> format)
    {
        // A phone's row has to fit a card centred clear of a notch (the label, the slider and the value were 642 on
        // their own, wider than that card). The slider takes whatever width is left.
        bool phone = TouchUi.Phone;
        HBoxContainer row = Row(phone ? 10 : 16);
        Label label = Body(name);
        label.CustomMinimumSize = new Vector2(phone ? 150 : 220, 0);
        var slider = new HSlider
        {
            MinValue = min, MaxValue = max, Step = step, Value = value,
            CustomMinimumSize = new Vector2(phone ? 160 : 280, 32), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        if (phone)
        {
            slider.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }

        Label shown = Body(format(value), phone ? 16 : 20, Dim);
        shown.CustomMinimumSize = new Vector2(phone ? 88 : 110, 0);
        slider.ValueChanged += v =>
        {
            shown.Text = format(v);
            changed(v);
            Pb.Game.Audio.UiSounds.Tick();
        };
        row.AddChild(label);
        row.AddChild(slider);
        row.AddChild(shown);
        return row;
    }

    public static HBoxContainer OptionRow(string name, string[] options, int selected, Action<int> changed)
    {
        HBoxContainer row = Row(16);
        Label label = Body(name);
        label.CustomMinimumSize = new Vector2(220, 0);
        var picker = new OptionButton { CustomMinimumSize = new Vector2(280, 40) };
        foreach (string option in options)
        {
            picker.AddItem(option);
        }

        picker.Selected = selected;
        picker.ItemSelected += i =>
        {
            Pb.Game.Audio.UiSounds.Click();
            changed((int)i);
        };
        row.AddChild(label);
        row.AddChild(picker);
        return row;
    }

    /// <summary>
    /// "Label  [A] [B] [C]": one choice from a few, as toggle buttons that stay lit (clearer than a drop-down
    /// from across a room). Each button is named <paramref name="namePrefix"/> + its index, for tests.
    /// </summary>
    /// <param name="wrap">Buttons that don't fit across go on to a second line.</param>
    public static HBoxContainer ChoiceRow(string name, string[] options, int selected, Action<int> changed, string namePrefix,
        int buttonWidth = 150, bool wrap = false)
    {
        HBoxContainer row = Row(10);
        if (name.Length > 0)
        {
            Label label = Body(name);
            label.CustomMinimumSize = new Vector2(TouchUi.Phone ? 120 : 150, 0);
            row.AddChild(label);
        }

        Container holder = row;
        // On a phone the choices wrap onto more lines where the screen's too narrow for them all.
        if (wrap || TouchUi.Phone)
        {
            var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            flow.AddThemeConstantOverride("h_separation", 10);
            flow.AddThemeConstantOverride("v_separation", 10);
            row.AddChild(flow);
            holder = flow;
        }

        var group = new ButtonGroup();
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            var button = new Button
            {
                Name = namePrefix + i,
                Text = options[i],
                ToggleMode = true,
                ButtonGroup = group,
                ButtonPressed = i == selected,
                CustomMinimumSize = new Vector2(buttonWidth, 44),
                FocusMode = Control.FocusModeEnum.All,
            };
            button.Toggled += on =>
            {
                if (on)
                {
                    Pb.Game.Audio.UiSounds.Click();
                    changed(index);
                }
            };
            button.MouseEntered += Pb.Game.Audio.UiSounds.Hover;
            holder.AddChild(button);
        }

        return row;
    }

    /// <summary>
    /// "LABEL" over [A] [B] [C] stacked: one choice from a list too long for a row (where to play in an area), as
    /// toggle buttons that stay lit. Each button is named <paramref name="namePrefix"/> + its index, for tests.
    /// </summary>
    public static VBoxContainer ChoiceColumn(string name, string[] options, int selected, Action<int> changed, string namePrefix,
        int buttonWidth = 340)
    {
        VBoxContainer column = Column(8);
        column.AddChild(Body(name, 18, Dim));
        var group = new ButtonGroup();
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            var button = new Button
            {
                Name = namePrefix + i,
                Text = options[i],
                ToggleMode = true,
                ButtonGroup = group,
                ButtonPressed = i == selected,
                CustomMinimumSize = new Vector2(buttonWidth, 44),
                FocusMode = Control.FocusModeEnum.All,
                Alignment = HorizontalAlignment.Left,
            };
            button.Toggled += on =>
            {
                if (on)
                {
                    Pb.Game.Audio.UiSounds.Click();
                    changed(index);
                }
            };
            button.MouseEntered += Pb.Game.Audio.UiSounds.Hover;
            column.AddChild(button);
        }

        return column;
    }

    /// <summary>"Label  [On]": a toggle button that reads On or Off (clearer than a small tick box from across a room).</summary>
    public static HBoxContainer CheckRow(string name, bool value, Action<bool> changed)
    {
        HBoxContainer row = Row(16);
        Label label = Body(name);
        label.CustomMinimumSize = new Vector2(220, 0);
        var toggle = new Button
        {
            ToggleMode = true, ButtonPressed = value, Text = value ? "On" : "Off",
            CustomMinimumSize = new Vector2(120, 40), FocusMode = Control.FocusModeEnum.All,
        };
        toggle.Toggled += on =>
        {
            toggle.Text = on ? "On" : "Off";
            Pb.Game.Audio.UiSounds.Toggle();
            changed(on);
        };
        row.AddChild(label);
        row.AddChild(toggle);
        return row;
    }

    private static Theme BuildTheme()
    {
        var theme = new Theme { DefaultFontSize = 20 };

        static StyleBoxFlat Box(Color background, Color border, int borderWidth, int radius, int margin) => new()
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = borderWidth, BorderWidthRight = borderWidth, BorderWidthTop = borderWidth, BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
            ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = margin * 0.5f, ContentMarginBottom = margin * 0.5f,
        };

        theme.SetStylebox("normal", "Button", Box(new Color(0.12f, 0.125f, 0.13f, 0.95f), new Color(0.32f, 0.32f, 0.32f), 1, 4, 18));
        theme.SetStylebox("hover", "Button", Box(new Color(0.19f, 0.19f, 0.2f, 0.98f), Accent, 2, 4, 18));
        theme.SetStylebox("pressed", "Button", Box(Accent.Darkened(0.45f), Accent, 2, 4, 18));
        theme.SetStylebox("hover_pressed", "Button", Box(Accent.Darkened(0.35f), Accent, 2, 4, 18));
        theme.SetStylebox("focus", "Button", Box(new Color(0f, 0f, 0f, 0f), Accent, 2, 4, 18));
        theme.SetStylebox("disabled", "Button", Box(new Color(0.09f, 0.09f, 0.095f, 0.8f), new Color(0.2f, 0.2f, 0.2f), 1, 4, 18));
        theme.SetColor("font_color", "Button", Text);
        theme.SetColor("font_hover_color", "Button", Colors.White);
        theme.SetColor("font_pressed_color", "Button", Colors.White);
        theme.SetColor("font_focus_color", "Button", Colors.White);
        theme.SetColor("font_disabled_color", "Button", new Color(0.45f, 0.45f, 0.45f));
        theme.SetFontSize("font_size", "Button", 21);

        theme.SetStylebox("panel", "PanelContainer", Box(new Color(0.06f, 0.065f, 0.07f, 0.9f), new Color(1f, 1f, 1f, 0.08f), 1, 6, 34));
        theme.SetColor("font_color", "Label", Text);
        theme.SetStylebox("normal", "OptionButton", Box(new Color(0.12f, 0.125f, 0.13f, 0.95f), new Color(0.32f, 0.32f, 0.32f), 1, 4, 14));
        theme.SetStylebox("hover", "OptionButton", Box(new Color(0.19f, 0.19f, 0.2f, 0.98f), Accent, 2, 4, 14));
        return theme;
    }
}
