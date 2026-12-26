using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Wardline.PromptTypes;
using Dict = Godot.Collections.Dictionary;

namespace Wardline;

/// <summary>
/// Autoload: owns prompt presentation, never input consumption or gameplay functions.
/// </summary>
public partial class InputPromptService : Node
{
    /// <summary>Published after a complete change of bindings, device, style or locale.</summary>
    [Signal] public delegate void PromptsChangedEventHandler();

    /// <summary>The running autoload.</summary>
    public static InputPromptService Instance { get; private set; }

    private static readonly string[] KeyboardActions = { "left", "right", "jump", "escape" };

    /// <summary>True while the last deliberate input came from a controller.</summary>
    public bool UsingController { get; private set; }

    /// <summary>The active controller's device id, or -1.</summary>
    public int ActiveController { get; private set; } = -1;

    /// <summary>The prompt-style setting.</summary>
    public GlyphStyle Style { get; private set; } = GlyphStyle.AutoDetect;

    /// <summary>The visible screen's prompt context name.</summary>
    public string Context { get; private set; } = "menu";

    private Godot.Collections.Array<string> _actions = new() { "ui_up", "ui_down", "ui_accept", "ui_cancel" };
    private string _locale = "";
    private bool _followsAccount;

    /// <summary>True when controller prompts are in use.</summary>
    public bool IsGamepad => UsingController && Style != GlyphStyle.Keyboard;

    /// <summary>A copy of the visible screen's actions.</summary>
    public Godot.Collections.Array<string> ContextActions => _actions.Duplicate();

    /// <summary>The button-image set used for controller prompts right now.</summary>
    public GlyphSet ActiveGlyphSet => GlyphSetFor(IsGamepad);

