class_name CyberBossMech2D
extends CharacterBody2D
## The multi-phase Vanguard-X boss: hover strafing, plasma missile barrages, an Overdrive phase at
## 50 % health and an explosive defeat. Inside Shattered Aegis an [AegisBossController] can take
## over its sequencing and damage.

signal boss_health_changed(current: float, max_value: float, phase: int)
signal boss_defeated

@export var max_health: float = 300.0
@export var patrol_distance: float = 400.0
@export var base_speed: float = 130.0
@export var point_value: int = 50

var current_health: float = 300.0
var current_phase: int = 1
var is_dying: bool = false
## Optional fortress controller; absent in standalone scenes.
var fortress_controller: AegisBossController

var _origin_position := Vector2.ZERO
var _hover_timer := 0.0
var _attack_cooldown := 0.0
var _entered_phase_two := false
var _sprite: AnimatedSprite2D
var _eye_light: PointLight2D
var _cannon_audio: AudioStreamPlayer2D
var _alarm_audio: AudioStreamPlayer2D
var _missile_scene: PackedScene


## Sets up visuals, stats, missile resources and the HUD health signal.
func _ready() -> void:
	add_to_group("enemies")
	_origin_position = global_position
	current_health = max_health
	_sprite = get_node_or_null("Sprite2D")
	_eye_light = get_node_or_null("EyeLight")
	if _sprite != null:
		# Loaded in code because the boss art awaits regeneration (docs/ART_REGENERATION.md).
		_sprite.sprite_frames = OperativeVisuals.load_frames_at("res://assets/characters/rendered/heavy.tres")
		_sprite.play("idle")
	if ResourceLoader.exists("res://scenes/gameplay/cyber_boss_missile_2d.tscn"):
		_missile_scene = load("res://scenes/gameplay/cyber_boss_missile_2d.tscn")
	_cannon_audio = _create_audio_player("res://assets/audio/sfx/boss_cannon.wav", 0.0)
	_alarm_audio = _create_audio_player("res://assets/audio/sfx/boss_alarm.wav", 2.0)
	boss_health_changed.emit(current_health, max_health, current_phase)


## Loads a present sound and attaches an owned positional player; missing audio is harmless.
func _create_audio_player(path: String, volume_db: float) -> AudioStreamPlayer2D:
	if not ResourceLoader.exists(path):
		return null
	var stream := load(path) as AudioStream
	if stream == null:
		return null
	var player := AudioStreamPlayer2D.new()
	player.stream = stream
	player.volume_db = volume_db
	player.max_distance = 1200.0
	player.bus = "Master"
	add_child(player)
	return player


## Runs fortress sequencing when opted in, otherwise the original hover and barrage loop.
func _physics_process(delta: float) -> void:
	if is_dying:
		return
	if fortress_controller != null:
		fortress_controller.tick(delta)
		return
	_hover_timer += delta
	_attack_cooldown += delta
	var target_x := _origin_position.x + sin(_hover_timer * 0.8) * patrol_distance
	var hover_y := _origin_position.y + sin(_hover_timer * 2.5) * 24.0
	velocity = Vector2((target_x - global_position.x) * 2.5, (hover_y - global_position.y) * 3.0)
	move_and_slide()
	if _sprite != null and velocity.x != 0.0:
		_sprite.flip_h = velocity.x < 0.0
	var interval := 1.4 if current_phase == 2 else 2.2
	if _attack_cooldown >= interval:
		_attack_cooldown = 0.0
		_fire_missile_attack()


## Aims the volley safely even when player and boss positions coincide.
func _fire_missile_attack() -> void:
	if _missile_scene == null or not is_inside_tree():
		return
	if _cannon_audio != null:
		_cannon_audio.play()
	var player: Node2D = get_tree().root.find_child("CyberShogun", true, false)
	var offset := player.global_position - global_position if player != null else Vector2.LEFT
	var to_player := offset.normalized() if offset.length_squared() > 0.0 else Vector2.LEFT
	_spawn_missile(to_player)
	if current_phase != 1:
		# Phase 2: triple spread.
		_spawn_missile(to_player.rotated(deg_to_rad(18.0)))
		_spawn_missile(to_player.rotated(deg_to_rad(-18.0)))


## Creates a bounded projectile with explicit boss ownership.
func _spawn_missile(direction: Vector2) -> void:
	if _missile_scene == null:
		return
	var missile: CyberBossMissile2D = _missile_scene.instantiate()
	missile.global_position = global_position + direction * 35.0
	missile.direction = direction
	missile.owning_boss = self
	get_parent().add_child(missile)


