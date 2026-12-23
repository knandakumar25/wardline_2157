class_name ConcreteWildfireMission
extends CodeLevel
## Mission 2: Concrete Wildfire. Secure three civilian routes, disable the three biometric spires
## and silence the siege battery, then reach extraction. This class is also the combat host of the
## Wildfire encounters (duck-typed: combat_player, gameplay_suspended, encounter_retirement_distance,
## has_combat_event, try_complete_combat_event, can_activate_encounter, reward_member, launch_round).

## Test and blockout switch: false skips the route scenery.
@export var dressing_enabled := true

## The mission's progress ledger.
var progress := WildfireProgress.new()
## Shelling lanes controller.
var artillery: WildfireArtillery
## The siege battery encounter.
var battery: WildfireBattery
## Distance beyond which a remote encounter retires.
var encounter_retirement_distance := 1500.0

var _encounters: Array[WildfireEncounter] = []
## Spire defences: array of {"spire": PalaceObjective, "encounter": String}.
var _spire_defenses: Array = []
var _rescues: Array[WildfireRescueGroup] = []
var _membrane: PalacePlatform
var _exit: PalaceObjective
var _final_rubble: AbilityGate
var _recovering_local := false

## The combat host's player.
var combat_player: CyberShogun:
	get:
		return player

## True while combat and hazards must hold still.
var gameplay_suspended: bool:
	get:
		return arrival_active or _recovering_local or mission_complete or player.current_health <= 0


## Spires disabled so far (0 to 3).
func spires_disabled() -> int:
	return progress.spires()


## Civilian groups evacuated so far (0 to 3).
func civilian_groups_evacuated() -> int:
	return progress.rescued()


## True once all three spires are down.
func membrane_open() -> bool:
	return spires_disabled() == 3


## True when every extraction condition holds.
func extraction_ready() -> bool:
	return progress.can_extract()


## The ability key in the current input style.
func ability_control() -> String:
	return context_binding("karate")


## Defenders still alive in the named ledger id ("encounter:<id>").
func remaining_defenders(id: String) -> int:
	for e in _encounters:
		if "encounter:" + e.id == id:
			return e.remaining_members()
	return 0


func has_combat_event(id: String) -> bool:
	return progress.has(id)


## Records a finished encounter; refused while recovering.
func try_complete_combat_event(id: String) -> bool:
	return not gameplay_suspended and progress.complete(id)


func can_activate_encounter(_members: int) -> bool:
	return true


func mission_number() -> int:
	return 2


func music_path() -> String:
	return "res://assets/music/wardline/mission-02.ogg"


func world_bounds() -> Rect2i:
	return Rect2i(0, -700, 35800, 1520)


func start_position() -> Vector2:
	return Vector2(200, 600 - FEET_OFFSET)


func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.WILDFIRE


func platform_tint() -> Color:
	return Color(1, 0.86, 0.8)


func completion_line() -> String:
	return WildfireText.get_text("WF_COMPLETE", "MISSION COMPLETE / ALL EVACUEES SAFE. BATTERY SILENCED.")


func intro_line() -> String:
	return WildfireText.get_text("WF_INTRO", "AXIOM-7: Secure three civilian routes, disable the biometric spires, and silence the siege battery.")


func title_card_objective(_narrative_objective: String) -> String:
	return WildfireText.get_text("WF_BRIEFING", "Secure three civilian shelters. Disable the biometric spires. Destroy the siege battery.")


func shrines() -> Array:
	return [{"name": "ShrineRoad", "position": Vector2(5400, 600)}, {"name": "ShrineOverpass", "position": Vector2(16000, 600)},
		{"name": "ShrineMembrane", "position": Vector2(24800, 600)}, {"name": "ShrineBattery", "position": Vector2(28300, 600)}]


func fragment_positions() -> Array[Vector2]:
	return [Vector2(8500, 390), Vector2(13350, 450), Vector2(21300, 170)]


func fragment_log(found: int) -> String:
	var text := "LOG: Zone 4 held four thousand families. The census says forty."
	if found == 1:
		text = "LOG: They fenced our neighbourhoods one street at a time, calling each fence temporary."
	elif found == 2:
		text = "LOG: The scanner spires read faces, not names. We started wearing each other's."
	return WildfireText.get_text("WF_FRAGMENT_%d" % found, text)