    /// <summary>Registers defaults before saved keyboard overrides are restored.</summary>
    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        InputActionDefaults.Initialize();
    }

    /// <summary>Follows controller connections; settings load after all autoloads exist.</summary>
    public override void _Ready()
    {
        Input.Singleton.JoyConnectionChanged += OnConnectionChanged;
        // The root is still adding the autoloads, so the guard joins it a moment later.
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, new NintendoControllerBlock { Name = "NintendoControllerBlock" });
        _locale = TranslationServer.GetLocale();
        Callable.From(LoadSettings).CallDeferred();
    }

    /// <summary>Releases subscriptions.</summary>
    public override void _ExitTree()
    {
        Input.Singleton.JoyConnectionChanged -= OnConnectionChanged;
        if (SessionManager.Instance != null && _followsAccount)
            SessionManager.Instance.AccountLoaded -= OnAccountLoaded;
        _followsAccount = false;
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Refreshes bound controls when translations change in place.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && IsInsideTree())
            NotifyBindingsChanged();
    }

    /// <summary>Catches locale changes made outside the locale service.</summary>
    public override void _Process(double delta)
    {
        string locale = TranslationServer.GetLocale();
        if (_locale == locale)
            return;
        _locale = locale;
        NotifyBindingsChanged();
    }

    /// <summary>Tracks events scene owners have not observed.</summary>
    public override void _Input(InputEvent @event) => ObserveInput(@event);

    /// <summary>Selects a device from deliberate input; never consumes an event.</summary>
    public void ObserveInput(InputEvent input)
    {
        // Mouse events copied from touches are not deliberate mouse use.
        if (input is InputEventMouse && input.Device == (int)InputEvent.DeviceIdEmulation)
            return;
        bool controller;
        switch (input)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
            case InputEventMouseButton mouse when mouse.Pressed:
            case InputEventMouseMotion motion when motion.Relative.LengthSquared() >= 16.0f:
                controller = false;
                break;
            case InputEventJoypadButton button when button.Pressed:
            case InputEventJoypadMotion axis when MeaningfulMotion(axis):
                controller = true;
                break;
            default:
                return;
        }
        int device = controller ? input.Device : ActiveController;
        bool changed = controller != UsingController || (controller && device != ActiveController);
        UsingController = controller;
        if (controller)
            ActiveController = device;
        UpdatePointer();
        if (changed)
            NotifyBindingsChanged();
    }

    /// <summary>Filters resting sticks by action deadzones and triggers by their press threshold.</summary>
    private bool MeaningfulMotion(InputEventJoypadMotion motion)
    {
        if (motion.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight)
            return motion.AxisValue > 0.5f;
        float threshold = 0.4f;
        foreach (string action in _actions)
        {
            if (!InputMap.HasAction(action))
                continue;
            foreach (InputEvent candidate in InputMap.ActionGetEvents(action))
            {
                if (candidate is InputEventJoypadMotion bound && bound.Axis == motion.Axis
                    && Mathf.Sign(bound.AxisValue) == Mathf.Sign(motion.AxisValue))
                    threshold = Math.Max(threshold, InputMap.ActionGetDeadzone(action));
            }
        }
        return Math.Abs(motion.AxisValue) > threshold;
    }

    /// <summary>Updates presentation for changes to the active controller.</summary>
    private void OnConnectionChanged(long device, bool connected)
    {
        if (!connected)
            ControllerDisconnected((int)device);
        else if (device == ActiveController)
            NotifyBindingsChanged();
    }

    /// <summary>Falls back to keyboard labels when the active pad is unplugged.</summary>
    public void ControllerDisconnected(int device)
    {
        if (device != ActiveController)
            return;
        ActiveController = -1;
        UsingController = false;
        UpdatePointer();
        NotifyBindingsChanged();
    }

    /// <summary>Shows the pointer for menu use and hides it for pad or platformer use.</summary>
    private void UpdatePointer()
    {
        if (DisplayServer.GetName() == "headless")
            return;
        Input.MouseMode = UsingController || Context == "platformer" ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
    }

    /// <summary>Replaces the visible screen's actions and updates the pointer.</summary>
    public void SetContext(string newContext, Godot.Collections.Array<string> actions = null)
    {
        actions ??= new Godot.Collections.Array<string>();
        if (newContext == Context && _actions.SequenceEqual(actions))
            return;
        Context = newContext;
        _actions = actions.Duplicate();
        UpdatePointer();
        NotifyBindingsChanged();
    }

    /// <summary><see cref="SetContext(string, Godot.Collections.Array{string})"/> with the actions listed out.</summary>
    public void SetContext(string newContext, string first, params string[] rest) =>
        SetContext(newContext, new Godot.Collections.Array<string>(rest.Prepend(first)));

    /// <summary>The current screen's action list for the banner.</summary>
    public string GetContextText() =>
        string.Join("   |   ", _actions.Select(action => Describe(action, InputPromptLabels.ActionLabel(action))));

    /// <summary>Changes labels without disabling devices; optionally persists the style.</summary>
    public void SetStyle(int value, bool persist = true)
    {
        Style = Enum.IsDefined((GlyphStyle)value) ? (GlyphStyle)value : GlyphStyle.AutoDetect;
        if (persist && IsInsideTree() && SessionManager.Instance != null
            && !SessionManager.Instance.WriteState("input_prompt_settings", new Dict { { "glyph_style", (int)Style } }))
            GD.PushWarning("Input prompt settings were not saved: sign in to keep them on your account.");
        NotifyBindingsChanged();
    }

    /// <summary>Loads the style from the account; bad values mean Automatic.</summary>
    private void LoadSettings()
    {
        SessionManager sessions = SessionManager.Instance;
        if (sessions != null && !_followsAccount)
        {
            _followsAccount = true;
            sessions.AccountLoaded += OnAccountLoaded;
        }
        int value = 0;
        if (sessions != null && sessions.ReadState("input_prompt_settings").TryGetValue("glyph_style", out Variant saved)
            && saved.VariantType is Variant.Type.Int or Variant.Type.Float)
        {
            double number = saved.AsDouble();
            if (number == Math.Round(number) && number >= 0 && number <= (int)GlyphStyle.XboxOne)
                value = (int)number;
        }
        SetStyle(value, false);
    }

    /// <summary>Reloads the style whenever an account loads or signs out.</summary>
    private void OnAccountLoaded(bool signedIn)
    {
        if (IsInsideTree())
            LoadSettings();
    }

    /// <summary>Publishes that prompts must be redrawn.</summary>
    public void NotifyBindingsChanged()
    {
        if (IsInsideTree())
            EmitSignal(SignalName.PromptsChanged);
    }

    /// <summary>Rebuilds project and runtime actions; does not write storage.</summary>
    public void ResetDefaults()
    {
        InputActionDefaults.Reset();
        NotifyBindingsChanged();
    }

    /// <summary>Removes an action's keyboard events.</summary>
    private static void EraseKeys(string action)
    {
        foreach (InputEvent candidate in InputMap.ActionGetEvents(action))
        {
            if (candidate is InputEventKey)
                InputMap.ActionEraseEvent(action, candidate);
        }
    }

    /// <summary>Replaces keyboard events only, keeping controller and mouse bindings.</summary>
    public void ReplaceKeyboardBinding(string action, InputEventKey key)
    {
        if (!InputMap.HasAction(action))
            return;
        EraseKeys(action);
        InputMap.ActionAddEvent(action, (InputEvent)key.Duplicate());
        NotifyBindingsChanged();
    }

    /// <summary>The four remappable keyboard actions, with chord modifiers.</summary>
    public Dict CaptureKeyboardBindings()
    {
        var result = new Dict();
        foreach (string action in KeyboardActions)
        {
            var keys = new Godot.Collections.Array();
            foreach (InputEventKey key in InputMap.ActionGetEvents(action).OfType<InputEventKey>())
            {
                keys.Add(new Dict
                {
                    { "physical", (long)key.PhysicalKeycode }, { "keycode", (long)key.Keycode }, { "shift", key.ShiftPressed },
                    { "ctrl", key.CtrlPressed }, { "alt", key.AltPressed }, { "meta", key.MetaPressed },
                });
            }
            result[action] = keys;
        }
        return result;
    }

    /// <summary>Restores chord records or legacy numeric keys without removing controller events.</summary>
    public void ApplyKeyboardBindings(Dict data)
    {
        foreach (string action in KeyboardActions)
        {
            if (!data.TryGetValue(action, out Variant saved) || saved.VariantType != Variant.Type.Array)
                continue;
            var keys = new List<InputEventKey>();
            var items = saved.AsGodotArray();
            foreach (Variant item in items)
            {
                if (item.VariantType == Variant.Type.Dictionary)
                {
                    Dict record = item.AsGodotDictionary();
                    Variant Field(string name) => record.TryGetValue(name, out Variant value) ? value : default;
                    var key = new InputEventKey
                    {
                        PhysicalKeycode = (Key)Field("physical").AsInt64(), Keycode = (Key)Field("keycode").AsInt64(),
                        ShiftPressed = Field("shift").AsBool(), CtrlPressed = Field("ctrl").AsBool(),
                        AltPressed = Field("alt").AsBool(), MetaPressed = Field("meta").AsBool(),
                    };
                    if (key.PhysicalKeycode != Key.None || key.Keycode != Key.None)
                        keys.Add(key);
                }
                else if (item.VariantType is Variant.Type.Int or Variant.Type.Float && item.AsInt64() > 0)
                {
                    keys.Add(new InputEventKey { PhysicalKeycode = (Key)item.AsInt64() });
                }
            }
            // An explicit empty list is an unbound action; malformed nonempty data is ignored.
            if (keys.Count == 0 && items.Count > 0)
                continue;
            EraseKeys(action);
            foreach (InputEventKey key in keys)
                InputMap.ActionAddEvent(action, key);
        }
        NotifyBindingsChanged();
    }

    /// <summary>The binding label for the active device, callable from GDScript (which cannot see a nullable argument).</summary>
    public string GetBinding(string action) => Binding(action);

    /// <summary>The binding label for one device family, callable from GDScript.</summary>
    public string GetBindingForDevice(string action, bool controller) => Binding(action, controller);

    /// <summary>Every distinct current binding or "Unbound". A null device means the active one.</summary>
    public string Binding(string action, bool? controller = null) =>
        string.Join(" / ", Tokens(action, controller).Select(token => token.Label).Distinct());

    /// <summary>Like <see cref="Binding"/>, with button-image markers for rich labels.</summary>
    public string MarkedBinding(string action, bool? controller = null) => string.Join(" / ", Tokens(action, controller)
        .Select(token => token.GlyphPath.Length == 0 ? token.Label : InputGlyphText.Mark(token.GlyphPath, token.Label))
        .Distinct());

    /// <summary>Marked version of <see cref="Describe"/>.</summary>
    public string MarkedDescribe(string action, string label) => $"{label}: [ {MarkedBinding(action)} ]";

    /// <summary>BBCode for one action's bindings.</summary>
    public string GetRichBinding(string action, int height) => InputGlyphText.ToBbcode(MarkedBinding(action), height);

    /// <summary>Shows "label: [ bindings ]" on a button; the label must already be translated.</summary>
    public void SetActionButton(Button button, string label, string action) =>
        InputGlyphText.SetButton(button, MarkedDescribe(action, label));

    /// <summary>BBCode version of <see cref="GetContextText"/>.</summary>
    public string GetRichContextText(int height) => InputGlyphText.ToBbcode(
        string.Join("   |   ", _actions.Select(action => MarkedDescribe(action, InputPromptLabels.ActionLabel(action)))), height);

    /// <summary>The image set for a pad lookup; keyboard lookups never get images.</summary>
    private GlyphSet GlyphSetFor(bool pad)
    {
        if (!pad || Style == GlyphStyle.Keyboard)
            return GlyphSet.None;
        GlyphSet forced = ControllerGlyphCatalog.ForcedSet(Style);
        if (forced != GlyphSet.None)
            return forced;
        GlyphSet platform = ControllerGlyphCatalog.PlatformSet(feature => OS.HasFeature(feature));
        return platform != GlyphSet.None ? platform : DetectActiveSet();
    }

    /// <summary>Reads the active pad's name and, where reported, its USB IDs.</summary>
    private GlyphSet DetectActiveSet()
    {
        if (ActiveController < 0)
            return GlyphSet.None;
        Dict info = Input.GetJoyInfo(ActiveController);
        int Id(string key) => info.TryGetValue(key, out Variant value) ? ControllerGlyphCatalog.ParseId(value.ToString()) : 0;
        return ControllerGlyphCatalog.Detect(Input.GetJoyName(ActiveController), Id("vendor_id"), Id("product_id"));
    }

    /// <summary>A localized action title with bracketed bindings.</summary>
    public string Describe(string action, string label) => $"{label}: [ {Binding(action)} ]";

    /// <summary>Joins a screen's (action, label) pairs.</summary>
    public string Join(IEnumerable<(string Action, string Label)> actions) =>
        string.Join("   |   ", actions.Select(pair => Describe(pair.Action, pair.Label)));

    /// <summary>Physical binding data, independent of how it is drawn.</summary>
    public List<BindingToken> Tokens(string action, bool? controller = null)
    {
        bool pad = controller ?? IsGamepad;
        GlyphSet glyphs = GlyphSetFor(pad);
        var result = new List<BindingToken>();
        // The story intro also accepts the remappable pause and UI-cancel actions.
        string[] sources = action switch
        {
            "story_skip" => new[] { action, "escape", "ui_cancel" },
            "deployment_skip" => new[] { action, "ui_cancel", "ui_accept" },
            _ => new[] { action },
        };
        foreach (string source in sources)
        {
            if (!InputMap.HasAction(source))
                continue;
            foreach (InputEvent input in InputMap.ActionGetEvents(source))
            {
                if (pad != input is InputEventJoypadButton or InputEventJoypadMotion)
                    continue;
                BindingToken token = Token(input, glyphs);
                if (token != null && !result.Contains(token))
                    result.Add(token);
            }
        }
        if (result.Count == 0)
        {
            InputKind kind = pad ? InputKind.ControllerButton : InputKind.Keyboard;
            result.Add(new BindingToken(kind, -1, 0.0f, false, false, false, false, InputPromptLabels.TranslateLabel("Unbound")));
        }
        return result;
    }

    /// <summary>A captured event in the current keyboard layout and controller presentation.</summary>
    public string FormatBindingEvent(InputEvent input) =>
        Token(input, GlyphSet.None)?.Label ?? InputPromptLabels.TranslateLabel("Unbound");

    /// <summary>A supported event as a token with its localized text; null otherwise.</summary>
    private BindingToken Token(InputEvent input, GlyphSet glyphs)
    {
        static string Tr(string text) => InputPromptLabels.TranslateLabel(text);
        string label;
        int code;
        float direction = 0.0f;
        InputKind kind;
        bool shift = false, ctrl = false, alt = false, meta = false;
        switch (input)
        {
            case InputEventKey key:
                kind = InputKind.Keyboard;
                code = (int)(key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode);
                var display = (Key)code;
                if (key.PhysicalKeycode != Key.None && DisplayServer.GetName() != "headless")
                    display = DisplayServer.KeyboardGetKeycodeFromPhysical(key.PhysicalKeycode);
                (shift, ctrl, alt, meta) = (key.ShiftPressed, key.CtrlPressed, key.AltPressed, key.MetaPressed);
                var parts = new List<string>();
                if (ctrl && display != Key.Ctrl)
                    parts.Add(Tr("Ctrl"));
                if (alt && display != Key.Alt)
                    parts.Add(Tr("Alt"));
                if (shift && display != Key.Shift)
                    parts.Add(Tr("Shift"));
                if (meta && display != Key.Meta)
                    parts.Add(Tr("Meta"));
                parts.Add(Tr(OS.GetKeycodeString(display)));
                label = string.Join("+", parts);
                break;
            case InputEventMouseButton mouse:
                kind = InputKind.MouseButton;
                code = (int)mouse.ButtonIndex;
                (shift, ctrl, alt, meta) = (mouse.ShiftPressed, mouse.CtrlPressed, mouse.AltPressed, mouse.MetaPressed);
                label = Tr(mouse.ButtonIndex switch
                {
                    MouseButton.Left => "Left mouse",
                    MouseButton.Right => "Right mouse",
                    MouseButton.Middle => "Middle mouse",
                    MouseButton.WheelUp => "Wheel up",
                    MouseButton.WheelDown => "Wheel down",
                    MouseButton.WheelLeft => "Wheel left",
                    MouseButton.WheelRight => "Wheel right",
                    _ => $"Mouse {code}",
                });
                if (meta)
                    label = Tr("Meta") + "+" + label;
                if (shift)
                    label = Tr("Shift") + "+" + label;
                if (alt)
                    label = Tr("Alt") + "+" + label;
                if (ctrl)
                    label = Tr("Ctrl") + "+" + label;
                break;
            case InputEventJoypadButton button:
                kind = InputKind.ControllerButton;
                code = (int)button.ButtonIndex;
                label = Tr(InputPromptLabels.ButtonLabel(code, Family()));
                break;
            case InputEventJoypadMotion motion:
                kind = InputKind.ControllerAxis;
                code = (int)motion.Axis;
                direction = Mathf.Sign(motion.AxisValue);
                label = Tr(InputPromptLabels.AxisLabel(motion.Axis, direction, Family()));
                break;
            default:
                return null;
        }
        return new BindingToken(kind, code, direction, shift, ctrl, alt, meta, label,
            ControllerGlyphCatalog.Path(glyphs, kind, code, direction));
    }

    /// <summary>A manual family preference, the console build, then the pad's identity.</summary>
    private ControllerFamily Family()
    {
        GlyphSet forced = ControllerGlyphCatalog.ForcedSet(Style);
        if (forced != GlyphSet.None)
            return ControllerGlyphCatalog.FamilyOf(forced);
        GlyphSet platform = ControllerGlyphCatalog.PlatformSet(feature => OS.HasFeature(feature));
        if (platform != GlyphSet.None)
            return ControllerGlyphCatalog.FamilyOf(platform);
        // Use the image detection so text and images always agree.
        GlyphSet detected = DetectActiveSet();
        if (detected != GlyphSet.None)
            return ControllerGlyphCatalog.FamilyOf(detected);
        return InputPromptLabels.DetectFamily(ActiveController >= 0 ? Input.GetJoyName(ActiveController) : "");
    }
}
