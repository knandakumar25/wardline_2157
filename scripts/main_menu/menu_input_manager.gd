class_name MenuInputManager
extends Node
## The main menu's controls popup: lists the rebindable actions, runs the "press a key" rebind
## modal, resets bindings and picks the controller-glyph style. It talks to the InputPromptService
## autoload (C# until the final switch, so every call tries snake_case then PascalCase) and to the
## `Global` autoload to save bindings.

## Rebindable actions: input action name and the title shown to the player.
const ACTIONS: Array = [["left", "Move Left"], ["right", "Move Right"], ["jump", "Jump"], ["escape", "Pause Game"]]

## Controller-glyph style choices: label and the saved style number (the list order may differ).
const STYLE_CHOICES: Array = [
	["Automatic", 0], ["Xbox 360", 5], ["Xbox One", 6], ["Xbox Series X|S", 1],
	["PlayStation 5", 2], ["Nintendo Switch 2", 3], ["Keyboard", 4],
]

var _controls_button: Button
var _keybindings_popup: Panel
var _keybinding_rows_container: VBoxContainer
var _reset_defaults_button: Button
var _close_keybindings_button: Button
var _key_detect_modal: Panel
var _prompt_label: Label
var _detected_key_label: Label
var _accept_key_button: Button
var _cancel_key_button: Button
var _settings_manager: Node
var _remapping_action := ""
var _remapping_title := ""
var _proposed_key: InputEventKey = null


## Stores the scene's controls nodes and connects their buttons once.
func initialize(controls_button: Button, keybindings_popup: Panel, rows_container: VBoxContainer,
		reset_btn: Button, close_btn: Button, detect_modal: Panel, prompt_lbl: Label,
		detected_lbl: Label, accept_btn: Button, cancel_btn: Button, settings_manager: Node) -> void:
	_controls_button = controls_button
	_keybindings_popup = keybindings_popup
	_keybinding_rows_container = rows_container
	_reset_defaults_button = reset_btn
	_close_keybindings_button = close_btn
	_key_detect_modal = detect_modal
	_prompt_label = prompt_lbl
	_detected_key_label = detected_lbl
	_accept_key_button = accept_btn
	_cancel_key_button = cancel_btn
	_settings_manager = settings_manager
	_connect_button_safely(_controls_button, open_controls)
	_connect_button_safely(_reset_defaults_button, reset_defaults)
	_connect_button_safely(_close_keybindings_button, close_controls)
	_connect_button_safely(_accept_key_button, accept_key)
	_connect_button_safely(_cancel_key_button, cancel_key)


## Connects Pressed unless the callable is already connected (initialize may run twice).
static func _connect_button_safely(btn: Button, action: Callable) -> void:
	if btn != null and not btn.pressed.is_connected(action):
		btn.pressed.connect(action)


## The InputPromptService autoload, or null in a bare test.
func _prompts() -> Node:
	return get_node_or_null("/root/InputPromptService")


## Calls a method on the prompt service by snake_case or PascalCase name; returns [param fallback]
## when the service or the method is missing.
func _ask(snake: String, args: Array = [], fallback: Variant = null) -> Variant:
	var service := _prompts()
	if service == null:
		return fallback
	if service.has_method(snake):
		return service.callv(snake, args)
	var pascal := snake.to_pascal_case()
	if service.has_method(pascal):
		return service.callv(pascal, args)
	return fallback


## Calls a no-result method on the Global autoload when it exists.
func _save_bindings() -> void:
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.call("save_custom_keybindings")


## Shows the controls popup on top of its siblings and focuses Close.
func open_controls() -> void:
	populate_keybinding_rows(_settings_manager)
	if _keybindings_popup == null:
		return
	_keybindings_popup.visible = true
	var parent := _keybindings_popup.get_parent()
	if parent != null:
		parent.move_child(_keybindings_popup, parent.get_child_count() - 1)
	if _close_keybindings_button != null:
		_close_keybindings_button.call_deferred("grab_focus")


## Hides the popup and the rebind modal, returning focus to the Controls button.
func close_controls() -> void:
	if _keybindings_popup != null:
		_keybindings_popup.visible = false
	if _key_detect_modal != null:
		_key_detect_modal.visible = false
	if _controls_button != null:
		_controls_button.call_deferred("grab_focus")


