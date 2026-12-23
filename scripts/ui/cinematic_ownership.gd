class_name CinematicOwnership
extends RefCounted
## Captures cursor and menu-help state for one cinematic and restores it on every exit path.

var _owner: Node
var _mouse: Input.MouseMode
var _prompt_visible: bool = true
var _restored: bool = false


## Captures before the presentation changes global UI. Gameplay's own controls stay independently owned.
func _init(owner: Node) -> void:
	_owner = owner
	_mouse = Input.mouse_mode
	var global := owner.get_node_or_null("/root/Global")
	var prompt: Variant = global.get("_prompt_label") if global != null else null
	if prompt is CanvasItem:
		_prompt_visible = (prompt as CanvasItem).is_visible_in_tree()
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	if global != null:
		global.call("set_control_prompt_visible", false)


## Restores exactly the state this presentation captured; repeated teardown cannot overwrite a later owner.
func restore() -> void:
	if _restored:
		return
	_restored = true
	Input.mouse_mode = _mouse
	if is_instance_valid(_owner) and _owner.is_inside_tree():
		var global := _owner.get_node_or_null("/root/Global")
		if global != null:
			global.call("set_control_prompt_visible", _prompt_visible)


## Shared responsive subtitle bounds leave room for shot composition, letterboxing and small windows.
static func layout_subtitles(panel: PanelContainer) -> void:
	if panel == null:
		return
	panel.custom_minimum_size = Vector2.ZERO
	panel.anchor_left = 0.08
	panel.anchor_right = 0.92
	panel.anchor_top = 0.77
	panel.anchor_bottom = 0.96
	panel.offset_left = 0
	panel.offset_right = 0
	panel.offset_top = 0
	panel.offset_bottom = 0


## A subtitle size that keeps at least fourteen physical pixels after canvas stretching in a small window.
static func subtitle_font(owner: Control) -> int:
	var canvas_width := owner.get_viewport_rect().size.x
	var window_width := maxf(1.0, owner.get_window().size.x)
	return clampi(roundi(maxf(22.0, 14.0 * canvas_width / window_width)), 22, 56)
