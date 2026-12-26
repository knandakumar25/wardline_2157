using System;
using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// On-screen controls of one play mode: the GoHUD joystick and round buttons. Everything is sent as
/// InputMap actions, so gameplay code is unchanged. Hidden while paused or suppressed by the host, and
/// hiding releases every held action.
/// </summary>
public partial class TouchControls : CanvasLayer
{
    /// <summary>Raised when the controls appear or disappear.</summary>
    [Signal] public delegate void ShownChangedEventHandler(bool shown);

    /// <summary>The joystick widget of the GoHUD add-on (GDScript).</summary>
    private const string JoystickScript = "res://addons/gohud/widgets/go_joystick.gd";

    private static TouchControls _current;

    /// <summary>The layout shown.</summary>
    public TouchLayout Layout { get; set; } = TouchLayout.Platformer();

    private Control _root;
    private Control _joystick;
    private readonly Dictionary<string, TouchActionButton> _buttons = new();
    private readonly Dictionary<string, float> _stick = new();
    private bool _wanted;
    private bool _suppressed;

    /// <summary>True while controls are on screen; top-down aim checks it, as touches move the mouse.</summary>
    public static bool IsActive => IsInstanceValid(_current) && _current.IsShown;

    /// <summary>True when drawn.</summary>
    public bool IsShown => _root != null && _root.Visible;

    /// <summary>The joystick node.</summary>
    public Control Joystick => _joystick;

    /// <summary>Controls for a layout; add the result to the scene.</summary>
    public static TouchControls Create(TouchLayout layout) =>
        new() { Layout = layout, Name = "TouchControls", Layer = 20, ProcessMode = ProcessModeEnum.Always };

