class_name CyberHazardFloor2D
extends Node2D
## An electrified floor hazard: periodic surge states, crackling sparks, damage to characters
## standing on the surface.

@export var floor_width: float = 200.0
@export var damage: float = 20.0
@export var active_duration: float = 3.0
@export var inactive_duration: float = 2.0
@export var start_offset: float = 0.0
@export var always_active: bool = false

## True while the floor is electrified.
var is_surging: bool = true
var _cycle_timer := 0.0
var _hazard_area: Area2D
var _collision_shape: CollisionShape2D
var _sparks: CPUParticles2D
var _floor_visual: ColorRect


## Sizes the authored children to [member floor_width] and starts the cycle.
func _ready() -> void:
	_hazard_area = get_node_or_null("HazardArea")
	_collision_shape = get_node_or_null("HazardArea/CollisionShape2D")
	_sparks = get_node_or_null("Sparks")
	_floor_visual = get_node_or_null("FloorVisual")
	if _collision_shape != null:
		var rect := RectangleShape2D.new()
		rect.size = Vector2(floor_width, 14.0)
		_collision_shape.shape = rect
		_collision_shape.position = Vector2(floor_width * 0.5, 7.0)
	if _floor_visual != null:
		_floor_visual.size = Vector2(floor_width, 10.0)
	if _sparks != null:
		_sparks.position = Vector2(floor_width * 0.5, 0.0)
		_sparks.emission_rect_extents = Vector2(floor_width * 0.5, 2.0)
	if _hazard_area != null:
		_hazard_area.body_entered.connect(_on_body_entered)
	_cycle_timer = start_offset
	_update_surge_state(true)


## Alternates the surge on and off unless always active.
func _process(delta: float) -> void:
	if always_active:
		if not is_surging:
			_update_surge_state(true)
		return
	_cycle_timer += delta
	if is_surging:
		if _cycle_timer >= active_duration:
			_cycle_timer = 0.0
			_update_surge_state(false)
	elif _cycle_timer >= inactive_duration:
		_cycle_timer = 0.0
		_update_surge_state(true)


## Switches collision, sparks and colour to the new state.
func _update_surge_state(surging: bool) -> void:
	is_surging = surging
	if _collision_shape != null:
		_collision_shape.set_deferred("disabled", not surging)
	if _sparks != null:
		_sparks.emitting = surging
	if _floor_visual != null:
		_floor_visual.color = Color(0.0, 0.94, 1.0, 0.9) if surging else Color(0.1, 0.15, 0.2, 0.6)


## Damages a body that touches the live floor.
func _on_body_entered(body: Node2D) -> void:
	if not is_surging:
		return
	if body is CyberShogun:
		(body as CyberShogun).take_damage(damage, Vector2(0.0, -320.0))
	elif body.has_method("take_damage") or body.has_method("TakeDamage"):
		CyberShogun._call_either(body, "take_damage", [damage])
