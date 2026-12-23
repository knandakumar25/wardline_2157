class_name NeonRustMission
extends CodeLevel
## Mission 3: Neon Rust. Hijack three shipments, disable both uplinks, black out the relay and escape
## with Mirage Blade. Also the duck-typed combat host of its encounters.

## The mission's sabotage ledger.
var progress := NeonRustProgress.new()
## Distance beyond which a remote encounter retires.
var encounter_retirement_distance := 1500.0

var _encounters: Array[WildfireEncounter] = []
## Seals: array of {"barrier": PalacePlatform, "event": String}.
var _seals: Array = []
## Ability targets: array of {"gate": AbilityGate, "event": String, "marker": Label}.
var _targets: Array = []
## Saved process modes during recovery: array of {"node": Node, "mode": int}.
var _recovery_modes: Array = []
var _exit: PalaceObjective
var _aura: RecruitBeat
var _mirage: RecruitBeat
var _recovering_local := false
var _previous_position := Vector2.ZERO

## The combat host's player.
var combat_player: CyberShogun:
	get:
		return player

## True while combat and hazards must hold still.
var gameplay_suspended: bool:
	get:
		return arrival_active or _recovering_local or mission_complete or player.current_health <= 0


func comms_blacked_out() -> bool:
	return progress.comms_blacked_out()


func extraction_ready() -> bool:
	return progress.can_extract()


func mission_number() -> int:
	return 3


func music_path() -> String:
	return "res://assets/music/wardline/mission-03.ogg"


func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 48000, 2120)


func start_position() -> Vector2:
	return Vector2(200, 600 - FEET_OFFSET)


func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.NEON_RUST


func platform_tint() -> Color:
	return Color(0.8, 0.98, 1)


func completion_line() -> String:
	return WildfireText.get_text("NR_COMPLETE", "MISSION COMPLETE / SHIPMENTS HIJACKED. COMM GRID BLACKED OUT.")


func intro_line() -> String:
	return "AXIOM-7: Comm towers are broadcasting denial of service. Reach the relay and black out their patrol network."


func title_card_objective(_narrative_objective: String) -> String:
	return WildfireText.get_text("NR_BRIEFING", "Hijack three shipments. Disable both uplinks. Black out the relay and escape with Mirage.")


func shrines() -> Array:
	return [{"name": "ShrineFreight", "position": Vector2(5850, 600)}, {"name": "ShrineRunoff", "position": Vector2(11850, 600)},
		{"name": "ShrineHarmonic", "position": Vector2(17850, 600)}, {"name": "ShrineWest", "position": Vector2(21900, 600)},
		{"name": "ShrineTower", "position": Vector2(27900, 600)}, {"name": "ShrineSummit", "position": Vector2(34900, -500)},
		{"name": "ShrineEscape", "position": Vector2(40900, -500)}]


func fragment_positions() -> Array[Vector2]:
	return [Vector2(8350, 400), Vector2(25050, 400), Vector2(45350, 400)]


func fragment_log(found: int) -> String:
	var text := "ARCHIVE: In the blackout, the first unscheduled train went home."
	if found == 1:
		text = "ARCHIVE: Every crate carries a stolen name. The manifests remember."
	elif found == 2:
		text = "ARCHIVE: West uplink sold the city's voices as patrol coordinates."
	return WildfireText.get_text("NR_FRAGMENT_%d" % found, text)


## Floor height at world x: depot floor, tower steps up, relay deck, escape steps down, road.
static func route_floor(x: float) -> float:
	if x < 29000.0:
		return 600.0
	if x < 34500.0:
		return 600.0 - (1 + int((x - 29000.0) / 500.0)) * 100.0
	if x < 41100.0:
		return -500.0
	if x < 43100.0:
		return -500.0 + (1 + int((x - 41100.0) / 200.0)) * 110.0
	return 600.0


