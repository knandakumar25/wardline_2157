class_name CyberShogun
extends BaseCharacter
## The playable operative controller: sword, karate and blade-dash combat, shields and health,
## combos, melee hit checks, the signature abilities (parry, douse, slam, resonate, phase, bulwark),
## squad swapping, wall slide and wall jump. Port of CyberShogun.cs.
##
## Damage and gate calls reach other nodes by snake_case name through [method _call_either].

## Reports an executed move; a hit signal is emitted separately after collision checks.
signal action_executed(action: String)
## Reports the attack type that actually damaged a target.
signal attack_landed(action: String)
signal health_changed(current_health: float, max_health: float, current_shield: float, max_shield: float)
signal dash_cooldown_updated(remaining: float, max_duration: float)
signal combo_changed(combo_count: int)
signal player_defeated
signal operative_profile_changed(profile: OperativeProfile)
## Raised when the signature ability fires; the argument is its tag (see [LevelCatalog]).
signal ability_used(tag: String)
## Raised when a parry deflects an attack; the argument is the attacker that was hit back.
signal parry_deflected(source: Node2D)

const COMBO_WINDOW := 2.0
## Seconds a swap locks out further swaps, so swapping cannot dodge or reset cooldowns.
const SWAP_COOLDOWN_SECONDS := 1.0

## Training owns checkpoint recovery instead of campaign scene reloads.
@export var external_respawn: bool = false
@export var operative_name: String = "Cyber Shogun"
@export var max_health: float = 100.0
@export var max_shield: float = 50.0
@export var dash_cooldown: float = 1.0

## Current attack identity for visuals and collision-confirmed lessons.
var active_action: String = "idle"
var active_profile: OperativeProfile = OperativeRegistry.get_profile("Cyber Shogun")
var current_health: float = 100.0
var current_shield: float = 50.0
var dash_cooldown_timer: float = 0.0
var combo_count: int = 0
var combo_timer: float = 0.0
## Seconds until the signature ability can fire again (the melee strike itself is never gated).
var ability_cooldown_timer: float = 0.0
## Remaining swap lockout in seconds.
var swap_cooldown_timer: float = 0.0

var _action_remaining := 0.0
var _wall_push_remaining := 0.0
var _wall_push_velocity := 0.0
var _dash_hits: Dictionary = {}
var _parry_remaining := 0.0
var _phase_remaining := 0.0
var _bulwark_remaining := 0.0
var _invulnerability_timer := 0.0
var _shield_regen_cooldown := 0.0
var _is_attacking := false
var _attack_pressed := false
var _q_pressed := false
var _dash_pressed := false
var _attack_area: Area2D
var _aura_light: PointLight2D
var _slash_player: AudioStreamPlayer2D
var _clash_player: AudioStreamPlayer2D
var _dash_player: AudioStreamPlayer2D
var _shield_player: AudioStreamPlayer2D

## Tag of the active operative's signature ability (parry, douse, slam, resonate, phase, bulwark).
var ability_tag: String:
	get: return OperativeRoster.ability_tag_of(active_profile.display_name)
## +1 when facing right, -1 when facing left.
var facing_sign: float:
	get: return -1.0 if sprite2d != null and sprite2d.flip_h else 1.0
## True while Kinetic Parry would deflect an incoming attack.
var is_parrying: bool:
	get: return _parry_remaining > 0.0
## True during Phase Blink: hazards and beams pass through the operative.
var is_phased: bool:
	get: return _phase_remaining > 0.0
## True during Solar Bulwark: hazards and ranged attacks are absorbed.
var is_bulwarked: bool:
	get: return _bulwark_remaining > 0.0


## Calls [param snake] on a node when it has that method; false when it does not (a duck-typed call, so
## damage and gate calls work against any actor). The name is kept from the C# period, when it also tried
## the PascalCase method name.
static func _call_either(target: Object, snake: String, args: Array = []) -> bool:
	if target.has_method(snake):
		target.callv(snake, args)
		return true
	return false


