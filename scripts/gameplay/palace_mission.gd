class_name PalaceMission
extends CodeLevel
## Mission 1: the Eternal Zen Dojo. Infiltrate the garden, cross the lantern court (parry lesson),
## climb the Blossom Gorge, run the rooftops, descend into the archive, overload the shielded
## demolition beacon by parrying sentry fire, take the Data-Blade and reach the extraction gate.

const BEACON_SHIELD_CHARGES := 2
const PARRY_RANGE := 900.0

## True once the demolition beacon is destroyed.
var beacon_neutralized := false
## True once the Data-Blade is taken.
var data_blade_recovered := false

var _beacon: PalaceObjective
var _data_blade: PalaceObjective
var _extraction: PalaceObjective
var _dojo_gate: PalacePlatform
var _blade_hint_shown := false
var _blade_status: Label
# Rich labels: these two name the ability binding, which is a button image on a controller.
var _lantern_instruction: RichTextLabel
var _beacon_status: RichTextLabel
var _parry_success_remaining := 0.0
var _court_deflected := false


func mission_number() -> int:
	return 1


func music_path() -> String:
	return "res://assets/music/wardline/mission-01.ogg"


func start_position() -> Vector2:
	return Vector2(200.0, 600.0 - FEET_OFFSET)


func backdrop_path() -> String:
	return "res://assets/images/level1/palace_garden_painted.png"


func completion_line() -> String:
	return "MISSION COMPLETE  /  THE ETERNAL MEMORY"


func intro_line() -> String:
	return "KAITO: They do not just take our land; they delete our soul. We will save the story."


func shrines() -> Array:
	return [{"name": "ShrineGorge", "position": Vector2(3700, -640)}, {"name": "ShrineRooftop", "position": Vector2(5780, -640)},
		{"name": "ShrineCourt", "position": Vector2(7080, 0)}]


func fragment_positions() -> Array[Vector2]:
	return [Vector2(2085, 350), Vector2(4450, -850), Vector2(7630, -150)]


func fragment_log(found: int) -> String:
	match found:
		1: return "ARCHIVE LOG: The garden once marked the changing of each imperial season."
		2: return "ARCHIVE LOG: The dojo sheltered historians during the first occupation."
	return "ARCHIVE LOG: The Data-Blade holds the testimony of every erased district."


func build_geometry() -> void:
	var wood := PalacePlatform.Surface.WOOD
	var stone := PalacePlatform.Surface.STONE
	var wall := PalacePlatform.Surface.WALL
	var roof := PalacePlatform.Surface.ROOF
	var top := world_bounds().position.y
	# Zone A — Garden Gate: open ground, a low planter to hop, then a river gap with a stepping stone.
	add_platform(-100, 600, 1200, 700)
	add_platform(520, 540, 160, 60)
	add_platform(1230, 612, 70, 60)
	add_platform(1420, 600, 520, 700)
	# Cliff wall at the world's west edge so the player can't walk off the start.
	add_platform(-160, top, 160, 2400, wall)
	# Zone B — Lantern Court: two terraces up, an optional blossom perch, then a timber bridge under a laser.
	add_platform(1940, 500, 420, 800)
	add_platform(2360, 400, 340, 900)
	add_platform(2010, 350, 150, 22, wood, true, "FragmentPerchLantern")
	add_platform(2700, 400, 440, 26, wood, true, "LanternBridge")
	add_platform(2896, 196, 48, 28, stone, false, "LaserBracket")
	# Zone C — Blossom Gorge: a 240 px wide shaft. Alternating timber ledges every 150 px let anyone
	# climb it, while confident players can skip them with wall jumps off the carved walls.
	add_platform(3140, 400, 330, 900, stone, false, "GorgeFloor")
	add_platform(3140, -820, 90, 1070, wall, false, "GorgeWestWall")
	add_platform(3470, -640, 90, 1040, wall, false, "GorgeEastWall")
	var ledge_y: Array[float] = [250, 100, -50, -200, -350, -500]
	for i in ledge_y.size():
		add_platform(3340 if i % 2 == 0 else 3230, ledge_y[i], 130, 22, wood, true, "GorgeLedge%d" % (i + 1))
	# Zone D — Rooftop Run: tiled roofs with gaps, a high perch and a moving platform over the widest gap.
	add_platform(3560, -640, 560, 90, roof)
	add_platform(4300, -700, 360, 90, roof)
	add_platform(4380, -850, 140, 22, wood, true, "FragmentPerchRoof")
	add_platform(4860, -640, 300, 90, roof)
	add_mover("SkyFerry", Vector2(5200, -640), Vector2(240, 0), 5.5)
	add_platform(5640, -640, 420, 90, roof)
	# Zone E — Archive Descent: shelves step down into the archive. Falling just sends you to a checkpoint.
	var shelf_y: Array[float] = [-520, -400, -280, -160]
	for i in shelf_y.size():
		add_platform(6120 + i * 220, shelf_y[i], 160, 22, wood, true, "ArchiveShelf%d" % (i + 1))
	add_platform(7560, -150, 140, 22, wood, true, "FragmentPerchArchive")
	# Zone F — Archive floor and Beacon Court share one long floor; the beacon sits on a low dais.
	add_platform(6960, 0, 2400, 900, stone, false, "ArchiveCourtFloor")
	add_platform(8420, -60, 160, 60, stone, false, "BeaconDais")
	# The dojo gate runs above the camera ceiling, so wall-jumping can't bypass it.
	_dojo_gate = add_platform(8900, top, 40, -top, PalacePlatform.Surface.GATE, false, "DojoGate")
	add_platform(9360, top, 100, 1400, wall, false, "EastWall")


