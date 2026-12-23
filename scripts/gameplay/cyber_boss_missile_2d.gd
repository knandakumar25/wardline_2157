class_name CyberBossMissile2D
extends CampaignProjectile
## Owned, bounded, swept missile of the Vanguard-X mech. A parry redirects the actual projectile back
## at its launching boss. (The C# class was matched by a type check in CyberShogun; here it shares
## the [CampaignProjectile] reflect/cancel contract.)

## Travel speed in pixels per second.
@export var speed: float = 420.0
## Impact damage; Bulwark absorbs it and Blink gives no ranged immunity.
@export var damage: float = 18.0
## Maximum life, including the reflected return journey.
@export var lifetime: float = 4.0
## Locked launch heading, replaced on reflection.
var direction: Vector2 = Vector2.LEFT
## Explicit owner (a CyberBossMech2D); removing or defeating it invalidates this projectile.
var owning_boss: Node2D
## True after an actual player parry.
var reflected: bool = false
var _age := 0.0
var _cancelled := false
var _reflector: CyberShogun


## Disables area monitoring in favour of swept collision.
func _ready() -> void:
	add_to_group("aegis_projectiles")
	monitoring = false
	collision_layer = 0
	rotation = direction.angle()


## Flies back toward the live owner; a missing owner consumes the shot without fabricating damage.
func reflect() -> void:
	if _cancelled or not is_instance_valid(owning_boss) or owning_boss.is_dying:
		cancel()
		return
	reflected = true
	var offset := owning_boss.global_position - global_position
	direction = offset.normalized() if offset.length_squared() > 0.0 else -direction
	rotation = direction.angle()
	modulate = Color("#77efff")


## Consumes the shot synchronously; deferred deletion is safe during a parry or physics callback.
func cancel() -> void:
	_cancelled = true
	process_mode = Node.PROCESS_MODE_DISABLED
	queue_free()


## Sweeps thin cover and the player or owner, avoiding tunnelling and zero-vector normalisation.
func _physics_process(delta: float) -> void:
	if _cancelled:
		return
	_age += delta
	if _age >= lifetime or not is_instance_valid(owning_boss) or owning_boss.is_dying or owning_boss.is_queued_for_deletion():
		cancel()
		return
	var controller: Node = owning_boss.fortress_controller
	if controller != null and controller.mission.gameplay_suspended:
		cancel()
		return
	if direction.length_squared() <= 0.0:
		cancel()
		return
	if reflected:
		var offset := owning_boss.global_position - global_position
		if offset.length_squared() > 0.0:
			direction = offset.normalized()
	var end := global_position + direction * speed * delta
	var query := PhysicsRayQueryParameters2D.create(global_position, end, 5 if reflected else 1)
	query.hit_from_inside = true
	if reflected:
		# Player and world share layer 1; exclude the player so counterfire can leave its collider.
		var excluded: Array[RID] = []
		for node in get_tree().get_nodes_in_group("player"):
			if node is CollisionObject2D:
				excluded.append((node as CollisionObject2D).get_rid())
		if controller != null and controller.mission.player != null:
			excluded.append(controller.mission.player.get_rid())
		if is_instance_valid(_reflector):
			excluded.append(_reflector.get_rid())
		query.exclude = excluded
	var hit := get_world_2d().direct_space_state.intersect_ray(query)
	if not hit.is_empty():
		var body: Object = hit["collider"]
		if body is CyberShogun and not reflected:
			_reflector = body
			var parrying := _reflector.is_parrying and not _reflector.is_bulwarked
			global_position = end
			_reflector.take_damage_from(damage, direction * 260.0 + Vector2(0, -80), self)
			if parrying and reflected:
				return
		elif reflected and body == owning_boss:
			if controller != null:
				owning_boss.take_reflected_damage(35.0)
			else:
				owning_boss.take_damage(35.0)
		cancel()
		return
	global_position = end
	rotation = direction.angle()
