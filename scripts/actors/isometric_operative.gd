class_name IsometricOperative
extends CyberShogun
## Isometric mission controller that reuses CyberShogun's profile, shield, health and combat
## signals. Twin-stick movement replaces the platformer movement only in the top-down scene.
## Port of IsometricOperative.cs.

var _primary_requested := false
var _ability_requested := false
var _dash_requested := false
var _query_shape: CircleShape2D
var _aim_direction := Vector2.RIGHT
var _move_direction := Vector2.ZERO
var _ability_cooldown_remaining := 0.0
var _dash_remaining := 0.0
var _attack_animation_remaining := 0.0
var _using_gamepad_aim := false
var _ability_cooldown := 5.5


## Read-only attack direction, used by aiming and encounter tests.
func aim_direction() -> Vector2:
	return _aim_direction


## Read-only remaining time on the signature ability.
func ability_cooldown_remaining() -> float:
	return _ability_cooldown_remaining


## Installs isometric controls, enables visible mouse aim and prepares spatial hit queries.
func _ready() -> void:
	InputActionDefaults.initialize()
	# CyberShogun's ready loads the operative's frames (or an invisible placeholder) before idle plays.
	super._ready()
	operative_profile_changed.connect(_apply_mission_character_art)
	_apply_mission_character_art(active_profile)
	external_respawn = true
	_query_shape = CircleShape2D.new()
	_query_shape.radius = 52.0
	scale = Vector2.ONE
	sprite2d.scale = Vector2(0.48, 0.48)
	queue_redraw()


## Uses the operative's SpriteCook frames, the same as every other mission.
func _apply_mission_character_art(profile: OperativeProfile) -> void:
	sprite2d.sprite_frames = OperativeVisuals.load_frames(profile.display_name)
	sprite2d.play("idle")


## Uses the shared deliberate-device detector for aim, independent of prompt style overrides.
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		prompts.call("observe_input", event)
		_using_gamepad_aim = bool(prompts.get("using_controller"))


## Queues only gameplay events that UI controls have not consumed.
func _unhandled_input(input: InputEvent) -> void:
	# Godot copies every touch into an emulated left click, and iso_primary_attack is bound to the
	# left mouse button on any device, so a tap on the ground would attack. On a touchscreen the
	# on-screen Attack button is the way to attack.
	if input is InputEventMouse and input.device == InputEvent.DEVICE_ID_EMULATION:
		return
	if _is_gameplay_press(input, "iso_primary_attack"):
		_primary_requested = true
	if _is_gameplay_press(input, "iso_special_ability"):
		_ability_requested = true
	if _is_gameplay_press(input, "iso_dash"):
		_dash_requested = true


## Accepts trigger threshold crossings once instead of repeating on every held-axis event.
static func _is_gameplay_press(input: InputEvent, action: String) -> bool:
	return InputActionDefaults.matches(input, action) and (not (input is InputEventJoypadMotion) or Input.is_action_just_pressed(action))


## Replaces gravity and jump with normalised top-down movement and combat.
func _handle_alternate_movement(delta: float) -> bool:
	_ability_cooldown_remaining = maxf(0.0, _ability_cooldown_remaining - delta)
	_dash_remaining = maxf(0.0, _dash_remaining - delta)
	_attack_animation_remaining = maxf(0.0, _attack_animation_remaining - delta)
	_move_direction = Input.get_vector("iso_move_left", "iso_move_right", "iso_move_up", "iso_move_down")
	var stick_aim := Input.get_vector("iso_aim_left", "iso_aim_right", "iso_aim_up", "iso_aim_down")
	if _using_gamepad_aim and stick_aim.length_squared() > 0.09:
		_aim_direction = stick_aim.normalized()
	elif TouchControls.is_active():
		# Touches move the emulated mouse onto the buttons, so on-screen controls aim where the
		# operative walks, keeping the last direction while standing still.
		if _move_direction.length_squared() > 0.04:
			_aim_direction = _move_direction.normalized()
	elif not _using_gamepad_aim:
		var mouse_direction := get_global_mouse_position() - global_position
		if mouse_direction.length_squared() > 16.0:
			_aim_direction = mouse_direction.normalized()
	if _dash_remaining > 0.0:
		velocity = _aim_direction * active_profile.dash_speed
	else:
		velocity = _move_direction * active_profile.move_speed
	move_and_slide()
	if sprite2d.sprite_frames != null and _dash_remaining <= 0.0 and _attack_animation_remaining <= 0.0:
		var animation := "running" if _move_direction.length_squared() > 0.02 else "default"
		if sprite2d.sprite_frames.has_animation(animation) and sprite2d.animation != animation:
			sprite2d.play(animation)
		sprite2d.flip_h = _aim_direction.x < -0.15
	if _primary_requested:
		_attack_animation_remaining = 0.24
		if sprite2d.sprite_frames != null and sprite2d.sprite_frames.has_animation("sword_attack"):
			sprite2d.play("sword_attack")
		_perform_strike(_aim_direction * 54.0, 56.0, active_profile.melee_primary_damage)
	if _ability_requested:
		_use_signature_ability()
	if _dash_requested and dash_cooldown_timer <= 0.0:
		_start_dash_cooldown()
		_dash_remaining = 0.16
		velocity = _aim_direction * active_profile.dash_speed
		if sprite2d.sprite_frames != null and sprite2d.sprite_frames.has_animation("blade_dash"):
			sprite2d.play("blade_dash")
		action_executed.emit("dash")
	_primary_requested = false
	_ability_requested = false
	_dash_requested = false
	queue_redraw()
	return true


