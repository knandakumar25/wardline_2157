class_name TouchControls
extends CanvasLayer
## On-screen touch controls for one play mode: a GoHUD virtual joystick at the bottom left and round
## action buttons at the bottom right (see [TouchLayout]). Port of TouchControls.cs.
##
## Input path: everything is sent as InputMap actions through Input.parse_input_event, the same layer
## keyboards and controllers use, so no gameplay code changes. Visibility (owner decision 2026-11-17,
## rule in [TouchVisibility]): shown from the start on iOS/Android, otherwise only after a touch;
## hidden by a deliberate key, controller or real mouse press; also hidden while the game is paused
## and while the host suppresses it (for example while the world map is open). Hiding releases every
## held action. Layout follows the viewport size and the device's safe area.

## Emitted with the new state whenever the controls appear or disappear (hosts swap their text hints).
signal shown_changed(shown: bool)

## The joystick widget from the GoHUD add-on (MIT), drawn in code.
const _JOYSTICK_SCRIPT := "res://addons/gohud/widgets/go_joystick.gd"

static var _current: TouchControls

## The layout this instance shows.
var layout: TouchLayout = TouchLayout.platformer()

var _root: Control
var _joystick: Control
var _buttons: Dictionary = {}
var _stick: Dictionary = {}
var _wanted: bool = false
var _suppressed: bool = false


## True while touch controls are on screen in the running scene. Gameplay that would otherwise follow
## the mouse (top-down aim) checks this, because touches move the emulated mouse.
static func is_active() -> bool:
	return _current != null and is_instance_valid(_current) and _current.is_shown()


## True when the controls are currently drawn.
func is_shown() -> bool:
	return _root != null and _root.visible


## The joystick node (a GoHUD GoJoystick), exposed for tests.
func joystick() -> Control:
	return _joystick


## Creates touch controls for a layout; add the result to the scene (it is its own CanvasLayer).
static func create(for_layout: TouchLayout) -> TouchControls:
	var controls := TouchControls.new()
	controls.layout = for_layout
	controls.name = "TouchControls"
	controls.layer = 20
	controls.process_mode = Node.PROCESS_MODE_ALWAYS
	return controls


## Picks "platformer", "isometric" or "world" before the node enters the tree (kept from the C#
## version, where GDScript callers needed it). Unknown names keep the platformer layout.
func use_layout(layout_name: String) -> void:
	layout = TouchLayout.by_name(layout_name)
	name = "TouchControls"
	layer = 20
	process_mode = Node.PROCESS_MODE_ALWAYS


## Builds the joystick and buttons, sets the starting visibility and follows window resizes.
func _ready() -> void:
	_current = self
	_root = Control.new()
	_root.name = "Root"
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(_root)
	_build_joystick()
	for spec: TouchLayout.ButtonSpec in layout.buttons:
		var button := TouchActionButton.create(spec.action, spec.label)
		_buttons[spec.action] = button
		_root.add_child(button)
	_wanted = TouchVisibility.initial(TouchVisibility.is_mobile_build())
	get_viewport().size_changed.connect(_apply_layout)
	_apply_layout()
	_update_shown()


## Stops following the window, releases held actions and clears the shared reference.
func _exit_tree() -> void:
	var viewport := get_viewport()
	if viewport != null and viewport.size_changed.is_connected(_apply_layout):
		viewport.size_changed.disconnect(_apply_layout)
	_release_all()
	if _current == self:
		_current = null


## Shows on touch and hides on deliberate key, pad or mouse use; never consumes the event.
func _input(input: InputEvent) -> void:
	var next := TouchVisibility.next(_wanted, TouchVisibility.classify(input))
	if next == _wanted:
		return
	_wanted = next
	_update_shown()


## Releases everything when the app or window loses focus: the matching finger releases may never arrive.
func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT or what == NOTIFICATION_WM_WINDOW_FOCUS_OUT:
		_release_all()


## Hides the controls while the game is paused, so they never cover the pause menu.
func _process(_delta: float) -> void:
	var paused := is_inside_tree() and get_tree().paused
	if is_shown() == (_wanted and not _suppressed and not paused):
		return
	_update_shown()