## Sets up combat, audio and the selected operative profile.
func _ready() -> void:
	super._ready()
	# Achievements: a new run starts with no damage taken, and each parry counts toward Parry Master.
	GameAchievements.run_started()
	parry_deflected.connect(func(_source: Node2D) -> void: GameAchievements.parry_landed())
	# Platformer wall sliding must not inherit the floor-block-on-wall latch.
	floor_block_on_wall = false
	_attack_area = get_node_or_null("AttackArea")
	_setup_audio()
	var selected := operative_name
	if is_inside_tree():
		var global := get_node_or_null("/root/Global")
		if global != null:
			var chosen := str(global.get("selected_character"))
			if not chosen.strip_edges().is_empty():
				selected = chosen
	apply_operative_profile(selected)


## Applies an operative by name or by [OperativeProfile]: stats, passives, mobility and aura.
func apply_operative_profile(profile_or_name: Variant) -> void:
	var profile: OperativeProfile = profile_or_name if profile_or_name is OperativeProfile else OperativeRegistry.get_profile(str(profile_or_name))
	active_profile = profile if profile != null else OperativeRegistry.get_profile("Cyber Shogun")
	operative_name = active_profile.display_name
	max_health = active_profile.max_health
	current_health = max_health
	max_shield = active_profile.max_shield
	current_shield = max_shield
	speed = active_profile.move_speed
	jump_velocity = active_profile.jump_velocity
	dash_cooldown = active_profile.dash_cooldown
	dash_cooldown_timer = 0.0
	if sprite2d != null:
		sprite2d.sprite_frames = OperativeVisuals.load_frames(active_profile.display_name)
		sprite2d.scale = Vector2(0.37, 0.37)
		sprite2d.modulate = Color.WHITE
		if is_inside_tree():
			sprite2d.play("idle")
	_update_aura_light()
	operative_profile_changed.emit(active_profile)
	health_changed.emit(current_health, max_health, current_shield, max_shield)
	dash_cooldown_updated.emit(0.0, dash_cooldown)


## Creates or recolours the operative aura inside an active scene.
func _update_aura_light() -> void:
	if not is_inside_tree():
		return
	if _aura_light == null:
		_aura_light = get_node_or_null("OperativeAuraLight")
		if _aura_light == null:
			_aura_light = PointLight2D.new()
			_aura_light.name = "OperativeAuraLight"
			_aura_light.position = Vector2(0, 10)
			_aura_light.energy = 0.85
			_aura_light.texture_scale = 1.4
			var gradient := Gradient.new()
			gradient.add_point(0.0, Color(1, 1, 1, 1))
			gradient.add_point(1.0, Color(1, 1, 1, 0))
			var texture := GradientTexture2D.new()
			texture.gradient = gradient
			texture.width = 64
			texture.height = 64
			texture.fill = GradientTexture2D.FILL_RADIAL
			texture.fill_from = Vector2(0.5, 0.5)
			texture.fill_to = Vector2(0.5, 0.0)
			_aura_light.texture = texture
			add_child(_aura_light)
	if _aura_light != null and active_profile != null:
		_aura_light.color = active_profile.theme_color


## Loads the shared combat sound effects.
func _setup_audio() -> void:
	_slash_player = _create_sfx_player("res://assets/audio/sfx/katana_slash.wav", -2.0)
	_clash_player = _create_sfx_player("res://assets/audio/sfx/blade_clash.wav", 0.0)
	_dash_player = _create_sfx_player("res://assets/audio/sfx/blade_dash.wav", -1.0)
	_shield_player = _create_sfx_player("res://assets/audio/sfx/shield_hit.wav", 0.0)


## Creates a child sound player only when its resource exists.
func _create_sfx_player(path: String, volume_db: float = 0.0) -> AudioStreamPlayer2D:
	if not ResourceLoader.exists(path):
		return null
	var stream := load(path) as AudioStream
	if stream == null:
		return null
	var player := AudioStreamPlayer2D.new()
	player.stream = stream
	player.volume_db = volume_db
	player.bus = "Master"
	add_child(player)
	return player


