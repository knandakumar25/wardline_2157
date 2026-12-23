class_name AegisBossController
extends Node2D
## Opt-in fortress combat sequence for the Vanguard-X boss in Shattered Aegis: aim, missile volley,
## marked floor strike, optional pylon lockdown, then a five-second melee recovery. A standalone
## Vanguard-X keeps its original behaviour and HUD signal contract.

## Mission controlling attempt lifetime and speech (needs gameplay_suspended, player,
## add_boss_projectile(missile, pos), add_arena_device(device), queue_beat(id)).
var mission: Node
## The armoured missile mech (CyberBossMech2D).
var boss: Node2D
## Three fixed health phases, split at 200 and 100 HP.
var phase: int = 1
## Current attack state: aim, missiles, warning, strike, lockdown, recovery or offline.
var stage: String = "aim"

var _pylons: Array[AegisDevice] = []
var _missiles: Array[CyberBossMissile2D] = []
var _clock := 0.0
var _marked_x := 0.0
var _strike_cooldown := 0.0
var _exposure_x := 0.0
var _aim := Vector2.ZERO
var _lane := 0


## True during the melee recovery when no pylon shields the core.
func is_exposed() -> bool:
	return stage == "recovery" and not is_shielded()


## True from phase 2 while any arena pylon is still online.
func is_shielded() -> bool:
	if phase < 2:
		return false
	for p in _pylons:
		if not p.is_offline:
			return true
	return false


## Ticks from the boss's physics callback, respecting mission pause and recovery boundaries.
func tick(delta: float) -> void:
	if mission.gameplay_suspended or boss.is_dying:
		return
	_clock += delta
	var player_pos: Vector2 = mission.player.global_position
	boss.global_position = Vector2(_exposure_x if is_exposed() else clampf(player_pos.x + 150.0, 21900.0, 24100.0),
		515.0 if is_exposed() else 310.0)
	match stage:
		"aim":
			_aim = player_pos - boss.global_position
			if _clock >= 1.1:
				_volley()
				_set_stage("missiles")
		"missiles":
			# End the volley completely before marking a floor strike: no missile/strike overlap.
			if _clock >= 1.7:
				clear_projectiles()
				_mark_strike()
		"warning":
			if _clock >= 1.05:
				_strike_cooldown = 0.0
				_set_stage("strike")
		"strike":
			_strike_cooldown -= delta
			if _strike_cooldown <= 0.0 and absf(player_pos.x - _marked_x) < 210.0 and player_pos.y > 390.0:
				mission.player.take_damage(28.0)
				_strike_cooldown = 0.4
			if _clock >= 0.3:
				_set_stage("lockdown" if is_shielded() else "recovery")
		"lockdown":
			if not is_shielded():
				_set_stage("recovery")
			elif _clock >= 1.2:
				_mark_strike()
		"recovery":
			if _clock >= 5.0:
				_set_stage("aim")
	queue_redraw()


## Snapshots one marked lane; most of the broad arena stays safe with ordinary movement.
func _mark_strike() -> void:
	if is_shielded():
		_lane += 1
		_marked_x = 22500.0 if _lane % 2 == 0 else 23700.0
	else:
		_marked_x = clampf(mission.player.global_position.x, 21700.0, 24300.0)
	_set_stage("warning")


## Locks an aimed missile (phase three: a three-way spread) after the visible aim warning.
func _volley() -> void:
	var heading := _aim.normalized() if _aim.length_squared() > 0.0 else Vector2.LEFT
	var angles: Array[float] = []
	angles.assign([-0.25, 0.0, 0.25] if phase == 3 else [0.0])
	for angle in angles:
		var missile: CyberBossMissile2D = (load("res://scenes/gameplay/cyber_boss_missile_2d.tscn") as PackedScene).instantiate()
		missile.owning_boss = boss
		missile.direction = heading.rotated(angle)
		mission.add_boss_projectile(missile, boss.global_position)
		_missiles.append(missile)


## Filters shielded hits and clamps health at each phase boundary; a reflected projectile is valid
## counterfire outside recovery. Returns the new health.
func resolve_damage(health: float, damage: float, reflected: bool = false) -> float:
	if damage <= 0.0 or is_shielded() or not (is_exposed() or reflected):
		return health
	var boundary := 200.0 if phase == 1 else (100.0 if phase == 2 else 0.0)
	var next := maxf(boundary, health - damage)
	if next == boundary and phase < 3:
		phase += 1
		clear_projectiles()
		if phase == 2:
			for x in [22300.0, 23800.0]:
				var pylon := AegisDevice.new()
				pylon.name = "ArenaPylon%d" % _pylons.size()
				pylon.position = Vector2(x, 540)
				pylon.health = 60.0
				pylon.acceptance = func() -> bool: return not mission.gameplay_suspended
				_pylons.append(pylon)
				mission.add_arena_device(pylon)
			mission.queue_beat("phase2")
			_set_stage("lockdown")
		else:
			mission.queue_beat("phase3")
			_set_stage("aim")
	return next


## Changes stage synchronously; recovery always starts with a completely clear projectile field.
func _set_stage(new_stage: String) -> void:
	stage = new_stage
	_clock = 0.0
	if new_stage == "recovery":
		clear_projectiles()
		# Hold a real melee target still: following the player would let the core evade every approach.
		_exposure_x = boss.global_position.x
		boss.global_position = Vector2(_exposure_x, 515.0)
	queue_redraw()


## Cancels every owned missile (safe even inside a projectile's collision callback).
func clear_projectiles() -> void:
	for missile in _missiles:
		if is_instance_valid(missile) and not missile.is_queued_for_deletion():
			missile.cancel()
	_missiles.clear()


## Teardown or recovery removes transient pylons too; a new attempt rebuilds both from scratch.
func cancel_attempt() -> void:
	clear_projectiles()
	for pylon in _pylons:
		if is_instance_valid(pylon):
			pylon.process_mode = Node.PROCESS_MODE_DISABLED
			pylon.remove_from_group("enemies")
			pylon.queue_free()
	_pylons.clear()
	stage = "offline"
	queue_redraw()


## Draws distinct aim, floor warning, active strike and core-exposure feedback in world space.
func _draw() -> void:
	if not is_instance_valid(boss) or stage == "offline":
		return
	if stage == "aim":
		draw_line(boss.global_position, mission.player.global_position, Color(1, 0.65, 0.2, 0.65), 3.0)
	if stage == "warning" or stage == "strike":
		draw_rect(Rect2(_marked_x - 210.0, 390.0, 420.0, 210.0), Color(1, 0.35, 0.15, 0.22 if stage == "warning" else 0.7))
	if is_exposed():
		draw_arc(boss.global_position, 70.0, 0.0, TAU, 40, Color("#77efff"), 4.0)


## Scene removal cannot leave sibling projectiles or pylons active.
func _exit_tree() -> void:
	cancel_attempt()