## Lets the host hide the controls for a while (for example the world map); hiding releases actions.
func set_suppressed(suppressed: bool) -> void:
	_suppressed = suppressed
	_update_shown()


## Shows or hides one button (for example Squad before a second operative joins) and re-lays out.
func set_button_visible(action: String, shown: bool) -> void:
	if not _buttons.has(action) or _buttons[action].visible == shown:
		return
	_buttons[action].visible = shown
	_apply_layout()


## The button for an action, or null; used by tests.
func button_for(action: String) -> TouchActionButton:
	return _buttons.get(action)


## Forces the visibility wish, as a touch or a key would; used by tests and the smoke harness.
func set_wanted(wanted: bool) -> void:
	_wanted = wanted
	_update_shown()


## Applies the combined visibility and releases everything when hidden.
func _update_shown() -> void:
	if _root == null:
		return
	var paused := is_inside_tree() and get_tree().paused
	var show_now := _wanted and not _suppressed and not paused
	if not show_now:
		_release_all()
	if _root.visible == show_now:
		return
	_root.visible = show_now
	shown_changed.emit(show_now)


## Creates the GoHUD joystick: it appears where the thumb lands inside its zone (FOLLOW mode).
func _build_joystick() -> void:
	var script := load(_JOYSTICK_SCRIPT) as GDScript
	if script == null:
		push_warning("TouchControls: GoHUD joystick script is missing.")
		return
	_joystick = script.new() as Control
	_joystick.name = "Joystick"
	_joystick.set("mode", 1) # GoJoystick.Mode.FOLLOW
	_joystick.set("ink", Color("00f0ff"))
	_joystick.set("dead_zone", 0.12)
	_joystick.connect("moved", _on_stick)
	_root.add_child(_joystick)


## Turns the joystick vector into action strengths, sending only the directions that changed.
func _on_stick(vector: Vector2) -> void:
	# A thumb that stayed on the stick when the controls hid can still send drags; ignore all but the
	# release, so nothing is pressed while the map is open or the game is paused.
	if not is_shown() and vector != Vector2.ZERO:
		return
	var strengths := layout.stick_strengths(vector)
	for action: String in strengths:
		var strength: float = strengths[action]
		if is_equal_approx(float(_stick.get(action, 0.0)), strength):
			continue
		_stick[action] = strength
		if InputMap.has_action(action):
			var event := InputEventAction.new()
			event.action = action
			event.pressed = strength > 0.0
			event.strength = strength
			Input.parse_input_event(event)


## Releases every joystick direction and button, so nothing stays held after hiding.
func _release_all() -> void:
	# GoJoystick keeps the finger index it is following; end that hold so a new finger works after the
	# controls return (otherwise it ignores touches until the old finger lifts).
	if _joystick != null and is_instance_valid(_joystick) and _joystick.call("is_active"):
		_joystick.call("_end")
	if _stick.size() > 0:
		_on_stick(Vector2.ZERO)
	for button: TouchActionButton in _buttons.values():
		if is_instance_valid(button):
			button.release()


