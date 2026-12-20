class_name CyberGraveMission
extends LaterCodeLevel
## Mission 6: Cyber-Grave Labs. Breach the freight sump, liberate captives from the gene pods,
## override coolant, bypass the resonance lock, phase through the laser grid, contain the siphon,
## defeat three vault waves, open the vault terminal and take the extraction lift. Also the
## duck-typed combat host of its encounters.

## The mission's ledger.
var progress := CyberGraveProgress.new()
## Distance beyond which a remote encounter retires.
var encounter_retirement_distance := 1600.0

var _encounters: Array[WildfireEncounter] = []
var _pods: Array[GenePod] = []
var _vents: Array[CoolantVent] = []
## Saved process modes during recovery: array of {"node": Node, "mode": int}.
var _recovery_modes: Array = []
var _vault_terminal: PalaceObjective
var _exit_trigger: PalaceObjective
var _dialogue: CyberDialogueBubble
var _accepted_sound: AudioStreamPlayer
var _milestone_rewards := {}
var _recovering_local := false
var _previous_player_pos := Vector2.ZERO

## The combat host's player.
var combat_player: CyberShogun:
	get:
		return player

## True while combat and hazards must hold still.
var gameplay_suspended: bool:
	get:
		return _recovering_local or mission_complete or not is_inside_tree() or get_tree().paused


func ledger() -> LaterMissionProgress:
	return progress


func can_extract() -> bool:
	return progress.can_extract()


func mission_number() -> int:
	return 6


func world_bounds() -> Rect2i:
	return Rect2i(0, -1100, 26000, 2100)


func start_position() -> Vector2:
	return Vector2(200, 554)


func platform_tint() -> Color:
	return Color(0.22, 0.42, 0.38)


func music_path() -> String:
	return "res://assets/music/wardline/mission-06.ogg"


func title_card_title(_narrative_title: String) -> String:
	return WildfireText.get_text("CYBER_GRAVE_TITLE", "CYBER-GRAVE LABS")


func title_card_objective(_narrative_objective: String) -> String:
	return WildfireText.get_text("CYBER_GRAVE_BRIEFING", "Liberate captive operatives. Overload bio-synthetic conduits. Breach central security vault.")


func intro_line() -> String:
	return WildfireText.get_text("CYBER_GRAVE_INTRO", "AXIOM-7: Depth -400m. Bio-synthetic incubators and heavy conduits ahead. Breach perimeter and extract captives.")


func completion_line() -> String:
	return "CYBER-GRAVE LABS SECURED // CAPTIVES EVACUATED"


func shrines() -> Array:
	return [{"name": "FreightLift", "position": Vector2(500, 600)}, {"name": "Incubation", "position": Vector2(4500, 600)},
		{"name": "Coolant", "position": Vector2(9000, 600)}, {"name": "ResonanceCore", "position": Vector2(13500, 600)},
		{"name": "Geothermal", "position": Vector2(18000, 600)}, {"name": "CentralVault", "position": Vector2(22500, 600)}]


func fragment_positions() -> Array[Vector2]:
	return [Vector2(2450, 440), Vector2(11700, 420), Vector2(17000, 420)]


func fragment_log(found: int) -> String:
	var text := "DATA SLATE 03 // EXTRACTION DIRECTIVE: Evacuate all personnel. No human component may fall into enemy command hands."
	if found == 1:
		text = "DATA SLATE 01 // BIO-SYNTHESIS LOG: Subjects 401 through 480 transferred to incubation. Neural mapping running at 94%."
	elif found == 2:
		text = "DATA SLATE 02 // GEOTHERMAL SIPHON: Overdrive reactor feeding primary conduits. Any disruption threatens structural containment."
	return WildfireText.get_text("CYBER_GRAVE_FRAGMENT_%d" % found, text)


func build_geometry() -> void:
	var wall := PalacePlatform.Surface.WALL
	var steel := PalacePlatform.Surface.STEEL
	add_platform(-100, -1100, 100, 2100, wall)
	add_platform(0, 600, 26000, 900, PalacePlatform.Surface.CONCRETE, false, "FacilityFloor")
	add_platform(26000, -1100, 100, 2100, wall)
	# Wall-jump columns; 160 px stay clear beneath so ground defenders remain reachable.
	for wx in [1400.0, 1580.0, 5200.0, 7600.0, 9800.0, 11800.0, 19200.0, 21400.0]:
		add_platform(wx, 260, 24, 180, wall, false)
	# One-way gantries per sector: x, top, width.
	for c in [[700, 440, 380], [1700, 410, 420], [2300, 440, 320], [2900, 430, 400], [4700, 430, 450], [5900, 410, 420],
			[7200, 430, 460], [9200, 430, 380], [10200, 350, 380], [11500, 420, 420], [13900, 380, 420], [15200, 320, 440],
			[16800, 420, 400], [18600, 440, 420], [19800, 360, 460], [21100, 430, 420], [23100, 430, 440], [24200, 360, 480]]:
		add_platform(c[0], c[1], c[2], 22, steel, true)
	# Ability-gated obstacles, one per later sector entrance.
	add_gate("StasisBulkhead", AbilityGate.Kind.RUBBLE_WALL, Vector2(4000, 600), Vector2(120, 1700))
	add_objective_gate("CoolantVentGate", AbilityGate.Kind.FIRE_VENT, Vector2(8500, 600), "coolant_override")
	add_objective_gate("ResonanceLock", AbilityGate.Kind.SONIC_LOCK, Vector2(13000, 600), "resonance_bypass")
	add_objective_gate("RadiationSiphonGate", AbilityGate.Kind.HEAT_VENT, Vector2(17500, 600), "siphon_contain")


