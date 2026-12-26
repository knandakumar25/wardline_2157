using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.PromptTypes;
using static Wardline.SceneTest;
using Dict = Godot.Collections.Dictionary;
using Names = Godot.Collections.Array<string>;

namespace Wardline;

/// <summary>
/// The live prompt service: labels, images, device switching and keyboard rebinding. InputMap, device state
/// and language are restored after each case; nothing is persisted and no controller is needed.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class InputPromptServiceTests
{
    private const string Scratch = "__prompt_test_action";
    private const string Images = "res://assets/ui/input_prompts/";

    private InputPromptService _service;
    private readonly Dictionary<StringName, (InputEvent[] Events, float Deadzone)> _bindings = new();
    private string _locale, _context;
    private Names _contextActions;
    private GlyphStyle _style;
    private Input.MouseModeEnum _mouse;
    private int _changes;

    /// <summary>Snapshots the input state and starts on keyboard with an empty scratch action.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        _service = Autoload<InputPromptService>("InputPromptService");
        _locale = TranslationServer.GetLocale();
        _style = _service.Style;
        _mouse = Input.MouseMode;
        _context = _service.Context;
        _contextActions = _service.ContextActions;
        Language("english");
        _bindings.Clear();
        foreach (StringName action in InputMap.GetActions())
            _bindings[action] = (InputMap.ActionGetEvents(action).ToArray(), InputMap.ActionGetDeadzone(action));
        Style(GlyphStyle.AutoDetect);
        See(Press(Key.A));
        InputMap.AddAction(Scratch);
        _changes = 0;
        _service.PromptsChanged += Changed;
    }

    /// <summary>Restores the input state.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        _service.PromptsChanged -= Changed;
        Cleanup();
        foreach (StringName action in InputMap.GetActions())
            if (!_bindings.ContainsKey(action))
                InputMap.EraseAction(action);
        foreach (var (action, saved) in _bindings)
        {
            if (!InputMap.HasAction(action))
                InputMap.AddAction(action);
            InputMap.ActionEraseEvents(action);
            InputMap.ActionSetDeadzone(action, saved.Deadzone);
            foreach (InputEvent input in saved.Events)
                InputMap.ActionAddEvent(action, input);
        }
        Style(_style);
        See(Press(Key.A));
        Language(_locale);
        _service.SetContext(_context, _contextActions);
        _service.NotifyBindingsChanged();
        Input.MouseMode = _mouse;
    }

    private void Changed() => _changes++;
    private static void Language(string name) => Call(Autoload<Node>("LocaleService"), "ApplyLocale", name);
    private void Style(GlyphStyle style) => _service.SetStyle((int)style, false);
    private void See(InputEvent input) => _service.ObserveInput(input);
    private static string Tr(string key) => TranslationServer.Translate(key);
    private static void Bind(InputEvent input) => InputMap.ActionAddEvent(Scratch, input);
    private string Keys(string action) => _service.GetBindingForDevice(action, false);
    private string Pad(string action) => _service.GetBindingForDevice(action, true);

    private static InputEventKey Press(Key code, bool shift = false) => new() { PhysicalKeycode = code, ShiftPressed = shift, Pressed = true };
    private static InputEventJoypadButton Button(JoyButton index, int device = 23) => new() { ButtonIndex = index, Device = device, Pressed = true };
    private static InputEventJoypadMotion Axis(JoyAxis axis, float value) => new() { Axis = axis, AxisValue = value, Device = 23 };
    private static InputEventMouseButton Click(MouseButton button = MouseButton.Left) => new() { ButtonIndex = button, Pressed = true };

    /// <summary>A style changes the label of a face position, never the binding.</summary>
    [GdUnit4.TestCase]
    public void FacePositionsChangeLabelsOnly()
    {
        var south = Button(JoyButton.A);
        Bind(south);
        See(south);
        foreach (var (style, label) in new[] { (GlyphStyle.Xbox, "A"), (GlyphStyle.PlayStation, "Cross"), (GlyphStyle.NintendoSwitch, "B") })
        {
            Style(style);
            Assert.That(_service.GetBinding(Scratch), Is.EqualTo(label));
            Assert.That(((InputEventJoypadButton)InputMap.ActionGetEvents(Scratch)[0]).ButtonIndex, Is.EqualTo(JoyButton.A));
        }
        // An unknown device is described by position.
        Style(GlyphStyle.AutoDetect);
        Assert.That(_service.GetBinding(Scratch), Does.Contain("South"));
    }

    /// <summary>Keyboard labels can be forced while a pad stays active.</summary>
    [GdUnit4.TestCase]
    public void KeyboardStyleKeepsThePadActive()
    {
        Bind(Press(Key.R));
        Bind(Button(JoyButton.A));
        See(Button(JoyButton.A));
        Style(GlyphStyle.Keyboard);
        Assert.That(_service.UsingController, Is.True);
        Assert.That(_service.IsGamepad, Is.False);
        Assert.That(_service.GetBinding(Scratch), Is.EqualTo("R"));
        Style(GlyphStyle.PlayStation);
        See(Press(Key.R));
        Assert.That(_service.GetBinding(Scratch), Is.EqualTo("R"));
    }

    /// <summary>Every alternative is listed once, with its modifiers.</summary>
    [GdUnit4.TestCase]
    public void AlternativesAndModifiers()
    {
        Bind(Press(Key.A));
        Bind(new InputEventKey { Keycode = Key.A });
        Bind(Press(Key.Tab, true));
        string label = Keys(Scratch);
        Assert.That(label, Does.Contain("A").And.Contain("Shift").And.Contain("Tab"));
        Assert.That(label.Split(" / ").Count(part => part == "A"), Is.EqualTo(1));
    }

    /// <summary>A missing action or device reads as unbound.</summary>
    [GdUnit4.TestCase]
    public void UnboundIsExplicit()
    {
        Assert.That(Keys(Scratch), Is.EqualTo(Tr("Unbound")));
        Assert.That(_service.GetBinding("__no_such_action"), Is.EqualTo(Tr("Unbound")));
        Bind(Press(Key.A));
        Assert.That(Pad(Scratch), Is.EqualTo(Tr("Unbound")));
    }

    /// <summary>Wheel, stick and trigger bindings are readable.</summary>
    [GdUnit4.TestCase]
    public void WheelSticksAndTriggers()
    {
        Bind(Click(MouseButton.WheelUp));
        Assert.That(Keys(Scratch), Does.Contain("Wheel"));
        Bind(Axis(JoyAxis.RightX, -1));
        Bind(Axis(JoyAxis.TriggerLeft, 1));
        Style(GlyphStyle.Xbox);
        Assert.That(Pad(Scratch).ToLower(), Does.Contain("right stick"));
        Assert.That(Pad(Scratch), Does.Contain("LT"));
    }

    /// <summary>Stick drift, key echoes, releases and tiny mouse motion do not switch devices.</summary>
    [GdUnit4.TestCase]
    public void NoiseDoesNotSwitchDevice()
    {
        _service.SetContext("platformer", new Names { "left", "right" });
        foreach (StringName action in InputMap.GetActions())
            foreach (InputEvent input in InputMap.ActionGetEvents(action))
                if (input is InputEventJoypadMotion { Axis: JoyAxis.LeftX })
                    InputMap.ActionSetDeadzone(action, 0.7f);
        See(Axis(JoyAxis.LeftX, 0.6f));
        Assert.That(_service.UsingController, Is.False);
        See(Axis(JoyAxis.LeftX, 0.9f));
        Assert.That(_service.UsingController, Is.True);
        var echo = Press(Key.A);
        echo.Echo = true;
        See(echo);
        See(new InputEventKey { PhysicalKeycode = Key.A });
        See(new InputEventMouseMotion { Relative = new Vector2(0.5f, 0.5f) });
        Assert.That(_service.UsingController, Is.True);
        See(new InputEventMouseMotion { Relative = new Vector2(16, 2) });
        Assert.That(_service.UsingController, Is.False);
    }

    /// <summary>A trigger switches only past its press threshold, and returning to neutral keeps the pad.</summary>
    [GdUnit4.TestCase]
    public void TriggerThreshold()
    {
        See(Axis(JoyAxis.TriggerRight, -1));
        See(Axis(JoyAxis.TriggerRight, 0.5f));
        Assert.That(_service.UsingController, Is.False);
        See(Axis(JoyAxis.TriggerRight, 0.75f));
        Assert.That(_service.UsingController, Is.True);
        See(Axis(JoyAxis.TriggerRight, 0));
        Assert.That(_service.UsingController, Is.True);
    }

    /// <summary>Only the active pad's disconnect, or a mouse click, returns to keyboard.</summary>
    [GdUnit4.TestCase]
    public void ClickAndDisconnect()
    {
        See(Button(JoyButton.A));
        Assert.That(_service.ActiveController, Is.EqualTo(23));
        _service.ControllerDisconnected(24);
        Assert.That(_service.UsingController, Is.True);
        _service.ControllerDisconnected(23);
        Assert.That(_service.UsingController, Is.False);
        See(Button(JoyButton.A, 24));
        See(Click());
        Assert.That(_service.UsingController, Is.False);
    }

    /// <summary>Context, binding and language changes are announced.</summary>
    [GdUnit4.TestCase]
    public async Task ChangesArePublished()
    {
        _service.SetContext("platformer", new Names { "attack", "jump" });
        Assert.That(_service.Context, Is.EqualTo("platformer"));
        int before = _changes;
        _service.NotifyBindingsChanged();
        Assert.That(_changes, Is.GreaterThan(before));
        before = _changes;
        Language("arabic");
        await Frames();
        Assert.That(_changes, Is.GreaterThan(before));
        Assert.That(_service.FormatBindingEvent(Click(MouseButton.WheelUp)), Is.EqualTo(Tr("Wheel") + " " + Tr("Up")));
    }

    /// <summary>Reset restores erased actions and both controller aliases for attack.</summary>
    [GdUnit4.TestCase]
    public void ResetRestoresDefaults()
    {
        string[] actions = { "karate", "dash", "iso_interact", "world_map" };
        foreach (string action in actions)
            if (InputMap.HasAction(action))
                InputMap.EraseAction(action);
        InputMap.ActionEraseEvents("attack");
        _service.ResetDefaults();
        foreach (string action in actions)
            Assert.That(InputMap.HasAction(action), Is.True, action);
        var buttons = InputMap.ActionGetEvents("attack").OfType<InputEventJoypadButton>().Select(input => input.ButtonIndex).ToList();
        Assert.That(buttons, Does.Contain(JoyButton.X).And.Contain(JoyButton.B));
        Assert.That(Keys("attack"), Does.Contain("F"));
    }

    /// <summary>A captured keyboard binding survives a JSON round trip and leaves the pad bindings alone.</summary>
    [GdUnit4.TestCase]
    public void CaptureAndReloadKeepPadBindings()
    {
        var pad = InputMap.ActionGetEvents("jump").Where(input => input is InputEventJoypadButton or InputEventJoypadMotion).ToList();
        void PadKept()
        {
            foreach (InputEvent input in pad)
                Assert.That(InputMap.ActionHasEvent("jump", input), Is.True);
        }

        var replacement = Press(Key.R, true);
        replacement.CtrlPressed = true;
        _service.ReplaceKeyboardBinding("jump", replacement);
        PadKept();
        // The save stores JSON; round trip through it without writing any player data.
        Dict reloaded = Json.ParseString(Json.Stringify(_service.CaptureKeyboardBindings())).AsGodotDictionary();
        _service.ResetDefaults();
        Assert.That(Keys("jump"), Does.Not.Contain("Ctrl+Shift+R"));
        _service.ApplyKeyboardBindings(reloaded);
        Assert.That(Keys("jump"), Is.EqualTo("Ctrl+Shift+R"));
        PadKept();
        // The older number-array form still loads.
        _service.ApplyKeyboardBindings(new Dict { { "jump", new Godot.Collections.Array { (int)Key.T } } });
        Assert.That(Keys("jump"), Is.EqualTo("T"));
        PadKept();
    }

    /// <summary>A bad saved key keeps the working binding; an empty list unbinds.</summary>
    [GdUnit4.TestCase]
    public void InvalidOverrideKeepsBindings()
    {
        string previous = Keys("jump");
        _service.ApplyKeyboardBindings(new Dict { { "jump", new Godot.Collections.Array { "not a key" } } });
        Assert.That(Keys("jump"), Is.EqualTo(previous));
        _service.ApplyKeyboardBindings(new Dict { { "jump", new Godot.Collections.Array() } });
        Assert.That(Keys("jump"), Is.EqualTo(Tr("Unbound")));
    }

    /// <summary>Style numbers out of range fall back to automatic; the newer ones load.</summary>
    [GdUnit4.TestCase]
    public void StyleNumbers()
    {
        foreach (int invalid in new[] { 999, -1, 7 })
        {
            _service.SetStyle(invalid, false);
            Assert.That(_service.Style, Is.EqualTo(GlyphStyle.AutoDetect), invalid.ToString());
        }
        Style(GlyphStyle.XboxOne);
        Assert.That((int)_service.Style, Is.EqualTo(6));
        See(Button(JoyButton.X));
        Assert.That(_service.ActiveController, Is.EqualTo(23));
    }

    /// <summary>Shift+Tab is the previous operative only; plain Tab is the next.</summary>
    [GdUnit4.TestCase]
    public void ShiftTabNeedsExactModifiers()
    {
        var reverse = Press(Key.Tab, true);
        Assert.That(reverse.IsActionPressed("squad_previous", false, true), Is.True);
        Assert.That(reverse.IsActionPressed("squad_next", false, true), Is.False);
        var forward = Press(Key.Tab);
        Assert.That(forward.IsActionPressed("squad_previous", false, true), Is.False);
        Assert.That(forward.IsActionPressed("squad_next", false, true), Is.True);
    }

    /// <summary>Starting a scene's input bootstrap again never restores a remapped default.</summary>
    [GdUnit4.TestCase]
    public void BootstrapsKeepRemaps()
    {
        _service.ReplaceKeyboardBinding("jump", Press(Key.R));
        for (int transition = 0; transition < 3; transition++)
        {
            Add(new InputBootstrap());
            Assert.That(Keys("jump"), Is.EqualTo("R"));
            Cleanup();
        }
        _service.ResetDefaults();
        Assert.That(Keys("jump"), Does.Contain("Space").And.Not.Contain("R"));
    }

    /// <summary>Holding Shift does not break the attack, ability or dash keys.</summary>
    [GdUnit4.TestCase(Key.F, "primary")]
    [GdUnit4.TestCase(Key.Q, "secondary")]
    [GdUnit4.TestCase(Key.C, "dash")]
    public void ShiftDoesNotBlockActions(Key key, string action)
    {
        var player = Load("res://scenes/gameplay/cyber_shogun.tscn");
        player.SetPhysicsProcess(false);
        player._Input(Press(key, true));
        player._PhysicsProcess(0.016);
        Assert.That(Get<object>(player, "ActiveAction").ToString(), Is.EqualTo(action));
    }

    /// <summary>The world context uses its own dead zone, not the platformer's.</summary>
    [GdUnit4.TestCase]
    public void WorldDeadzone()
    {
        InputMap.ActionSetDeadzone("left", 0.7f);
        InputMap.ActionSetDeadzone("world_left", 0.2f);
        _service.SetContext("world", new Names { "world_left", "world_right" });
        See(Axis(JoyAxis.LeftX, 0.45f));
        Assert.That(_service.UsingController, Is.True);
    }

    /// <summary>A mouse binding names its modifiers.</summary>
    [GdUnit4.TestCase]
    public void MouseModifiers()
    {
        var click = Click();
        click.CtrlPressed = true;
        click.ShiftPressed = true;
        Bind(click);
        Assert.That(Keys(Scratch), Does.Contain("Ctrl").And.Contain("Shift"));
        Assert.That(Keys(Scratch).ToLower(), Does.Contain("mouse"));
    }

    /// <summary>The squad strip rebuilds on every change without leaving orphan nodes.</summary>
    [GdUnit4.TestCase]
    public void SquadStripRefreshesWithoutOrphans()
    {
        double orphans = Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);
        var holder = Add(new Node());
        var player = GD.Load<PackedScene>("res://scenes/gameplay/cyber_shogun.tscn").Instantiate<CyberShogun>();
        holder.AddChild(player);
        player.SetPhysicsProcess(false);
        var strip = new SquadStrip();
        holder.AddChild(strip);
        strip.Bind(player);
        InputMap.ActionEraseEvents("squad_slot_1");
        InputMap.ActionAddEvent("squad_slot_1", Press(Key.R));
        _service.NotifyBindingsChanged();
        string First()
        {
            _service.NotifyBindingsChanged();
            Assert.That(strip.GetChildCount(), Is.EqualTo(6));
            return strip.GetChild(0).GetChild(0).Get("text").AsString();
        }

        foreach (string language in new[] { "english", "arabic", "german" })
        {
            Language(language);
            foreach (GlyphStyle style in new[] { GlyphStyle.Xbox, GlyphStyle.PlayStation, GlyphStyle.NintendoSwitch })
            {
                Style(style);
                See(Press(Key.R));
                Assert.That(First(), Does.StartWith("R "));
                See(Button(JoyButton.X));
                Assert.That(First(), Does.Not.Contain("R "));
            }
        }
        Cleanup();
        _service.NotifyBindingsChanged();
        Assert.That(Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount), Is.EqualTo(orphans));
    }

    /// <summary>Each console style draws its own south-button image; the plain label stays text.</summary>
    [GdUnit4.TestCase(GlyphStyle.Xbox360, "xbox_360")]
    [GdUnit4.TestCase(GlyphStyle.XboxOne, "xbox_one")]
    [GdUnit4.TestCase(GlyphStyle.Xbox, "xbox_series")]
    [GdUnit4.TestCase(GlyphStyle.PlayStation, "ps5")]
    [GdUnit4.TestCase(GlyphStyle.NintendoSwitch, "switch2")]
    public void ConsoleStylesDrawImages(GlyphStyle style, string folder)
    {
        Bind(Button(JoyButton.A));
        See(Button(JoyButton.A));
        Style(style);
        string image = $"{Images}{folder}/face_south.png";
        Assert.That(_service.GetRichBinding(Scratch, 20), Is.EqualTo($"[img height=20]{image}[/img]"));
        Assert.That(ResourceLoader.Exists(image), Is.True);
        Assert.That(_service.GetBinding(Scratch), Does.Not.Contain("[img"));
    }

    /// <summary>Keyboard use, keyboard style and unknown pads stay as text.</summary>
    [GdUnit4.TestCase]
    public void TextWhereNoImageApplies()
    {
        Bind(Press(Key.R));
        Bind(Button(JoyButton.A));
        Style(GlyphStyle.PlayStation);
        See(Press(Key.R));
        Assert.That(_service.GetRichBinding(Scratch, 20), Is.EqualTo("R"));
        See(Button(JoyButton.A));
        Style(GlyphStyle.Keyboard);
        Assert.That(_service.GetRichBinding(Scratch, 20), Is.EqualTo("R"));
        Style(GlyphStyle.AutoDetect);
        Assert.That(_service.ActiveGlyphSet, Is.EqualTo(GlyphSet.None));
        Assert.That(_service.GetRichBinding(Scratch, 20), Does.Not.Contain("[img").And.Contain("South"));
    }

    /// <summary>Context text escapes its brackets around an image.</summary>
    [GdUnit4.TestCase]
    public void RichContextTextEscapesBrackets()
    {
        _service.SetContext("platformer", new Names { "jump" });
        Style(GlyphStyle.Xbox);
        See(Button(JoyButton.A));
        Assert.That(_service.GetRichContextText(18),
            Does.Contain("[lb] ").And.Contain(" [rb]").And.Contain($"[img height=18]{Images}xbox_series/face_south.png[/img]"));
        Assert.That(_service.GetContextText(), Does.Contain("/ A ]"));
    }

    /// <summary>A button draws images through an overlay and returns to plain text on keyboard.</summary>
    [GdUnit4.TestCase]
    public void ActionButtonSwitchesImagesAndText()
    {
        Bind(Press(Key.R));
        Bind(Button(JoyButton.Start));
        var button = Add(new Godot.Button());
        Style(GlyphStyle.PlayStation);
        See(Button(JoyButton.Start));
        _service.SetActionButton(button, "Skip", Scratch);
        var overlay = button.GetNode<RichTextLabel>("PromptGlyphs");
        Assert.That(button.Text, Is.Empty);
        Assert.That(overlay.Visible, Is.True);
        Assert.That(overlay.Text, Does.Contain("ps5/start.png"));
        Assert.That(button.TooltipText, Is.EqualTo("Skip: [ Options ]"));
        See(Press(Key.R));
        _service.SetActionButton(button, "Skip", Scratch);
        Assert.That(button.Text, Is.EqualTo("Skip: [ R ]"));
        Assert.That(overlay.Visible, Is.False);
    }

    /// <summary>A click copied from a touch does not switch prompts to keyboard.</summary>
    [GdUnit4.TestCase]
    public void CopiedTouchClicksAreIgnored()
    {
        See(Button(JoyButton.A));
        var copied = Click();
        copied.Device = (int)InputEvent.DeviceIdEmulation;
        See(copied);
        Assert.That(_service.UsingController, Is.True);
        See(Click());
        Assert.That(_service.UsingController, Is.False);
    }
}
