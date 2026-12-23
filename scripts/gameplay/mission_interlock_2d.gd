class_name MissionInterlock2D
extends Node2D
## A full-height sector interlock that opens only after accepted mission progress, so players cannot
## jump past incomplete objectives (and never need defenders behind a locked ability gate).

## World-space vertical extent; collision is independent from environment artwork.
var height: float = 0.0
## Mission ledger predicate queried while the sector stays sealed (a Callable returning bool).
var accepted: Callable = func() -> bool: return false
var _shape: CollisionShape2D
var _open := false


## Builds the narrow forcefield and a ground-level status label.
func _ready() -> void:
	var body := StaticBody2D.new()
	body.collision_layer = 1
	body.collision_mask = 0
	_shape = CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = Vector2(24, height)
	_shape.shape = rect
	_shape.position = Vector2(0, -height / 2.0)
	body.add_child(_shape)
	add_child(body)
	var label := Label.new()
	label.position = Vector2(-180, -130)
	label.text = "SECTOR INTERLOCK // COMPLETE OBJECTIVE"
	label.add_theme_color_override("font_color", Color("ffcc88"))
	add_child(label)


## Opens once the ledger accepts the stage; retries before an accepted boss defeat stay sealed.
func _physics_process(_delta: float) -> void:
	if _open or not accepted.call():
		return
	_open = true
	_shape.set_deferred("disabled", true)
	visible = false


## Draws the barrier and its ground-level emitter hardware.
func _draw() -> void:
	draw_rect(Rect2(-12, -height, 24, height), Color("ffbb4438"))
	draw_line(Vector2(0, -height), Vector2.ZERO, Color("ffbb44"), 3.0)
	draw_rect(Rect2(-30, -20, 60, 20), Color("687786"))
