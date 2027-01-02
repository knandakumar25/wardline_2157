using Godot;

namespace Wardline;

/// <summary>Owns project and runtime input defaults. Scene entry never adds bindings back after a remap.</summary>
public static class InputActionDefaults
{
    private static bool _initialized;

    /// <summary>Runs before saved keyboard overrides; later calls do nothing.</summary>
    public static void Initialize()
    {
        if (_initialized)
            return;
        RegisterDefaults();
        _initialized = true;
    }

    /// <summary>Rebuilds project and runtime actions, including those of exited scenes.</summary>
    public static void Reset()
    {
        InputMap.LoadFromProjectSettings();
        RegisterDefaults();
        NintendoControllerBlock.Apply();
        _initialized = true;
    }

    /// <summary>A non-repeating press; prefers specific chords while allowing combat during held modifiers.</summary>
    public static bool Matches(InputEvent input, StringName action)
    {
        if (!InputMap.HasAction(action) || input.IsEcho())
            return false;
        if (input is not InputEventKey key)
            return input.IsActionPressed(action, false, true);
        if (!key.Pressed)
            return false;
        foreach (InputEvent candidate in InputMap.ActionGetEvents(action))
        {
            if (candidate is not InputEventKey binding)
                continue;
            Key code = binding.PhysicalKeycode != Key.None ? binding.PhysicalKeycode : binding.Keycode;
            Key actual = binding.PhysicalKeycode != Key.None && key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
            if (actual != code)
                continue;
            // OS events mark a modifier pressed when that modifier itself goes down.
            if ((binding.ShiftPressed && !key.ShiftPressed) || (binding.CtrlPressed && !key.CtrlPressed)
                || (binding.AltPressed && !key.AltPressed) || (binding.MetaPressed && !key.MetaPressed))
                continue;
            // Tab has a more specific reverse-cycle chord. Other unmodified combat aliases still work
            // while Shift is held after a dash.
            if (code == Key.Tab && key.ShiftPressed != binding.ShiftPressed)
                continue;
            return true;
        }
        return false;
    }