func build_geometry() -> void:
	var wall := PalacePlatform.Surface.WALL
	var concrete := PalacePlatform.Surface.CONCRETE
	var steel := PalacePlatform.Surface.STEEL
	add_platform(-160, -1300, 160, 2600, wall, false, "WestWall")
	add_platform(0, 600, 29000, 700, concrete, false, "DepotFoundation")
	for i in 11:
		add_platform(29000 + i * 500, 500 - i * 100, 500, 800 + i * 100, concrete, false, "TowerStep%d" % (i + 1))
	add_platform(34500, -500, 6600, 1800, steel, false, "RelayDeck")
	for i in 10:
		add_platform(41100 + i * 200, -390 + i * 110, 200, 1800 - i * 110, steel, false, "EscapeStep%d" % (i + 1))
	add_platform(43100, 600, 4900, 700, concrete, false, "ExtractionRoad")
	add_platform(48000, -1300, 100, 2600, wall, false, "EastWall")
	# Low cover breaks gunner sightlines without exceeding the weakest operative's jump clearance.
	for x in [1800.0, 3100.0, 4700.0, 7300.0, 8700.0, 10100.0, 12900.0, 14700.0, 16200.0, 20100.0, 21100.0, 23100.0,
			24400.0, 26100.0, 28600.0, 30200.0, 31700.0, 33200.0, 35700.0, 36700.0, 37700.0, 38500.0, 39300.0,
			43500.0, 44700.0, 46100.0]:
		add_platform(x, route_floor(x) - 90.0, 150, 90, concrete, false, "DepotCover%d" % int(x))
	# Optional upper service decks have two-way local access and safe stationary ground underneath.
	for x in [6800.0, 9400.0, 12500.0, 15300.0, 22600.0, 25400.0]:
		add_platform(x, 500, 180, 100, concrete)
		add_platform(x + 150.0, 400, 600, 24, steel, true, "ServiceDeck%d" % int(x))
		add_platform(x + 720.0, 500, 180, 100, concrete)
	for x in [8100.0, 24800.0, 45100.0]:
		add_platform(x, 500, 180, 100, concrete)
		add_platform(x + 150.0, 400, 240, 24, steel, true, "ArchivePerch%d" % int(x))
	_build_depot_artwork()


func _build_depot_artwork() -> void:
	for i in 12:
		var x := 1400.0 + i * 3900.0
		var backdrop := Node2D.new()
		backdrop.name = "DepotScenery%d" % i
		backdrop.position = Vector2(x, route_floor(x))
		backdrop.z_index = -5
		backdrop.modulate = Color(0.65, 0.75, 0.85, 0.85)
		world.add_child(backdrop)
		NeonRustVisual.add_sprite(backdrop, "depot", Vector2(1900, 950), Vector2(0, -430))
	for x in [7400.0, 9900.0, 12800.0, 15600.0, 22900.0, 25700.0]:
		var freight := Node2D.new()
		freight.name = "FreightArt%d" % int(x)
		freight.position = Vector2(x, 600)
		freight.z_index = -2
		world.add_child(freight)
		NeonRustVisual.add_sprite(freight, "freight", Vector2(900, 390), Vector2(0, -162))
	for x in [13400.0, 16600.0, 35800.0, 38600.0]:
		var machine := Node2D.new()
		machine.name = "MachineryArt%d" % int(x)
		machine.position = Vector2(x, route_floor(x))
		machine.z_index = -2
		world.add_child(machine)
		NeonRustVisual.add_sprite(machine, "machinery", Vector2(330, 350), Vector2(0, -158))
	for x in [29400.0, 30900.0, 32400.0, 33900.0]:
		var support := Node2D.new()
		support.name = "TowerSupportArt%d" % int(x)
		support.position = Vector2(x, route_floor(x))
		support.z_index = -3
		world.add_child(support)
		NeonRustVisual.add_sprite(support, "support", Vector2(410, 650), Vector2(0, -290))