## Rebuilds the action rows and the glyph-style row.
func populate_keybinding_rows(settings_manager: Node) -> void:
	if _keybinding_rows_container == null:
		return
	for child in _keybinding_rows_container.get_children():
		child.queue_free()
	var orbitron := load("res://assets/fonts/Orbitron-VariableFont.ttf") as Font
	var rajdhani := load("res://assets/fonts/Rajdhani-Bold.ttf") as Font
	for entry: Array in ACTIONS:
		var action_key: String = entry[0]
		var action_title: String = entry[1]
		var row := HBoxContainer.new()
		row.custom_minimum_size = Vector2(0, 56)
		row.add_theme_constant_override("separation", 16)
		var name_lbl := Label.new()
		name_lbl.text = tr(action_title)
		name_lbl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		name_lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		name_lbl.add_theme_font_override("font", orbitron)
		name_lbl.add_theme_font_size_override("font_size", 16)
		name_lbl.add_theme_color_override("font_color", Color(0, 0.94, 1, 0.95))
		row.add_child(name_lbl)
		var keys_lbl := Label.new()
		keys_lbl.text = "[ %s ]" % get_bound_keys_string(action_key)
		keys_lbl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		keys_lbl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		keys_lbl.custom_minimum_size = Vector2(240, 0)
		keys_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		keys_lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		keys_lbl.add_theme_font_override("font", rajdhani)
		keys_lbl.add_theme_font_size_override("font_size", 18)
		keys_lbl.add_theme_color_override("font_color", Color(0.95, 0.98, 1, 0.9))
		row.add_child(keys_lbl)
		var rebind_btn := Button.new()
		rebind_btn.text = tr("Rebind")
		rebind_btn.custom_minimum_size = Vector2(120, 44)
		if settings_manager != null:
			CyberShogun._call_either(settings_manager, "style_cyber_button", [rebind_btn, orbitron, Color(1, 0, 0.5, 0.9)])
		rebind_btn.pressed.connect(func() -> void: _open_key_detect_modal(action_key, action_title))
		row.add_child(rebind_btn)
		# Re-labels the row when the language, device or bindings change.
		InputPromptBinding.track(row, func() -> void:
			name_lbl.text = tr(action_title)
			keys_lbl.text = "[ %s ]" % get_bound_keys_string(action_key)
			rebind_btn.text = tr("Rebind"))
		_keybinding_rows_container.add_child(row)
		_keybinding_rows_container.add_child(_spacer())
	_add_style_row()


func _spacer() -> Control:
	var spacer := Control.new()
	spacer.custom_minimum_size = Vector2(0, 10)
	return spacer


## The saved glyph style number of the live service (0 = Automatic when there is none).
func _current_style() -> int:
	var service := _prompts()
	if service == null:
		return 0
	var value: Variant = service.get("style")
	if value == null:
		value = service.get("style")
	return 0 if value == null else int(value)


## Adds the "Input prompt style" drop-down row.
func _add_style_row() -> void:
	var style_row := HBoxContainer.new()
	var style_label := Label.new()
	style_label.text = tr("Input prompt style")
	style_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	style_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	style_row.add_child(style_label)
	var style := OptionButton.new()
	style.custom_minimum_size = Vector2(240, 44)
	# Each item's id is the saved style number, so the list order can differ from it.
	for choice: Array in STYLE_CHOICES:
		style.add_item(tr(choice[0]), choice[1])
	style.select(style.get_item_index(_current_style()))
	style.item_selected.connect(func(index: int) -> void: _ask("set_style", [style.get_item_id(index)]))
	style_row.add_child(style)
	InputPromptBinding.track(style_row, func() -> void:
		style_label.text = tr("Input prompt style")
		for i in STYLE_CHOICES.size():
			style.set_item_text(i, tr(STYLE_CHOICES[i][0]))
		style.select(style.get_item_index(_current_style())))
	_keybinding_rows_container.add_child(style_row)


## The keys bound to [param action_name] as text, or "Unbound".
func get_bound_keys_string(action_name: String) -> String:
	var text: Variant = _ask("binding", [action_name, false], null)
	return tr("Unbound") if text == null or str(text).is_empty() else str(text)


