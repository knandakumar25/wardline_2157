class_name CyberDropdown
extends Control
## Custom-drawn dropdown selector replacing OptionButton: chamfered corners, neon borders and a
## floating popup list on its own CanvasLayer so it always draws on top. Port of CyberDropdown.cs.

## Emitted when the player picks an item.
signal item_selected(index: int, value: String)

var _items: Array[String] = []
var _selected_index := -1
var _is_hovered := false
var _is_open := false

const _BG_NORMAL := Color(0.04, 0.08, 0.16, 0.92)
const _BG_HOVER := Color(0.08, 0.18, 0.32, 0.98)
const _BORDER_CYAN := Color(0.00, 0.94, 1.00, 0.90)
const _BORDER_MAGENTA := Color(1.00, 0.00, 0.50, 0.95)
const _TEXT_COLOR := Color(0.95, 0.98, 1.00, 1.00)

var _font: Font
var _popup_layer: CanvasLayer
var _popup_panel: PanelContainer
var _popup_vbox: VBoxContainer

## The selected index; setting it outside the list is ignored.
var selected_index: int:
	get: return _selected_index
	set(value):
		if value >= 0 and value < _items.size():
			_selected_index = value
			queue_redraw()


## The selected item's text, or "" when nothing is selected.
func selected_value() -> String:
	return _items[_selected_index] if _selected_index >= 0 and _selected_index < _items.size() else ""


## Creates a keyboard-accessible selector whose font covers every offered language.
func _ready() -> void:
	custom_minimum_size = Vector2(320, 52)
	mouse_filter = Control.MOUSE_FILTER_STOP
	focus_mode = Control.FOCUS_ALL
	_font = load("res://assets/fonts/LocaleSelectorFont.tres") as Font
	if _font == null:
		_font = ThemeDB.fallback_font
	add_theme_font_override("font", _font)
	focus_entered.connect(func() -> void:
		_is_hovered = true
		queue_redraw())
	focus_exited.connect(func() -> void:
		_is_hovered = false
		queue_redraw())
	mouse_entered.connect(func() -> void:
		_is_hovered = true
		queue_redraw())
	mouse_exited.connect(func() -> void:
		_is_hovered = has_focus()
		queue_redraw())
	_create_popup_layer()


## Redraws the painted selection text on a language change; closes the popup when hidden.
func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()
	if what == NOTIFICATION_VISIBILITY_CHANGED and _is_open and not is_visible_in_tree():
		close_popup()


## Clears all items and the selection.
func clear() -> void:
	_items.clear()
	_selected_index = -1
	queue_redraw()


## Adds a selectable item; the first one added becomes selected.
func add_item(item: String) -> void:
	_items.append(item)
	if _selected_index == -1:
		_selected_index = 0
	queue_redraw()


## Selects the item whose text matches.
func select_item_by_text(text: String) -> void:
	var idx := _items.find(text)
	if idx >= 0:
		_selected_index = idx
		queue_redraw()


## True for the accept inputs: ui_accept, pad A, Enter or Space.
static func _is_accept(event: InputEvent) -> bool:
	if event.is_action_pressed("ui_accept"):
		return true
	if event is InputEventJoypadButton:
		return (event as InputEventJoypadButton).pressed and (event as InputEventJoypadButton).button_index == JOY_BUTTON_A
	if event is InputEventKey:
		var k := event as InputEventKey
		return k.pressed and not k.echo and (k.keycode == KEY_ENTER or k.keycode == KEY_SPACE)
	return false


## Click or accept opens and closes the popup.
func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and (event as InputEventMouseButton).pressed and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		grab_focus()
		_toggle_popup()
		accept_event()
		return
	if _is_accept(event):
		_toggle_popup()
		accept_event()


## Closes the popup on an outside click or ui_cancel, and reports input to the prompt service.
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		prompts.call("observe_input", event)
	if _is_open and event is InputEventMouseButton and (event as InputEventMouseButton).pressed \
			and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		var at := (event as InputEventMouseButton).position
		if not _popup_panel.get_global_rect().has_point(at) and not get_global_rect().has_point(at):
			close_popup()
			get_viewport().set_input_as_handled()
			return
	if _is_open and event.is_action_pressed("ui_cancel"):
		close_popup()
		get_viewport().set_input_as_handled()


## Creates the popup on a separate CanvasLayer so it renders above other UI.
func _create_popup_layer() -> void:
	_popup_layer = CanvasLayer.new()
	_popup_layer.layer = 150
	add_child(_popup_layer)
	_popup_panel = PanelContainer.new()
	_popup_panel.visible = false
	_popup_panel.z_index = 200
	var box := StyleBoxFlat.new()
	box.bg_color = Color(0.03, 0.06, 0.12, 0.98)
	box.set_border_width_all(2)
	box.border_color = _BORDER_CYAN
	box.set_corner_radius_all(4)
	box.shadow_color = Color(0, 0.94, 1, 0.35)
	box.shadow_size = 10
	box.set_content_margin_all(8)
	_popup_panel.add_theme_stylebox_override("panel", box)
	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size = Vector2(340, 260)
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_popup_panel.add_child(scroll)
	_popup_vbox = VBoxContainer.new()
	_popup_vbox.add_theme_constant_override("separation", 4)
	scroll.add_child(_popup_vbox)
	_popup_layer.add_child(_popup_panel)


