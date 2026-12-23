class_name TouchActionButton
extends Control
## One round on-screen button that holds an InputMap action down while a finger is on it. It tracks
## its own touch index, so several fingers work at once (stick plus jump); Godot's Button only
## follows one pointer. Presses go through Input.parse_input_event as InputEventAction, so code that
## reads events and code that polls both see them. A left mouse press works the same way (index -2)
## but only tests reach it; copies of touches are ignored. The action is always released when the
## button is hidden, disabled by pause or freed. Port of TouchActionButton.cs.

const _NO_POINTER := -1
const _MOUSE_POINTER := -2
## Accent colours, matching the cyan mission HUD.
const _RING := Color("00f0ff")
const _FILL := Color(0.02, 0.05, 0.09, 0.55)
const _HELD_FILL := Color(0.0, 0.94, 1.0, 0.45)

## The InputMap action this button presses.
var action: String = ""
## Source text of the label; translated when drawn.
var label: String = ""

var _pointer: int = _NO_POINTER
static var _font: Font


## True while a finger (or the mouse) holds the button.
func is_held() -> bool:
	return _pointer != _NO_POINTER


## Creates a button for [param button_action] labelled with [param button_label] (a translation key).
static func create(button_action: String, button_label: String) -> TouchActionButton:
	var button := TouchActionButton.new()
	button.action = button_action
	button.label = button_label
	button.name = "Touch_" + button_action
	button.mouse_filter = Control.MOUSE_FILTER_STOP
	# A button press is a physical place on the screen, so right-to-left languages do not mirror it.
	button.layout_direction = Control.LAYOUT_DIRECTION_LTR
	return button


## Redraws on translation changes and releases the action when hidden or removed.
func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()
	elif what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree():
		release()
	elif what == NOTIFICATION_EXIT_TREE:
		release()


## Starts or ends a hold for touches by index and for the left mouse button.
func _gui_input(input: InputEvent) -> void:
	if input is InputEventScreenTouch:
		var touch := input as InputEventScreenTouch
		if touch.pressed and _pointer == _NO_POINTER:
			_press(touch.index)
			accept_event()
		elif not touch.pressed and touch.index == _pointer:
			release()
			accept_event()
	elif input is InputEventMouseButton and (input as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		var mouse := input as InputEventMouseButton
		# Copies of touches are swallowed so they never reach gameplay as a click.
		if mouse.device != InputEvent.DEVICE_ID_EMULATION:
			if mouse.pressed and _pointer == _NO_POINTER:
				_press(_MOUSE_POINTER)
			elif not mouse.pressed and _pointer == _MOUSE_POINTER:
				release()
		accept_event()


## Presses the action once and remembers which pointer owns the hold.
func _press(pointer: int) -> void:
	_pointer = pointer
	_send(true)
	queue_redraw()


## Releases the action if this button is holding it; safe to call repeatedly.
func release() -> void:
	if _pointer == _NO_POINTER:
		return
	_pointer = _NO_POINTER
	_send(false)
	if is_inside_tree():
		queue_redraw()


## Sends the action press or release through the normal input pipeline.
func _send(pressed: bool) -> void:
	if action.is_empty() or not InputMap.has_action(action):
		return
	var event := InputEventAction.new()
	event.action = action
	event.pressed = pressed
	event.strength = 1.0 if pressed else 0.0
	Input.parse_input_event(event)


## Draws a filled circle with a cyan ring and the translated label, brighter while held.
func _draw() -> void:
	var radius := minf(size.x, size.y) * 0.5 - 2.0
	var centre := size * 0.5
	draw_circle(centre, radius, _HELD_FILL if is_held() else _FILL)
	draw_arc(centre, radius, 0.0, TAU, 48, _RING, 4.0 if is_held() else 2.5, true)
	if _font == null:
		_font = load("res://assets/fonts/Orbitron-VariableFont.ttf") as Font
		if _font == null:
			_font = ThemeDB.fallback_font
	var translated := tr(label)
	# Non-Latin labels fall back to the theme font, which carries the locale's glyphs.
	var font: Font = _font if _is_ascii(translated) else get_theme_font("font")
	var text := translated.to_upper()
	var font_size := clampi(roundi(radius * 0.38), 10, 22)
	var extent := font.get_string_size(text, HORIZONTAL_ALIGNMENT_CENTER, -1, font_size)
	# Shrink long translations to fit inside the circle.
	if extent.x > radius * 1.7 and extent.x > 0.0:
		font_size = maxi(8, floori(font_size * radius * 1.7 / extent.x))
		extent = font.get_string_size(text, HORIZONTAL_ALIGNMENT_CENTER, -1, font_size)
	var origin := Vector2(centre.x - extent.x * 0.5, centre.y + font.get_ascent(font_size) * 0.5 - font.get_descent(font_size) * 0.5)
	draw_string(font, origin, text, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, Color.WHITE if is_held() else _RING)


## True when every character is basic Latin, which the HUD font can draw.
static func _is_ascii(text: String) -> bool:
	for i in text.length():
		if text.unicode_at(i) > 127:
			return false
	return true


## The hit area is the full circle (to the button's edge). It is round, not square, because
## neighbouring buttons on the arc sit diagonally and their square corners would overlap.
func _has_point(point: Vector2) -> bool:
	return point.distance_to(size * 0.5) <= minf(size.x, size.y) * 0.5