func build_objectives() -> void:
	_beacon = PalaceObjective.new()
	_beacon.name = "DemolitionBeacon"
	_beacon.kind = "Beacon"
	_beacon.position = Vector2(8500, -60)
	_beacon.shield_charges = BEACON_SHIELD_CHARGES
	_beacon.neutralized.connect(_on_beacon_neutralized)
	actors.add_child(_beacon)
	_data_blade = PalaceObjective.new()
	_data_blade.name = "DataBlade"
	_data_blade.kind = "Blade"
	_data_blade.sealed = true
	_data_blade.position = Vector2(9080, 0)
	actors.add_child(_data_blade)
	_extraction = PalaceObjective.new()
	_extraction.name = "ExtractionGate"
	_extraction.kind = "Exit"
	_extraction.position = Vector2(9250, 0)
	actors.add_child(_extraction)
	# Parried sentry shots near the beacon overload its shield.
	player.parry_deflected.connect(_on_parry_deflected)


func build_hazards() -> void:
	var scene := load("res://scenes/gameplay/cyber_laser_grid_2d.tscn") as PackedScene
	# Tall laser across the bridge: wait for the off-phase, then run through.
	var bridge_laser: CyberLaserGrid2D = scene.instantiate()
	bridge_laser.position = Vector2(2920, 224)
	bridge_laser.beam_length = 176.0
	bridge_laser.active_duration = 2.0
	bridge_laser.inactive_duration = 2.2
	actors.add_child(bridge_laser)
	# Low tripwire in the archive: short enough to simply jump over.
	var tripwire: CyberLaserGrid2D = scene.instantiate()
	tripwire.position = Vector2(7660, -88)
	tripwire.beam_length = 88.0
	tripwire.always_active = true
	tripwire.damage = 15.0
	actors.add_child(tripwire)
	# Surge plate; a few pixels above the floor so the player's feet overlap its damage area.
	var surge: CyberHazardFloor2D = (load("res://scenes/gameplay/cyber_hazard_floor_2d.tscn") as PackedScene).instantiate()
	surge.position = Vector2(7280, -8)
	surge.floor_width = 180.0
	surge.active_duration = 2.4
	surge.inactive_duration = 2.0
	actors.add_child(surge)


