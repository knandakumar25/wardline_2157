class_name TouchLayout
extends RefCounted
## The on-screen controls for one play mode: the four joystick actions ("" when that direction is
## not used) and the buttons. Every action is an existing InputMap action, so touch controls feed
## the same action layer as keyboard and controllers. Port of TouchLayout.cs.

## Where a touch button sits: the main arc at the bottom right, or the small row above the arc.
enum Zone { ARC, TOP_ROW }


## One on-screen button: the InputMap action it presses, its translation key and its zone.
class ButtonSpec:
	var action: String
	var label: String
	var zone: Zone

	## Creates a button spec.
	func _init(p_action: String, p_label: String, p_zone: Zone = Zone.ARC) -> void:
		action = p_action
		label = p_label
		zone = p_zone


## Short name used in node names and tests.
var name: String
## Joystick actions for left, right, up and down; "" means that direction does nothing.
var left: String
var right: String
var up: String
var down: String
## The buttons in placement order (the arc fills from the bottom-right corner outward).
var buttons: Array = []


## Creates a layout.
func _init(p_name: String, p_left: String, p_right: String, p_up: String, p_down: String, p_buttons: Array) -> void:
	name = p_name
	left = p_left
	right = p_right
	up = p_up
	down = p_down
	buttons = p_buttons


## Platformer missions 1-12. The stick only moves sideways: "jump" is also bound to stick-up for
## controllers, but a thumb drifting upward on a touch stick must not jump.
static func platformer() -> TouchLayout:
	return TouchLayout.new("platformer", "left", "right", "", "", [
		ButtonSpec.new("jump", "Jump"), ButtonSpec.new("attack", "Attack"),
		ButtonSpec.new("karate", "Ability"), ButtonSpec.new("dash", "Dash"),
		ButtonSpec.new("escape", "Pause", Zone.TOP_ROW), ButtonSpec.new("squad_next", "Squad", Zone.TOP_ROW)])


## The top-down mission: eight-way movement; aim follows movement while touch is in use.
static func isometric() -> TouchLayout:
	return TouchLayout.new("isometric", "iso_move_left", "iso_move_right", "iso_move_up", "iso_move_down", [
		ButtonSpec.new("iso_primary_attack", "Attack"), ButtonSpec.new("iso_special_ability", "Ability"),
		ButtonSpec.new("iso_dash", "Dash"), ButtonSpec.new("iso_interact", "Use"),
		ButtonSpec.new("iso_pause", "Pause", Zone.TOP_ROW)])


## The open world. Guard and Run are held, like their keys.
static func world() -> TouchLayout:
	return TouchLayout.new("world", "world_left", "world_right", "world_up", "world_down", [
		ButtonSpec.new("world_attack", "Attack"), ButtonSpec.new("world_dodge", "Dodge"),
		ButtonSpec.new("world_defend", "Guard"), ButtonSpec.new("world_interact", "Interact"),
		ButtonSpec.new("world_run", "Run"), ButtonSpec.new("world_bike", "Bike"),
		ButtonSpec.new("world_map", "Map", Zone.TOP_ROW), ButtonSpec.new("world_swap", "Squad", Zone.TOP_ROW)])


## The layout named "isometric" or "world"; anything else is the platformer layout.
static func by_name(layout_name: String) -> TouchLayout:
	match layout_name:
		"isometric": return isometric()
		"world": return world()
	return platformer()


## Every action this layout can press (joystick directions first, then buttons).
func actions() -> Array[String]:
	var result: Array[String] = []
	for a in [left, right, up, down]:
		if not a.is_empty():
			result.append(a)
	for b: ButtonSpec in buttons:
		result.append(b.action)
	return result


## Splits a joystick vector (length 0-1, +Y down) into action strengths. Each used direction gets
## the positive part of its axis; unused directions are left out, so an unused axis never presses
## anything. A vector shorter than [param dead_zone] releases all. Returns action -> strength.
func stick_strengths(stick: Vector2, dead_zone: float = 0.15) -> Dictionary:
	var result := {}
	var idle := stick.length() < dead_zone
	for pair in [[left, -stick.x], [right, stick.x], [up, -stick.y], [down, stick.y]]:
		if not pair[0].is_empty():
			result[pair[0]] = 0.0 if idle else clampf(pair[1], 0.0, 1.0)
	return result
