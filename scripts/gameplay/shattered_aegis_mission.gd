class_name ShatteredAegisMission
extends CodeLevel
## Mission 4 (Act I finale): the Shattered Aegis fortress. Reach Surya, cross the heat works,
## disable the gun deck, breach the inner curtain, defeat Voss's Vanguard-X in the command arena and
## walk the civilians across the open crossing. Also the duck-typed combat host of its encounters.

## The mission's progress ledger.
var progress := AegisProgress.new()
## The Vanguard-X boss while it is alive.
var boss: CyberBossMech2D
## The fortress sequence controller of the boss fight.
var fortress: AegisBossController
## Distance beyond which a remote encounter retires.
var encounter_retirement_distance := 1500.0

var _encounters: Array[WildfireEncounter] = []
## Seals: array of {"barrier": PalacePlatform, "event": String}.
var _seals: Array = []
## Saved process modes during recovery: array of {"node": Node, "mode": int}.
var _recovery_modes: Array = []
var _curtains: Array[CyberLaserGrid2D] = []
var _gun_art: Array[Node2D] = []
var _civilians: Array[Node2D] = []
var _thermal_art: Array[Node2D] = []
var _gun_targets: Array[AbilityGate] = []
var _surya: RecruitBeat
var _dialogue: AegisDialogue
var _exit: PalaceObjective
var _arena_door: PalacePlatform
var _previous_position := Vector2.ZERO
var _recovering_local := false
var _handoff := false
var _practice_armed := false
var _live_armed := false
var _guns_offline := false
var _curtain_offline := false

## The combat host's player.
var combat_player: CyberShogun:
	get:
		return player

## True while combat and hazards must hold still.
var gameplay_suspended: bool:
	get:
		return arrival_active or _recovering_local or mission_complete or not is_inside_tree() or get_tree().paused


## True once Voss is defeated.
func boss_defeated() -> bool:
	return progress.has("boss:voss")


func mission_number() -> int:
	return 4


func music_path() -> String:
	return "res://assets/music/wardline/mission-04.ogg"


func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 28000, 2120)


func start_position() -> Vector2:
	return Vector2(200, 600 - FEET_OFFSET)


func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.CITADEL


func platform_tint() -> Color:
	return Color(0.86, 0.82, 1)


func completion_line() -> String:
	return "ACT I COMPLETE / CROSSING OPEN. BRING THEM HOME."


func intro_line() -> String:
	return "AXIOM-7: Reach Surya. Secure the heat works, disable the gun deck, and breach the inner curtain."


func title_card_objective(_narrative_objective: String) -> String:
	return "Secure the fortress systems. Open the crossing before extraction."


func shrines() -> Array:
	return [{"name": "ShrineApproach", "position": Vector2(3950, 600)}, {"name": "ShrineSurya", "position": Vector2(7850, 600)},
		{"name": "ShrineThermal", "position": Vector2(11900, 600)}, {"name": "ShrineGunDeck", "position": Vector2(16850, 0)},
		{"name": "ShrineCurtain", "position": Vector2(20750, 600)}, {"name": "ShrineArena", "position": Vector2(21100, 600)},
		{"name": "ShrineCrossing", "position": Vector2(25100, 600)}]


func fragment_positions() -> Array[Vector2]:
	return [Vector2(2900, 400), Vector2(14650, -200), Vector2(19600, 400)]


func fragment_log(found: int) -> String:
	match found:
		1: return "ARCHIVE: Every gun watches a road inside the border."
		2: return "ARCHIVE: The coolant map serves homes as well as weapons. Spare the district."
	return "ARCHIVE: Crossing permits expired before their holders reached the wall."


## The floor height at world x: the road, the gun-deck steps down and up, then the command road.
static func route_floor(x: float) -> float:
	if x < 12000.0:
		return 600.0
	if x < 15000.0:
		return 500.0 - int((x - 12000.0) / 500.0) * 100.0
	if x < 17000.0:
		return 0.0
	if x < 20000.0:
		return 100.0 + int((x - 17000.0) / 500.0) * 100.0
	return 600.0