func spawn_enemies() -> void:
	var positions: Array[Vector2] = [
		Vector2(960, 330), Vector2(2140, 150), Vector2(2520, 40),
		Vector2(3850, -900), Vector2(4620, -920), Vector2(5420, -900),
		Vector2(7400, -330), Vector2(7840, -330),
		Vector2(8240, -320), Vector2(8700, -330), Vector2(8500, -470)]
	for i in positions.size():
		add_sentry("PurgeSentry%02d" % (i + 1), positions[i], 90.0 if i >= 8 else 70.0)


func on_level_ready() -> void:
	_lantern_instruction = _rich_guidance_label(get_node("MissionHUD/HUDRoot"), "LanternInstruction", Vector2(0, 230))
	_lantern_instruction.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	_lantern_instruction.offset_left = -340
	_lantern_instruction.offset_right = 340
	_lantern_instruction.offset_top = 230
	_lantern_instruction.offset_bottom = 310
	_lantern_instruction.visible = false
	# Keep all sealed-state lines above the extraction portal's lintel rather than behind its bright bar.
	_blade_status = _guidance_label(_data_blade, "BladeStatus", Vector2(-180, -260))
	_blade_status.size = Vector2(360, 105)
	_beacon_status = _rich_guidance_label(_beacon, "BeaconStatus", Vector2(-240, -245))
	_beacon_status.size = Vector2(480, 110)
	_guidance_label(world, "ArchiveRoofSign", Vector2(5700, -860)).text = WildfireText.get_text("PALACE_ARCHIVE_ROOF", "ARCHIVE →\nDESCEND THE SHELVES")
	_guidance_label(world, "ArchiveDescentSign", Vector2(6530, -420)).text = WildfireText.get_text("PALACE_ARCHIVE_DOWN", "↓ ARCHIVE / BEACON COURT →")
	var lesson := RecruitBeat.new()
	lesson.name = "ParryLesson"
	lesson.level = self
	lesson.operative = "Cyber Shogun"
	lesson.position = Vector2(1700, 600)
	lesson.lines = ["AXIOM-7: Sentry fire ahead. Time your Kinetic Parry on the shot and it becomes theirs.",
		"AXIOM-7: The demolition beacon is shielded. Only parried sentry fire can overload that field."]
	actors.add_child(lesson)


## A wrapping cyan guidance label under [param parent].
static func _guidance_label(parent: Node, label_name: String, at: Vector2) -> Label:
	var label := Label.new()
	label.name = label_name
	label.position = at
	label.size = Vector2(320, 90)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label.modulate = Color("#77efff")
	label.add_theme_font_size_override("font_size", 18)
	parent.add_child(label)
	return label


## A rich (button-image capable) cyan guidance label under [param parent].
static func _rich_guidance_label(parent: Node, label_name: String, at: Vector2) -> RichTextLabel:
	var label := InputGlyphText.create_label(18, Color.WHITE)
	label.name = label_name
	label.fit_content = false
	label.position = at
	label.size = Vector2(320, 90)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.modulate = Color("#77efff")
	parent.add_child(label)
	return label


## Updates the lesson, beacon and blade guidance texts each frame.
func _process(delta: float) -> void:
	super._process(delta)
	if _lantern_instruction == null or mission_complete or arrival_active:
		return
	_parry_success_remaining = maxf(0.0, _parry_success_remaining - delta)
	var in_court := player.position.x >= 1550.0 and player.position.x < 3100.0
	_lantern_instruction.visible = in_court and (not _court_deflected or _parry_success_remaining > 0.0)
	if _court_deflected:
		InputGlyphText.set_label(_lantern_instruction, WildfireText.get_text("PALACE_PARRY_SUCCESS", "DEFLECTION CONFIRMED / KINETIC PARRY"))
	else:
		InputGlyphText.set_label(_lantern_instruction, WildfireText.get_text("PALACE_PARRY_CONTEXT", "KINETIC PARRY / {ability} as a sentry shot lands. Deflect it back.").replace("{ability}", context_glyph("karate")))
	InputGlyphText.set_label(_beacon_status, "" if beacon_neutralized else _beacon_guidance())
	if beacon_neutralized:
		_blade_status.text = WildfireText.get_text("PALACE_BLADE_READY", "DATA-BLADE / ACCESSIBLE")
	elif _beacon.is_shielded():
		_blade_status.text = WildfireText.get_text("PALACE_BLADE_SEALED", "DATA-BLADE / SEALED\nOVERLOAD SHIELD, THEN STRIKE BEACON")
	else:
		_blade_status.text = WildfireText.get_text("PALACE_BLADE_EXPOSED", "DATA-BLADE / SEALED\nSTRIKE THE EXPOSED BEACON")
	_blade_status.modulate = Color("#77ffba") if beacon_neutralized else Color("#ffcf8a")