func build_objectives() -> void:
	for entry in [["Pod1", "pod:1", 4900.0, "Liberate operative 01"], ["Pod2", "pod:2", 6500.0, "Liberate operative 02"]]:
		var pod := GenePod.new()
		pod.name = entry[0]
		pod.objective = entry[1]
		pod.mission = self
		pod.position = Vector2(entry[2], 600)
		pod.caption = entry[3]
		actors.add_child(pod)
		_pods.append(pod)
	for entry in [["Vent1", 9600.0, 0.0], ["Vent2", 10900.0, 1.0]]:
		var vent := CoolantVent.new()
		vent.name = entry[0]
		vent.position = Vector2(entry[1], 600)
		vent.start_offset = entry[2]
		actors.add_child(vent)
		_vents.append(vent)
	# Laser grid in sector 4, bypassed with Mirage's Phase Shift.
	var laser := CyberLaserGrid2D.new()
	laser.name = "LaserSecurity"
	laser.position = Vector2(15800, 360)
	laser.beam_length = 240.0
	laser.direction = Vector2.DOWN
	laser.active_duration = 3.0
	laser.inactive_duration = 1.2
	laser.damage = 25.0
	track_phase_boundary(laser, "grid_phase")
	actors.add_child(laser)
	_vault_terminal = PalaceObjective.new()
	_vault_terminal.name = "VaultTerminal"
	_vault_terminal.kind = "Memory"
	_vault_terminal.position = Vector2(24600, 600)
	actors.add_child(_vault_terminal)
	_exit_trigger = PalaceObjective.new()
	_exit_trigger.name = "ExtractionLift"
	_exit_trigger.kind = "Exit"
	_exit_trigger.position = Vector2(25400, 600)
	actors.add_child(_exit_trigger)
	var sectors := ["SEC.01 // SUBTERRANEAN FREIGHT SUMP", "SEC.02 // GENE-WARPING INCUBATION CHAMBER",
		"SEC.03 // CRYOGENIC COOLANT DISTRIBUTION", "SEC.04 // RESONANCE CONTAINMENT CORE",
		"SEC.05 // GEOTHERMAL SIPHON & OVERDRIVE", "SEC.06 // CENTRAL EXTRACTION VAULT"]
	var sector_xs := [400.0, 4400.0, 8900.0, 13400.0, 17900.0, 22400.0]
	for s in sectors.size():
		var label := Label.new()
		label.text = sectors[s]
		label.position = Vector2(sector_xs[s], 280)
		label.modulate = Color(0, 0.94, 1.0, 0.65)
		label.add_theme_font_size_override("font_size", 14)
		world.add_child(label)
	_dialogue = CyberDialogueBubble.new()
	_dialogue.name = "MissionDialogue"
	add_child(_dialogue)
	_accepted_sound = AudioStreamPlayer.new()
	_accepted_sound.name = "AcceptedSound"
	_accepted_sound.bus = "SFX"
	_accepted_sound.volume_db = -4.0
	add_child(_accepted_sound)
	if ResourceLoader.exists("res://assets/sound/parry.wav"):
		_accepted_sound.stream = load("res://assets/sound/parry.wav")


func spawn_enemies() -> void:
	# Each entry: id, activation x, width, then member x positions with a gunner flag (all at y 554).
	var T := true
	var F := false
	for e in [["sump1", 1000, 1200, [[1600, T], [1900, F]]], ["sump2", 2400, 1200, [[3000, T], [3300, T]]],
			["incubate1", 4400, 1000, [[4800, F], [5100, T]]], ["incubate2", 5800, 1000, [[6200, T], [6500, F]]],
			["incubate3", 7000, 1200, [[7400, T], [7700, T]]], ["coolant1", 9200, 1000, [[9800, T], [10100, F]]],
			["coolant2", 10600, 1200, [[11200, T], [11500, T]]], ["resonance1", 13600, 1000, [[14200, F], [14500, T]]],
			["resonance2", 14800, 1000, [[15300, T], [15600, F]]], ["laser1", 16200, 1000, [[16700, T], [17000, T]]],
			["siphon1", 18200, 1000, [[18800, T], [19100, F]]], ["siphon2", 19600, 1200, [[20200, T], [20500, T]]],
			["core1", 22600, 1000, [[23200, T], [23500, F]]], ["core2", 23600, 1000, [[24000, T], [24300, T]]],
			["core3", 24500, 1000, [[24800, T], [25100, F]]]]:
		var members: Array = []
		for m: Array in e[3]:
			members.append({"position": Vector2(m[0], 554), "gunner": m[1]})
		_add_encounter(e[0], Rect2(e[1], 200, e[2], 500), members)