## Queues keyboard and controller combat requests for the physics tick; mouse events never queue combat.
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		prompts.call("observe_input", event)
	if event is InputEventMouse:
		return
	if InputActionDefaults.matches(event, "squad_previous"):
		cycle_operative(-1)
		return
	if InputActionDefaults.matches(event, "squad_next"):
		cycle_operative(1)
		return
	for slot in OperativeRoster.ROSTER_ORDER.size():
		if InputActionDefaults.matches(event, "squad_slot_%d" % (slot + 1)):
			swap_operative(OperativeRoster.ROSTER_ORDER[slot])
			return
	if InputActionDefaults.matches(event, "attack"):
		_attack_pressed = true
	elif InputActionDefaults.matches(event, "karate"):
		_q_pressed = true
	elif InputActionDefaults.matches(event, "dash"):
		_dash_pressed = true


## Updates combat timers, shield recovery, physics and wall mobility.
func _physics_process(delta: float) -> void:
	swap_cooldown_timer = maxf(0.0, swap_cooldown_timer - delta)
	ability_cooldown_timer = maxf(0.0, ability_cooldown_timer - delta)
	if _parry_remaining > 0.0:
		_parry_remaining -= delta
	if _phase_remaining > 0.0:
		_phase_remaining -= delta
		if _phase_remaining <= 0.0:
			_set_ghost_look(false)
	if _bulwark_remaining > 0.0:
		_bulwark_remaining -= delta
		if _bulwark_remaining <= 0.0:
			_set_ghost_look(false)
	if _action_remaining > 0.0:
		_action_remaining -= delta
		if _action_remaining <= 0.0:
			_is_attacking = false
			active_action = "idle"
			# Only zero horizontal velocity on the ground; in the air keep momentum for smooth jump arcs.
			if is_on_floor():
				velocity.x = 0.0
	_wall_push_remaining = maxf(0.0, _wall_push_remaining - delta)
	if dash_cooldown_timer > 0.0:
		dash_cooldown_timer = maxf(0.0, dash_cooldown_timer - delta)
		dash_cooldown_updated.emit(dash_cooldown_timer, dash_cooldown)
	_invulnerability_timer = maxf(0.0, _invulnerability_timer - delta)
	if combo_timer > 0.0:
		combo_timer = maxf(0.0, combo_timer - delta)
		if combo_timer <= 0.0 and combo_count > 0:
			combo_count = 0
			combo_changed.emit(0)
	# Passive shield regeneration (operative synergy).
	if _shield_regen_cooldown > 0.0:
		_shield_regen_cooldown = maxf(0.0, _shield_regen_cooldown - delta)
	elif current_shield < max_shield and current_health > 0.0 and active_profile != null:
		current_shield = minf(max_shield, current_shield + active_profile.shield_regen_rate * delta)
		health_changed.emit(current_health, max_health, current_shield, max_shield)
	# Alternate mission controllers reuse this class's health, shield and profile systems; returning
	# here keeps their movement independent from platform gravity and wall logic.
	if _handle_alternate_movement(delta):
		return
	var was_grounded := is_on_floor()
	super._physics_process(delta)
	if was_grounded and velocity.y < 0.0:
		action_executed.emit("jump")
	if active_action == "dash":
		_perform_melee_hit_check(active_profile.melee_primary_damage * 1.15, Vector2(-28 if sprite2d.flip_h else 28, 0))
	# Wall slide and wall jump.
	if is_inside_tree() and not is_on_floor() and is_on_wall():
		if velocity.y > 0.0:
			velocity.y = minf(velocity.y, 140.0)
			action_executed.emit("wall_slide")
		if Input.is_action_just_pressed("jump"):
			var normal := get_wall_normal()
			if normal.length_squared() > 0.01:
				velocity = Vector2(normal.x * 380.0, jump_velocity * 0.85)
				_wall_push_remaining = 0.18
				_wall_push_velocity = normal.x * 380.0
				action_executed.emit("wall_jump")
				if jump_sound != null:
					jump_sound.play()
				if _dash_player != null:
					_dash_player.play()