## Opens the "press any key" modal for one action.
func _open_key_detect_modal(action_key: String, action_title: String) -> void:
	_remapping_action = action_key
	_remapping_title = action_title
	_proposed_key = null
	get_viewport().gui_release_focus()
	var orbitron := load("res://assets/fonts/Orbitron-VariableFont.ttf") as Font
	var rajdhani := load("res://assets/fonts/Rajdhani-Bold.ttf") as Font
	if _prompt_label != null:
		_refresh_remap_prompt()
		_prompt_label.add_theme_font_override("font", orbitron)
		_prompt_label.add_theme_font_size_override("font_size", 18)
		_prompt_label.add_theme_color_override("font_color", Color(0, 0.94, 1, 0.95))
	if _detected_key_label != null:
		_detected_key_label.text = "[ %s ]" % tr("AWAITING KEY INPUT...")
		_detected_key_label.add_theme_font_override("font", rajdhani)
		_detected_key_label.add_theme_font_size_override("font_size", 22)
		_detected_key_label.add_theme_color_override("font_color", Color(0.7, 0.8, 0.95, 0.8))
	if _accept_key_button != null:
		_accept_key_button.focus_mode = Control.FOCUS_NONE
		_accept_key_button.disabled = true
	if _cancel_key_button != null:
		_cancel_key_button.focus_mode = Control.FOCUS_NONE
	if _key_detect_modal != null:
		_key_detect_modal.visible = true
		var parent := _key_detect_modal.get_parent()
		if parent != null:
			parent.move_child(_key_detect_modal, parent.get_child_count() - 1)


func _refresh_remap_prompt() -> void:
	if _prompt_label != null:
		_prompt_label.text = "%s [%s]..." % [tr("PRESS ANY KEY TO REBIND"), tr(_remapping_title)]


func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_inside_tree() \
			and _key_detect_modal != null and _key_detect_modal.visible:
		_refresh_remap_prompt()


## Called by the menu for every input event: while the modal is open, a fresh key press becomes the
## proposed binding and enables Accept.
func handle_input(event: InputEvent) -> void:
	if _key_detect_modal == null or not _key_detect_modal.visible:
		return
	if event is InputEventKey and event.pressed and not event.echo:
		_proposed_key = event
		var shown: Variant = _ask("format_binding_event", [event], null)
		var key_name: String = event.as_text() if shown == null else str(shown)
		if _detected_key_label != null:
			_detected_key_label.text = "%s: [ %s ]" % [tr("PROPOSED KEY"), key_name]
			_detected_key_label.add_theme_color_override("font_color", Color(1, 0.9, 0.2, 1))
		if _accept_key_button != null:
			_accept_key_button.disabled = false
		get_viewport().set_input_as_handled()


## Applies the proposed key to the action, saves, and closes the modal.
func accept_key() -> void:
	if _proposed_key != null and not _remapping_action.is_empty():
		_ask("replace_keyboard_binding", [_remapping_action, _proposed_key])
		_save_bindings()
	if _key_detect_modal != null:
		_key_detect_modal.visible = false
	populate_keybinding_rows(_settings_manager)


## Discards the proposed key and closes the modal.
func cancel_key() -> void:
	_proposed_key = null
	if _key_detect_modal != null:
		_key_detect_modal.visible = false


## Restores the default bindings, saves, and redraws the rows.
func reset_defaults() -> void:
	_ask("reset_defaults")
	_save_bindings()
	populate_keybinding_rows(_settings_manager)


## Writes the three instruction lines (move, jump, pause) with the current bindings; controller
## buttons are drawn as images.
func update_instructions_controls_text(move_lbl: RichTextLabel, jump_lbl: RichTextLabel, pause_lbl: RichTextLabel) -> void:
	if move_lbl == null or jump_lbl == null or pause_lbl == null:
		return
	var left := InputPromptBinding.marked_binding("left")
	var right := InputPromptBinding.marked_binding("right")
	var jump := InputPromptBinding.marked_binding("jump")
	var pause := InputPromptBinding.marked_binding("escape")
	InputGlyphText.set_label(move_lbl, "%s: %s [ %s ]  |  %s [ %s ]" % [tr("Move"), tr("Left"), left, tr("Right"), right])
	InputGlyphText.set_label(jump_lbl, "%s: [ %s ]" % [tr("Jump"), jump])
	InputGlyphText.set_label(pause_lbl, "%s: [ %s ]" % [tr("Pause"), pause])
