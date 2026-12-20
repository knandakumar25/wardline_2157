class_name InputActionDefaults
extends RefCounted
## Owns project and runtime input defaults. Scene entry never adds bindings back after a remap.

static var _initialized: bool = false


## Runs before saved keyboard overrides; later scene calls are inert.
static func initialize() -> void:
	if _initialized:
		return
	_register_defaults()
	_initialized = true


## Reconstructs project and runtime actions together, including actions from exited scenes.
static func reset() -> void:
	InputMap.load_from_project_settings()
	_register_defaults()
	_initialized = true


## Matches a non-repeating press, preferring specific chords while allowing combat during held
## modifiers.
static func matches(input: InputEvent, action: StringName) -> bool:
	if not InputMap.has_action(action) or input.is_echo():
		return false
	if not input is InputEventKey:
		return input.is_action_pressed(action, false, true)
	var key := input as InputEventKey
	if not key.pressed:
		return false
	for candidate in InputMap.action_get_events(action):
		if not candidate is InputEventKey:
			continue
		var binding := candidate as InputEventKey
		var code: Key = binding.physical_keycode if binding.physical_keycode != KEY_NONE else binding.keycode
		var actual: Key = key.physical_keycode if binding.physical_keycode != KEY_NONE and key.physical_keycode != KEY_NONE else key.keycode
		if actual != code:
			continue
		# OS events mark a modifier pressed when that modifier itself goes down.
		if binding.shift_pressed and not key.shift_pressed:
			continue
		if binding.ctrl_pressed and not key.ctrl_pressed:
			continue
		if binding.alt_pressed and not key.alt_pressed:
			continue
		if binding.meta_pressed and not key.meta_pressed:
			continue
		# Tab has a more-specific reverse-cycle chord. Other unmodified combat aliases retain the
		# former raw-key behavior while Shift is held after a dash.
		if code == KEY_TAB and key.shift_pressed != binding.shift_pressed:
			continue
		return true
	return false