## Lets a specialised mission controller replace platform movement for this tick.
func _handle_alternate_movement(_delta: float) -> bool:
	return false


## Starts the profile's dash cooldown and notifies HUD listeners.
func _start_dash_cooldown() -> void:
	dash_cooldown_timer = dash_cooldown
	dash_cooldown_updated.emit(dash_cooldown_timer, dash_cooldown)


## Starts combat actions (blade dash, sword strike, karate plus signature) on the ground and in the
## air, keeping a short outward impulse after wall jumps. True when an action or wall push owns this frame.
func _handle_special_actions() -> bool:
	if _wall_push_remaining > 0.0:
		velocity.x = _wall_push_velocity
		return true
	if sprite2d == null:
		sprite2d = get_node_or_null("Sprite2D")
	var frames: SpriteFrames = sprite2d.sprite_frames if sprite2d != null else null
	var flipped := sprite2d != null and sprite2d.flip_h
	var dir := -1.0 if flipped else 1.0
	if not _is_attacking:
		# 1. Blade dash (Shift / C / pad RB) with its cooldown.
		if _dash_pressed and dash_cooldown_timer <= 0.0 and (frames == null or frames.has_animation("blade_dash")):
			_dash_pressed = false
			_start_dash_cooldown()
			var theme: Color = active_profile.theme_color if active_profile != null else Color(0, 0.94, 1, 1)
			var primary: float = active_profile.melee_primary_damage if active_profile != null else 35.0
			var dash_speed: float = active_profile.dash_speed if active_profile != null else 800.0
			# In the air, suspend downward momentum at the start for a snappy horizontal dash.
			velocity = Vector2(dir * dash_speed, velocity.y if is_on_floor() else 0.0)
			_start_action("dash", 0.24)
			GameAchievements.dashed(active_profile.display_name if active_profile != null else operative_name)
			if is_inside_tree() and sprite2d != null:
				sprite2d.play("blade_dash")
			if is_inside_tree() and _dash_player != null:
				_dash_player.play()
			_spawn_slash_vfx(Vector2(dir * 24.0, 0.0), theme)
			_perform_melee_hit_check(primary * 1.15, Vector2(dir * 28.0, 0.0))
			return true
		# 2. Sword attack.
		if _attack_pressed and (frames == null or frames.has_animation("sword_attack")):
			_attack_pressed = false
			# Grounded swings anchor the operative; aerial swings keep jump momentum.
			if is_on_floor():
				velocity.x = 0.0
			_start_action("primary", 0.36)
			if is_inside_tree() and sprite2d != null:
				sprite2d.play("sword_attack")
			if is_inside_tree() and _slash_player != null:
				_slash_player.play()
			var theme2: Color = active_profile.theme_color if active_profile != null else Color(0.1, 0.85, 1, 0.95)
			var primary2: float = active_profile.melee_primary_damage if active_profile != null else 35.0
			_spawn_slash_vfx(Vector2(dir * 20.0, -4.0), theme2)
			_perform_melee_hit_check(primary2, Vector2(dir * 26.0, 0.0))
			return true
		# 3. Karate strike plus the signature ability.
		if _q_pressed and (frames == null or frames.has_animation("karate_attack")):
			_q_pressed = false
			if is_on_floor():
				velocity.x = 0.0
			_start_action("secondary", 0.36)
			if is_inside_tree() and sprite2d != null:
				sprite2d.play("karate_attack")
			if is_inside_tree() and _slash_player != null:
				_slash_player.play()
			var theme3: Color = active_profile.theme_color.lightened(0.2) if active_profile != null else Color(1, 0.2, 0.5, 0.9)
			var secondary: float = active_profile.melee_secondary_damage if active_profile != null else 25.0
			_spawn_slash_vfx(Vector2(dir * 16.0, 0.0), theme3)
			_perform_melee_hit_check(secondary, Vector2(dir * 20.0, 0.0))
			trigger_signature_ability()
			return true
	# Clear stale input flags that were not consumed.
	_dash_pressed = false
	_attack_pressed = false
	_q_pressed = false
	return _is_attacking


