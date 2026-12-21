class_name HoverBoss
extends CharacterBody2D
## Shared behaviour of the three hovering three-phase bosses: IGNIS-COLOSSUS (Mission 7),
## Aero-Centurion (Mission 8) and Spire Sentinel V-9 (Mission 9). In C# these were three near
## copies; here the copies are one class and each boss sets its numbers in [method _configure].
##
## The boss sweeps side to side around its start point while bobbing, and fires a projectile volley on
## a phase-dependent timer. Health stops at each phase boundary (70 % and 35 %) until the mission
## accepts the phase (so its defenders must be cleared first); only then does the next phase start.

## Emitted when health or phase state changes, for the HUD.
signal boss_health_changed(current: float, max_value: float, phase: int)
## Emitted when the boss is destroyed.
signal boss_defeated

## Maximum health across all three phases.
@export var max_health: float = 450.0
## Patrol travel radius.
@export var patrol_distance: float = 480.0
## Base strafe velocity (kept for scenes that set it; the sweep uses the gains below).
@export var base_speed: float = 140.0
## Point reward on defeat.
@export var point_value: int = 150

## Current health.
var current_health: float = 450.0
## Combat phase, 1 to 3.
var current_phase: int = 1
## True from the moment health reaches 0 (the defeat sequence).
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
var _body_size := Vector2(80, 100)
var _speed_mult := [1.0, 1.6, 2.2]
var _attack_interval := [2.0, 1.4, 1.0]
var _x_freq := 0.7
var _y_freq := 2.2
var _y_amp := 28.0
var _x_gain := 2.2
var _y_gain := 2.5
var _spread := 0.22
var _muzzle := Vector2(45, 0)
var _proj_speed := [450.0, 500.0, 550.0]
var _proj_damage := [22.0, 22.0, 28.0]
var _use_visual_root := true

var _origin_position := Vector2.ZERO
var _hover_timer := 0.0
var _attack_cooldown := 0.0
var _visual_root: Node2D


## Subclasses fill in the per-boss numbers above.
func _configure() -> void:
	pass


## Subclasses return a new projectile of their type (not yet in the tree).
func _new_projectile() -> BossProjectile:
	return null


## Subclass hook called at the end of _ready.
func _ready_extra() -> void:
	pass


## Subclass hook called after the phase number increases.
func _on_phase_advanced() -> void:
	pass


## Subclass hook that turns the boss to face its horizontal travel direction.
func _face(velocity_x: float) -> void:
	if _visual_root != null:
		_visual_root.scale = Vector2(-1.0 if velocity_x < 0.0 else 1.0, 1.0)


## Applies the subclass defaults at construction.
func _init() -> void:
	_configure()


## Sets collision, groups, artwork and HUD telemetry.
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
	if _use_visual_root:
		_visual_root = Node2D.new()
		_visual_root.name = "VisualRoot"
		add_child(_visual_root)
	_ready_extra()
	CampaignArtwork.attach_boss(self, _family)
	boss_health_changed.emit(current_health, max_health, current_phase)


## The health at which the current phase stops absorbing damage.
func _phase_floor() -> float:
	match current_phase:
		1: return max_health * 0.70
		2: return max_health * 0.35
	return 0.0


## Hover sweep, facing and the timed attack.
func _physics_process(delta: float) -> void:
	if is_dying:
		return
	if current_health <= _phase_floor():
		take_damage(0.0)
	if is_dying:
		return
	_hover_timer += delta
	_attack_cooldown += delta
	var phase_index := clampi(current_phase, 1, 3) - 1
	var target_x := _origin_position.x + sin(_hover_timer * _x_freq) * patrol_distance
	var hover_y := _origin_position.y + sin(_hover_timer * _y_freq) * _y_amp
	velocity = Vector2(
		(target_x - global_position.x) * _x_gain * _speed_mult[phase_index],
		(hover_y - global_position.y) * _y_gain)
	move_and_slide()
	queue_redraw()
	if absf(velocity.x) > 5.0:
		_face(velocity.x)
	if _attack_cooldown >= _attack_interval[phase_index]:
		_attack_cooldown = 0.0
		_launch_barrage()


## Fires one, two or three projectiles (by phase) in a fan aimed at the player.
func _launch_barrage() -> void:
	if not is_inside_tree() or is_dying:
		return
	var target_pos: Vector2 = target.global_position if is_instance_valid(target) else global_position + Vector2.LEFT * 400.0
	var diff := target_pos - global_position
	var dir := diff.normalized() if diff.length_squared() > 0.0 else Vector2.LEFT
	var count := 3 if current_phase == 3 else (2 if current_phase == 2 else 1)
	var phase_index := clampi(current_phase, 1, 3) - 1
	for i in count:
		var angle := (i - (count - 1) * 0.5) * _spread
		var shot := _new_projectile()
		shot.global_position = global_position + Vector2(-_muzzle.x if velocity.x < 0.0 else _muzzle.x, _muzzle.y)
		shot.direction = dir.rotated(angle)
		shot.owning_boss = self
		shot.speed = _proj_speed[phase_index]
		shot.damage = _proj_damage[phase_index]
		get_parent().add_child(shot)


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
		_on_phase_advanced()
	if amount > 0.0 or old_phase != current_phase or was_blocked != phase_blocked:
		boss_health_changed.emit(current_health, max_health, current_phase)
	if current_health <= 0.0 and not phase_blocked:
		_die()


## Removes collision, cancels this boss's projectiles, announces defeat and fades out.
func _die() -> void:
	# Accepted defeat removes collision immediately while the visual fade completes.
	set_deferred("collision_layer", 0)
	set_deferred("collision_mask", 0)
	if is_dying:
		return
	is_dying = true
	set_physics_process(false)
	if is_inside_tree():
		for node in get_tree().get_nodes_in_group(_projectile_group):
			if node is BossProjectile and node.owning_boss == self:
				node.cancel()
	GameAchievements.boss_defeated(self)
	boss_defeated.emit()
	if is_inside_tree():
		var tween := create_tween()
		tween.tween_property(self, "modulate:a", 0.0, 1.2)
		tween.tween_callback(queue_free)
	else:
		queue_free()