    /// <summary>Installs the shared action catalog, keeping shipped aliases and accepting any pad.</summary>
    private static void RegisterDefaults()
    {
        // Project pad IDs must not restrict gameplay to pad zero.
        foreach (StringName action in InputMap.GetActions())
        {
            foreach (InputEvent input in InputMap.ActionGetEvents(action))
            {
                if (input is not (InputEventJoypadButton or InputEventJoypadMotion) || input.Device == -1)
                    continue;
                InputMap.ActionEraseEvent(action, input);
                var wildcard = (InputEvent)input.Duplicate();
                wildcard.Device = -1;
                Add(action, wildcard);
            }
        }
        Direction("left", Key.A, JoyAxis.LeftX, -1, JoyButton.DpadLeft);
        Add("left", Keyboard(Key.Left));
        Direction("right", Key.D, JoyAxis.LeftX, 1, JoyButton.DpadRight);
        Add("right", Keyboard(Key.Right));
        Direction("forward", Key.W, JoyAxis.LeftY, -1);
        Direction("backward", Key.S, JoyAxis.LeftY, 1);
        Buttons("jump", Key.Space, new[] { JoyButton.A, JoyButton.DpadUp });
        Add("jump", Keyboard(Key.Up));
        Add("jump", Axis(JoyAxis.LeftY, -1));
        Buttons("attack", Key.F, new[] { JoyButton.X, JoyButton.B });
        Buttons("karate", Key.Q, new[] { JoyButton.Y, JoyButton.LeftShoulder });
        Buttons("dash", Key.Shift, new[] { JoyButton.RightShoulder });
        Add("dash", Keyboard(Key.C));
        Buttons("escape", Key.Escape, new[] { JoyButton.Start, JoyButton.Back });
        Buttons("squad_next", Key.Tab, new[] { JoyButton.DpadDown });
        Add("squad_previous", Keyboard(Key.Tab, true));
        Add("squad_previous", Button(JoyButton.Back));
        for (int slot = 1; slot <= 6; slot++)
            Add("squad_slot_" + slot, Keyboard(Key.Key1 + slot - 1));

        Direction("iso_move_left", Key.A, JoyAxis.LeftX, -1, JoyButton.Invalid, 0.25f);
        Direction("iso_move_right", Key.D, JoyAxis.LeftX, 1, JoyButton.Invalid, 0.25f);
        Direction("iso_move_up", Key.W, JoyAxis.LeftY, -1, JoyButton.Invalid, 0.25f);
        Direction("iso_move_down", Key.S, JoyAxis.LeftY, 1, JoyButton.Invalid, 0.25f);
        Direction("iso_aim_left", Key.None, JoyAxis.RightX, -1, JoyButton.Invalid, 0.25f);
        Direction("iso_aim_right", Key.None, JoyAxis.RightX, 1, JoyButton.Invalid, 0.25f);
        Direction("iso_aim_up", Key.None, JoyAxis.RightY, -1, JoyButton.Invalid, 0.25f);
        Direction("iso_aim_down", Key.None, JoyAxis.RightY, 1, JoyButton.Invalid, 0.25f);
        Add("iso_primary_attack", Keyboard(Key.F), 0.25f);
        Add("iso_primary_attack", Mouse(MouseButton.Left));
        Add("iso_primary_attack", Axis(JoyAxis.TriggerLeft, 1));
        Add("iso_special_ability", Keyboard(Key.Q), 0.25f);
        Add("iso_special_ability", Mouse(MouseButton.Right));
        Add("iso_special_ability", Axis(JoyAxis.TriggerRight, 1));
        Buttons("iso_dash", Key.Shift, new[] { JoyButton.RightShoulder });
        Buttons("iso_interact", Key.E, new[] { JoyButton.A });
        Buttons("iso_pause", Key.Escape, new[] { JoyButton.Start });

        Direction("world_left", Key.A, JoyAxis.LeftX, -1, JoyButton.DpadLeft, 0.2f);
        Direction("world_right", Key.D, JoyAxis.LeftX, 1, JoyButton.DpadRight, 0.2f);
        Direction("world_up", Key.W, JoyAxis.LeftY, -1, JoyButton.DpadUp, 0.2f);
        Direction("world_down", Key.S, JoyAxis.LeftY, 1, JoyButton.DpadDown, 0.2f);
        Buttons("world_run", Key.Shift, new[] { JoyButton.LeftStick });
        Buttons("world_map", Key.M, new[] { JoyButton.Back });
        Buttons("world_interact", Key.E, new[] { JoyButton.A });
        Buttons("world_swap", Key.Tab, new[] { JoyButton.Y });
        Buttons("world_zoom_in", Key.Equal, new[] { JoyButton.RightShoulder });
        Buttons("world_zoom_out", Key.Minus, new[] { JoyButton.LeftShoulder });
        Buttons("world_bike", Key.B, new[] { JoyButton.X });
        Buttons("world_attack", Key.F, new[] { JoyButton.B });
        Buttons("world_dodge", Key.V, new[] { JoyButton.RightShoulder });
        // Pad A also interacts: the open world jumps only when there is nothing to interact with.
        Buttons("world_jump", Key.Space, new[] { JoyButton.A });
        Buttons("world_defend", Key.Q, new[] { JoyButton.LeftShoulder });
        // Extra pad buttons for the 3D missions only: the open world already uses X and A.
        Add("street_attack", Button(JoyButton.X));
        Add("street_dodge", Keyboard(Key.V));
        Add("street_dodge", Button(JoyButton.RightShoulder));
        // The 3D missions' special move.
        Add("street_special", Keyboard(Key.R));
        Add("street_special", Axis(JoyAxis.TriggerRight, 1));
        // Kaito's kit. X also stays on street_attack, which only the other operatives read.
        Add("street_heavy", Mouse(MouseButton.Right));
        Add("street_heavy", Button(JoyButton.X));
        Add("street_skill3", Keyboard(Key.C));
        Add("street_skill3", Axis(JoyAxis.TriggerLeft, 1));
        Add("street_ultimate", Keyboard(Key.G));
        Add("street_ultimate", Button(JoyButton.RightStick));

        Buttons("cinematic_skip", Key.Escape, new[] { JoyButton.Start, JoyButton.A });
        Add("cinematic_skip", Keyboard(Key.Space));
        Add("cinematic_skip", Keyboard(Key.Enter));
        Buttons("cinematic_skip_back", Key.Escape, new[] { JoyButton.Start, JoyButton.A, JoyButton.B });
        Add("cinematic_skip_back", Keyboard(Key.Space));
        Add("cinematic_skip_back", Keyboard(Key.Enter));
        Buttons("story_advance", Key.Space, new[] { JoyButton.A, JoyButton.X });
        Add("story_advance", Keyboard(Key.Enter));
        Buttons("story_skip", Key.Escape, new[] { JoyButton.Start, JoyButton.Back, JoyButton.Y, JoyButton.B });
        Buttons("home_start", Key.Enter, new[] { JoyButton.A, JoyButton.Start });
        Add("home_start", Keyboard(Key.Space));
        Add("home_start", Mouse(MouseButton.Left));
        Add("deployment_skip", Button(JoyButton.Start));
    }

    /// <summary>A layout-independent physical key binding, optionally a Shift chord.</summary>
    private static InputEventKey Keyboard(Key key, bool shift = false) => new() { PhysicalKeycode = key, ShiftPressed = shift, Device = -1 };

    /// <summary>A controller button binding accepted from any device.</summary>
    private static InputEventJoypadButton Button(JoyButton button) => new() { ButtonIndex = button, Device = -1 };

    /// <summary>A signed axis binding usable by every pad.</summary>
    private static InputEventJoypadMotion Axis(JoyAxis axis, float value) => new() { Axis = axis, AxisValue = value, Device = -1 };

    /// <summary>A mouse button binding accepted from any device.</summary>
    private static InputEventMouseButton Mouse(MouseButton button) => new() { ButtonIndex = button, Device = -1 };

    /// <summary>Adds a keyboard binding and all controller button aliases.</summary>
    private static void Buttons(StringName action, Key key, JoyButton[] buttons)
    {
        Add(action, Keyboard(key));
        foreach (JoyButton button in buttons)
            Add(action, Button(button));
    }

    /// <summary>Adds an optional key, a signed stick direction and an optional D-pad alternative.</summary>
    private static void Direction(StringName action, Key key, JoyAxis axis, float value,
        JoyButton button = JoyButton.Invalid, float deadzone = 0.5f)
    {
        if (key != Key.None)
            Add(action, Keyboard(key), deadzone);
        Add(action, Axis(axis, value), deadzone);
        if (button != JoyButton.Invalid)
            Add(action, Button(button), deadzone);
    }

    /// <summary>Creates a missing action and adds the binding only if it is not already there.</summary>
    private static void Add(StringName action, InputEvent input, float deadzone = 0.5f)
    {
        if (!InputMap.HasAction(action))
            InputMap.AddAction(action, deadzone);
        if (!InputMap.ActionHasEvent(action, input))
            InputMap.ActionAddEvent(action, input);
    }
}