func build_geometry() -> void:
	var wall := PalacePlatform.Surface.WALL
	var concrete := PalacePlatform.Surface.CONCRETE
	var steel := PalacePlatform.Surface.STEEL
	add_platform(-160, -1300, 160, 2600, wall, false, "WestWall")
	add_platform(0, 600, 12000, 800, concrete, false, "ServiceRoad")
	for i in 6:
		add_platform(12000 + i * 500, 500 - i * 100, 500, 1500, steel, false, "GunStep%d" % i)
	add_platform(15000, 0, 2000, 1400, steel, false, "GunDeck")
	for i in 6:
		add_platform(17000 + i * 500, 100 + i * 100, 500, 1500, concrete, false, "CurtainStep%d" % i)
	add_platform(20000, 600, 8000, 800, concrete, false, "CommandRoad")
	add_platform(28000, -1300, 100, 2700, wall, false, "EastWall")
	for x in [1000.0, 2200.0, 3200.0, 4600.0, 5600.0, 8400.0, 9800.0, 10600.0, 12700.0, 13700.0, 17800.0, 18800.0, 20200.0]:
		add_platform(x, route_floor(x) - 80.0, 120, 80, concrete, false, "Cover%d" % int(x))
	for x in [2700.0, 14450.0, 19400.0]:
		add_platform(x, route_floor(x) - 100.0, 150, 100, concrete)
		add_platform(x + 100.0, route_floor(x) - 200.0, 330, 22, steel, true, "ArchiveDeck%d" % int(x))
	# Both gun approaches reconnect on the same deck; the upper coolant route has broad two-way stairs.
	for i in 3:
		add_platform(15000 + i * 180, -100 - i * 100, 180, 22, steel, true, "CoolantStair%d" % i)
	add_platform(15540, -300, 750, 22, steel, true, "CoolantDeck")
	for i in 3:
		add_platform(16290 + i * 180, -200 + i * 100, 180, 22, steel, true, "CoolantReturn%d" % i)
	_seal("ApproachInterlock", 3900, "interlock:approach")
	_seal("SuryaLessonInterlock", 7800, "crossing:bulwark")
	_seal("ThermalInterlock", 11800, "coolant:intake")
	_seal("GunInterlock", 16750, "guns:western")
	_seal("BlinkPracticeInterlock", 17600, "lesson:blink")
	_seal("CurtainInterlock", 20500, "curtain:inner")
	_arena_door = add_platform(21400, -1300, 30, 1900, PalacePlatform.Surface.GATE, false, "ArenaDoor")
	_arena_door.open()
	_seal("BorderWall", 24800, "crossing:open")
	_build_fortress_artwork()


## Background fortress art, gun emplacements, coolant plants, sign labels and the open crossing.
func _build_fortress_artwork() -> void:
	for i in 8:
		var x := 1400.0 + i * 3400.0
		var backdrop := Node2D.new()
		backdrop.name = "FortressBackdrop%d" % i
		backdrop.position = Vector2(x, route_floor(x))
		backdrop.z_index = -5
		backdrop.modulate = Color(0.65, 0.7, 0.85, 0.8)
		world.add_child(backdrop)
		AegisVisual.add(backdrop, "fortress", Vector2(1900, 1000), Vector2(0, -460))
	for x in [1800.0, 5300.0, 12600.0, 14800.0, 16400.0]:
		var gun := Node2D.new()
		gun.name = "GunEmplacement%d" % int(x)
		gun.position = Vector2(x, route_floor(x))
		gun.z_index = -2
		world.add_child(gun)
		_gun_art.append(gun)
		AegisVisual.add(gun, "gun", Vector2(600, 550), Vector2(0, -280))
	for x in [9000.0, 10100.0, 11200.0]:
		var heat := Node2D.new()
		heat.name = "ThermalPlant%d" % int(x)
		heat.position = Vector2(x, 600)
		heat.z_index = -2
		world.add_child(heat)
		_thermal_art.append(heat)
		AegisVisual.add(heat, "coolant", Vector2(400, 400), Vector2(0, -210))
	var markers := [[6400.0, "SURYA / SHELTER"], [6900.0, "BULWARK / PRACTICE"], [7450.0, "BULWARK / LIVE"],
		[11400.0, "OCEANUS / COOLANT"], [15500.0, "COOLANT ABOVE / BREACH BELOW"], [17400.0, "MIRAGE / PRACTICE"],
		[20300.0, "AURA / LOCAL CONTROL"], [21100.0, "COMMAND ARENA"], [24550.0, "CROSSING RELEASE"]]
	for marker: Array in markers:
		var label := Label.new()
		label.text = marker[1]
		label.position = Vector2(marker[0] - 150.0, route_floor(marker[0]) - 240.0)
		label.modulate = Color("#9ddde5")
		label.mouse_filter = Control.MOUSE_FILTER_IGNORE
		world.add_child(label)
	var crossing := Node2D.new()
	crossing.name = "OpenCrossingArt"
	crossing.position = Vector2(25300, 600)
	crossing.z_index = -2
	world.add_child(crossing)
	AegisVisual.add(crossing, "crossing", Vector2(800, 800), Vector2(0, -380))