## Opens the popup when closed, closes it when open.
func _toggle_popup() -> void:
	if _is_open:
		close_popup()
	else:
		_open_popup()


## Fills the popup with a button per item, positions it below (or above if it would leave the screen) and focuses the current item.
func _open_popup() -> void:
	if _items.is_empty():
		return
	for child in _popup_vbox.get_children():
		_popup_vbox.remove_child(child)
		child.queue_free()
	for i in _items.size():
		var index := i
		var item_text := _items[i]
		var btn := Button.new()
		btn.text = item_text
		btn.custom_minimum_size = Vector2(320, 42)
		btn.alignment = HORIZONTAL_ALIGNMENT_LEFT
		btn.add_theme_font_override("font", _font)
		btn.add_theme_font_size_override("font_size", 20)
		var normal := StyleBoxFlat.new()
		normal.bg_color = Color(0, 0.4, 0.6, 0.4) if index == _selected_index else Color(0.06, 0.12, 0.22, 0.8)
		normal.border_width_left = 4 if index == _selected_index else 0
		normal.border_color = _BORDER_MAGENTA
		normal.content_margin_left = 14
		normal.content_margin_right = 14
		var hover := StyleBoxFlat.new()
		hover.bg_color = Color(0, 0.6, 0.9, 0.5)
		hover.border_width_left = 4
		hover.border_color = _BORDER_CYAN
		hover.content_margin_left = 18
		hover.content_margin_right = 14
		btn.add_theme_stylebox_override("normal", normal)
		btn.add_theme_stylebox_override("hover", hover)
		btn.add_theme_stylebox_override("focus", hover)
		btn.add_theme_color_override("font_color", _TEXT_COLOR)
		btn.add_theme_color_override("font_hover_color", Color(0, 1, 1, 1))
		btn.pressed.connect(func() -> void:
			_selected_index = index
			queue_redraw()
			item_selected.emit(index, item_text)
			close_popup())
		_popup_vbox.add_child(btn)
	# Below the body, flipped above when it would leave the screen.
	var gp := global_position
	var popup_height := _popup_panel.size.y if _popup_panel.size.y > 0 else 276.0
	var pos_y := gp.y + size.y + 6.0
	if pos_y + popup_height > get_viewport_rect().size.y and gp.y - popup_height - 6.0 >= 0.0:
		pos_y = gp.y - popup_height - 6.0
	_popup_panel.position = Vector2(gp.x, pos_y)
	_popup_panel.visible = true
	_is_open = true
	queue_redraw()
	if _popup_vbox.get_child_count() > 0:
		var focus_idx := clampi(_selected_index, 0, _popup_vbox.get_child_count() - 1)
		(_popup_vbox.get_child(focus_idx) as Button).grab_focus.call_deferred()


## Closes the popup and returns focus to the dropdown.
func close_popup() -> void:
	if _popup_panel != null:
		_popup_panel.visible = false
	_is_open = false
	queue_redraw()
	if is_inside_tree() and is_visible_in_tree():
		grab_focus.call_deferred()


## Draws the chamfered body, border, reticles, the selection text and the arrow.
func _draw() -> void:
	var cut := 12.0
	var points := PackedVector2Array([Vector2(cut, 0), Vector2(size.x - cut, 0), Vector2(size.x, cut),
		Vector2(size.x, size.y - cut), Vector2(size.x - cut, size.y), Vector2(cut, size.y),
		Vector2(0, size.y - cut), Vector2(0, cut)])
	var fill := _BG_HOVER if (_is_hovered or has_focus()) else _BG_NORMAL
	var stroke := _BORDER_MAGENTA if (_is_hovered or _is_open or has_focus()) else _BORDER_CYAN
	draw_colored_polygon(points, fill)
	var outline := points.duplicate()
	outline.append(points[0])
	draw_polyline(outline, stroke, 2.5 if (_is_hovered or _is_open) else 1.8, true)
	var r_len := 6.0
	draw_line(Vector2(cut, 0), Vector2(cut + r_len, 0), stroke, 2.0)
	draw_line(Vector2(size.x - cut - r_len, 0), Vector2(size.x - cut, 0), stroke, 2.0)
	var text := selected_value()
	if text.is_empty():
		text = "Select Language"
	text = tr(text)
	# Shape translated/RTL text inside the space left by the arrow; long text trims with an ellipsis.
	var line := TextLine.new()
	line.direction = TextServer.DIRECTION_RTL if is_layout_rtl() else TextServer.DIRECTION_LTR
	line.alignment = HORIZONTAL_ALIGNMENT_RIGHT if is_layout_rtl() else HORIZONTAL_ALIGNMENT_LEFT
	line.width = maxf(0.0, size.x - 64.0)
	line.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	line.add_string(text, _font, 20)
	line.draw(get_canvas_item(), Vector2(16, (size.y - line.get_size().y) / 2.0), _TEXT_COLOR)
	var arrow := "▲" if _is_open else "▼"
	draw_string(_font, Vector2(size.x - 38, size.y / 2.0 + 6.0), arrow, HORIZONTAL_ALIGNMENT_CENTER, 24, 18, stroke)