func build_geometry() -> void:
	var concrete := PalacePlatform.Surface.CONCRETE
	var steel := PalacePlatform.Surface.STEEL
	add_platform(-160, -700, 160, 2100, PalacePlatform.Surface.WALL)
	add_platform(-100, 600, 11300, 700, concrete)
	for x in [900.0, 2400.0, 3700.0, 7000.0, 9200.0, 10400.0]:
		add_platform(x, 510, 170, 90, concrete)
	add_platform(8200, 500, 160, 100, concrete)
	add_platform(8400, 390, 230, 24, steel, true, "FragmentPerchRoad")
	for i in 4:
		var x := 11200.0 + i * 1200.0
		add_mover("OverpassFerry%d" % (i + 1), Vector2(x + 150.0, 600), Vector2(330, 0), 4.5)
		add_platform(x + 500.0, 600, 700, 70, concrete, false, "OverpassIsland%d" % (i + 1))
	add_platform(13150, 520, 150, 80, concrete)
	add_platform(13270, 450, 180, 24, steel, true, "FragmentPerchIsland")
	add_platform(16000, 600, 19800, 700, concrete)
	# Broad stairs on both sides let every recruited operative climb without wall-jump assumptions.
	for i in 3:
		add_platform(19500 + i * 220, 490 - i * 110, 220, 110 + i * 110, concrete)
		add_platform(21100 + i * 220, 270 + i * 110, 220, 330 - i * 110, concrete)
	add_platform(20160, 270, 940, 330, concrete, false, "SpireTower")
	add_platform(21180, 170, 240, 24, steel, true, "FragmentPerchCompound")
	for x in [17000.0, 18100.0, 22600.0, 26100.0, 28000.0, 29000.0, 31900.0]:
		add_platform(x, 500, 170, 100, concrete)
	_membrane = add_platform(24400, -700, 40, 1300, PalacePlatform.Surface.GATE, false, "Membrane")
	add_platform(35800, -700, 100, 2000, PalacePlatform.Surface.WALL, false, "EastWall")


func build_objectives() -> void:
	var fire := AbilityGate.Kind.FIRE_VENT
	var rubble := AbilityGate.Kind.RUBBLE_WALL
	add_gate("OceanusPracticeFire", fire, Vector2(6100, 600), Vector2(180, 100))
	add_gate("FireCorridor1", fire, Vector2(6700, 600), Vector2(320, 200))
	var residential_fire := add_gate("ResidentialRouteFire", fire, Vector2(9850, 600), Vector2(180, 170))
	add_gate("FireCorridor2", fire, Vector2(10700, 600), Vector2(300, 170))
	var overpass_fire := add_gate("OverpassRouteFire", fire, Vector2(15600, 600), Vector2(150, 150))
	add_gate("SpireFire", fire, Vector2(22900, 600), Vector2(280, 190))
	_track_barrier(add_gate("TitanPracticeRubble", rubble, Vector2(25500, 600), Vector2(140, full_height_from(600))), "lesson")
	_track_barrier(add_gate("DefendedRubble", rubble, Vector2(27200, 600), Vector2(140, full_height_from(600))), "approach")
	_final_rubble = add_gate("MembraneRubble", rubble, Vector2(33100, 600), Vector2(150, full_height_from(600)))
	_track_barrier(_final_rubble, "final")
	_add_spire("BiometricSpire1", "street", Vector2(17600, 600))
	_add_spire("BiometricSpire2", "tower", Vector2(20500, 270))
	_add_spire("BiometricSpire3", "courtyard", Vector2(23400, 600))
	_exit = PalaceObjective.new()
	_exit.name = "ExtractionGate"
	_exit.kind = "Exit"
	_exit.position = Vector2(35100, 600)
	actors.add_child(_exit)
	_add_rescue("residential", Vector2(9650, 600), ["encounter:residential-route"], [residential_fire])
	_add_rescue("overpass", Vector2(15380, 600), ["encounter:overpass-exit"], [overpass_fire])
	_add_rescue("extraction", Vector2(33300, 600), ["encounter:extraction-guard", "barrier:final", "battery:core"], [])


## Records a barrier in the ledger when its gate is cleared.
func _track_barrier(gate: AbilityGate, id: String) -> void:
	gate.gate_cleared.connect(func() -> void: progress.complete("barrier:" + id))


