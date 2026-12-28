using System;
using Godot;

namespace Wardline;

/// <summary>
/// The first screen of a launch: a health warning, legal notices and the third-party notices, then a
/// cross-fade into the main menu. It is the project's main scene, so returning to the menu from a mission does not show it again.
/// Text is translated by its English source, so a saved language applies as soon as it has loaded.
/// </summary>
public partial class SplashScreen : CanvasLayer
{
    /// <summary>Seconds a page takes to fade in or out.</summary>
    public const double PageFade = 0.6;

    /// <summary>Seconds after a page appears before a press can skip it.</summary>
    public const double SkipAfter = 2.0;

    /// <summary>Seconds after which a page leaves by itself.</summary>
    public const double PageTime = 6.0;

    /// <summary>Seconds the last page takes to give way to the main menu.</summary>
    public const double RevealTime = 1.5;

    /// <summary>The licence texts shown on the last page. The export presets must pack this file.</summary>
    public const string NoticesPath = "res://THIRD_PARTY_NOTICES.txt";

    private const float ScrollStep = 80;

    private const string MenuScene = "res://scenes/main_menu/main_menu.tscn";

    /// <summary>A title and its paragraphs for each page. The copyright line is not translated.</summary>
    private static readonly string[][] Pages =
    {
        new[]
        {
            "Health warning",
            "A small number of people may have seizures when exposed to flashing lights or patterns.",
            "If you feel dizzy, have vision changes or twitching, stop playing and see a doctor.",
            "Take regular breaks while you play.",
        },
        new[]
        {
            "Legal notices",
            "© 2026 Karthik Nandakumar",
            "All rights reserved.",
            "This is a work of fiction.",
            "All trademarks are the property of their respective owners.",
        },
        new[]
        {
            "Third-party notices",
            "Scroll to read. Press any other button to continue.",
        },
    };

    private Control _screen;
    private VBoxContainer _text;
    private double _time;
    private double _leaving = -1;
    private double _revealed;
    private int _settle;
    private RichTextLabel _notices;
    private bool _held;
    private Vector2? _pointer;
    private bool _dragged;
    private float _stick;

    /// <summary>The page on screen, from 0.</summary>
    public int Page { get; private set; }

    /// <summary>The main menu, once the last page has started to give way to it; otherwise null.</summary>
    public Node Menu { get; private set; }

    /// <summary>Builds the black screen and the first page, above the control prompt bar.</summary>
    public override void _Ready()
    {
        Layer = 95;
        _screen = new Control();
        _screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_screen);

        var background = new ColorRect { Color = Colors.Black };
        background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _screen.AddChild(background);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _screen.AddChild(center);