## An ability target for ledger event [param id], with a status label and sprite.
func _target(target_name: String, kind: AbilityGate.Kind, x: float, id: String, full_height: bool = true) -> AbilityGate:
	var floor_y := route_floor(x)
	var gate := add_gate(target_name, kind, Vector2(x, floor_y), Vector2(90, full_height_from(floor_y) if full_height else 140))
	gate.acceptance = func() -> bool: return not gameplay_suspended and progress.can_complete(id)
	var marker := Label.new()
	marker.name = "ObjectiveStatus"
	marker.position = Vector2(-240, -285)
	marker.size = Vector2(480, 130)
	marker.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	marker.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	marker.modulate = Color("#77efff")
	marker.mouse_filter = Control.MOUSE_FILTER_IGNORE
	marker.add_theme_font_size_override("font_size", 18)
	gate.add_child(marker)
	_targets.append({"gate": gate, "event": id, "marker": marker})
	var art := "coupler" if id.begins_with("coupler:") else ("sonic" if kind == AbilityGate.Kind.SONIC_LOCK else "machinery")
	NeonRustVisual.add_sprite(gate, art, Vector2(150, 180), Vector2(0, -90))
	gate.gate_cleared.connect(func() -> void:
		if not progress.complete(id):
			return
		if kind == AbilityGate.Kind.FIRE_VENT:
			gate.secure_for_evacuation()
		show_dialogue(WildfireText.get_text("NR_DONE_" + id.replace(":", "_").to_upper(), "AXIOM-7: Target secured. Proceed to the next objective."), 5.0))
	return gate


func build_objectives() -> void:
	_target("CollapsedWall", AbilityGate.Kind.RUBBLE_WALL, 1500, "barrier:insertion")
	_target("FreightShipment", AbilityGate.Kind.RUBBLE_WALL, 11400, "shipment:freight")
	_target("RunoffShipment", AbilityGate.Kind.FIRE_VENT, 17300, "shipment:runoff", false)
	# Fire cannot physically block traversal, so the interlock opens only after the douse succeeds.
	_add_seal("RunoffInterlock", 17600, "shipment:runoff")
	_target("AuraPracticeLock", AbilityGate.Kind.SONIC_LOCK, 19500, "lesson:aura")
	_target("HarmonicShipment", AbilityGate.Kind.SONIC_LOCK, 27200, "shipment:harmonic")
	_target("WestUplink", AbilityGate.Kind.SONIC_LOCK, 27600, "uplink:west")
	_target("EastUplink", AbilityGate.Kind.SONIC_LOCK, 34550, "uplink:east")
	_target("WestCoupler", AbilityGate.Kind.SONIC_LOCK, 36900, "coupler:west")
	_target("EastCoupler", AbilityGate.Kind.SONIC_LOCK, 37900, "coupler:east")
	var relay := _target("CommRelay", AbilityGate.Kind.SONIC_LOCK, 39700, "relay:central")
	relay.gate_cleared.connect(func() -> void:
		show_dialogue("AURA PHOENICIA: Listen. That is what a free city sounds like. Comm grid down.", 8.0))
	_add_seal("PracticeInterlock", 40800, "lesson:mirage")
	_exit = PalaceObjective.new()
	_exit.name = "ExtractionGate"
	_exit.kind = "Exit"
	_exit.position = Vector2(47700, 600)
	actors.add_child(_exit)


func build_hazards() -> void:
	for x in [13700.0, 15900.0]:
		var fire := add_gate("CoolingFire%d" % int(x), AbilityGate.Kind.FIRE_VENT, Vector2(x, 600), Vector2(160, 130))
		fire.acceptance = func() -> bool: return not gameplay_suspended
	for x in [29900.0, 31400.0, 32900.0]:
		var beam := add_laser_field(Vector2(x, route_floor(x) - 240.0), 240.0, 25.0)
		beam.always_active = false
		beam.active_duration = 2.0
		beam.inactive_duration = 2.2
	var practice := add_laser_field(Vector2(40500, -1300), 800.0, 0.0)
	practice.name = "MiragePracticeBeam"
	for x in [43800.0, 45000.0, 46600.0]:
		add_laser_field(Vector2(x, -1300), 1900.0)
	for child in actors.get_children():
		if child is CyberLaserGrid2D:
			NeonRustVisual.add_sprite(child, "laser", Vector2(110, 240), Vector2(0, child.beam_length - 100.0))


