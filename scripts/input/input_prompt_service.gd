extends Node
## Owns prompt presentation, never input consumption or gameplay functions (autoload; no
## class_name, because a global class named like an autoload hides the autoload).
##
## Static text helpers live in [InputPromptLabels]; enums and the binding token live in
## [PromptTypes].

## Published after a complete mutation batch of bindings, device, style or locale.
signal prompts_changed

## True while the last deliberate input came from a controller.
var using_controller: bool = false
## The active controller's device id, or -1.
var active_controller: int = -1
## The prompt-style setting ([enum PromptTypes.GlyphStyle]).
var style: PromptTypes.GlyphStyle = PromptTypes.GlyphStyle.AUTO_DETECT
## The visible screen's prompt context name.
var context: String = "menu"

## True when controller prompts are in use right now.
var is_gamepad: bool:
	get:
		return using_controller and style != PromptTypes.GlyphStyle.KEYBOARD

## The visible screen's explicit actions (a copy).
var context_actions: Array:
	get:
		return _actions.duplicate()

var _actions: Array = ["ui_up", "ui_down", "ui_accept", "ui_cancel"]
var _locale: String = ""
## True once this service follows account loading (prompt style is an account setting, 2026-11-18).
var _follows_account: bool = false


## The button-image set used for controller prompts right now: none for Keyboard style or while the
## keyboard is in use; otherwise a style forced in the Controls menu, then the console the game was
## exported for, then the connected controller (closest set; unknown pads get none).
var active_glyph_set: PromptTypes.GlyphSet:
	get:
		return _glyph_set_for(is_gamepad)


## Registers defaults before Global can restore keyboard overrides.
func _enter_tree() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	InputActionDefaults.initialize()


## Observes hardware connection changes and defers persisted settings until all autoloads exist.
func _ready() -> void:
	Input.joy_connection_changed.connect(_on_connection_changed)
	_locale = TranslationServer.get_locale()
	_load_settings.call_deferred()


## Releases the native signal subscription.
func _exit_tree() -> void:
	if Input.joy_connection_changed.is_connected(_on_connection_changed):
		Input.joy_connection_changed.disconnect(_on_connection_changed)


## Refreshes bound controls when Godot changes translations in place.
func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_inside_tree():
		notify_bindings_changed()


## Catches direct locale changes made outside LocaleService without replaying gameplay.
func _process(_delta: float) -> void:
	var locale := TranslationServer.get_locale()
	if _locale != locale:
		_locale = locale
		notify_bindings_changed()


## Tracks events that scene owners have not already observed.
func _input(input: InputEvent) -> void:
	observe_input(input)


## Idempotently selects a device from deliberate input; never consumes an event.
func observe_input(input: InputEvent) -> void:
	# Mouse events Godot copies from touches are not deliberate mouse use; counting them would flip
	# controller prompts to keyboard text on every tap (review finding cb-M6, 2026-11-17).
	if input is InputEventMouse and input.device == InputEvent.DEVICE_ID_EMULATION:
		return
	var controller: bool
	if input is InputEventKey and input.pressed and not input.echo:
		controller = false
	elif input is InputEventMouseButton and input.pressed:
		controller = false
	elif input is InputEventMouseMotion and input.relative.length_squared() >= 16.0:
		controller = false
	elif input is InputEventJoypadButton and input.pressed:
		controller = true
	elif input is InputEventJoypadMotion and _meaningful_motion(input):
		controller = true
	else:
		return
	var device: int = input.device if controller else active_controller
	var changed := controller != using_controller or (controller and device != active_controller)
	using_controller = controller
	if controller:
		active_controller = device
	_update_pointer()
	if changed:
		notify_bindings_changed()