## A shielded biometric spire; its shield falls once its local encounter is defeated.
func _add_spire(spire_name: String, id: String, at: Vector2) -> void:
	var spire := PalaceObjective.new()
	spire.name = spire_name
	spire.kind = "Beacon"
	spire.position = at
	spire.shield_charges = 1
	spire.neutralized.connect(func() -> void:
		if not progress.complete("spire:" + id):
			return
		if not membrane_open():
			return
		_membrane.open()
		show_dialogue(WildfireText.get_text("WF_MEMBRANE", "OCEANUS: The membrane is falling. Move, all of you, now!"), 7.0))
	_spire_defenses.append({"spire": spire, "encounter": "spire-" + id})
	actors.add_child(spire)
	var marker := Label.new()
	marker.name = "DefenseStatus"
	marker.position = Vector2(-230, -235)
	marker.size = Vector2(460, 100)
	marker.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	marker.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	marker.modulate = Color("#ffcf8a")
	marker.mouse_filter = Control.MOUSE_FILTER_IGNORE
	marker.add_theme_font_size_override("font_size", 18)
	spire.add_child(marker)


## A civilian group with its ledger prerequisites and the route fires that must be out.
func _add_rescue(id: String, at: Vector2, conditions: Array[String], fires: Array[AbilityGate]) -> void:
	var group := WildfireRescueGroup.new()
	group.name = "Rescue_" + id
	group.id = id
	group.position = at
	group.mission = self
	group.conditions = conditions
	group.route_fires = fires
	group.shelter_offset = Vector2(440, 0)
	_rescues.append(group)
	actors.add_child(group)


func spawn_enemies() -> void:
	_add_encounter("road-parry", 1200, 2)
	_add_encounter("road-dash", 3500, 3)
	_add_encounter("residential-entry", 7350, 3)
	_add_encounter("residential-roofs", 8750, 3)
	_add_encounter("residential-route", 9550, 3)
	_add_encounter("overpass-west", 12100, 2)
	_add_encounter("overpass-center", 13300, 2, 520)
	_add_encounter("overpass-east", 14500, 2)
	_add_encounter("overpass-exit", 15500, 3)
	_add_encounter("compound-barricade", 16800, 3)
	_add_encounter("spire-street", 17550, 4)
	_add_encounter("compound-approach", 18800, 3)
	_add_encounter("spire-tower", 20500, 4, 270)
	_add_encounter("compound-descent", 22000, 3)
	_add_encounter("spire-courtyard", 23400, 4)
	_add_encounter("breach-approach", 26500, 3)
	_add_encounter("breach-defense", 27600, 4)
	_add_encounter("battery-approach", 29500, 3)
	var reinforcements := _add_encounter("battery-reinforcements", 31000, 4, 600, true)
	_add_encounter("extraction-guard", 33800, 3)
	battery = WildfireBattery.new()
	battery.name = "SiegeBattery"
	battery.position = Vector2(30800, 600)
	battery.mission = self
	battery.reinforcements = reinforcements
	actors.add_child(battery)


## One authored encounter: gunners on even slots, sentries on odd slots, centred on [param x].
func _add_encounter(id: String, x: float, count: int, floor_y: float = 600.0, manual: bool = false) -> WildfireEncounter:
	var members: Array = []
	for i in count:
		members.append({"position": Vector2(x + (i - (count - 1) * 0.5) * 120.0, floor_y if i % 2 == 0 else floor_y - 140.0), "gunner": i % 2 == 0})
	var encounter := WildfireEncounter.new()
	encounter.name = "Encounter_" + id
	encounter.id = id
	encounter.mission = self
	encounter.members = members
	encounter.manual_activation = manual
	encounter.activation = Rect2(x - 650.0, floor_y - 650.0, 1300, 750)
	_encounters.append(encounter)
	actors.add_child(encounter)
	return encounter


func build_hazards() -> void:
	artillery = WildfireArtillery.new()
	artillery.name = "Artillery"
	artillery.mission = self
	artillery.lanes = [Rect2(2600, 200, 650, 400), Rect2(7450, 200, 650, 400), Rect2(18000, 200, 650, 400),
		Rect2(22200, 200, 650, 400), Rect2(26100, 200, 650, 400), Rect2(28900, 200, 2800, 400)]
	actors.add_child(artillery)


