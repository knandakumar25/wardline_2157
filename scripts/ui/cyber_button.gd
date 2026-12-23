# class_name is added at the final switch: the C# class of the same name is a [GlobalClass] and would clash until it is deleted.
extends Control
## High-fidelity 2D menu button: nine-patch background (normal, hover, pressed), crisp typography
## overlay (index, main text, sub text), hover/press animation and full keyboard/gamepad support.
## Port of CyberButton.cs. Property names are snake_case here; scenes that set the old PascalCase
## properties are updated at the final switch.

signal pressed

@export var index_text: String = "01":
	set(value):
		index_text = value
		if _index_label != null:
			_index_label.text = index_text

@export var main_text: String = "DEPLOY MISSION":
	set(value):
		main_text = value
		if _main_label != null:
			_main_label.text = _translate(main_text)

@export var sub_text: String = "// SECTOR ACCESS":
	set(value):
		sub_text = value
		if _sub_label != null:
			_sub_label.text = _translate(sub_text)

@export var is_disabled: bool = false:
	set(value):
		is_disabled = value
		if value:
			_is_pressed = false
		if is_inside_tree() and _nine_patch != null:
			_animate_press(false)

static var _tex_normal: Texture2D
static var _tex_hover: Texture2D
static var _tex_pressed: Texture2D
static var _orbitron: Font
static var _rajdhani: Font

var _nine_patch: NinePatchRect
var _label_layer: Control
var _index_label: Label
var _main_label: Label
var _sub_label: Label
var _is_hovered := false
var _is_pressed := false
var _pointer_inside := false
var _scale_tween: Tween
var _color_tween: Tween


## Builds the background and labels and wires focus and mouse hover.
func _ready() -> void:
	custom_minimum_size = Vector2(240, 68)
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	focus_mode = Control.FOCUS_ALL
	mouse_filter = Control.MOUSE_FILTER_STOP
	_load_static_resources()
	_setup_nine_patch()
	_setup_labels()
	_update_child_layout()
	focus_entered.connect(func() -> void:
		if is_disabled:
			return
		_is_hovered = true
		_animate_hover(true)
		_sound("play_hover_sound"))
	focus_exited.connect(func() -> void:
		_is_hovered = _pointer_inside
		_is_pressed = false
		_animate_hover(_is_hovered and not is_disabled))
	mouse_entered.connect(func() -> void:
		_pointer_inside = true
		if is_disabled:
			return
		var was_hovered := _is_hovered
		_is_hovered = true
		_animate_hover(true)
		if _is_pressed:
			_animate_press(true)
		if not was_hovered:
			_sound("play_hover_sound"))
	mouse_exited.connect(func() -> void:
		_pointer_inside = false
		_is_hovered = has_focus()
		_animate_hover(_is_hovered and not is_disabled))


## Plays a UISoundManager sound when that autoload exists.
func _sound(method: String) -> void:
	var sounds := get_node_or_null("/root/UISoundManager")
	if sounds == null:
		return
	# Until the final switch the autoload may still be the C# class, whose methods are PascalCase.
	if sounds.has_method(method):
		sounds.call(method)
	elif sounds.has_method(method.to_pascal_case()):
		sounds.call(method.to_pascal_case())


## Re-lays out on resize, re-translates on a language change, clears hover state when hidden.
func _notification(what: int) -> void:
	if what == NOTIFICATION_RESIZED:
		_update_child_layout()
	elif what == NOTIFICATION_TRANSLATION_CHANGED:
		update_localization()
		_update_child_layout()
	elif what == NOTIFICATION_LAYOUT_DIRECTION_CHANGED:
		_update_child_layout()
	elif what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree():
		_is_pressed = false
		_pointer_inside = false


## Loads the shared textures and fonts once. The three button images were deleted on 2026-11-12 and
## await SpriteCook regeneration (docs/ART_REGENERATION.md); until they return, [OptionalArt]
## yields null, the nine-patch draws nothing and the button shows its text only.
static func _load_static_resources() -> void:
	if _tex_normal == null:
		_tex_normal = OptionalArt.texture("res://assets/images/cyber_button_normal.png")
	if _tex_hover == null:
		_tex_hover = OptionalArt.texture("res://assets/images/cyber_button_hover.png")
	if _tex_pressed == null:
		_tex_pressed = OptionalArt.texture("res://assets/images/cyber_button_pressed.png")
	if _orbitron == null:
		_orbitron = load("res://assets/fonts/Orbitron-VariableFont.ttf") as Font
	if _rajdhani == null:
		_rajdhani = load("res://assets/fonts/Rajdhani-Bold.ttf") as Font