## Filters resting sticks by action deadzones and triggers by their positive press threshold.
func _meaningful_motion(motion: InputEventJoypadMotion) -> bool:
	if motion.axis == JOY_AXIS_TRIGGER_LEFT or motion.axis == JOY_AXIS_TRIGGER_RIGHT:
		return motion.axis_value > 0.5
	var threshold := 0.4
	for action in _actions:
		if not InputMap.has_action(action):
			continue
		for event in InputMap.action_get_events(action):
			if event is InputEventJoypadMotion and event.axis == motion.axis \
					and signf(event.axis_value) == signf(motion.axis_value):
				threshold = maxf(threshold, InputMap.action_get_deadzone(action))
	return absf(motion.axis_value) > threshold


## Updates presentation only for changes to the active controller.
func _on_connection_changed(device: int, connected: bool) -> void:
	if not connected:
		controller_disconnected(device)
	elif device == active_controller:
		notify_bindings_changed()


## Falls back to keyboard labels when the active pad is unplugged; another pad must send input first.
func controller_disconnected(device: int) -> void:
	if device != active_controller:
		return
	active_controller = -1
	using_controller = false
	_update_pointer()
	notify_bindings_changed()


## Shows pointers for menu/world/isometric use and hides them during pad or platformer use.
func _update_pointer() -> void:
	if DisplayServer.get_name() == "headless":
		return
	Input.mouse_mode = Input.MOUSE_MODE_HIDDEN if using_controller or context == "platformer" else Input.MOUSE_MODE_VISIBLE


## Replaces the visible screen's explicit actions and updates pointer policy.
func set_context(new_context: String, actions: Array = []) -> void:
	if new_context == context and _actions == actions:
		return
	context = new_context
	_actions = actions.duplicate()
	_update_pointer()
	notify_bindings_changed()


## Same as [method set_context]; the name the GDScript screens already use.
func set_prompt_context(new_context: String, actions: Array) -> void:
	set_context(new_context, actions)


## Formats the current screen's action list for the compatibility banner.
func get_context_text() -> String:
	var parts: Array[String] = []
	for action in _actions:
		parts.append(describe(action, InputPromptLabels.action_label(action)))
	return "   |   ".join(parts)


## Changes labels without disabling devices; optionally persists only the style, never device history.
func set_style(value: int, persist: bool = true) -> void:
	style = (value as PromptTypes.GlyphStyle) if value >= 0 and value <= PromptTypes.GlyphStyle.XBOX_ONE else PromptTypes.GlyphStyle.AUTO_DETECT
	if persist and is_inside_tree():
		var manager := get_node_or_null("/root/SessionManager")
		if manager and not manager.write_state("input_prompt_settings", {"glyph_style": int(style)}):
			push_warning("Input prompt settings were not saved: sign in to keep them on your account.")
	notify_bindings_changed()


## Loads the prompt-style document from the account; absent or malformed styles resolve to
## Automatic. Re-runs whenever an account loads or signs out.
func _load_settings() -> void:
	var sessions := get_node_or_null("/root/SessionManager")
	if sessions and not _follows_account:
		_follows_account = true
		sessions.account_loaded.connect(func(_signed_in: bool) -> void:
			if is_inside_tree():
				_load_settings())
	var data: Dictionary = sessions.read_state("input_prompt_settings") if sessions else {}
	var value := 0
	var saved: Variant = data.get("glyph_style")
	if (saved is int or saved is float) and is_equal_approx(float(saved), roundf(float(saved))) \
			and float(saved) >= 0.0 and float(saved) <= float(PromptTypes.GlyphStyle.XBOX_ONE):
		value = int(saved)
	set_style(value, false)


## Publishes a presentation invalidation after a complete mutation batch.
func notify_bindings_changed() -> void:
	if is_inside_tree():
		prompts_changed.emit()


## Reconstructs project and runtime actions before notifying screens; does not write storage.
func reset_defaults() -> void:
	InputActionDefaults.reset()
	notify_bindings_changed()


## Replaces keyboard events only, retaining all controller and mouse bindings.
func replace_keyboard_binding(action: String, key: InputEventKey) -> void:
	if not InputMap.has_action(action):
		return
	for event in InputMap.action_get_events(action):
		if event is InputEventKey:
			InputMap.action_erase_event(action, event)
	InputMap.action_add_event(action, key.duplicate())
	notify_bindings_changed()