## Restarts mission-local action timing after a checkpoint respawn.
func reset_isometric_transient_state() -> void:
	_primary_requested = false
	_ability_requested = false
	_dash_requested = false
	_ability_cooldown_remaining = 0.0
	_dash_remaining = 0.0
	_attack_animation_remaining = 0.0
	_aim_direction = Vector2.RIGHT
	velocity = Vector2.ZERO
	queue_redraw()


## Draws a subtle directional reticle so mouse and stick aim are readable.
func _draw() -> void:
	var color: Color = active_profile.theme_color if active_profile != null else Color("#40edff")
	draw_line(Vector2.ZERO, _aim_direction * 74.0, Color(color, 0.65), 3.0, true)
	draw_arc(_aim_direction * 88.0, 8.0, 0.0, TAU, 20, color, 2.0, true)


## Runs the profile's signature ability with a distinct shape and effect.
func _use_signature_ability() -> void:
	if _ability_cooldown_remaining > 0.0:
		return
	_ability_cooldown_remaining = _ability_cooldown
	_attack_animation_remaining = 0.3
	if sprite2d.sprite_frames.has_animation("karate_attack"):
		sprite2d.play("karate_attack")
	var op := active_profile.display_name
	if op == "Mirage Blade":
		global_position += _aim_direction * 145.0
		_perform_strike(_aim_direction * 58.0, 116.0, active_profile.melee_primary_damage * 1.8)
	elif op == "Apex Titan" or op == "Aura Phoenicia":
		_perform_strike(Vector2.ZERO, 150.0 if op == "Apex Titan" else 170.0, active_profile.melee_secondary_damage * 1.8)
	elif op == "Oceanus":
		_perform_strike(_aim_direction * 112.0, 82.0, active_profile.melee_primary_damage * 1.9)
	else:
		_perform_strike(_aim_direction * 72.0, 106.0 if op == "Surya Prime" else 82.0, active_profile.melee_primary_damage * 1.8)
	action_executed.emit(active_profile.primary_ability_name)


## Hits each enemy or destructible objective inside an aimed circle once, with a small knockback.
func _perform_strike(offset: Vector2, radius: float, damage: float) -> void:
	if not is_inside_tree():
		return
	_query_shape.radius = radius
	var query := PhysicsShapeQueryParameters2D.new()
	query.shape = _query_shape
	query.transform = Transform2D(0.0, global_position + offset)
	query.collision_mask = 4
	query.collide_with_areas = true
	query.collide_with_bodies = true
	query.exclude = [get_rid()]
	var hit := {}
	for result in get_world_2d().direct_space_state.intersect_shape(query, 24):
		var target := result["collider"] as Node
		if target is Area2D:
			target = target.get_parent()
		if target == null or target == self:
			continue
		if not (target.has_method("take_damage") or target.has_method("TakeDamage")):
			continue
		if hit.has(target.get_instance_id()):
			continue
		hit[target.get_instance_id()] = true
		CyberShogun._call_either(target, "take_damage", [damage])
		if target is CharacterBody2D:
			var knockback: Vector2 = (target as CharacterBody2D).global_position - global_position
			if knockback.length_squared() > 0.001:
				(target as CharacterBody2D).velocity += knockback.normalized() * 125.0
		register_hit()
		attack_landed.emit("primary")