## A full-height gate that opens when the ledger event [param id] is done.
func _seal(seal_name: String, x: float, id: String) -> void:
	var barrier := add_platform(x, -1300, 24, full_height_from(route_floor(x)), PalacePlatform.Surface.GATE, false, seal_name)
	_seals.append({"barrier": barrier, "event": id})


## A control device that completes ledger event [param id] when attacked and allowed.
func _device(device_name: String, x: float, id: String) -> AegisDevice:
	var device := AegisDevice.new()
	device.name = device_name
	device.position = Vector2(x, route_floor(x) - 60.0)
	device.acceptance = func() -> bool: return not gameplay_suspended and progress.can_complete(id)
	device.operated = func() -> bool: return progress.complete(id)
	actors.add_child(device)
	return device


## An ability target (gate) that completes [param id] when its ability lands and the ledger allows.
func _target(target_name: String, kind: AbilityGate.Kind, at: Vector2, id: String) -> AbilityGate:
	var target := add_gate(target_name, kind, at, Vector2(80, 130))
	target.acceptance = func() -> bool: return not gameplay_suspended and progress.can_complete(id)
	if kind == AbilityGate.Kind.SONIC_LOCK:
		AegisVisual.add(target, "controller", Vector2(150, 180), Vector2(0, -85))
	target.gate_cleared.connect(func() -> void:
		if progress.complete(id) and kind == AbilityGate.Kind.FIRE_VENT:
			target.secure_for_evacuation())
	return target


func build_objectives() -> void:
	_device("ApproachControl", 3750, "interlock:approach")
	_target("CoolantIntake", AbilityGate.Kind.FIRE_VENT, Vector2(11400, 600), "coolant:intake")
	_gun_targets.append(_target("GunCoolant", AbilityGate.Kind.FIRE_VENT, Vector2(15900, -300), "guns:western"))
	_gun_targets.append(_target("MaintenanceBreach", AbilityGate.Kind.RUBBLE_WALL, Vector2(16100, 0), "guns:western"))
	_target("InnerController", AbilityGate.Kind.SONIC_LOCK, Vector2(20300, 600), "curtain:inner")
	var crossing := _device("CrossingControl", 24550, "crossing:open")
	crossing.operated = func() -> bool:
		if not progress.complete("crossing:open"):
			return false
		queue_beat("crossing")
		_make_crossing_safe()
		return true
	_exit = PalaceObjective.new()
	_exit.name = "ExtractionGate"
	_exit.kind = "Exit"
	_exit.position = Vector2(27700, 600)
	actors.add_child(_exit)


func build_hazards() -> void:
	_vent("BulwarkPractice", 6900, true, false)
	_vent("BulwarkLive", 7450, false, false)
	_vent("MaintenanceHeat", 8650, false, true)
	_vent("ThermalPulseA", 9450, false, true)
	_vent("ThermalPulseB", 10250, false, true, 2.0)
	_vent("GunCoolantHeat", 15700, false, true)
	for x in [17400.0, 18300.0, 19300.0, 19950.0]:
		var beam := add_laser_field(Vector2(x, -1300), route_floor(x) + 1300.0, 0.0 if x == 17400.0 else 999.0)
		beam.name = "BlinkPractice" if x == 17400.0 else "InnerBeam%d" % int(x)
		_curtains.append(beam)