## Serializes the four remappable keyboard actions including chord modifiers.
func capture_keyboard_bindings() -> Dictionary:
	var result := {}
	for action in ["left", "right", "jump", "escape"]:
		var keys: Array = []
		for event in InputMap.action_get_events(action):
			if event is InputEventKey:
				keys.append({"physical": int(event.physical_keycode), "keycode": int(event.keycode),
					"shift": event.shift_pressed, "ctrl": event.ctrl_pressed,
					"alt": event.alt_pressed, "meta": event.meta_pressed})
		result[action] = keys
	return result


## Restores current chord records or legacy numeric keys without removing controller events.
func apply_keyboard_bindings(data: Dictionary) -> void:
	for action in ["left", "right", "jump", "escape"]:
		var saved: Variant = data.get(action)
		if not saved is Array:
			continue
		var keys: Array[InputEventKey] = []
		for item in saved:
			if item is Dictionary:
				var key := InputEventKey.new()
				key.physical_keycode = int(item.get("physical", 0)) as Key
				key.keycode = int(item.get("keycode", 0)) as Key
				key.shift_pressed = bool(item.get("shift", false))
				key.ctrl_pressed = bool(item.get("ctrl", false))
				key.alt_pressed = bool(item.get("alt", false))
				key.meta_pressed = bool(item.get("meta", false))
				if key.physical_keycode != KEY_NONE or key.keycode != KEY_NONE:
					keys.append(key)
			elif (item is int or item is float) and int(item) > 0:
				var legacy := InputEventKey.new()
				legacy.physical_keycode = int(item) as Key
				keys.append(legacy)
		# An explicit empty list is an unbound keyboard action; malformed nonempty data is ignored.
		if keys.is_empty() and not saved.is_empty():
			continue
		for event in InputMap.action_get_events(action):
			if event is InputEventKey:
				InputMap.action_erase_event(action, event)
		for key in keys:
			InputMap.action_add_event(action, key)
	notify_bindings_changed()


## Active-device binding lookup (the name GDScript screens already use).
func get_binding(action: String) -> String:
	return binding(action)


## Lookup for an explicit device family, used by the keyboard remapper.
func get_binding_for_device(action: String, controller: bool) -> String:
	return binding(action, controller)


## Shows every distinct current binding, or a localized Unbound label. [param controller] is null
## for the active device, true for a controller, false for keyboard and mouse.
func binding(action: String, controller: Variant = null) -> String:
	var labels: Array[String] = []
	for token in tokens(action, controller):
		if not labels.has(token.label):
			labels.append(token.label)
	return " / ".join(labels)


## Like [method binding], but controller bindings that have an image come back as [InputGlyphText]
## markers. Only send the result to a label through [method InputGlyphText.set_label] or
## [method InputGlyphText.set_button].
func marked_binding(action: String, controller: Variant = null) -> String:
	var labels: Array[String] = []
	for token in tokens(action, controller):
		var text: String = token.label if token.glyph_path.is_empty() else InputGlyphText.mark(token.glyph_path, token.label)
		if not labels.has(text):
			labels.append(text)
	return " / ".join(labels)


## Marked version of [method describe] ("Label: [ image ]").
func marked_describe(action: String, label: String) -> String:
	return "%s: [ %s ]" % [label, marked_binding(action)]


## BBCode for one action's bindings, for labels that set bbcode_enabled. Images are [param height]
## pixels tall; text is escaped.
func get_rich_binding(action: String, height: int) -> String:
	return InputGlyphText.to_bbcode(marked_binding(action), height)


## Shows "label: [ bindings ]" on a button, drawing controller buttons as images (see
## [method InputGlyphText.set_button]). [param label] must already be translated.
func set_action_button(button: Button, label: String, action: String) -> void:
	InputGlyphText.set_button(button, "%s: [ %s ]" % [label, marked_binding(action)])


## BBCode version of [method get_context_text] for the shared prompt banner.
func get_rich_context_text(height: int) -> String:
	var parts: Array[String] = []
	for action in _actions:
		parts.append(marked_describe(action, InputPromptLabels.action_label(action)))
	return InputGlyphText.to_bbcode("   |   ".join(parts), height)