    /// <summary>Sets up a node created without <see cref="Create"/>, choosing the layout by name.</summary>
    public void UseLayout(string layoutName)
    {
        Layout = layoutName switch
        {
            "isometric" => TouchLayout.Isometric(),
            "world" => TouchLayout.World(),
            _ => TouchLayout.Platformer(),
        };
        Name = "TouchControls";
        Layer = 20;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>Builds joystick and buttons and follows window resizes.</summary>
    public override void _Ready()
    {
        _current = this;
        _root = new Control { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        BuildJoystick();
        foreach (ButtonSpec spec in Layout.Buttons)
        {
            var button = TouchActionButton.Create(spec.Action, spec.Label);
            _buttons[spec.Action] = button;
            _root.AddChild(button);
        }
        _wanted = TouchVisibility.Initial(TouchVisibility.IsMobileBuild);
        GetViewport().SizeChanged += ApplyLayout;
        ApplyLayout();
        UpdateShown();
    }

    /// <summary>Stops following the window and releases held actions.</summary>
    public override void _ExitTree()
    {
        if (GetViewport() is Viewport viewport)
            viewport.SizeChanged -= ApplyLayout;
        ReleaseAll();
        if (_current == this)
            _current = null;
    }

    /// <summary>Shows on touch, hides on deliberate key, pad or mouse use; never consumes.</summary>
    public override void _Input(InputEvent input)
    {
        bool next = TouchVisibility.Next(_wanted, TouchVisibility.Classify(input));
        if (next == _wanted)
            return;
        _wanted = next;
        UpdateShown();
    }

    /// <summary>Releases on focus loss: the finger releases may never arrive.</summary>
    public override void _Notification(int what)
    {
        if (what == MainLoop.NotificationApplicationFocusOut || what == Node.NotificationWMWindowFocusOut)
            ReleaseAll();
    }

    /// <summary>Hides while paused, so the pause menu is never covered.</summary>
    public override void _Process(double delta)
    {
        bool paused = IsInsideTree() && GetTree().Paused;
        if (IsShown != (_wanted && !_suppressed && !paused))
            UpdateShown();
    }

    /// <summary>Lets the host hide the controls for a while.</summary>
    public void SetSuppressed(bool suppressed)
    {
        _suppressed = suppressed;
        UpdateShown();
    }

    /// <summary>Shows or hides one button and lays out again.</summary>
    public void SetButtonVisible(string action, bool shown)
    {
        if (!_buttons.TryGetValue(action, out TouchActionButton button) || button.Visible == shown)
            return;
        button.Visible = shown;
        ApplyLayout();
    }

    /// <summary>The button of an action, or null.</summary>
    public TouchActionButton ButtonFor(string action) => _buttons.GetValueOrDefault(action);

    /// <summary>Forces the visibility wish; used by tests.</summary>
    public void SetWanted(bool wanted)
    {
        _wanted = wanted;
        UpdateShown();
    }

    /// <summary>Applies the combined visibility, releasing when hidden.</summary>
    private void UpdateShown()
    {
        if (_root == null)
            return;
        bool paused = IsInsideTree() && GetTree().Paused;
        bool show = _wanted && !_suppressed && !paused;
        if (!show)
            ReleaseAll();
        if (_root.Visible == show)
            return;
        _root.Visible = show;
        EmitSignal(SignalName.ShownChanged, show);
    }

    /// <summary>The joystick appears where the thumb lands inside its zone.</summary>
    private void BuildJoystick()
    {
        if (GD.Load<GDScript>(JoystickScript) is not GDScript script)
        {
            GD.PushWarning("TouchControls: GoHUD joystick script is missing.");
            return;
        }
        _joystick = script.New().As<Control>();
        _joystick.Name = "Joystick";
        _joystick.Set("mode", 1); // GoJoystick.Mode.FOLLOW
        _joystick.Set("ink", new Color("00f0ff"));
        _joystick.Set("dead_zone", 0.12);
        _joystick.Connect("moved", Callable.From<Vector2>(OnStick));
        _root.AddChild(_joystick);
    }

    /// <summary>Sends the directions that changed.</summary>
    private void OnStick(Vector2 vector)
    {
        // A held thumb can still drag after the controls hide; only its release is taken then.
        if (!IsShown && vector != Vector2.Zero)
            return;
        foreach (var (action, strength) in Layout.StickStrengths(vector))
        {
            if (Mathf.IsEqualApprox(_stick.GetValueOrDefault(action), strength))
                continue;
            _stick[action] = strength;
            if (InputMap.HasAction(action))
                Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = strength > 0f, Strength = strength });
        }
    }

    /// <summary>Releases every direction and button.</summary>
    private void ReleaseAll()
    {
        // End the widget's finger hold, or it ignores new touches until the old finger lifts.
        if (IsInstanceValid(_joystick) && _joystick.Call("is_active").AsBool())
            _joystick.Call("_end");
        if (_stick.Count > 0)
            OnStick(Vector2.Zero);
        foreach (TouchActionButton button in _buttons.Values)
        {
            if (IsInstanceValid(button))
                button.Release();
        }
    }