## Simulates a primary katana strike input (tests and scripted sequences).
func perform_primary_attack() -> void:
	_attack_pressed = true
	_handle_special_actions()


## Simulates a secondary karate / signature strike input (tests and scripted actions).
func perform_secondary_attack() -> void:
	_q_pressed = true
	_handle_special_actions()


## Simulates a blade dash input (tests and scripted dashes).
func perform_blade_dash() -> void:
	_dash_pressed = true
	_handle_special_actions()


## Starts a physics-timed action independently of artwork frame counts.
func _start_action(action: String, duration: float) -> void:
	active_action = action
	_is_attacking = true
	_action_remaining = duration
	_dash_hits.clear()
	action_executed.emit(action)


## Queries the current hitbox transform (no stale overlap caches, no duplicate hits) and damages whatever it overlaps.
func _perform_melee_hit_check(damage: float, offset: Vector2) -> void:
	if _attack_area == null or not is_inside_tree():
		return
	_attack_area.position = offset
	var shape_node: CollisionShape2D = _attack_area.get_node("CollisionShape2D")
	var query := PhysicsShapeQueryParameters2D.new()
	query.shape = shape_node.shape
	query.transform = shape_node.global_transform
	query.collide_with_areas = true
	query.collide_with_bodies = true
	query.collision_mask = _attack_area.collision_mask
	query.exclude = [get_rid()]
	var seen := {}
	var hit := false
	for result in get_world_2d().direct_space_state.intersect_shape(query):
		var target := result["collider"] as Node
		if target is Area2D:
			target = target.get_parent()
		if target == null or target == self:
			continue
		if not (target.has_method("take_damage")):
			continue
		var id := target.get_instance_id()
		if seen.has(id):
			continue
		seen[id] = true
		if active_action == "dash":
			if _dash_hits.has(id):
				continue
			_dash_hits[id] = true
		_call_either(target, "take_damage", [damage])
		hit = true
	if hit:
		if _clash_player != null:
			_clash_player.play()
		register_hit()
		attack_landed.emit(active_action)


## Fires the active operative's signature ability (bound to Q with the secondary strike): starts its
## effect, notifies matching [AbilityGate]s in range and sets a cooldown. Nothing happens on cooldown
## or when the operative has no ability tag.
func trigger_signature_ability() -> void:
	var tag := ability_tag
	if tag == "" or ability_cooldown_timer > 0.0:
		return
	match tag:
		LevelCatalog.PARRY: ability_cooldown_timer = 1.2
		LevelCatalog.DOUSE: ability_cooldown_timer = 2.0
		LevelCatalog.SLAM: ability_cooldown_timer = 2.5
		LevelCatalog.RESONATE: ability_cooldown_timer = 2.5
		LevelCatalog.PHASE: ability_cooldown_timer = 2.0
		_: ability_cooldown_timer = 3.0
	match tag:
		LevelCatalog.PARRY:
			_parry_remaining = 0.45
		LevelCatalog.PHASE:
			_phase_remaining = 0.8
			_set_ghost_look(true)
			_blink_forward(180.0)
		LevelCatalog.BULWARK:
			_bulwark_remaining = 1.4
			_set_ghost_look(true)
	# Gates only care about the tag and where / which way it was used.
	if is_inside_tree():
		for node in get_tree().get_nodes_in_group("ability_gates"):
			_call_either(node, "receive_ability", [tag, global_position, facing_sign])
	ability_used.emit(tag)


## Teleports up to [param distance] px forward, stopping short of walls (Phase Blink).
func _blink_forward(distance: float) -> void:
	var d := distance
	while d >= 24.0:
		var motion := Vector2(facing_sign * d, 0.0)
		if not test_move(global_transform, motion):
			global_position += motion
			return
		d -= 24.0