## Creates the nine-patch background.
func _setup_nine_patch() -> void:
	_nine_patch = NinePatchRect.new()
	_nine_patch.name = "NinePatchBackground"
	_nine_patch.texture = _tex_normal
	_nine_patch.patch_margin_left = 70
	_nine_patch.patch_margin_right = 70
	_nine_patch.patch_margin_top = 16
	_nine_patch.patch_margin_bottom = 16
	_nine_patch.axis_stretch_horizontal = NinePatchRect.AXIS_STRETCH_MODE_STRETCH
	_nine_patch.axis_stretch_vertical = NinePatchRect.AXIS_STRETCH_MODE_STRETCH
	_nine_patch.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_nine_patch)
	_nine_patch.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)


## Creates one label of the overlay.
func _make_label(label_name: String, text: String, pos: Vector2, font: Font, font_size: int, color: Color, outline: int) -> Label:
	var label := Label.new()
	label.name = label_name
	label.text = text
	label.position = pos
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	if font != null:
		label.add_theme_font_override("font", font)
	label.add_theme_font_size_override("font_size", font_size)
	label.add_theme_color_override("font_color", color)
	label.add_theme_color_override("font_outline_color", Color.BLACK)
	label.add_theme_constant_override("outline_size", outline)
	_label_layer.add_child(label)
	return label


## Creates the index number, the main title and the subtitle.
func _setup_labels() -> void:
	_label_layer = Control.new()
	_label_layer.name = "LabelOverlay"
	_label_layer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	# Placed by hand in _update_child_layout: automatic mirroring put right-to-left text off the button.
	_label_layer.layout_direction = Control.LAYOUT_DIRECTION_LTR
	add_child(_label_layer)
	_label_layer.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_index_label = _make_label("IndexLabel", index_text, Vector2(28, 22), _orbitron, 15, Color(0, 0.52, 0.65), 4)
	_main_label = _make_label("MainLabel", _translate(main_text), Vector2(72, 12), _rajdhani, 22, Color(0.62, 0.70, 0.78), 5)
	_sub_label = _make_label("SubLabel", _translate(sub_text), Vector2(72, 38), _rajdhani, 13, Color(0, 0.48, 0.60, 0.90), 3)


## Sets the pivot and places the labels, mirrored for right-to-left languages.
func _update_child_layout() -> void:
	var s := size
	if s.x <= 0 or s.y <= 0:
		s = custom_minimum_size
	pivot_offset = s / 2.0
	var max_width := maxf(s.x - 110.0, 100.0)
	if _main_label == null or _sub_label == null or _index_label == null:
		return
	var mirrored := is_layout_rtl()
	var alignment := HORIZONTAL_ALIGNMENT_RIGHT if mirrored else HORIZONTAL_ALIGNMENT_LEFT
	var text_x := s.x - 72.0 - max_width if mirrored else 72.0
	for label: Label in [_main_label, _sub_label]:
		label.horizontal_alignment = alignment
		label.size = Vector2(max_width, 28 if label == _main_label else 20)
		label.position.x = text_x
	_index_label.position.x = s.x - 28.0 - _index_label.get_minimum_size().x if mirrored else 28.0


## Swaps the background texture, scales up and recolours the labels for hover.
func _animate_hover(hovering: bool) -> void:
	if _nine_patch != null:
		_nine_patch.texture = (_tex_hover if _tex_hover != null else _tex_normal) if hovering else _tex_normal
	if _scale_tween != null:
		_scale_tween.kill()
	_scale_tween = create_tween()
	_scale_tween.set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	_scale_tween.tween_property(self, "scale", Vector2(1.025, 1.025) if hovering else Vector2.ONE, 0.18)
	if _color_tween != null:
		_color_tween.kill()
	_color_tween = create_tween().set_parallel(true)
	_color_tween.set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	var main_color := Color(0.85, 0.90, 0.95) if hovering else Color(0.62, 0.70, 0.78)
	var index_color := Color(0.75, 0, 0.38) if hovering else Color(0, 0.52, 0.65)
	if _main_label != null:
		_color_tween.tween_property(_main_label, "theme_override_colors/font_color", main_color, 0.18)
	if _index_label != null:
		_color_tween.tween_property(_index_label, "theme_override_colors/font_color", index_color, 0.18)


