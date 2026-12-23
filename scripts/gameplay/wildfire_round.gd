class_name WildfireRound
extends Node2D
## Finite swept cyan bullet. The first world collision consumes it; source-aware damage uses the
## existing parry.

## Locked normalised heading.
var heading: Vector2 = Vector2.ZERO
## The owning gunner; reflection damages this attacker, an invalid source consumes the bullet.
var source: Node
var _remaining := 2.2


## Lets the mission remove all transient rounds before recovery.
func _ready() -> void:
	add_to_group("wildfire_rounds")


## Sweeps the full distance each physics tick so thin cover cannot be tunnelled through.
func _physics_process(delta: float) -> void:
	_remaining -= delta
	if _remaining <= 0.0 or not is_instance_valid(source) or source.is_queued_for_deletion():
		queue_free()
		return
	var end := global_position + heading * 480.0 * delta
	var query := PhysicsRayQueryParameters2D.create(global_position, end, 1)
	# Close-range rounds can begin inside the player's body; consume that overlap instead of shooting through it.
	query.hit_from_inside = true
	var hit := get_world_2d().direct_space_state.intersect_ray(query)
	if not hit.is_empty():
		if hit["collider"] is CyberShogun:
			(hit["collider"] as CyberShogun).take_damage_from(12.0, Vector2.ZERO, source)
		queue_free()
		return
	global_position = end


## Cyan tracers are visually distinct from orange ground artillery markers.
func _draw() -> void:
	draw_line(-heading * 15.0, heading * 4.0, Color("#77efff"), 4.0, true)