## Resolves the image set for a controller (pad) lookup; keyboard lookups never get images.
func _glyph_set_for(pad: bool) -> PromptTypes.GlyphSet:
	if not pad or style == PromptTypes.GlyphStyle.KEYBOARD:
		return PromptTypes.GlyphSet.NONE
	var forced := ControllerGlyphCatalog.forced_set(style)
	if forced != PromptTypes.GlyphSet.NONE:
		return forced
	var platform := ControllerGlyphCatalog.platform_set(func(feature: String) -> bool: return OS.has_feature(feature))
	if platform != PromptTypes.GlyphSet.NONE:
		return platform
	return _detect_active_set()


## Reads the active pad's name and, where the platform reports them, its USB vendor/product IDs.
func _detect_active_set() -> PromptTypes.GlyphSet:
	if active_controller < 0:
		return PromptTypes.GlyphSet.NONE
	var vendor := 0
	var product := 0
	var info := Input.get_joy_info(active_controller)
	# Godot's drivers may report the IDs as numbers or as decimal text; both are accepted.
	if info.has("vendor_id"):
		vendor = ControllerGlyphCatalog.parse_id(str(info["vendor_id"]))
	if info.has("product_id"):
		product = ControllerGlyphCatalog.parse_id(str(info["product_id"]))
	return ControllerGlyphCatalog.detect(Input.get_joy_name(active_controller), vendor, product)


## Pairs a localized action title with readable bracketed bindings.
func describe(action: String, label: String) -> String:
	return "%s: [ %s ]" % [label, binding(action)]


## Joins a screen-owned list of [action, label] pairs with spacing suitable for wrapping labels.
func join(actions: Array) -> String:
	var parts: Array[String] = []
	for pair in actions:
		parts.append(describe(pair[0], pair[1]))
	return "   |   ".join(parts)


## Returns physical binding data independently of how a future renderer draws it: an array of
## [PromptTypes.BindingToken]. [param controller] is null for the active device.
func tokens(action: String, controller: Variant = null) -> Array:
	var pad: bool = is_gamepad if controller == null else bool(controller)
	var glyphs := _glyph_set_for(pad)
	var result: Array = []
	# The story intro also accepts the remappable pause and UI-cancel actions.
	var sources: Array
	match action:
		"story_skip": sources = [action, "escape", "ui_cancel"]
		"deployment_skip": sources = [action, "ui_cancel", "ui_accept"]
		_: sources = [action]
	for source in sources:
		if not InputMap.has_action(source):
			continue
		for input in InputMap.action_get_events(source):
			var is_pad: bool = input is InputEventJoypadButton or input is InputEventJoypadMotion
			if pad != is_pad:
				continue
			var token := _token(input, glyphs)
			if token != null and not result.any(func(existing: PromptTypes.BindingToken) -> bool: return existing.same_as(token)):
				result.append(token)
	if result.is_empty():
		var kind := PromptTypes.InputKind.CONTROLLER_BUTTON if pad else PromptTypes.InputKind.KEYBOARD
		result.append(PromptTypes.BindingToken.new(kind, -1, 0.0, false, false, false, false, InputPromptLabels.translate_label("Unbound")))
	return result


## Formats a captured event using the current keyboard layout and controller presentation.
func format_binding_event(input: InputEvent) -> String:
	var token := _token(input, PromptTypes.GlyphSet.NONE)
	return token.label if token != null else InputPromptLabels.translate_label("Unbound")