## Swaps to the pressed texture and shrinks slightly while pressed.
func _animate_press(pressed_now: bool) -> void:
	if _nine_patch != null:
		if pressed_now:
			_nine_patch.texture = _first_texture([_tex_pressed, _tex_hover, _tex_normal])
		else:
			_nine_patch.texture = _first_texture([_tex_hover, _tex_normal]) if _is_hovered else _tex_normal
	if _scale_tween != null:
		_scale_tween.kill()
	_scale_tween = create_tween()
	_scale_tween.set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	var target := Vector2(0.97, 0.97) if pressed_now else (Vector2(1.025, 1.025) if _is_hovered else Vector2.ONE)
	_scale_tween.tween_property(self, "scale", target, 0.1)


## The first non-null texture of a list.
static func _first_texture(options: Array) -> Texture2D:
	for t: Texture2D in options:
		if t != null:
			return t
	return null


## Accepts Enter, Space, A or ui_accept while focused.
func _unhandled_input(event: InputEvent) -> void:
	if is_disabled or not has_focus():
		return
	var accept := event.is_action_pressed("ui_accept")
	if event is InputEventJoypadButton:
		accept = accept or ((event as InputEventJoypadButton).pressed and (event as InputEventJoypadButton).button_index == JOY_BUTTON_A)
	elif event is InputEventKey:
		var key := event as InputEventKey
		accept = accept or (key.pressed and not key.echo and (key.keycode == KEY_ENTER or key.keycode == KEY_SPACE))
	if accept:
		_sound("play_click_sound")
		pressed.emit()
		get_viewport().set_input_as_handled()


## Handles the left mouse button: press grabs focus, release inside activates.
func _gui_input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		prompts.call("observe_input", event)
	if not (event is InputEventMouseButton) or (event as InputEventMouseButton).button_index != MOUSE_BUTTON_LEFT:
		return
	var mouse := event as InputEventMouseButton
	# Disabled controls still own their click region, so gameplay beneath them cannot fire.
	accept_event()
	if is_disabled:
		_is_pressed = false
		return
	if mouse.pressed:
		grab_focus()
		_is_pressed = true
		_animate_press(true)
		return
	var activate := _is_pressed and Rect2(Vector2.ZERO, size).has_point(mouse.position)
	_is_pressed = false
	_animate_press(false)
	if not activate:
		return
	_sound("play_click_sound")
	pressed.emit()


## Re-translates both texts (also runs on a language change).
func update_localization() -> void:
	if _main_label != null and not main_text.is_empty():
		_main_label.text = _translate(main_text)
	if _sub_label != null and not sub_text.is_empty():
		_sub_label.text = _translate(sub_text)


## Translates a label: direct key, then the inside of a "// text" subtitle, then the common
## upper-case menu words (PLAY, SETTINGS, QUIT, CONTINUE, HOW TO PLAY). Otherwise the text as given.
func _translate(input: String) -> String:
	if input.is_empty():
		return ""
	var translated := TranslationServer.translate(input)
	if translated != input:
		return translated
	var trimmed := input.strip_edges()
	if trimmed.begins_with("//"):
		var inner := trimmed.substr(2).strip_edges()
		var has_trailing := inner.ends_with("//")
		if has_trailing:
			inner = inner.substr(0, inner.length() - 2).strip_edges()
		var tr_inner := TranslationServer.translate(inner)
		if tr_inner != inner:
			return "// %s //" % tr_inner if has_trailing else "// %s" % tr_inner
	for pair in [["PLAY", "Play"], ["SETTINGS", "Settings"], ["QUIT", "Quit"], ["CONTINUE", "Continue"], ["HOW TO PLAY", "How to Play"]]:
		if trimmed.to_upper() == pair[0]:
			var value := TranslationServer.translate(pair[1])
			if value != pair[1]:
				return value
			break
	return input