        _text = new VBoxContainer { CustomMinimumSize = new Vector2(1200, 0) };
        _text.AddThemeConstantOverride("separation", 28);
        center.AddChild(_text);
        ShowPage(0);
    }

    /// <summary>Advances the fades and page timers. Long frames are capped so a load cannot skip a fade.</summary>
    public override void _Process(double delta)
    {
        double step = Math.Min(delta, 0.1);
        if (Menu != null)
        {
            Reveal(step);
            return;
        }

        _time += step;
        if (_stick != 0)
            Scroll(_stick * (float)step * 900);
        if (_leaving < 0)
        {
            _text.Modulate = new Color(1, 1, 1, (float)Math.Min(_time / PageFade, 1));
            if (_time >= PageTime && !_held)
                Leave();
            return;
        }

        _leaving += step;
        _text.Modulate = new Color(1, 1, 1, (float)Math.Max(1 - _leaving / PageFade, 0));
        if (_leaving >= PageFade)
            ShowPage(Page + 1);
    }

    /// <summary>
    /// Keeps every input from the menu underneath. On the notices page the wheel, a drag, up, down and the
    /// left stick scroll and stop the page leaving by itself; any other press or tap moves on.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        GetViewport().SetInputAsHandled();
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                if (wheel.Pressed)
                    Scroll(wheel.ButtonIndex == MouseButton.WheelUp ? -ScrollStep : ScrollStep);
                break;
            // Touches arrive here too, as emulated mouse events. A tap counts on release, so a drag does not.
            case InputEventMouseButton mouse:
                if (mouse.Pressed)
                {
                    _pointer = mouse.Position;
                    _dragged = false;
                }
                else if (_pointer != null)
                {
                    _pointer = null;
                    if (!_dragged)
                        Press();
                }

                break;
            case InputEventMouseMotion motion when _pointer is { } from:
                _dragged |= motion.Position.DistanceTo(from) > 16;
                if (_dragged)
                    Scroll(-motion.Relative.Y);
                break;
            case InputEventKey { Pressed: true, Keycode: Key.Up or Key.Down or Key.Pageup or Key.Pagedown } key when _notices != null:
                float size = key.Keycode is Key.Pageup or Key.Pagedown ? _notices.Size.Y : ScrollStep;
                Scroll(key.Keycode is Key.Up or Key.Pageup ? -size : size);
                break;
            case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadUp or JoyButton.DpadDown } pad when _notices != null:
                Scroll(pad.ButtonIndex == JoyButton.DpadUp ? -ScrollStep : ScrollStep);
                break;
            case InputEventJoypadMotion { Axis: JoyAxis.LeftY } stick:
                _stick = _notices != null && Math.Abs(stick.AxisValue) > 0.5f ? stick.AxisValue : 0;
                break;
            case InputEventKey { Pressed: true, Echo: false }:
            case InputEventJoypadButton { Pressed: true }:
                Press();
                break;
        }
    }

    /// <summary>Moves on, unless the page has only just appeared.</summary>
    private void Press()
    {
        if (_time >= SkipAfter)
            Leave();
    }

    /// <summary>Scrolls the notices, if they are on screen, and holds the page for the reader.</summary>
    private void Scroll(float pixels)
    {
        if (_notices == null || Menu != null)
            return;
        _held = true;
        _notices.GetVScrollBar().Value += pixels;
    }

    /// <summary>Starts leaving the current page: fade to the next, or bring in the menu after the last.</summary>
    private void Leave()
    {
        if (_leaving >= 0 || Menu != null)
            return;
        if (Page < Pages.Length - 1)
        {
            _leaving = 0;
            return;
        }

        // The menu goes under this layer. Input reaches later siblings first, so stay last.
        Menu = GD.Load<PackedScene>(MenuScene).Instantiate();
        GetTree().Root.AddChild(Menu);
        GetParent().MoveChild(this, -1);
        _settle = 2;
    }

    /// <summary>Fades this whole layer away over the menu, then hands the scene over and frees itself.</summary>
    private void Reveal(double step)
    {
        // The menu's first frames are slow to draw; start the fade once they are done.
        if (_settle > 0)
        {
            _settle--;
            return;
        }

        _revealed += step;
        _screen.Modulate = new Color(1, 1, 1, (float)Math.Max(1 - _revealed / RevealTime, 0));
        if (_revealed < RevealTime)
            return;
        if (GetTree().CurrentScene == this)
            GetTree().CurrentScene = Menu;
        SetProcess(false);
        QueueFree();
    }

    /// <summary>Replaces the text with one page's title and paragraphs, invisible until it fades in.</summary>
    private void ShowPage(int page)
    {
        Page = page;
        _time = 0;
        _leaving = -1;
        _notices = null;
        _held = false;
        _stick = 0;
        foreach (Node child in _text.GetChildren())
        {
            _text.RemoveChild(child);
            child.QueueFree();
        }

        for (int i = 0; i < Pages[page].Length; i++)
        {
            var label = new Label
            {
                Text = Pages[page][i],
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            label.AddThemeFontSizeOverride("font_size", i == 0 ? 56 : 32);
            if (i == 0)
            {
                label.AddThemeFontOverride("font", GD.Load<Font>("res://assets/fonts/Orbitron-VariableFont.ttf"));
                label.AddThemeColorOverride("font_color", new Color(0.0f, 0.95f, 1.0f));
            }

            _text.AddChild(label);
        }

        if (page == Pages.Length - 1)
            AddNotices();
        _text.Modulate = new Color(1, 1, 1, 0);
    }

    /// <summary>Adds the scrolling box of licence texts, which are in English and read left to right.</summary>
    private void AddNotices()
    {
        _notices = new RichTextLabel
        {
            Name = "Notices",
            Text = FileAccess.GetFileAsString(NoticesPath),
            CustomMinimumSize = new Vector2(0, 620),
            AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
            LayoutDirection = Control.LayoutDirectionEnum.Ltr,
            TextDirection = Control.TextDirection.Ltr,
        };
        _notices.AddThemeFontSizeOverride("normal_font_size", 22);
        _text.AddChild(_notices);
    }
}
