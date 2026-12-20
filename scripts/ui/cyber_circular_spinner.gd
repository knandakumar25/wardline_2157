class_name CyberCircularSpinner
extends Control
## Procedural cyberpunk circular loading spinner: two counter-rotating glowing rings (cyan outer,
## magenta inner) around a centre core.

@export var radius: float = 36.0
@export var thickness: float = 5.0
@export var outer_color: Color = Color(0.0, 0.94, 1.0, 1.0)
@export var inner_color: Color = Color(1.0, 0.0, 0.5, 1.0)
@export var speed: float = 4.5

var _angle_outer: float = 0.0
var _angle_inner: float = 0.0


## Reserves room for the rings and centres the control in its container.
func _ready() -> void:
	custom_minimum_size = Vector2(radius * 2 + 20, radius * 2 + 20)
	size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	size_flags_vertical = Control.SIZE_SHRINK_CENTER


## Turns the rings (outer clockwise, inner faster counter-clockwise) and redraws.
func _process(delta: float) -> void:
	_angle_outer += delta * speed
	_angle_inner -= delta * speed * 1.35
	queue_redraw()


## Draws both tracks, the two glowing arcs and the core dot.
func _draw() -> void:
	var c := size / 2.0
	draw_arc(c, radius, 0.0, TAU, 48, Color(0.04, 0.08, 0.22, 0.85), thickness)
	var end_outer := _angle_outer + PI * 0.75
	draw_arc(c, radius, _angle_outer, end_outer, 32, outer_color, thickness)
	draw_arc(c, radius, _angle_outer, end_outer, 32, Color(outer_color, 0.35), thickness + 4.0)
	var inner_radius := radius - 10.0
	draw_arc(c, inner_radius, 0.0, TAU, 36, Color(0.04, 0.08, 0.22, 0.65), thickness - 1.5)
	var end_inner := _angle_inner + PI * 0.55
	draw_arc(c, inner_radius, _angle_inner, end_inner, 24, inner_color, thickness - 1.5)
	draw_arc(c, inner_radius, _angle_inner, end_inner, 24, Color(inner_color, 0.35), thickness + 2.5)
	draw_circle(c, 5.0, Color(outer_color, 0.3))
	draw_circle(c, 3.5, outer_color)