## The beacon line of the objective: shield charges left, or "strike it".
func _beacon_guidance() -> String:
	if _beacon.is_shielded():
		return WildfireText.get_text("PALACE_BEACON_SHIELD", "BEACON SHIELD / {charges} CHARGES\nKINETIC PARRY: {ability} as nearby sentry fire lands") \
			.replace("{charges}", str(_beacon.shield_charges)).replace("{ability}", context_glyph("karate"))
	return WildfireText.get_text("PALACE_BEACON_EXPOSED", "Shield down—strike the beacon")


## A parry in the lantern court confirms the lesson; one near a shielded beacon overloads a charge.
func _on_parry_deflected(_source: Node2D) -> void:
	if player.position.x >= 1550.0 and player.position.x < 3100.0:
		_court_deflected = true
		_parry_success_remaining = 3.0
	if beacon_neutralized or not _beacon.is_shielded():
		return
	if _beacon.global_position.distance_to(player.global_position) > PARRY_RANGE:
		return
	var dropped := _beacon.hit_shield()
	show_dialogue("BEACON SHIELD OVERLOADED. Strike it now!" if dropped else "Shield charge overloaded. Parry again.", 4.0)


## Collects fragments and runs the mission rules once (used by tests).
func collect_nearby_objectives() -> void:
	collect_fragments()
	update_mission()


func update_mission() -> void:
	var blade_distance := player.global_position.distance_to(_data_blade.global_position + Vector2(0, -60))
	if not data_blade_recovered and blade_distance < 110.0:
		if not beacon_neutralized:
			if not _blade_hint_shown:
				show_dialogue("The Data-Blade is sealed. Destroy the demolition beacon first.", 5.0)
			_blade_hint_shown = true
		else:
			data_blade_recovered = true
			_data_blade.set_collected()
			show_dialogue("DATA-BLADE SECURED. AXIOM-7: Enforcer signatures converging. Reach the extraction gate!", 8.0)
			add_sentry("ReroutedEnforcer1", Vector2(8980, -330), 100.0)
			add_sentry("ReroutedEnforcer2", Vector2(9170, -360), 100.0)
	if data_blade_recovered and player.global_position.distance_to(_extraction.global_position + Vector2(0, -80)) < 120.0:
		show_dialogue("The dojo falls, but the resistance rises. Tokyo remembers.", 6.0)
		complete_mission()


func compute_objective() -> String:
	var x := player.global_position.x
	if data_blade_recovered:
		return "Reach the extraction gate"
	if beacon_neutralized:
		return "Take the Data-Blade from the dojo core"
	if x > 7000.0:
		return _beacon_guidance()
	if x > 5600.0:
		return "Descend into the archive"
	if x > 3560.0:
		return "Run the palace rooftops"
	if x > 3100.0:
		return "Climb the Blossom Gorge"
	if x > 1500.0:
		return "Cross the Lantern Court"
	return "Infiltrate the Eternal Zen Dojo"


## Unseals the dojo gate and the Data-Blade when the beacon falls.
func _on_beacon_neutralized() -> void:
	beacon_neutralized = true
	_data_blade.sealed = false
	_dojo_gate.open()
	show_dialogue("AXIOM-7: Beacon neutralized. The dojo gate is unsealed. Take the Data-Blade!", 8.0)