func on_level_ready() -> void:
	var oceanus := RecruitBeat.new()
	oceanus.name = "OceanusJoins"
	oceanus.level = self
	oceanus.operative = "Oceanus"
	oceanus.position = Vector2(5700, 600)
	oceanus.lines = ["OCEANUS: As long as I draw breath, they will not relocate us like cargo in our own city. The tide rises HERE.",
		WildfireText.get_text("WF_OCEANUS_LESSON", "AXIOM-7: Oceanus has joined. Practice Tidal Torrent on the isolated vent, then secure the residential route.")]
	actors.add_child(oceanus)
	var titan := RecruitBeat.new()
	titan.name = "TitanJoins"
	titan.level = self
	titan.operative = "Apex Titan"
	titan.position = Vector2(25000, 600)
	titan.lines = ["APEX TITAN: Nobody crosses me today, little ones. When the shells come, stand close. I am the wall they hit.",
		WildfireText.get_text("WF_TITAN_LESSON", "AXIOM-7: Apex Titan has joined. Practice Tectonic Slam on the safe rubble before the defended breach.")]
	actors.add_child(titan)
	var hud_root: Control = get_node("MissionHUD/HUDRoot")
	battery.bind_hud(hud_root)
	(hud_root.get_child(0) as Control).custom_minimum_size = Vector2(410, 135)
	# Set dressing_enabled=false for route blockout checks; art generation follows traversal review.
	if dressing_enabled:
		_dress_route()
	begin_arrival_presentation()
	# The generic menu banner advertises unrelated navigation controls; this mission has its own combat hints.
	_connect_finished(get_node("ConcreteWildfireIntro"), func() -> void:
		var global_node := get_node_or_null("/root/Global")
		if global_node != null:
			global_node.call("set_control_prompt_visible", false))


func _exit_tree() -> void:
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("set_control_prompt_visible", true)
	super._exit_tree()


## Adds the damaged facades and the six sector signs along the route.
func _dress_route() -> void:
	for x in [600.0, 2800.0, 4700.0, 7200.0, 8800.0, 10300.0, 16600.0, 18400.0, 22200.0, 23800.0, 26200.0, 27900.0, 29200.0, 32300.0, 34600.0]:
		var scenery := Node2D.new()
		scenery.name = "DamagedFacade"
		scenery.position = Vector2(x, 600)
		scenery.z_index = -3
		world.add_child(scenery)
		WildfireVisual.add_sprite(scenery, "facade", Vector2(950, 600), Vector2(0, -290))
	var signs := [[400.0, "WF_SECTOR_ROAD", "01 / EVACUATION ROAD"], [5400.0, "WF_SECTOR_BLOCKS", "02 / BURNING RESIDENTIAL BLOCKS"],
		[11000.0, "WF_SECTOR_OVERPASS", "03 / BROKEN OVERPASS"], [16200.0, "WF_SECTOR_COMPOUND", "04 / BIOMETRIC COMPOUND"],
		[24800.0, "WF_SECTOR_BREACH", "05 / TITAN'S BREACH"], [28300.0, "WF_SECTOR_BATTERY", "06 / SIEGE BATTERY AND EXTRACTION"]]
	for entry: Array in signs:
		var sign_label := Label.new()
		sign_label.text = WildfireText.get_text(entry[1], entry[2])
		sign_label.position = Vector2(entry[0], 340)
		sign_label.modulate = Color("#77efff")
		sign_label.add_theme_font_size_override("font_size", 23)
		world.add_child(sign_label)


func update_mission() -> void:
	for defense: Dictionary in _spire_defenses:
		var spire: PalaceObjective = defense["spire"]
		var encounter: String = defense["encounter"]
		if spire.is_shielded() and progress.has("encounter:" + encounter):
			spire.hit_shield()
		(spire.get_node("DefenseStatus") as Label).text = \
			WildfireText.get_text("WF_SPIRE_DEFENSE", "SPIRE SHIELD / {group}\n{count} LOCAL DEFENDERS REMAIN") \
				.replace("{group}", encounter).replace("{count}", str(remaining_defenders("encounter:" + encounter))) \
			if spire.is_shielded() else WildfireText.get_text("WF_SPIRE_EXPOSED", "SPIRE EXPOSED / STRIKE THE SCANNER")
	if not extraction_ready() or player.global_position.distance_to(_exit.global_position + Vector2(0, -80)) >= 130.0:
		return
	artillery.stop_forever()
	complete_mission()