## Places the joystick zone and the buttons for the current viewport size inside the safe area. Main
## buttons: the first sits in the bottom-right corner and the rest on a quarter circle around it.
## Secondary buttons (Pause, Map, Squad): a smaller row above the arc, from the right edge.
func _apply_layout() -> void:
	if _root == null:
		return
	var view := get_viewport().get_visible_rect().size
	var safe := _safe_area(view)
	var unit := clampf(view.y * 0.105, 64.0, 132.0) # main button diameter
	var small := unit * 0.72                         # secondary button diameter
	# On small high-density phones the height-based size can be ~7 mm; keep at least 10 mm for main
	# buttons and 8 mm for secondary ones (thumb targets), capped so the layout still fits.
	var per_mm := _pixels_per_millimetre(view)
	if per_mm > 0.0:
		unit = minf(maxf(unit, 10.0 * per_mm), view.y * 0.17)
		small = minf(maxf(small, 8.0 * per_mm), unit)
	var gap := unit * 0.18

	if _joystick != null:
		var radius := unit * 0.95
		_joystick.set("radius", radius)
		_joystick.set("knob_radius", radius * 0.42)
		# A generous zone: the stick follows the thumb anywhere in the lower-left area.
		var zone := Vector2(maxf(radius * 2.6, view.x * 0.32), maxf(radius * 2.6, view.y * 0.45))
		_joystick.position = Vector2(safe.position.x, safe.end.y - zone.y)
		_joystick.size = zone

	var arc: Array[TouchActionButton] = []
	var row: Array[TouchActionButton] = []
	for spec: TouchLayout.ButtonSpec in layout.buttons:
		var button: TouchActionButton = _buttons[spec.action]
		if not button.visible:
			continue
		if spec.zone == TouchLayout.Zone.ARC:
			arc.append(button)
		else:
			row.append(button)

	var corner := Vector2(safe.end.x - unit * 0.5 - gap, safe.end.y - unit * 0.5 - gap)
	# Ring radius: far enough from the corner button, and wide enough that neighbours on the ring
	# (spaced 90 degrees / (n-1) apart) are at least one button plus a gap apart: chord = 2 R sin(step/2).
	var ring_count := mini(maxi(arc.size() - 1, 1), 4)
	var step := PI / 2.0 if ring_count <= 1 else deg_to_rad(90.0 / (ring_count - 1))
	var ring := maxf(unit + gap * 1.6, (unit + gap) / (2.0 * sin(step / 2.0)))
	for i in arc.size():
		var centre := corner
		if i > 0:
			# Spread the rest from straight left (180 degrees) to straight up (270); a second ring takes overflow.
			var on_ring := mini(arc.size() - 1, 4)
			var index := (i - 1) % 4
			var distance := ring * (1 + (i - 1) / 4)
			var angle := deg_to_rad(180.0 + (45.0 if on_ring == 1 else 90.0 * index / (on_ring - 1)))
			centre = corner + Vector2(cos(angle), sin(angle)) * distance
		_place(arc[i], centre, unit)

	var top := corner.y - ring * (2.0 if arc.size() > 5 else 1.0) - unit * 0.5 - gap * 2.0 - small * 0.5
	# A row (right to left) rather than a column, so the secondary buttons stay below the top-right
	# HUD (objective panel, world minimap) even when the arc has two rings.
	for i in row.size():
		_place(row[i], Vector2(safe.end.x - small * 0.5 - gap - i * (small + gap), top), small)


## Viewport pixels per physical millimetre, from the screen DPI and the window-to-viewport scale.
## Returns 0 when unknown (headless runs, or a DPI the OS does not report), which keeps the
## height-based sizes.
func _pixels_per_millimetre(view: Vector2) -> float:
	if DisplayServer.get_name() == "headless":
		return 0.0
	var dpi := DisplayServer.screen_get_dpi()
	var window := DisplayServer.window_get_size()
	if dpi <= 0 or window.y <= 0:
		return 0.0
	return dpi / 25.4 * (view.y / window.y)


## Centres a button of the given diameter on a point.
static func _place(button: Control, centre: Vector2, diameter: float) -> void:
	button.size = Vector2(diameter, diameter)
	button.position = centre - button.size * 0.5
	button.queue_redraw()


## The usable part of the viewport: the OS safe area (notches, home indicator) mapped from screen
## pixels to viewport coordinates, plus a small margin. Falls back to the whole viewport.
func _safe_area(view: Vector2) -> Rect2:
	const MARGIN := 16.0
	var full := Rect2(Vector2.ZERO, view)
	if DisplayServer.get_name() == "headless":
		return full.grow(-MARGIN)
	var window := DisplayServer.window_get_size()
	var safe := DisplayServer.get_display_safe_area()
	if window.x <= 0 or window.y <= 0 or safe.size.x <= 0 or safe.size.y <= 0:
		return full.grow(-MARGIN)
	var scale := view / Vector2(window)
	var origin := DisplayServer.window_get_position()
	var local := Rect2(Vector2(safe.position - origin) * scale, Vector2(safe.size) * scale).intersection(full)
	return (local if local.size.x > view.x * 0.5 and local.size.y > view.y * 0.5 else full).grow(-MARGIN)