func _add_seal(seal_name: String, x: float, id: String) -> void:
	var barrier := add_platform(x, -1300, 24, full_height_from(route_floor(x)), PalacePlatform.Surface.GATE, false, seal_name)
	_seals.append({"barrier": barrier, "event": id})


## An encounter member at x. Gunners stand on the highest solid platform that spans x.
func _member(x: float, gunner: bool) -> Dictionary:
	var floor_y := route_floor(x)
	if gunner:
		for child in world.get_children():
			if child is PalacePlatform:
				var platform := child as PalacePlatform
				if platform.surface != PalacePlatform.Surface.GATE and platform.surface != PalacePlatform.Surface.WALL \
						and x >= platform.position.x and x <= platform.position.x + platform.size.x:
					floor_y = minf(floor_y, platform.position.y)
	return {"position": Vector2(x, floor_y - (0.0 if gunner else 145.0)), "gunner": gunner}


func spawn_enemies() -> void:
	var centers := [[800.0, 2800.0, 4400.0], [6600.0, 8000.0, 9400.0, 10600.0], [12400.0, 14300.0, 16200.0],
		[20100.0, 20900.0], [22500.0, 23900.0, 25300.0, 26500.0], [28400.0, 29800.0, 31300.0, 32800.0, 33800.0],
		[35400.0, 36400.0, 37400.0, 38200.0, 39000.0], [43200.0, 44400.0, 45800.0, 47200.0]]
	for sector in centers.size():
		for group in centers[sector].size():
			var s: int = sector + 1
			var g: int = group + 1
			var id := "s%d-%d" % [s, g]
			var x: float = centers[sector][group]
			var floor_y := route_floor(x)
			var encounter := WildfireEncounter.new()
			encounter.name = "Encounter_" + id
			encounter.id = id
			encounter.mission = self
			encounter.activation = Rect2(x - 430.0, floor_y - 650.0, 900, 850)
			encounter.manual_activation = s == 7 and g >= 4
			if g % 2 == 0:
				encounter.members = [_member(x + 120.0, true), _member(x + 300.0, false), _member(x - 80.0, false), _member(x + 390.0, true)]
			else:
				encounter.members = [_member(x + 100.0, true), _member(x + 270.0, false), _member(x - 70.0, false)]
			if s == 7 and g == 4:
				encounter.acceptance = func() -> bool: return progress.has("coupler:east")
			if s == 7 and g == 5:
				encounter.acceptance = func() -> bool: return progress.has("encounter:s7-4")
			_encounters.append(encounter)
			actors.add_child(encounter)
			var required := NeonRustProgress.REQUIRED_ENCOUNTERS.has("encounter:" + id)
			var role := Label.new()
			role.name = "FormationRole"
			role.position = Vector2(x - 210.0, floor_y - 360.0)
			role.size = Vector2(420, 75)
			role.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			role.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
			role.modulate = Color("#ffcf8a")
			role.mouse_filter = Control.MOUSE_FILTER_IGNORE
			role.text = id + " / " + (WildfireText.get_text("NR_REQUIRED_DEFENSE", "OBJECTIVE DEFENDERS") if required \
				else WildfireText.get_text("NR_OPTIONAL_PATROL", "OPTIONAL PATROL / SCORE BONUS"))
			role.add_theme_font_size_override("font_size", 18)
			world.add_child(role)
			if required:
				_add_seal("CombatSeal_" + id, x + 470.0, "encounter:" + id)


