class_name CyberDrone2D
extends CharacterBody2D
## An airborne patrol drone in the 2D levels: hovers and patrols horizontally, reacts to sword and
## dash hits, bursts into neon sparks on defeat and awards points through the GameManager.

@export var max_health: float = 40.0
@export var patrol_distance: float = 140.0
@export var patrol_speed: float = 50.0
@export var point_value: int = 5
@export var contact_damage: float = 15.0

var current_health: float = 0.0
var _start_position := Vector2.ZERO
var _direction := 1
var _is_dying := false
var _sprite: AnimatedSprite2D
var _eye_light: PointLight2D


## Joins the enemy group and loads the drone art (missing art gives an invisible placeholder).
func _ready() -> void:
	current_health = max_health
	_start_position = global_position
	add_to_group("enemies")
	_sprite = get_node_or_null("Sprite2D")
	_eye_light = get_node_or_null("EyeLight")
	if _sprite != null:
		# Loaded in code because the drone art awaits regeneration (docs/ART_REGENERATION.md).
		_sprite.sprite_frames = OperativeVisuals.load_frames_at("res://assets/characters/rendered/vanguard.tres")
		_sprite.play("idle")


## Patrols, bobs and damages the player on contact.
func _physics_process(delta: float) -> void:
	if _is_dying:
		return
	var new_x := position.x + _direction * patrol_speed * delta
	if absf(new_x - _start_position.x) >= patrol_distance:
		_direction *= -1
		if _sprite != null:
			_sprite.flip_h = _direction < 0
	var hover := sin(Time.get_ticks_msec() * 0.004) * 0.8
	velocity = Vector2(_direction * patrol_speed, hover * 20.0)
	move_and_slide()
	for i in get_slide_collision_count():
		var collider := get_slide_collision(i).get_collider()
		if collider is CyberShogun:
			var diff: Vector2 = (collider as Node2D).global_position - global_position
			var knockback := (diff.normalized() if diff.length_squared() > 0.001 else Vector2.RIGHT) * 220.0
			(collider as CyberShogun).take_damage(contact_damage, knockback)


## Receives damage from the operative's attacks.
func take_damage(amount: float) -> void:
	if _is_dying or amount <= 0.0:
		return
	current_health -= amount
	_flash_hit()
	_spawn_hit_sparks()
	if current_health <= 0.0:
		_die()


## Flashes red.
func _flash_hit() -> void:
	if _sprite == null:
		return
	_sprite.modulate = Color(2.5, 0.4, 0.4, 1)
	create_tween().tween_property(_sprite, "modulate", Color.WHITE, 0.18)


## A short cyan spark burst at the drone.
func _spawn_hit_sparks() -> void:
	var sparks := CPUParticles2D.new()
	sparks.amount = 16
	sparks.lifetime = 0.3
	sparks.one_shot = true
	sparks.explosiveness = 0.95
	sparks.spread = 180.0
	sparks.initial_velocity_min = 80.0
	sparks.initial_velocity_max = 180.0
	sparks.color = Color(0, 0.94, 1, 1)
	sparks.gravity = Vector2(0, 120)
	sparks.scale = Vector2(1.8, 1.8)
	add_child(sparks)
	sparks.emitting = true
	get_tree().create_timer(0.35).timeout.connect(func() -> void:
		if is_instance_valid(sparks):
			sparks.queue_free())


## Awards points, plays the explosion burst and sound, then frees the drone.
func _die() -> void:
	_is_dying = true
	var manager := get_tree().root.find_child("GameManager", true, false)
	if manager != null and manager.has_method("add_point"):
		for i in point_value:
			manager.add_point()
	var explosion := CPUParticles2D.new()
	explosion.position = global_position
	explosion.amount = 32
	explosion.lifetime = 0.5
	explosion.one_shot = true
	explosion.explosiveness = 0.98
	explosion.spread = 180.0
	explosion.initial_velocity_min = 120.0
	explosion.initial_velocity_max = 260.0
	explosion.color = Color(1, 0.3, 0.1, 1)
	explosion.gravity = Vector2(0, 150)
	explosion.scale = Vector2(2.5, 2.5)
	var parent := get_parent()
	if parent != null:
		parent.add_child(explosion)
		explosion.emitting = true
		if ResourceLoader.exists("res://assets/audio/sfx/drone_explosion.wav"):
			var stream := load("res://assets/audio/sfx/drone_explosion.wav") as AudioStream
			if stream != null:
				var sfx := AudioStreamPlayer2D.new()
				sfx.stream = stream
				sfx.bus = "Master"
				parent.add_child(sfx)
				sfx.global_position = global_position
				sfx.play()
				sfx.finished.connect(sfx.queue_free)
	get_tree().create_timer(0.6).timeout.connect(func() -> void:
		if is_instance_valid(explosion):
			explosion.queue_free())
	queue_free()
