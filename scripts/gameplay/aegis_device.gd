class_name AegisDevice
extends Node2D
## Mission-owned attack target: existing melee and dash attacks operate interlocks and arena pylons
## without a new binding.

## Callable returning bool: defenders and objective dependencies must permit operation first.
var acceptance: Callable = Callable()
## Callable invoked exactly once on a successful operation.
var operated: Callable = Callable()
## Attack budget: ordinary interlocks use one hit, arena pylons several.
var health: float = 1.0
## True after this device has completed its operation.
var is_offline: bool = false
var _hurtbox: Area2D


## Registers with the same attack query as ordinary enemies; no outgoing damage or body collision.
func _ready() -> void:
	add_to_group("enemies")
	_hurtbox = Area2D.new()
	_hurtbox.name = "Hurtbox"
	_hurtbox.collision_layer = 2
	_hurtbox.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = Vector2(72, 110)
	shape.shape = rect
	shape.position = Vector2(0, -10)
	_hurtbox.add_child(shape)
	add_child(_hurtbox)


## Ignores refused or repeated attacks; the mission owns any durable objective reward.
func take_damage(amount: float) -> void:
	if is_offline or amount <= 0.0:
		return
	if acceptance.is_valid() and acceptance.call() == false:
		return
	health -= amount
	if health > 0.0:
		return
	is_offline = true
	remove_from_group("enemies")
	# The attack query uses collision layers, not groups: drop the spent hurtbox to prevent combo farming.
	_hurtbox.set_deferred("collision_layer", 0)
	if operated.is_valid():
		operated.call()
	queue_redraw()


## Amber live bars become dark cyan sockets after operation; visuals never control collision.
func _draw() -> void:
	draw_rect(Rect2(-36, -65, 72, 110), Color("#172736"))
	for i in 3:
		draw_rect(Rect2(-24, -50 + i * 28, 48, 12), Color("#245e66") if is_offline else Color("#ffc36a"))