func on_level_ready() -> void:
	_aura = RecruitBeat.new()
	_aura.name = "PhoeniciaJoins"
	_aura.level = self
	_aura.operative = "Aura Phoenicia"
	_aura.position = Vector2(18700, 600)
	_aura.recruitment_condition = func() -> bool: return not gameplay_suspended and progress.has("shipment:runoff")
	_aura.lesson_condition = func() -> bool: return progress.has("lesson:aura")
	_aura.lines = ["AURA PHOENICIA: Their denial-of-service hums in C-flat. Offended, honestly. Let me answer it.",
		"AXIOM-7: Aura Phoenicia has joined. Her Harmonic Pulse can open sonic locks, like the door at the tower."]
	_mirage = RecruitBeat.new()
	_mirage.name = "MirageJoins"
	_mirage.level = self
	_mirage.operative = "Mirage Blade"
	_mirage.position = Vector2(40150, -500)
	_mirage.recruitment_condition = func() -> bool: return not gameplay_suspended and comms_blacked_out()
	_mirage.lesson_condition = func() -> bool: return progress.has("lesson:mirage")
	_mirage.lines = ["MIRAGE BLADE: Patrols are blind. The route to the Border Fortress is open. Moving before you finish applauding.",
		"AXIOM-7: Mirage Blade has joined. His Phase Blink slips through laser fields that would kill anyone else."]
	actors.add_child(_aura)
	actors.add_child(_mirage)
	player.ability_used.connect(_on_ability_used)
	_previous_position = player.position
	begin_arrival_presentation(_make_overlay("NeonRustIntro"))


## Completes the Mirage lesson when Phase Blink crosses the practice beam.
func _on_ability_used(tag: String) -> void:
	if gameplay_suspended or tag != LevelCatalog.PHASE or not _mirage.triggered or player.active_profile.display_name != "Mirage Blade":
		return
	if _previous_position.x < 40500.0 and _previous_position.x >= 40320.0 and player.position.x > 40528.0 \
			and player.position.x - _previous_position.x >= 96.0 and player.is_phased and absf(player.position.y + 546.0) < 90.0:
		progress.complete("lesson:mirage")


func update_mission() -> void:
	if gameplay_suspended:
		return
	for target: Dictionary in _targets:
		var marker: Label = target["marker"]
		marker.text = InputGlyphText.to_plain(_target_guidance(target["event"]))
		marker.visible = not progress.has(target["event"])
	if _aura.triggered:
		progress.complete("recruit:aura")
	if _mirage.triggered:
		progress.complete("recruit:mirage")
	# Evaluate mission success before the recruit lesson check on the next tick.
	if progress.has("lesson:mirage") and not _mirage.completed:
		_mirage.check_lesson_success()
	for seal: Dictionary in _seals:
		if progress.has(seal["event"]) and not seal["barrier"].is_open:
			seal["barrier"].open()
	if progress.has("coupler:east"):
		for encounter in _encounters:
			if encounter.manual_activation and absf(player.position.x - encounter.activation.get_center().x) <= encounter_retirement_distance:
				encounter.activate()
	_previous_position = player.position
	if extraction_ready() and player.global_position.distance_to(_exit.global_position + Vector2(0, -80)) < 130.0:
		complete_mission()


func compute_objective() -> String:
	var objective := progress.objective()
	var key: String = objective["key"]
	var target := ""
	match key:
		"BREACH": target = "barrier:insertion"
		"FREIGHT": target = "shipment:freight"
		"RUNOFF": target = "shipment:runoff"
		"PRACTICE": target = "lesson:aura"
		"CARGO": target = "shipment:harmonic"
		"WEST": target = "uplink:west"
		"EAST": target = "uplink:east"
		"COUPLER_W": target = "coupler:west"
		"COUPLER_E": target = "coupler:east"
		"REINFORCE", "RELAY": target = "relay:central"
	var instruction: String = _target_guidance(target) if not target.is_empty() \
		else WildfireText.get_text("NR_" + key + "_LOCAL", objective["text"])
	if key == "PHASE" or key == "ESCAPE":
		instruction += " / " + context_glyph("karate")
	return WildfireText.interpolate("UI_NEONRUSTMISSION_COMPUTEOBJECTIVE_DD0F3113",
		"{0}/3 CARGO  {1}/2 UPLINKS\n{2}",
		[progress.shipments(), progress.uplinks(), instruction])