## A heat vent on the route floor.
func _vent(vent_name: String, x: float, practice: bool, thermal: bool, phase_offset: float = 0.0) -> void:
	var vent := AegisVent.new()
	vent.name = vent_name
	vent.position = Vector2(x, route_floor(x))
	vent.mission = self
	vent.practice = practice
	vent.thermal = thermal
	vent.offset = phase_offset
	actors.add_child(vent)


func spawn_enemies() -> void:
	var positions := [[900.0, 2100.0, 3250.0], [4700.0, 5800.0], [8400.0, 9700.0, 10850.0],
		[12600.0, 14000.0, 15200.0], [17700.0, 18700.0, 20100.0]]
	for s in positions.size():
		for g in positions[s].size():
			var x: float = positions[s][g]
			var floor_y := route_floor(x)
			var e := WildfireEncounter.new()
			e.name = "Encounter_s%d_%d" % [s + 1, g + 1]
			e.id = "s%d-%d" % [s + 1, g + 1]
			e.mission = self
			e.activation = Rect2(x - 450.0, floor_y - 700.0, 1100, 1000)
			e.members = [
				{"position": Vector2(x + 160.0, route_floor(x + 160.0)), "gunner": true},
				{"position": Vector2(x + 330.0, route_floor(x + 330.0) - 140.0), "gunner": false},
				{"position": Vector2(x - 100.0, route_floor(x - 100.0) - 160.0), "gunner": false}]
			_encounters.append(e)
			actors.add_child(e)


func on_level_ready() -> void:
	_dialogue = AegisDialogue.new()
	_dialogue.name = "AegisDialogue"
	_dialogue.mission = self
	add_child(_dialogue)
	_surya = RecruitBeat.new()
	_surya.name = "SuryaJoins"
	_surya.level = self
	_surya.operative = "Surya Prime"
	_surya.position = Vector2(6400, 600)
	_surya.recruitment_condition = func() -> bool: return not gameplay_suspended and progress.can_complete("recruit:surya")
	_surya.lesson_condition = func() -> bool: return progress.has("lesson:bulwark")
	_surya.lines = []
	actors.add_child(_surya)
	player.ability_used.connect(_on_ability_used)
	_previous_position = player.position
	begin_arrival_presentation(_make_overlay("ShatteredAegisIntro"))


## Completes the Blink lesson when Mirage Blade phases through the practice curtain.
func _on_ability_used(tag: String) -> void:
	if gameplay_suspended:
		return
	if tag == LevelCatalog.PHASE and player.active_profile.display_name == "Mirage Blade" and player.is_phased \
			and _previous_position.x >= 17220.0 and _previous_position.x < 17400.0 and player.position.x > 17430.0 \
			and player.position.x - _previous_position.x >= 96.0 \
			and absf(player.position.y - (route_floor(player.position.x) - 46.0)) < 90.0:
		progress.complete("lesson:blink")


## Tracks a Bulwark crossing of a vent at [param x]; returns the new "armed" state. A crossing counts
## only when Surya starts, stays and finishes protected on the floor.
func _check_protected_crossing(x: float, id: String, armed: bool) -> bool:
	var protected_now := player.is_bulwarked and player.active_profile.display_name == "Surya Prime" \
		and absf(player.position.y - (route_floor(x) - 46.0)) < 55.0
	var previous := _previous_position.x
	var current := player.position.x
	if previous < x - 100.0 and current >= x - 100.0:
		armed = protected_now
	if current >= x - 100.0 and current <= x + 100.0 and not protected_now:
		armed = false
	if previous <= x + 100.0 and current > x + 100.0:
		if armed and protected_now:
			progress.complete(id)
		armed = false
	return armed