    /// <summary>
    /// Places the joystick zone and buttons inside the safe area: the first button in the corner, the
    /// rest on a quarter ring, secondary buttons in a row above.
    /// </summary>
    private void ApplyLayout()
    {
        if (_root == null)
            return;
        Vector2 view = GetViewport().GetVisibleRect().Size;
        Rect2 safe = SafeArea(view);
        float unit = Mathf.Clamp(view.Y * 0.105f, 64f, 132f);
        float small = unit * 0.72f;
        // Keep at least 10 mm main and 8 mm secondary targets on dense phones.
        float perMm = PixelsPerMillimetre(view);
        if (perMm > 0f)
        {
            unit = Mathf.Min(Mathf.Max(unit, 10f * perMm), view.Y * 0.17f);
            small = Mathf.Min(Mathf.Max(small, 8f * perMm), unit);
        }
        float gap = unit * 0.18f;

        if (_joystick != null)
        {
            float radius = unit * 0.95f;
            _joystick.Set("radius", radius);
            _joystick.Set("knob_radius", radius * 0.42f);
            var zone = new Vector2(Mathf.Max(radius * 2.6f, view.X * 0.32f), Mathf.Max(radius * 2.6f, view.Y * 0.45f));
            _joystick.Position = new Vector2(safe.Position.X, safe.End.Y - zone.Y);
            _joystick.Size = zone;
        }

        var arc = new List<TouchActionButton>();
        var row = new List<TouchActionButton>();
        foreach (ButtonSpec spec in Layout.Buttons)
        {
            TouchActionButton button = _buttons[spec.Action];
            if (button.Visible)
                (spec.Zone == TouchZone.Arc ? arc : row).Add(button);
        }

        var corner = new Vector2(safe.End.X - unit * 0.5f - gap, safe.End.Y - unit * 0.5f - gap);
        // Wide enough that neighbours on the ring are a button plus a gap apart.
        int ringCount = Math.Min(Math.Max(arc.Count - 1, 1), 4);
        float step = ringCount <= 1 ? Mathf.Pi / 2f : Mathf.DegToRad(90f / (ringCount - 1));
        float ring = Mathf.Max(unit + gap * 1.6f, (unit + gap) / (2f * Mathf.Sin(step / 2f)));
        for (int i = 0; i < arc.Count; i++)
        {
            Vector2 centre = corner;
            if (i > 0)
            {
                // From straight left to straight up; a second ring takes the overflow.
                int onRing = Math.Min(arc.Count - 1, 4);
                int index = (i - 1) % 4;
                float distance = ring * (1 + (i - 1) / 4);
                float angle = Mathf.DegToRad(180f + (onRing == 1 ? 45f : 90f * index / (onRing - 1)));
                centre = corner + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            }
            Place(arc[i], centre, unit);
        }

        float top = corner.Y - ring * (arc.Count > 5 ? 2f : 1f) - unit * 0.5f - gap * 2f - small * 0.5f;
        // A row keeps secondary buttons below the top-right HUD.
        for (int i = 0; i < row.Count; i++)
            Place(row[i], new Vector2(safe.End.X - small * 0.5f - gap - i * (small + gap), top), small);
    }

    /// <summary>Viewport pixels per millimetre; 0 when unknown.</summary>
    private static float PixelsPerMillimetre(Vector2 view)
    {
        if (DisplayServer.GetName() == "headless")
            return 0f;
        int dpi = DisplayServer.ScreenGetDpi();
        Vector2I window = DisplayServer.WindowGetSize();
        return dpi <= 0 || window.Y <= 0 ? 0f : dpi / 25.4f * (view.Y / window.Y);
    }

    /// <summary>Centres a button of a diameter on a point.</summary>
    private static void Place(Control button, Vector2 centre, float diameter)
    {
        button.Size = new Vector2(diameter, diameter);
        button.Position = centre - button.Size * 0.5f;
        button.QueueRedraw();
    }

    /// <summary>The OS safe area in viewport coordinates with a margin, else the whole viewport.</summary>
    private static Rect2 SafeArea(Vector2 view)
    {
        const float margin = 16f;
        var full = new Rect2(Vector2.Zero, view);
        if (DisplayServer.GetName() == "headless")
            return full.Grow(-margin);
        Vector2I window = DisplayServer.WindowGetSize();
        Rect2I safe = DisplayServer.GetDisplaySafeArea();
        if (window.X <= 0 || window.Y <= 0 || safe.Size.X <= 0 || safe.Size.Y <= 0)
            return full.Grow(-margin);
        Vector2 scale = view / (Vector2)window;
        Vector2I origin = DisplayServer.WindowGetPosition();
        Rect2 local = new Rect2((Vector2)(safe.Position - origin) * scale, (Vector2)safe.Size * scale).Intersection(full);
        return (local.Size.X > view.X * 0.5f && local.Size.Y > view.Y * 0.5f ? local : full).Grow(-margin);
    }
}
