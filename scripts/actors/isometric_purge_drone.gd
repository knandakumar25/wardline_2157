class_name IsometricPurgeDrone
extends CharacterBody2D
## A close-range Xelthara demolition drone that hunts the active operative in the dojo.

## Raised when this drone is removed from the encounter.
signal defeated

## Maximum damage the drone can sustain before it is destroyed.
@export var max_health: float = 100.0
## Speed toward the operative once inside its detection radius.
@export var hunt_speed: float = 105.0
## Theme tint that differentiates demolition crew roles.
@export var drone_color: Color = Color("#8f5de0")

## Remaining integrity.
var current_health: float = 0.0
var _player: Node2D
var _attack_cooldown := 0.0
var _bob := 0.0
var _dying := false


## Sets combat layers, integrity and a compact circular body collider.
func _ready() -> void:
	current_health = max_health
	collision_layer = 4
	collision_mask = 1
	add_to_group("enemies")
	if get_node_or_null("CollisionShape2D") == null:
		var shape := CollisionShape2D.new()
		shape.name = "CollisionShape2D"
		var circle := CircleShape2D.new()
		circle.radius = 27.0
		shape.shape = circle
		add_child(shape)
	set_physics_process(true)


## Approaches the operative and deals contact damage on a guarded cadence.
func _physics_process(delta: float) -> void:
	if _dying:
		return
	_attack_cooldown = maxf(0.0, _attack_cooldown - delta)
	if _player == null:
		_player = get_tree().root.find_child("CyberShogun", true, false)
	if _player == null or not is_instance_valid(_player):
		return
	var difference := _player.global_position - global_position
	if difference.length() <= 560.0 and difference.length_squared() > 1.0:
		velocity = difference.normalized() * hunt_speed
		move_and_slide()
		if difference.length() < 48.0 and _attack_cooldown <= 0.0:
			CyberShogun._call_either(_player, "take_damage", [12.0, difference.normalized() * 95.0])
			_attack_cooldown = 0.9
	else:
		velocity = velocity.move_toward(Vector2.ZERO, hunt_speed * delta * 4.0)
	_bob += delta * 3.0
	queue_redraw()


## Receives one hit from the operative's aimed melee or signature ability.
func take_damage(amount: float) -> void:
	if _dying or amount <= 0.0:
		return
	current_health = maxf(0.0, current_health - amount)
	if current_health <= 0.0:
		_dying = true
		defeated.emit()
		queue_free()
		return
	queue_redraw()


## Draws the hovering saw-drone body, rotating blade and remaining integrity.
func _draw() -> void:
	_draw_ellipse(Vector2(0, 18), Vector2(32, 11), Color("#0a0d18"))
	draw_circle(Vector2(0, sin(_bob) * 3.0), 24.0, Color("#242a3c"))
	draw_arc(Vector2.ZERO, 25.0, _bob, _bob + TAU * 0.72, 20, drone_color, 5.0, true)
	draw_colored_polygon(PackedVector2Array([Vector2(-18, -1), Vector2(-10, -16), Vector2(0, -20), Vector2(10, -16),
		Vector2(18, -1), Vector2(10, 10), Vector2(0, 14), Vector2(-10, 10)]), Color("#66758d"))
	draw_circle(Vector2(0, -3), 6.0, Color("#dffcff"))
	draw_line(Vector2(-9, 23), Vector2(-9 + 18.0 * current_health / max_health, 23), drone_color, 3.0, true)


## Draws a filled ellipse as a polygon (CanvasItem has no ellipse primitive).
func _draw_ellipse(center: Vector2, radii: Vector2, color: Color) -> void:
	var points := PackedVector2Array()
	for i in 20:
		var angle := i * TAU / 20.0
		points.append(center + Vector2(cos(angle) * radii.x, sin(angle) * radii.y))
	draw_colored_polygon(points, color)