## Tints the sprite translucent while an intangible or shielded ability window is active.
func _set_ghost_look(on: bool) -> void:
	if sprite2d != null:
		sprite2d.modulate = Color(0.6, 1.0, 1.0, 0.55) if on else Color.WHITE


## Cycles mission-available operatives (excluding deployed support such as Surya at the Mission 5
## queue). False when nothing changed.
func cycle_operative(direction: int) -> bool:
	var list := OperativeRoster.current().available()
	if list.size() <= 1:
		return false
	var index := list.find(active_profile.display_name)
	var next := posmod(index + signi(direction), list.size())
	return swap_operative(list[next])


## Switches to an unlocked, mission-available squad member without interrupting movement. The squad
## shares one health and shield ratio (so swapping never heals), a running dash cooldown carries
## over and a short lockout applies. Refused while locked out, attacking, defeated, or when the
## operative is locked or already active. True when the swap happened.
func swap_operative(operative: String) -> bool:
	var roster := OperativeRoster.current()
	var target := OperativeRoster.normalize(operative)
	if target == active_profile.display_name or not roster.is_available(target):
		return false
	if swap_cooldown_timer > 0.0 or _is_attacking or current_health <= 0.0 or not is_moving:
		return false
	var health_ratio := current_health / max_health if max_health > 0.0 else 1.0
	var shield_ratio := current_shield / max_shield if max_shield > 0.0 else 1.0
	var dash_remaining := dash_cooldown_timer
	roster.set_active(target)
	apply_operative_profile(target)
	# apply_operative_profile fills health and shield and clears the dash cooldown; restore the carried values.
	current_health = maxf(1.0, health_ratio * max_health)
	current_shield = shield_ratio * max_shield
	dash_cooldown_timer = minf(dash_remaining, dash_cooldown)
	swap_cooldown_timer = SWAP_COOLDOWN_SECONDS
	health_changed.emit(current_health, max_health, current_shield, max_shield)
	dash_cooldown_updated.emit(dash_cooldown_timer, dash_cooldown)
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.set("selected_character", target)
	if is_inside_tree() and sprite2d != null:
		# A quick bright flash sells the swap and hides the sprite change.
		sprite2d.modulate = Color(2.2, 2.2, 2.6, 1.0)
		create_tween().tween_property(sprite2d, "modulate", Color.WHITE, 0.25)
	return true


## Resets transient combat and protection windows at a checkpoint without changing the operative or saves.
func reset_at_checkpoint(at: Vector2) -> void:
	position = at
	velocity = Vector2.ZERO
	is_moving = true
	_is_attacking = false
	_attack_pressed = false
	_q_pressed = false
	_dash_pressed = false
	_action_remaining = 0.0
	_wall_push_remaining = 0.0
	_invulnerability_timer = 0.0
	_shield_regen_cooldown = 0.0
	# Recovery starts a fresh action window; abandoned protection must never count as a new crossing.
	ability_cooldown_timer = 0.0
	_parry_remaining = 0.0
	_phase_remaining = 0.0
	_bulwark_remaining = 0.0
	dash_cooldown_timer = 0.0
	combo_timer = 0.0
	combo_count = 0
	active_action = "idle"
	_dash_hits.clear()
	heal(max_health, max_shield)
	sprite2d.flip_h = false
	sprite2d.modulate = Color.WHITE
	if is_inside_tree():
		sprite2d.play("idle")


## Registers a successful melee strike, incrementing the combo.
func register_hit() -> void:
	combo_count += 1
	combo_timer = COMBO_WINDOW
	combo_changed.emit(combo_count)


## Receives incoming damage: the shield drains before health, mitigated by the operative's armour passive.
func take_damage(damage: float, knockback: Vector2 = Vector2.ZERO) -> void:
	take_damage_from(damage, knockback, null)