func update_mission() -> void:
	if gameplay_suspended:
		return
	if not _handoff:
		_handoff = true
		queue_beat("handoff")
	if _surya.triggered and progress.complete("recruit:surya"):
		queue_beat("surya")
		queue_beat("recruit")
		queue_beat("practice")
	_practice_armed = _check_protected_crossing(6900, "lesson:bulwark", _practice_armed)
	_live_armed = _check_protected_crossing(7450, "crossing:bulwark", _live_armed)
	if progress.has("lesson:bulwark") and not _surya.completed:
		_surya.check_lesson_success()
	for seal: Dictionary in _seals:
		if progress.has(seal["event"]) and not seal["barrier"].is_open:
			seal["barrier"].open()
	for encounter in _encounters:
		if encounter.active and absf(player.position.x - encounter.activation.get_center().x) > 1500.0:
			encounter.reset_incomplete()
	if player.position.x > 14900.0 and not progress.has("guns:western"):
		queue_beat("ocean_route")
		queue_beat("titan_route")
	if player.position.x > 19000.0 and not progress.has("curtain:inner"):
		queue_beat("aura")
	if progress.has("coolant:intake"):
		for art in _thermal_art:
			art.modulate = Color(0.35, 0.8, 1)
	if progress.has("guns:western") and not _guns_offline:
		_guns_offline = true
		for art in _gun_art:
			art.modulate = Color(0.28, 0.38, 0.4)
		for target in _gun_targets:
			target.process_mode = Node.PROCESS_MODE_DISABLED
			target.visible = false
			target.queue_free()
	if progress.has("curtain:inner") and not _curtain_offline:
		_curtain_offline = true
		for beam in _curtains:
			beam.process_mode = Node.PROCESS_MODE_DISABLED
			beam.visible = false
			beam.queue_free()
	if not boss_defeated() and boss == null and player.position.x > 21500.0 and progress.can_complete("boss:voss"):
		_spawn_boss()
	if progress.can_extract():
		if player.position.x > 26200.0:
			queue_beat("home")
		if player.global_position.distance_to(_exit.global_position + Vector2(0, -80)) < 130.0:
			_dialogue.cancel()
			complete_mission()
	_previous_position = player.position


## Closes the arena door and spawns Voss with his fortress controller.
func _spawn_boss() -> void:
	_arena_door.close()
	boss = (load("res://scenes/gameplay/cyber_boss_mech_2d.tscn") as PackedScene).instantiate()
	boss.collision_layer = 6
	boss.name = "CyberBossMech2D"
	boss.position = Vector2(23200, 310)
	fortress = AegisBossController.new()
	fortress.name = "FortressEncounter"
	fortress.mission = self
	fortress.boss = boss
	actors.add_child(fortress)
	boss.fortress_controller = fortress
	actors.add_child(boss)
	boss.boss_defeated.connect(_on_boss_defeated)
	(get_node("CyberCombatHud") as CyberCombatHud).bind_boss(boss)
	queue_beat("arena")


## Opens the door, pays the one-time bonus and queues the victory beats.
func _on_boss_defeated() -> void:
	if not progress.complete("boss:voss"):
		return
	if fortress != null:
		fortress.cancel_attempt()
	_arena_door.open()
	if progress.reward("boss:voss"):
		for i in 50:
			score.add_point()
	queue_beat("defeat")
	queue_beat("kaito")
	boss = null


## Clears the encounters and fills the crossing with walking civilians.
func _make_crossing_safe() -> void:
	for e in _encounters:
		e.reset_incomplete()
	_clear_rounds()
	for i in 8:
		var actor := AegisCivilian.new()
		actor.name = "CrossingCivilian%d" % i
		actor.position = Vector2(25100 + i * 140, 600)
		actor.z_index = 1
		actors.add_child(actor)
		_civilians.append(actor)
		AegisVisual.add(actor, "civilians", Vector2(100, 100), Vector2(0, -48))


## Boss-fight hook: puts a missile into the world.
func add_boss_projectile(missile: CyberBossMissile2D, at: Vector2) -> void:
	actors.add_child(missile)
	missile.global_position = at


## Boss-fight hook: puts an arena device (power pylon) into the world.
func add_arena_device(device: AegisDevice) -> void:
	actors.add_child(device)


## Queues a scripted dialogue beat.
func queue_beat(id: String) -> void:
	_dialogue.enqueue(id)


