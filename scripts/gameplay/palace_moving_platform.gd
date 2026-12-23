class_name PalaceMovingPlatform
extends AnimatableBody2D
## A timber platform that glides between its spawn point and spawn point + [member travel]. Built on
## AnimatableBody2D with physics sync so a standing CharacterBody2D is carried with it.

## Platform size in world pixels; position is the top-left corner at the start of the cycle.
var size: Vector2 = Vector2(180, 28)
## Offset from the start position to the far end of the route.
var travel: Vector2 = Vector2(280, 0)
## Seconds for one full out-and-back cycle.
var period: float = 5.0
## Initial phase in seconds, so several platforms can be staggered.
var phase_offset: float = 0.0
var _origin := Vector2.ZERO
var _time := 0.0


## Installs a one-way collision rectangle and remembers the route start.
func _ready() -> void:
	_origin = position
	_time = phase_offset
	sync_to_physics = true
	collision_layer = 1
	collision_mask = 0
	var shape := CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = size
	shape.shape = rect
	shape.position = size * 0.5
	shape.one_way_collision = true
	shape.one_way_collision_margin = 10.0
	add_child(shape)


## Eases between the two route ends (cosine easing) so riders get a gentle slow-down at each stop.
func _physics_process(delta: float) -> void:
	_time += delta
	var t := (1.0 - cos(_time / period * TAU)) * 0.5
	position = _origin + travel * t


## Draws the timber deck plus glowing underside thrusters that explain why it floats.
func _draw() -> void:
	PalacePlatform.draw_surface(self, size, PalacePlatform.Surface.WOOD, true, 0.0)
	var x := 28.0
	while x < size.x:
		draw_line(Vector2(x, size.y), Vector2(x, size.y + 8.0 + sin(_time * 12.0 + x) * 3.0), Color("#81e3e6"), 4.0, true)
		x += 62.0


## Requests a redraw so the thruster flicker animates.
func _process(_delta: float) -> void:
	queue_redraw()