func _add_encounter(id: String, activation: Rect2, members: Array) -> void:
	var encounter := WildfireEncounter.new()
	encounter.name = "Encounter_" + id
	encounter.id = id
	encounter.activation = activation
	encounter.members = members
	encounter.mission = self
	encounter.manual_activation = id in ["core1", "core2", "core3"]
	encounter.acceptance = func() -> bool: return progress.can_start_formation(id)
	actors.add_child(encounter)
	_encounters.append(encounter)


## Commits a ledger event when allowed; pays one point per milestone and refreshes the objective.
func commit_objective(id: String) -> bool:
	if gameplay_suspended or not progress.can_complete(id):
		return false
	var completed := progress.complete(id)
	if completed:
		if _accepted_sound != null and is_inside_tree() and _accepted_sound.stream != null:
			_accepted_sound.play()
		if not _milestone_rewards.has(id):
			_milestone_rewards[id] = true
			score.add_point()
		current_objective = compute_objective()
		if id == "vault_override":
			_exit_trigger.visible = true
	return completed


func update_mission() -> void:
	super.update_mission()
	if gameplay_suspended or player == null:
		return
	# Accepted stages start their next finite wave anywhere within the defense arena.
	if player.global_position.x >= 22400.0 and player.global_position.x <= 25700.0:
		for encounter in _encounters:
			if encounter.manual_activation:
				encounter.activate()
	for id in ["sump_breach", "incubation_cleared", "core_defense:1", "core_defense:2", "core_defense:3"]:
		if not progress.has(id) and progress.can_complete(id):
			commit_objective(id)
	for id in ["coolant_override", "resonance_bypass", "grid_phase", "siphon_contain"]:
		if not progress.has(id) and progress.can_complete(id) and has_action_evidence(id):
			commit_objective(id)
	if _vault_terminal != null and not _vault_terminal.collected \
			and player.global_position.distance_to(_vault_terminal.global_position) < 120.0:
		accept_terminal(_vault_terminal, "vault_override", commit_objective)
	if _exit_trigger != null and progress.can_extract() \
			and player.global_position.distance_to(_exit_trigger.global_position) < 140.0:
		complete_mission()


func can_activate_checkpoint(shrine: PalaceObjective) -> bool:
	if gameplay_suspended:
		return false
	match str(shrine.name):
		"FreightLift": return true
		"Incubation": return progress.has("sump_breach")
		"Coolant": return progress.has("incubation_cleared")
		"ResonanceCore": return progress.has("coolant_override")
		"Geothermal": return progress.has("grid_phase")
		"CentralVault": return progress.has("siphon_contain")
	return false


func compute_objective() -> String:
	match progress.current():
		"sump_breach": return "Clear freight sump security units"
		"pod:1": return "Shatter gene-pod 01 to liberate captive"
		"pod:2": return "Shatter gene-pod 02 to liberate captive"
		"incubation_cleared": return "Clear incubation chamber defenses"
		"coolant_override": return "Override cryogenic coolant distribution network"
		"resonance_bypass": return "Bypass ultrasonic resonance barrier"
		"grid_phase": return "Phase through security laser grid"
		"siphon_contain": return "Contain geothermal siphon reactor radiation"
		"core_defense:1": return "Defeat vault perimeter defense wave 01"
		"core_defense:2": return "Defeat vault perimeter defense wave 02"
		"core_defense:3": return "Defeat elite security unit"
		"vault_override": return "Access central security terminal"
		"extract": return "Board freight extraction lift"
	return "Mission complete"


func has_combat_event(id: String) -> bool:
	return progress.has(id)


## Records a finished encounter; refused while recovering or paused.
func try_complete_combat_event(id: String) -> bool:
	return not gameplay_suspended and progress.complete(id)


## At most six enemies live at once.
func can_activate_encounter(members: int) -> bool:
	if gameplay_suspended:
		return false
	var living := 0
	for e in _encounters:
		living += e.living_members()
	return living + members <= 6


func reward_member(id: String) -> void:
	if progress.reward(id):
		score.add_point()


func launch_round(origin: Vector2, heading: Vector2, source: WildfireGunner) -> void:
	if gameplay_suspended or heading.length_squared() <= 0.0:
		return
	var round_node := WildfireRound.new()
	round_node.heading = heading
	round_node.source = source
	actors.add_child(round_node)
	round_node.global_position = origin


func on_recovery_starting() -> void:
	_recovering_local = true
	clear_transient_combat()
	if _accepted_sound != null:
		_accepted_sound.stop()
	for e in _encounters:
		e.reset_incomplete()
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
	_previous_player_pos = player.position
	_recovering_local = false