func compute_objective() -> String:
	var id := progress.current_objective()
	var text := "Crossing secured. Walk with the civilians to extraction."
	match id:
		"interlock:approach": text = "Secure approach defenders, then attack the interlock."
		"recruit:surya": text = "Defeat both road formations. Reach Surya at the shelter."
		"lesson:bulwark": text = "SURYA: Bulwark across the practice vent; stay protected until the far platform."
		"crossing:bulwark": text = "SURYA: Recover, then Bulwark across the live vent."
		"coolant:intake": text = "SURYA: Cross maintenance heat. OCEANUS: Clear intake defenders and douse the coolant intake."
		"guns:western": text = "Clear gun defenders. OCEANUS: Upper coolant line; TITAN: Lower maintenance breach."
		"lesson:blink": text = "MIRAGE: Stand beside the blue practice curtain, face right and Blink through."
		"curtain:inner": text = "MIRAGE: Blink each separated curtain. AURA: Clear defenders and pulse the far controller."
		"boss:voss":
			text = "Destroy both power pylons; avoid marked defense lanes." if fortress != null and fortress.is_shielded() \
				else "Defeat Voss: parry, absorb or dodge missiles; attack the lowered core during cyan recovery."
		"crossing:open": text = "KAITO: Open the crossing first. Attack its amber control."
	return WildfireText.get_text("AEGIS_OBJECTIVE_" + id.replace(":", "_").to_upper(), text)


func has_combat_event(id: String) -> bool:
	return progress.has(id)


## Records a finished encounter; refused while recovering or paused.
func try_complete_combat_event(id: String) -> bool:
	return not gameplay_suspended and progress.complete(id)


## At most four enemies live at once, and none during the boss fight or after the crossing opens.
func can_activate_encounter(members: int) -> bool:
	if boss_defeated() or progress.has("crossing:open") or boss != null:
		return false
	var living := 0
	for e in _encounters:
		living += e.living_members()
	return living + members <= 4


func reward_member(id: String) -> void:
	if progress.reward(id):
		score.add_point()


func launch_round(origin: Vector2, heading: Vector2, source: WildfireGunner) -> void:
	if gameplay_suspended:
		return
	var round_node := WildfireRound.new()
	round_node.heading = heading
	round_node.source = source
	actors.add_child(round_node)
	round_node.global_position = origin


## Removes every gunner round and boss projectile under this mission.
func _clear_rounds() -> void:
	for group in ["wildfire_rounds", "aegis_projectiles"]:
		for n in get_tree().get_nodes_in_group(group):
			if is_ancestor_of(n):
				n.process_mode = Node.PROCESS_MODE_DISABLED
				n.queue_free()


func on_recovery_starting() -> void:
	_recovering_local = true
	_dialogue.cancel()
	_clear_rounds()
	_practice_armed = false
	_live_armed = false
	for e in _encounters:
		e.reset_incomplete()
	if not boss_defeated() and boss != null:
		_dialogue.reset_boss_attempt()
		if fortress != null:
			fortress.process_mode = Node.PROCESS_MODE_DISABLED
			fortress.cancel_attempt()
			fortress.queue_free()
		boss.process_mode = Node.PROCESS_MODE_DISABLED
		boss.remove_from_group("enemies")
		boss.queue_free()
		boss = null
		fortress = null
		_arena_door.open()
	for n in actors.find_children("*", "", true, false):
		if n.is_queued_for_deletion():
			continue
		_recovery_modes.append({"node": n, "mode": n.process_mode})
		n.process_mode = Node.PROCESS_MODE_DISABLED


func on_recovery_completed() -> void:
	for state: Dictionary in _recovery_modes:
		if is_instance_valid(state["node"]) and not state["node"].is_queued_for_deletion():
			state["node"].process_mode = state["mode"]
	_recovery_modes.clear()
	_previous_position = player.position
	_recovering_local = false


func can_activate_checkpoint(shrine: PalaceObjective) -> bool:
	if gameplay_suspended:
		return false
	match str(shrine.name):
		"ShrineApproach": return progress.has("interlock:approach")
		"ShrineSurya": return progress.has("crossing:bulwark")
		"ShrineThermal": return progress.has("coolant:intake")
		"ShrineGunDeck": return progress.has("guns:western")
		"ShrineCurtain", "ShrineArena": return progress.has("curtain:inner") and boss == null
		"ShrineCrossing": return boss_defeated()
	return false