## Operative hint, local defender counts and ability prompt for target [param id].
func _target_guidance(id: String) -> String:
	var operative := "Aura Phoenicia / Harmonic Pulse"
	if id == "barrier:insertion" or id == "shipment:freight":
		operative = "Apex Titan / Slam"
	elif id == "shipment:runoff":
		operative = "Oceanus / Tidal Torrent"
	var parts: Array[String] = []
	for d in NeonRustProgress.defenders(id):
		if progress.has(d):
			continue
		var remaining := 0
		for e in _encounters:
			if "encounter:" + e.id == d:
				remaining = e.remaining_members()
				break
		parts.append(d.substr(10) + ": " + str(remaining))
	var blockers := ", ".join(parts)
	var use_key := "RESONATE"
	if id == "shipment:runoff":
		use_key = "DOUSE"
	elif id == "barrier:insertion" or id == "shipment:freight":
		use_key = "SLAM"
	return WildfireText.get_text("NR_TARGET_" + id.replace(":", "_").to_upper(), id.replace(":", " ").to_upper()) + "\n" \
		+ (WildfireText.get_text("NR_LOCAL_DEFENDERS", "LOCAL DEFENDERS / {groups}").replace("{groups}", blockers) + "\n" if not blockers.is_empty() else "") \
		+ WildfireText.get_text("NR_USE_" + use_key, operative) + " / " + context_glyph("karate")


func has_combat_event(id: String) -> bool:
	return progress.has(id)


## Records a finished encounter; refused while recovering.
func try_complete_combat_event(id: String) -> bool:
	return not gameplay_suspended and progress.complete(id)


## At most six enemies live at once; remote patrols retire first so they cannot hold the budget.
func can_activate_encounter(members: int) -> bool:
	for encounter in _encounters:
		encounter.retire_if_remote()
	var living := 0
	for e in _encounters:
		living += e.living_members()
	return living + members <= 6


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


func on_recovery_starting() -> void:
	_recovering_local = true
	for node in get_tree().get_nodes_in_group("wildfire_rounds"):
		if is_ancestor_of(node):
			node.process_mode = Node.PROCESS_MODE_DISABLED
			node.queue_free()
	for encounter in _encounters:
		encounter.reset_incomplete()
	for node in actors.find_children("*", "", true, false):
		if node.is_queued_for_deletion():
			continue
		_recovery_modes.append({"node": node, "mode": node.process_mode})
		node.process_mode = Node.PROCESS_MODE_DISABLED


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
	var needed := ""
	match str(shrine.name):
		"ShrineFreight": needed = "barrier:insertion"
		"ShrineRunoff": needed = "shipment:freight"
		"ShrineHarmonic": needed = "shipment:runoff"
		"ShrineWest": needed = "lesson:aura"
		"ShrineTower": needed = "uplink:west"
		"ShrineSummit": needed = "uplink:east"
		"ShrineEscape": needed = "lesson:mirage"
	return progress.has(needed)


## Drifting dust instead of petals.
func build_petals() -> void:
	var dust := CPUParticles2D.new()
	dust.name = "Dust"
	dust.position = Vector2(0, -620)
	dust.amount = 60
	dust.lifetime = 9.0
	dust.preprocess = 9.0
	dust.emission_shape = CPUParticles2D.EMISSION_SHAPE_RECTANGLE
	dust.emission_rect_extents = Vector2(1300, 10)
	dust.gravity = Vector2(60, 30)
	dust.initial_velocity_min = 10.0
	dust.initial_velocity_max = 30.0
	dust.direction = Vector2.ONE
	dust.spread = 40.0
	dust.color = Color(0.55, 0.95, 1, 0.55)
	dust.scale_amount_min = 1.2
	dust.scale_amount_max = 2.6
	dust.z_index = 20
	camera.add_child(dust)