## Installs the shared runtime action catalog, preserving shipped aliases and normalizing pad
## device IDs. Adds all shipped aliases once and makes controller bindings device independent.
static func _register_defaults() -> void:
	# Old project pad IDs must not restrict gameplay to pad zero. Copy the lists first: events are
	# replaced while walking them.
	for action in InputMap.get_actions():
		for input in InputMap.action_get_events(action):
			if not (input is InputEventJoypadButton or input is InputEventJoypadMotion) or input.device == -1:
				continue
			InputMap.action_erase_event(action, input)
			var wildcard: InputEvent = input.duplicate()
			wildcard.device = -1
			_add(action, wildcard)
	_direction("left", KEY_A, JOY_AXIS_LEFT_X, -1, JOY_BUTTON_DPAD_LEFT)
	_add("left", _keyboard(KEY_LEFT))
	_direction("right", KEY_D, JOY_AXIS_LEFT_X, 1, JOY_BUTTON_DPAD_RIGHT)
	_add("right", _keyboard(KEY_RIGHT))
	_direction("forward", KEY_W, JOY_AXIS_LEFT_Y, -1)
	_direction("backward", KEY_S, JOY_AXIS_LEFT_Y, 1)
	_buttons("jump", KEY_SPACE, [JOY_BUTTON_A, JOY_BUTTON_DPAD_UP])
	_add("jump", _keyboard(KEY_UP))
	_add("jump", _axis(JOY_AXIS_LEFT_Y, -1))
	_buttons("attack", KEY_F, [JOY_BUTTON_X, JOY_BUTTON_B])
	_buttons("karate", KEY_Q, [JOY_BUTTON_Y, JOY_BUTTON_LEFT_SHOULDER])
	_buttons("dash", KEY_SHIFT, [JOY_BUTTON_RIGHT_SHOULDER])
	_add("dash", _keyboard(KEY_C))
	_buttons("escape", KEY_ESCAPE, [JOY_BUTTON_START, JOY_BUTTON_BACK])
	_buttons("squad_next", KEY_TAB, [JOY_BUTTON_DPAD_DOWN])
	_add("squad_previous", _keyboard(KEY_TAB, true))
	_add("squad_previous", _button(JOY_BUTTON_BACK))
	for slot in range(1, 7):
		_add("squad_slot_" + str(slot), _keyboard((KEY_1 + slot - 1) as Key))

	_direction("iso_move_left", KEY_A, JOY_AXIS_LEFT_X, -1, JOY_BUTTON_INVALID, 0.25)
	_direction("iso_move_right", KEY_D, JOY_AXIS_LEFT_X, 1, JOY_BUTTON_INVALID, 0.25)
	_direction("iso_move_up", KEY_W, JOY_AXIS_LEFT_Y, -1, JOY_BUTTON_INVALID, 0.25)
	_direction("iso_move_down", KEY_S, JOY_AXIS_LEFT_Y, 1, JOY_BUTTON_INVALID, 0.25)
	_direction("iso_aim_left", KEY_NONE, JOY_AXIS_RIGHT_X, -1, JOY_BUTTON_INVALID, 0.25)
	_direction("iso_aim_right", KEY_NONE, JOY_AXIS_RIGHT_X, 1, JOY_BUTTON_INVALID, 0.25)
	_direction("iso_aim_up", KEY_NONE, JOY_AXIS_RIGHT_Y, -1, JOY_BUTTON_INVALID, 0.25)
	_direction("iso_aim_down", KEY_NONE, JOY_AXIS_RIGHT_Y, 1, JOY_BUTTON_INVALID, 0.25)
	_add("iso_primary_attack", _keyboard(KEY_F), 0.25)
	_add("iso_primary_attack", _mouse(MOUSE_BUTTON_LEFT))
	_add("iso_primary_attack", _axis(JOY_AXIS_TRIGGER_LEFT, 1))
	_add("iso_special_ability", _keyboard(KEY_Q), 0.25)
	_add("iso_special_ability", _mouse(MOUSE_BUTTON_RIGHT))
	_add("iso_special_ability", _axis(JOY_AXIS_TRIGGER_RIGHT, 1))
	_buttons("iso_dash", KEY_SHIFT, [JOY_BUTTON_RIGHT_SHOULDER])
	_buttons("iso_interact", KEY_E, [JOY_BUTTON_A])
	_buttons("iso_pause", KEY_ESCAPE, [JOY_BUTTON_START])

	_direction("world_left", KEY_A, JOY_AXIS_LEFT_X, -1, JOY_BUTTON_DPAD_LEFT, 0.2)
	_direction("world_right", KEY_D, JOY_AXIS_LEFT_X, 1, JOY_BUTTON_DPAD_RIGHT, 0.2)
	_direction("world_up", KEY_W, JOY_AXIS_LEFT_Y, -1, JOY_BUTTON_DPAD_UP, 0.2)
	_direction("world_down", KEY_S, JOY_AXIS_LEFT_Y, 1, JOY_BUTTON_DPAD_DOWN, 0.2)
	_buttons("world_run", KEY_SHIFT, [JOY_BUTTON_LEFT_STICK])
	_buttons("world_map", KEY_M, [JOY_BUTTON_BACK])
	_buttons("world_interact", KEY_E, [JOY_BUTTON_A])
	_buttons("world_swap", KEY_TAB, [JOY_BUTTON_Y])
	_buttons("world_zoom_in", KEY_EQUAL, [JOY_BUTTON_RIGHT_SHOULDER])
	_buttons("world_zoom_out", KEY_MINUS, [JOY_BUTTON_LEFT_SHOULDER])
	_buttons("world_bike", KEY_V, [JOY_BUTTON_X])
	_buttons("world_attack", KEY_F, [JOY_BUTTON_B])
	_buttons("world_dodge", KEY_SPACE, [JOY_BUTTON_RIGHT_SHOULDER])
	_buttons("world_defend", KEY_Q, [JOY_BUTTON_LEFT_SHOULDER])

	_buttons("cinematic_skip", KEY_ESCAPE, [JOY_BUTTON_START, JOY_BUTTON_A])
	_add("cinematic_skip", _keyboard(KEY_SPACE))
	_add("cinematic_skip", _keyboard(KEY_ENTER))
	_buttons("cinematic_skip_back", KEY_ESCAPE, [JOY_BUTTON_START, JOY_BUTTON_A, JOY_BUTTON_B])
	_add("cinematic_skip_back", _keyboard(KEY_SPACE))
	_add("cinematic_skip_back", _keyboard(KEY_ENTER))
	_buttons("story_advance", KEY_SPACE, [JOY_BUTTON_A, JOY_BUTTON_X])
	_add("story_advance", _keyboard(KEY_ENTER))
	_buttons("story_skip", KEY_ESCAPE, [JOY_BUTTON_START, JOY_BUTTON_BACK, JOY_BUTTON_Y, JOY_BUTTON_B])
	_buttons("home_start", KEY_ENTER, [JOY_BUTTON_A, JOY_BUTTON_START])
	_add("home_start", _keyboard(KEY_SPACE))
	_add("home_start", _mouse(MOUSE_BUTTON_LEFT))
	_add("deployment_skip", _button(JOY_BUTTON_START))


## Builds a layout-independent physical key binding, optionally a Shift chord.
static func _keyboard(key: Key, shift: bool = false) -> InputEventKey:
	var event := InputEventKey.new()
	event.physical_keycode = key
	event.shift_pressed = shift
	event.device = -1
	return event


## Builds a controller button binding accepted from any device.
static func _button(button: JoyButton) -> InputEventJoypadButton:
	var event := InputEventJoypadButton.new()
	event.button_index = button
	event.device = -1
	return event


## Builds one signed axis binding usable by every connected pad.
static func _axis(axis: JoyAxis, value: float) -> InputEventJoypadMotion:
	var event := InputEventJoypadMotion.new()
	event.axis = axis
	event.axis_value = value
	event.device = -1
	return event


## Builds a mouse button binding accepted from any device.
static func _mouse(button: MouseButton) -> InputEventMouseButton:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.device = -1
	return event


## Registers a keyboard binding and all controller button aliases.
static func _buttons(action: StringName, key: Key, buttons: Array) -> void:
	_add(action, _keyboard(key))
	for button in buttons:
		_add(action, _button(button))


## Adds an optional key, signed stick direction and optional D-pad alternative.
static func _direction(action: StringName, key: Key, axis: JoyAxis, value: float,
		button: JoyButton = JOY_BUTTON_INVALID, deadzone: float = 0.5) -> void:
	if key != KEY_NONE:
		_add(action, _keyboard(key), deadzone)
	_add(action, _axis(axis, value), deadzone)
	if button != JOY_BUTTON_INVALID:
		_add(action, _button(button), deadzone)


## Creates missing actions and adds only binding events that are not already present.
static func _add(action: StringName, input: InputEvent, deadzone: float = 0.5) -> void:
	if not InputMap.has_action(action):
		InputMap.add_action(action, deadzone)
	if not InputMap.action_has_event(action, input):
		InputMap.action_add_event(action, input)
