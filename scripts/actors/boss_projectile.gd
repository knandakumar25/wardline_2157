class_name BossProjectile
extends CampaignProjectile
## Shared behaviour of the six boss-launched projectiles (Aero missile, Foundry slag ball, Nexus
## pulse bolt, Praetor plasma bolt, Spire plasma bolt, Void plasma slash). In C# each was a
## near-identical copy; here the copies are one class and each projectile only sets its numbers,
## colours and shape in [method _configure] and [method _build_visuals].
##
## The projectile flies in swept steps (a ray per physics frame, so it cannot tunnel). It damages the
## player on contact; if the player is parrying, the same projectile turns around, flies back at its
## launching boss and hurts it instead.

## Travel speed in pixels per second.
@export var speed: float = 480.0
## Impact damage dealt to the player if not parried or bulwarked.
@export var damage: float = 22.0
## Maximum flight time before the projectile removes itself.
@export var lifetime: float = 4.5

## Launch direction.
var direction: Vector2 = Vector2.LEFT
## The boss that launched this projectile (any boss node with take_damage and is_dying).
var owning_boss: Node2D
## True once a parry has redirected it.
var reflected: bool = false

# Per-projectile settings, overwritten in _configure().
var _group := ""
var _reflect_speed := 0.0 # 0 keeps the original speed
var _reflect_modulate := Color("#00f0ff")
var _return_damage := -1.0 # < 0 means damage * 1.5
var _reflector: CyberShogun
var _age := 0.0
var _cancelled := false


## Subclasses set _group, speed, damage and the reflection settings here.
func _configure() -> void:
	pass


## Subclasses add their Polygon2D/Line2D body here (or override [method _draw]).
func _build_visuals() -> void:
	pass


## Applies the subclass defaults at construction, so a boss can still override speed and damage
## after `new()` and before adding the projectile to the scene (as the C# bosses do).
func _init() -> void:
	_configure()


## Joins the projectile group, disables area monitoring and builds the visuals.
func _ready() -> void:
	if _group != "":
		add_to_group(_group)
	monitoring = false
	collision_layer = 0
	rotation = direction.angle() if direction.length_squared() > 0.0 else 0.0
	_build_visuals()


## True when the owning boss is gone, queued for deletion or dying.
func _boss_gone() -> bool:
	if not is_instance_valid(owning_boss) or owning_boss.is_queued_for_deletion():
		return true
	var dying: Variant = owning_boss.get("is_dying")
	if dying == null:
		dying = owning_boss.get("is_dying")
	return dying == true


## Hits the boss with [param amount], through snake_case or the C# name.
func _hurt_boss(amount: float) -> void:
	CyberShogun._call_either(owning_boss, "take_damage", [amount])


## Called by the player's parry path (and by melee hits) to turn the projectile on its boss.
func take_damage(_amount: float) -> void:
	reflect()


## Redirects the projectile at its owning boss after a successful parry.
func reflect() -> void:
	if _cancelled or _boss_gone():
		cancel()
		return
	reflected = true
	_age = 0.0
	if _reflect_speed > 0.0:
		speed = _reflect_speed
	var offset := owning_boss.global_position - global_position
	direction = offset.normalized() if offset.length_squared() > 0.0 else -direction
	rotation = direction.angle()
	modulate = _reflect_modulate


## Stops the projectile and frees it safely.
func cancel() -> void:
	_cancelled = true
	process_mode = Node.PROCESS_MODE_DISABLED
	queue_free()


## One swept step: aged out, boss gone, hit the player, hit the boss (when reflected) or hit a wall.
func _physics_process(delta: float) -> void:
	if _cancelled:
		return
	_age += delta
	if _age >= lifetime or _boss_gone() or direction.length_squared() <= 0.0:
		cancel()
		return
	if reflected:
		var offset := owning_boss.global_position - global_position
		if offset.length_squared() > 0.0:
			direction = offset.normalized()
	var end := global_position + direction * speed * delta
	var query := PhysicsRayQueryParameters2D.create(global_position, end, 2 if reflected else 1)
	query.hit_from_inside = true
	if reflected:
		# Return fire belongs only to its launching boss; other enemies and the reflector cannot consume it.
		var excluded: Array[RID] = []
		if is_instance_valid(_reflector):
			excluded.append(_reflector.get_rid())
		for enemy in get_tree().get_nodes_in_group("enemies"):
			if enemy is CollisionObject2D and enemy != owning_boss:
				excluded.append((enemy as CollisionObject2D).get_rid())
		query.exclude = excluded
	var hit := get_world_2d().direct_space_state.intersect_ray(query)
	if not hit.is_empty():
		var collider: Object = hit["collider"]
		if not reflected and collider is CyberShogun:
			_reflector = collider
			global_position = hit["position"]
			_reflector.take_damage_from(damage, direction * 160.0, self)
			# A parry changes this very projectile synchronously; keep its return flight alive.
			if reflected:
				global_position += direction * 4.0
				return
			cancel()
			return
		if reflected and collider == owning_boss:
			_hurt_boss(_return_damage if _return_damage >= 0.0 else damage * 1.5)
			cancel()
			return
		if not reflected and collider is StaticBody2D:
			cancel()
			return
	global_position = end
	rotation = direction.angle()


## Adds a filled polygon child (helper for the subclasses).
func _add_polygon(points: PackedVector2Array, color: Color) -> void:
	var body := Polygon2D.new()
	body.polygon = points
	body.color = color
	add_child(body)


## Adds a two-point trail line behind the projectile.
func _add_trail(width: float, color: Color, tail: float, head: float) -> void:
	var trail := Line2D.new()
	trail.width = width
	trail.default_color = color
	trail.add_point(Vector2(head, 0))
	trail.add_point(Vector2(tail, 0))
	add_child(trail)