## Routes fortress damage through phase shields; standalone damage keeps its original threshold.
func take_damage(damage: float) -> void:
	if is_dying or current_health <= 0.0:
		return
	if fortress_controller != null:
		_apply_fortress_damage(damage, false)
		return
	current_health = maxf(0.0, current_health - damage)
	if current_health <= max_health * 0.5 and not _entered_phase_two:
		_trigger_phase_two()
	boss_health_changed.emit(current_health, max_health, current_phase)
	_flash_hit_vfx()
	if current_health <= 0.0:
		_die()


## Accepts real reflected counterfire while keeping phase shields and damage boundaries.
func take_reflected_damage(damage: float) -> void:
	_apply_fortress_damage(damage, true)


## Applies the controller's accepted damage and keeps legacy HUD bindings current.
func _apply_fortress_damage(damage: float, reflected: bool) -> void:
	if is_dying or fortress_controller == null:
		return
	current_health = fortress_controller.resolve_damage(current_health, damage, reflected)
	current_phase = fortress_controller.phase
	boss_health_changed.emit(current_health, max_health, current_phase)
	_flash_hit_vfx()
	if current_health > 0.0:
		return
	is_dying = true
	_cancel_owned_missiles()
	fortress_controller.cancel_attempt()
	GameAchievements.boss_defeated(self)
	boss_defeated.emit()
	queue_free()


## Enables the overdrive visuals and attack timing.
func _trigger_phase_two() -> void:
	_entered_phase_two = true
	current_phase = 2
	if is_inside_tree() and _alarm_audio != null:
		_alarm_audio.play()
	if _eye_light != null:
		_eye_light.color = Color(1.0, 0.15, 0.2, 1.0)
		_eye_light.energy = 3.5
	if _sprite != null:
		_sprite.modulate = Color(1.4, 0.45, 0.35, 1.0)


## Flashes the sprite only while attached to the tree.
func _flash_hit_vfx() -> void:
	if _sprite == null or not is_inside_tree():
		return
	var original := Color(1.4, 0.45, 0.35, 1.0) if current_phase == 2 else Color.WHITE
	_sprite.modulate = Color(2.5, 2.5, 2.5, 1.0)
	create_tween().tween_property(_sprite, "modulate", original, 0.12)


## The standalone defeat: reward points, a run of explosion bursts, then removal.
func _die() -> void:
	is_dying = true
	_cancel_owned_missiles()
	GameAchievements.boss_defeated(self)
	boss_defeated.emit()
	var manager := get_tree().root.find_child("GameManager", true, false)
	if manager != null and manager.has_method("add_point"):
		for i in point_value:
			manager.add_point()
	if get_parent() != null and is_inside_tree():
		for i in 4:
			_spawn_explosion_burst(global_position + Vector2(randf_range(-40.0, 40.0), randf_range(-30.0, 30.0)))
			await get_tree().create_timer(0.18).timeout
	queue_free()


## Cancels every projectile this mech owns, including standalone sibling shots.
func _cancel_owned_missiles() -> void:
	if not is_inside_tree():
		return
	for node in get_tree().get_nodes_in_group("aegis_projectiles"):
		if node is CyberBossMissile2D and node.owning_boss == self and not node.is_queued_for_deletion():
			node.cancel()


## Removing a mech cannot leave live missiles in its parent's scene.
func _exit_tree() -> void:
	_cancel_owned_missiles()


## A short owned visual and audio explosion at a world point.
func _spawn_explosion_burst(pos: Vector2) -> void:
	var parent := get_parent()
	if parent == null:
		return
	var burst := CPUParticles2D.new()
	burst.position = pos
	burst.amount = 28
	burst.lifetime = 0.45
	burst.one_shot = true
	burst.explosiveness = 0.95
	burst.spread = 180.0
	burst.initial_velocity_min = 100.0
	burst.initial_velocity_max = 220.0
	burst.color = Color(1.0, 0.3, 0.1, 1.0)
	burst.scale = Vector2(2.5, 2.5)
	parent.add_child(burst)
	burst.emitting = true
	if ResourceLoader.exists("res://assets/audio/sfx/drone_explosion.wav"):
		var stream := load("res://assets/audio/sfx/drone_explosion.wav") as AudioStream
		if stream != null:
			var sfx := AudioStreamPlayer2D.new()
			sfx.stream = stream
			sfx.bus = "Master"
			parent.add_child(sfx)
			sfx.global_position = pos
			sfx.play()
			sfx.finished.connect(sfx.queue_free)
	get_tree().create_timer(0.55).timeout.connect(func() -> void:
		if is_instance_valid(burst):
			burst.queue_free())
