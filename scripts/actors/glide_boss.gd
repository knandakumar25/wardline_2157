class_name GlideBoss
extends CharacterBody2D
## Shared behaviour of the three gliding bosses: Nexus Overseer V-10 (Mission 10), Bastion Praetor
## (Mission 11) and the Void Commander (Mission 12). They are moved by setting their position along a
## sine path (no collision sliding), fire fixed fan patterns on a phase timer, spin a decorative ring,
## and shrink away on defeat. In C# these were three near copies; here each sets its numbers in
## [method _configure] and its visuals in [method _build_visuals].

## Emitted when health or phase state changes, for the HUD.
signal boss_health_changed(current: float, max_value: float, phase: int)
## Emitted when the boss is destroyed.
signal boss_defeated

@export var max_health: float = 560.0
@export var patrol_distance: float = 560.0
@export var base_speed: float = 180.0
@export var point_value: int = 250

var current_health: float = 560.0
var current_phase: int = 1
var is_dying: bool = false
## Mission-owned player used for aiming.
var target: CyberShogun
## Mission authority: a Callable taking the phase and returning true when the boundary may be crossed.
var phase_acceptance: Callable = Callable()
## True at a boundary while defenders still block the next phase.
var phase_blocked: bool = false

# Per-boss settings, overwritten in _configure().
var _family := ""
var _projectile_group := ""
var _body_size := Vector2(96, 120)
var _floors := [0.66, 0.33]
var _x_freq := 0.8
var _y_freq := 2.2
var _y_amp := 50.0
var _cooldowns := [2.4, 1.8, 1.2]
var _spin_per_phase := 1.5
var _spawn_distance := 40.0
var _shrink_seconds := 0.65
## Fan angles (radians, relative to the aim line) fired in each phase.
var _fan: Array = [[0.0], [0.0, 0.18], [0.0, 0.22, -0.22]]

var _origin_position := Vector2.ZERO
var _hover_timer := 0.0
var _attack_cooldown := 0.0
var _visual_root: Node2D
## The rotating decorative node (orbital ring, shield or aura), if the boss has one.
var _spinner: Node2D


## Subclasses set the numbers above.
func _configure() -> void:
	pass


## Subclasses add their decorative nodes under [param root] and set [member _spinner].
func _build_visuals(_root: Node2D) -> void:
	pass


## Subclasses create their projectile (not yet in the tree).
func _new_projectile() -> BossProjectile:
	return null


## Subclass hook called after the phase number increases.
func _on_phase_shift(_new_phase: int) -> void:
	pass


## Applies the subclass defaults at construction.
func _init() -> void:
	_configure()


## Sets collision, groups, visuals, artwork and HUD telemetry.
func _ready() -> void:
	collision_layer = 2
	collision_mask = 1
	add_to_group("enemies")
	add_to_group("boss")
	_origin_position = global_position
	current_health = max_health
	if get_node_or_null("CollisionShape2D") == null:
		var shape := CollisionShape2D.new()
		shape.name = "CollisionShape2D"
		var rect := RectangleShape2D.new()
		rect.size = _body_size
		shape.shape = rect
		add_child(shape)
	_visual_root = Node2D.new()
	_visual_root.name = "VisualRoot"
	add_child(_visual_root)
	_build_visuals(_visual_root)
	CampaignArtwork.attach_boss(self, _family)
	boss_health_changed.emit(current_health, max_health, current_phase)


## The health at which the current phase stops absorbing damage.
func _phase_floor() -> float:
	match current_phase:
		1: return max_health * _floors[0]
		2: return max_health * _floors[1]
	return 0.0


## Applies damage, holding at phase boundaries until the mission accepts the phase.
func take_damage(amount: float) -> void:
	if is_dying or amount < 0.0 or not is_finite(amount):
		return
	var boundary := _phase_floor()
	var old_phase := current_phase
	var was_blocked := phase_blocked
	current_health = maxf(boundary, current_health - amount)
	phase_blocked = current_health <= boundary and phase_acceptance.is_valid() and phase_acceptance.call(current_phase) == false
	if current_health <= boundary and not phase_blocked and current_phase < 3:
		current_phase += 1
		_on_phase_shift(current_phase)
	if amount > 0.0 or old_phase != current_phase or was_blocked != phase_blocked:
		boss_health_changed.emit(current_health, max_health, current_phase)
	if current_health <= 0.0 and not phase_blocked:
		is_dying = true
		_on_defeated()


## Stops owned attacks, announces defeat and shrinks the boss away.
func _on_defeated() -> void:
	# Accepted defeat removes the hurtbox now; the visual fade may outlive checkpoint recovery.
	set_deferred("collision_layer", 0)
	set_deferred("collision_mask", 0)
	GameAchievements.boss_defeated(self)
	boss_defeated.emit()
	var tree := get_tree()
	if tree != null:
		for node in tree.get_nodes_in_group(_projectile_group):
			if node is BossProjectile:
				node.cancel()
	if is_inside_tree():
		var tween := create_tween()
		tween.tween_property(self, "scale", Vector2.ZERO, _shrink_seconds)
		tween.tween_callback(queue_free)
	else:
		queue_free()


## Glides along the sine path, spins the ring and fires on the phase timer.
func _physics_process(delta: float) -> void:
	if is_dying:
		return
	if current_health <= _phase_floor():
		take_damage(0.0)
	if is_dying:
		return
	_hover_timer += delta
	if _spinner != null and _spinner.visible:
		_spinner.rotation += delta * (current_phase * _spin_per_phase)
	global_position = Vector2(
		_origin_position.x + sin(_hover_timer * _x_freq) * patrol_distance,
		_origin_position.y + sin(_hover_timer * _y_freq) * _y_amp)
	_attack_cooldown -= delta
	if _attack_cooldown <= 0.0:
		_execute_attack_pattern()
		_attack_cooldown = _cooldowns[clampi(current_phase, 1, 3) - 1]


## Fires this phase's fan aimed at the mission player.
func _execute_attack_pattern() -> void:
	if not is_inside_tree() or is_dying:
		return
	var target_pos: Vector2 = target.global_position if is_instance_valid(target) else global_position + Vector2.LEFT * 400.0
	var diff := target_pos - global_position
	var dir := diff.normalized() if diff.length_squared() > 0.0 else Vector2.LEFT
	for angle: float in _fan[clampi(current_phase, 1, 3) - 1]:
		_spawn_projectile(dir.rotated(angle))


## Creates one projectile owned by this arena attempt.
func _spawn_projectile(direction: Vector2) -> void:
	var parent := get_parent()
	if parent == null:
		return
	var shot := _new_projectile()
	shot.global_position = global_position + direction * _spawn_distance
	shot.direction = direction
	shot.owning_boss = self
	parent.add_child(shot)