func compute_objective() -> String:
	var key := ""
	var text := ""
	var x := player.global_position.x
	if x < 5200.0:
		key = "ROAD"
		text = "Follow the evacuation road; parry cyan rounds and dash between cover"
	elif not progress.has("rescue:residential"):
		key = "RESIDENTIAL"
		text = "Residential shelter: defeat guards and douse the route fire"
	elif not progress.has("rescue:overpass"):
		key = "OVERPASS"
		text = "Cross the overpass; clear guards and fire at the east shelter"
	elif not membrane_open():
		key = "SPIRES"
		text = "Defeat each spire's defenders, then destroy its exposed scanner"
	elif x < 25500.0 and not progress.has("barrier:lesson"):
		key = "TITAN"
		text = "Recruit Apex Titan beyond the membrane; practice Slam on the safe wall"
	elif not battery.destroyed():
		key = "BATTERY"
		text = "Destroy both battery relays, then the exposed core"
	elif not _final_rubble.cleared:
		key = "FINAL_WALL"
		text = "Break the final barrier with Titan's Tectonic Slam"
	elif not progress.has("rescue:extraction"):
		key = "FINAL_RESCUE"
		text = "Defeat extraction guards and secure the last civilian group"
	else:
		key = "EXTRACT"
		text = "All civilians safe. Reach extraction"
	var instruction := WildfireText.get_text("WF_OBJECTIVE_" + key, text)
	var rescue: WildfireRescueGroup = null
	for r in _rescues:
		if not r.evacuated():
			rescue = r
			break
	if rescue != null and key in ["RESIDENTIAL", "OVERPASS", "FINAL_RESCUE"]:
		instruction = rescue.id.to_upper() + " / " + rescue.status_text()
	if key in ["TITAN", "FINAL_WALL"]:
		instruction += " / " + context_glyph("karate")
	if key == "SPIRES":
		for defense: Dictionary in _spire_defenses:
			if not (defense["spire"] as PalaceObjective).collected:
				instruction = defense["encounter"] + " / " + (defense["spire"].get_node("DefenseStatus") as Label).text
				break
	return "%s %d/3 | %s %d/3\n%s" % [WildfireText.get_text("WF_EVAC", "EVAC"), civilian_groups_evacuated(),
		WildfireText.get_text("WF_SPIRES", "SPIRES"), spires_disabled(), instruction]


## Scores a point once per defeated member (the ledger refuses duplicates).
func reward_member(id: String) -> void:
	if progress.reward(id):
		score.add_point()


## Launches one gunner round from [param origin] along [param heading].
func launch_round(origin: Vector2, heading: Vector2, source: WildfireGunner) -> void:
	if gameplay_suspended:
		return
	var round_node := WildfireRound.new()
	round_node.heading = heading
	round_node.source = source
	actors.add_child(round_node)
	round_node.global_position = origin


func on_recovery_starting() -> void:
	_recovering_local = true
	artillery.cancel_pending()
	for node in get_tree().get_nodes_in_group("wildfire_rounds"):
		if is_ancestor_of(node):
			node.process_mode = Node.PROCESS_MODE_DISABLED
			node.queue_free()
	for encounter in _encounters:
		encounter.reset_incomplete()


func on_recovery_completed() -> void:
	_recovering_local = false


func can_activate_checkpoint(shrine: PalaceObjective) -> bool:
	return shrine.name != "ShrineOverpass" or progress.has("route:overpass")


## Embers instead of petals.
func build_petals() -> void:
	var embers := CPUParticles2D.new()
	embers.name = "Embers"
	embers.position = Vector2(0, 620)
	embers.amount = 90
	embers.lifetime = 7.0
	embers.preprocess = 7.0
	embers.emission_shape = CPUParticles2D.EMISSION_SHAPE_RECTANGLE
	embers.emission_rect_extents = Vector2(1300, 10)
	embers.gravity = Vector2(30, -80)
	embers.initial_velocity_min = 10.0
	embers.initial_velocity_max = 50.0
	embers.direction = Vector2.UP
	embers.spread = 25.0
	embers.color = Color(1, 0.55, 0.2, 0.85)
	embers.scale_amount_min = 1.5
	embers.scale_amount_max = 3.2
	embers.z_index = 20
	camera.add_child(embers)