## Damage entry point for attacks that know their attacker (sentry beams, missiles). A non-null
## [param source] marks the hit as ranged: Kinetic Parry can reflect it and Phase Blink cannot ignore it.
func take_damage_from(damage: float, knockback: Vector2, source: Node) -> void:
	if _invulnerability_timer > 0.0 or not is_moving or current_health <= 0.0:
		return
	# Attacks that name a source (sentry beams, missiles) are "ranged"; sourceless damage comes from
	# environmental hazards (lasers, surge floors, vents).
	var ranged := source != null
	if is_phased and not ranged:
		return # Phase Blink slips through hazards
	if is_bulwarked:
		return # Solar Bulwark absorbs hazards and ranged fire
	if is_parrying and ranged:
		# Kinetic Parry throws ranged attacks back.
		if source.has_method("reflect"):
			# Reflect the owned projectile itself so counterfire returns to its launcher.
			_call_either(source, "reflect")
			if source is Node2D:
				parry_deflected.emit(source)
		elif source is Node2D:
			if source.has_method("take_damage"):
				_call_either(source, "take_damage", [35.0])
			parry_deflected.emit(source)
		_invulnerability_timer = 0.2
		return
	_shield_regen_cooldown = 3.0 # delay shield regeneration after damage
	GameAchievements.player_damaged()
	var mitigation: float = active_profile.damage_reduction if active_profile != null else 0.0
	var net := damage * (1.0 - mitigation)
	if current_shield > 0.0:
		if is_inside_tree() and _shield_player != null:
			_shield_player.play()
		var absorbed := minf(current_shield, net)
		current_shield -= absorbed
		net -= absorbed
	if net > 0.0:
		current_health = maxf(0.0, current_health - net)
	_invulnerability_timer = 0.5
	if knockback.length_squared() > 0.0:
		velocity += knockback * (1.0 - mitigation * 0.7)
	health_changed.emit(current_health, max_health, current_shield, max_shield)
	_flash_hurt_vfx()
	if current_health <= 0.0:
		_die()


## Heals health and shield.
func heal(health_amount: float, shield_amount: float = 0.0) -> void:
	current_health = minf(max_health, current_health + health_amount)
	current_shield = minf(max_shield, current_shield + shield_amount)
	health_changed.emit(current_health, max_health, current_shield, max_shield)


## Briefly highlights damage on the character.
func _flash_hurt_vfx() -> void:
	if sprite2d == null:
		return
	sprite2d.modulate = Color(3.0, 0.3, 0.3, 1.0)
	if is_inside_tree():
		create_tween().tween_property(sprite2d, "modulate", Color.WHITE, 0.22)
	else:
		sprite2d.modulate = Color.WHITE


## Signals defeat. Training recovers locally; the campaign reloads the scene after 0.8 s.
func _die() -> void:
	stop_movement()
	player_defeated.emit()
	if external_respawn or not is_inside_tree():
		return
	get_tree().create_timer(0.8).timeout.connect(func() -> void:
		if is_inside_tree():
			get_tree().reload_current_scene())


## Spawns a lightweight neon plasma slash particle burst for attacks and dashes.
func _spawn_slash_vfx(offset: Vector2, color: Color) -> void:
	if not is_inside_tree():
		return
	var particles := CPUParticles2D.new()
	particles.position = offset
	particles.amount = 14
	particles.lifetime = 0.25
	particles.one_shot = true
	particles.explosiveness = 0.92
	particles.spread = 45.0
	particles.initial_velocity_min = 140.0
	particles.initial_velocity_max = 280.0
	particles.color = color
	particles.gravity = Vector2(0, 50)
	particles.scale = Vector2(1.5, 1.5)
	particles.direction = Vector2(-1.0 if (sprite2d != null and sprite2d.flip_h) else 1.0, -0.15)
	add_child(particles)
	particles.emitting = true
	# Checkpoint changes can free the owner before this short timer fires.
	get_tree().create_timer(0.35).timeout.connect(func() -> void:
		if is_instance_valid(self) and is_instance_valid(particles) and particles.is_inside_tree():
			particles.queue_free())