## Converts supported engine events into stable physical tokens with localized display text and, for
## controller events, the image from [param glyphs] when that set has one. Returns null for
## unsupported events.
func _token(input: InputEvent, glyphs: PromptTypes.GlyphSet) -> PromptTypes.BindingToken:
	var label := ""
	var code := 0
	var direction := 0.0
	var kind: PromptTypes.InputKind
	var shift := false
	var ctrl := false
	var alt := false
	var meta := false
	if input is InputEventKey:
		kind = PromptTypes.InputKind.KEYBOARD
		code = int(input.physical_keycode if input.physical_keycode != KEY_NONE else input.keycode)
		var display: Key = code as Key
		if input.physical_keycode != KEY_NONE and DisplayServer.get_name() != "headless":
			display = DisplayServer.keyboard_get_keycode_from_physical(input.physical_keycode)
		label = InputPromptLabels.translate_label(OS.get_keycode_string(display))
		shift = input.shift_pressed
		ctrl = input.ctrl_pressed
		alt = input.alt_pressed
		meta = input.meta_pressed
		var modifiers: Array[String] = []
		if ctrl and display != KEY_CTRL:
			modifiers.append(InputPromptLabels.translate_label("Ctrl"))
		if alt and display != KEY_ALT:
			modifiers.append(InputPromptLabels.translate_label("Alt"))
		if shift and display != KEY_SHIFT:
			modifiers.append(InputPromptLabels.translate_label("Shift"))
		if meta and display != KEY_META:
			modifiers.append(InputPromptLabels.translate_label("Meta"))
		modifiers.append(label)
		label = "+".join(modifiers)
	elif input is InputEventMouseButton:
		kind = PromptTypes.InputKind.MOUSE_BUTTON
		code = int(input.button_index)
		shift = input.shift_pressed
		ctrl = input.ctrl_pressed
		alt = input.alt_pressed
		meta = input.meta_pressed
		var names := {MOUSE_BUTTON_LEFT: "Left mouse", MOUSE_BUTTON_RIGHT: "Right mouse", MOUSE_BUTTON_MIDDLE: "Middle mouse",
			MOUSE_BUTTON_WHEEL_UP: "Wheel up", MOUSE_BUTTON_WHEEL_DOWN: "Wheel down",
			MOUSE_BUTTON_WHEEL_LEFT: "Wheel left", MOUSE_BUTTON_WHEEL_RIGHT: "Wheel right"}
		label = InputPromptLabels.translate_label(names.get(input.button_index, "Mouse %d" % code))
		if meta:
			label = InputPromptLabels.translate_label("Meta") + "+" + label
		if shift:
			label = InputPromptLabels.translate_label("Shift") + "+" + label
		if alt:
			label = InputPromptLabels.translate_label("Alt") + "+" + label
		if ctrl:
			label = InputPromptLabels.translate_label("Ctrl") + "+" + label
	elif input is InputEventJoypadButton:
		kind = PromptTypes.InputKind.CONTROLLER_BUTTON
		code = int(input.button_index)
		label = InputPromptLabels.translate_label(InputPromptLabels.button_label(code, _family()))
	elif input is InputEventJoypadMotion:
		kind = PromptTypes.InputKind.CONTROLLER_AXIS
		code = int(input.axis)
		direction = signf(input.axis_value)
		label = InputPromptLabels.translate_label(InputPromptLabels.axis_label(input.axis, direction, _family()))
	else:
		return null
	return PromptTypes.BindingToken.new(kind, code, direction, shift, ctrl, alt, meta, label,
		ControllerGlyphCatalog.path(glyphs, kind, code, direction))


## Combines a manual family preference, the console build and the active controller's identity.
func _family() -> PromptTypes.ControllerFamily:
	var forced := ControllerGlyphCatalog.forced_set(style)
	if forced != PromptTypes.GlyphSet.NONE:
		return ControllerGlyphCatalog.family_of(forced)
	var platform := ControllerGlyphCatalog.platform_set(func(feature: String) -> bool: return OS.has_feature(feature))
	if platform != PromptTypes.GlyphSet.NONE:
		return ControllerGlyphCatalog.family_of(platform)
	# Use the image detection (USB IDs, then name) so text, tooltips and images always agree.
	var detected := _detect_active_set()
	if detected != PromptTypes.GlyphSet.NONE:
		return ControllerGlyphCatalog.family_of(detected)
	return InputPromptLabels.detect_family(Input.get_joy_name(active_controller) if active_controller >= 0 else "")
