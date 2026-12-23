class_name NamesWithoutNumbersMission
extends CodeLevel
## Mission 5: Names Without Numbers. Recover three sets of original identity records, isolate the
## exclusion command, survive three finite security waves, commit the identities and extract. This
## class is also the duck-typed combat host of its encounters and the owner of the registry terminals.

## The mission's progress ledger.
var progress := NamesProgress.new()

var _encounters: Array[WildfireEncounter] = []
var _terminals: Array[RecoveryTerminal] = []
## Seals: array of {"wall": PalacePlatform, "event": String}.
var _seals: Array = []
## Saved process modes during recovery: array of {"node": Node, "mode": int}.
var _recovery_modes: Array = []
var _civilian_gates: Array[Sprite2D] = []
var _dialogue: NamesDialogue
var _accepted: AudioStreamPlayer
var _recovering_local := false
var _sector := -1
var _previous := Vector2.ZERO

## The combat host's player.
var combat_player: CyberShogun:
	get:
		return player

## True while combat and hazards must hold still.
var gameplay_suspended: bool:
	get:
		return _recovering_local or mission_complete or not is_inside_tree() or get_tree().paused

## Cover blocks on the ground (also used to place enemies on top of them).
const COVER_XS: Array[float] = [2200.0, 3100.0, 5100.0, 6500.0, 7600.0, 9400.0, 10100.0, 11500.0, 13400.0,
	14500.0, 16300.0, 18200.0, 20700.0, 22500.0, 23500.0]
## Archive stair routes: start x and step count.
const ROUTES: Array = [[13200.0, 2], [15300.0, 4], [17600.0, 1]]
## Low steps leading to the elevated catwalks.
const STEP_XS: Array[float] = [2400.0, 10450.0, 17350.0]


func mission_number() -> int:
	return 5


func world_bounds() -> Rect2i:
	return Rect2i(0, -900, 28000, 1900)


func start_position() -> Vector2:
	return Vector2(200, 554)


func platform_tint() -> Color:
	return Color(0.65, 0.74, 0.83)


func music_path() -> String:
	return "res://assets/music/wardline/mission-05.ogg"


func title_card_title(_narrative_title: String) -> String:
	return WildfireText.get_text("NAMES_TITLE", LevelCatalog.get_entry(5)["title"])


func title_card_objective(_narrative_objective: String) -> String:
	return WildfireText.get_text("NAMES_BRIEFING", "Recover original identity records. Stop exclusion. Restore access.")


func intro_line() -> String:
	return WildfireText.get_text("NAMES_INTRO", "MIRAGE: Service passage below the processing hall. White scanner light burns; wait in the dark recesses.")


func shrines() -> Array:
	return [{"name": "Service", "position": Vector2(500, 600)}, {"name": "Hall", "position": Vector2(4300, 600)},
		{"name": "Utilities", "position": Vector2(8800, 600)}, {"name": "Records", "position": Vector2(12800, 600)},
		{"name": "Core", "position": Vector2(19800, 600)}, {"name": "District", "position": Vector2(24500, 600)}]


func fragment_positions() -> Array[Vector2]:
	return [Vector2(2650, 400), Vector2(10700, 400), Vector2(17600, 300)]


func fragment_log(found: int) -> String:
	var text := "CIVILIAN TESTIMONY: Keep the original. That was what my mother said. A name is more than permission to pass."
	if found == 1:
		text = "CIVILIAN TESTIMONY: My daughter wrote our names inside her coat. The scanner called us a number that no longer existed."
	elif found == 2:
		text = "CIVILIAN TESTIMONY: I repaired these water pipes for thirty years. Yesterday the district said I had never lived here."
	return WildfireText.get_text("NAMES_FRAGMENT_%d" % found, text)


func build_geometry() -> void:
	var wall := PalacePlatform.Surface.WALL
	var steel := PalacePlatform.Surface.STEEL
	var concrete := PalacePlatform.Surface.CONCRETE
	add_platform(-100, -900, 100, 2000, wall)
	add_platform(0, 600, 28000, 900, concrete, false, "DistrictFloor")
	add_platform(28000, -900, 100, 2000, wall)
	# Architectural wall columns for wall-sliding and wall-jumping.
	for wx in [1200.0, 1380.0, 4800.0, 7400.0, 9600.0, 11400.0, 21000.0, 23000.0]:
		add_platform(wx, 260, 24, 340, wall, false)
	# One-way catwalks and service gantries across the six sectors: x, top, width.
	for c in [[800, 430, 360], [1600, 410, 420], [3200, 420, 380], [4600, 430, 440], [5800, 410, 420], [7100, 430, 460],
			[9100, 430, 380], [9800, 340, 360], [11200, 420, 420], [14100, 330, 420], [16600, 250, 400], [18500, 380, 420],
			[20700, 440, 400], [21800, 370, 460], [22900, 440, 420], [25200, 430, 400], [26300, 430, 400]]:
		add_platform(c[0], c[1], c[2], 22, steel, true)
	for x in STEP_XS:
		add_platform(x, 500, 180, 100, steel)
		add_platform(x + 180.0, 400, 400, 22, steel, true)
	# Each required archive room approach: low cover, raised gallery, then descending utility stairs.
	for route: Array in ROUTES:
		var start: float = route[0]
		var n: int = route[1]
		for i in n:
			add_platform(start + i * 180.0, 500 - i * 100, 180, 100 + i * 100, steel, false)
		add_platform(start + n * 180.0, 600 - n * 100, 650, n * 100, steel, false)
		for i in n:
			add_platform(start + n * 180.0 + 650.0 + i * 180.0, 600 - (n - i - 1) * 100, 180, maxi(22, (n - i - 1) * 100), steel, false)
	for x in COVER_XS:
		add_platform(x, 520, 110, 80, concrete)
	for entry in [[4150.0, "phase"], [8600.0, "signal"], [12500.0, "maintenance"], [15100.0, "record:1"],
			[17400.0, "record:2"], [19500.0, "record:3"], [24200.0, "defense:3"], [27400.0, "commit"]]:
		_seal(entry[0], entry[1])


## A full-height gate that opens when ledger event [param id] is done.
func _seal(x: float, id: String) -> void:
	var wall := add_platform(x, -900, 24, 1500, PalacePlatform.Surface.GATE, false, "Seal" + id.replace(":", "_"))
	_seals.append({"wall": wall, "event": id})


func _terminal(id: String, caption: String, at: Vector2) -> void:
	var terminal := RecoveryTerminal.new()
	terminal.name = "Terminal" + id.replace(":", "_")
	terminal.objective = id
	terminal.caption = caption
	terminal.position = at
	terminal.mission = self
	_terminals.append(terminal)
	actors.add_child(terminal)


## An ability device that commits ledger event [param id] when its ability lands and the ledger allows.
func _device(id: String, kind: AbilityGate.Kind, at: Vector2) -> void:
	var device := add_gate("Device" + id, kind, at, Vector2(80, 140))
	device.acceptance = func() -> bool: return not gameplay_suspended and progress.can_complete(id)
	device.gate_cleared.connect(func() -> void:
		if commit_objective(id) and kind == AbilityGate.Kind.FIRE_VENT:
			device.secure_for_evacuation())


func build_objectives() -> void:
	_device("signal", AbilityGate.Kind.SONIC_LOCK, Vector2(8200, 600))
	_device("coolant", AbilityGate.Kind.FIRE_VENT, Vector2(10900, 600))
	_device("maintenance", AbilityGate.Kind.RUBBLE_WALL, Vector2(12100, 600))
	_terminal("record:1", "Authenticate family register", Vector2(13900, 400))
	_terminal("record:2", "Authenticate residency register", Vector2(16350, 200))
	_terminal("record:3", "Authenticate civic register", Vector2(18300, 500))
	_terminal("isolate", "Isolate the exclusion command", Vector2(20300, 600))
	_terminal("commit", "Commit recovered identities", Vector2(25000, 600))
	_terminal("extract", "Extract through accepted access", Vector2(27700, 600))


func build_hazards() -> void:
	for x in [1100.0, 1800.0, 5400.0, 6900.0, 7900.0]:
		var scanner := RegistryScanner.new()
		scanner.name = "Scanner%d" % int(x)
		scanner.position = Vector2(x, 600)
		scanner.mission = self
		actors.add_child(scanner)


## The floor height at world x, accounting for archive stairs, cover blocks and steps.
static func enemy_floor(x: float) -> float:
	var floor_y := 600.0
	for route: Array in ROUTES:
		var start: float = route[0]
		var n: int = route[1]
		var deck := start + n * 180.0
		var end_x := deck + 650.0
		if x >= start and x < deck:
			floor_y = 500.0 - int((x - start) / 180.0) * 100.0
		elif x >= deck and x < end_x:
			floor_y = 600.0 - n * 100.0
		elif x >= end_x and x < end_x + n * 180.0:
			floor_y = 600.0 - (n - int((x - end_x) / 180.0) - 1) * 100.0
	for cover in COVER_XS:
		if x >= cover and x < cover + 110.0:
			floor_y = minf(floor_y, 520.0)
	for step in STEP_XS:
		if x >= step and x < step + 180.0:
			floor_y = minf(floor_y, 500.0)
	return floor_y


func spawn_enemies() -> void:
	# Paired required groups sit just beyond their 1,250 px activation span so one approach does not
	# wake two full formations together. Objective order and count stay fixed.
	var xs := [2500.0, 3800.0, 5000.0, 6500.0, 8000.0, 9400.0, 10700.0, 12000.0, 13300.0, 14600.0, 15700.0,
		17000.0, 17900.0, 19200.0, 21400.0, 22500.0, 23400.0]
	for i in xs.size():
		var id: String = progress.formations[i]
		var x: float = xs[i]
		var is_core := id.begins_with("core")
		var is_service := id.begins_with("service")
		var gunner_warn := 1.25 if is_core else (1.35 if is_service else 1.45)
		var gunner_rec := 2.2 if is_core else (2.4 if is_service else 2.6)
		var sentry_warn := 0.85 if is_core else (0.9 if is_service else 1.0)
		# Exactly three members; composition varies by area. The flag is "gunner" (the C# local tuple
		# called it "Sentry" by mistake, but WildfireEncounter.Members reads it as Gunner).
		var members: Array
		if is_service:
			members = [_member(x + 80.0, 0.0, true), _member(x + 240.0, 0.0, true), _member(x - 120.0, 170.0, false)]
		elif is_core and id == "core3":
			members = [_member(x + 60.0, 0.0, true), _member(x + 240.0, 0.0, true), _member(x - 140.0, 170.0, false)]
		else:
			members = [_member(x + 100.0, 0.0, true), _member(x + 270.0, 170.0, false), _member(x - 120.0, 170.0, false)]
		var e := WildfireEncounter.new()
		e.name = "Formation" + id
		e.id = id
		e.mission = self
		e.manual_activation = is_core
		e.gunner_warning_duration = gunner_warn
		e.gunner_recovery_duration = gunner_rec
		e.sentry_warning_duration = sentry_warn
		e.activation = Rect2(x - 500.0, -200, 1250, 1000)
		e.acceptance = func() -> bool: return progress.can_start_formation(id)
		e.members = members
		_encounters.append(e)
		actors.add_child(e)


## One encounter member at x, [param lift] above the floor. [param gunner] marks a ranged enemy.
func _member(x: float, lift: float, gunner: bool) -> Dictionary:
	return {"position": Vector2(x, enemy_floor(x) - lift), "gunner": gunner}


func on_level_ready() -> void:
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("set_control_prompt_visible", false)
	_dialogue = NamesDialogue.new()
	_dialogue.name = "NamesDialogue"
	_dialogue.mission = self
	add_child(_dialogue)
	player.ability_used.connect(_on_ability)
	_previous = player.position
	_accepted = AudioStreamPlayer.new()
	_accepted.name = "AccessAccepted"
	_accepted.bus = "SFX"
	_accepted.volume_db = -14.0
	_accepted.process_mode = Node.PROCESS_MODE_PAUSABLE
	add_child(_accepted)
	var music := get_node_or_null("AudioStreamPlayer") as AudioStreamPlayer
	# Bus and level come from the music gain table; keep pausing and looping.
	if music != null:
		music.process_mode = Node.PROCESS_MODE_PAUSABLE
		if music.stream is AudioStreamOggVorbis:
			(music.stream as AudioStreamOggVorbis).loop = true
	_build_artwork()


## Completes the phase lesson when Mirage Blade phases through the white service marker.
func _on_ability(tag: String) -> void:
	if not gameplay_suspended and tag == LevelCatalog.PHASE and player.is_phased and _previous.x >= 3700.0 \
			and _previous.x < 3950.0 and player.position.x > 3950.0 and player.position.x - _previous.x >= 96.0 \
			and absf(player.position.y - 554.0) < 90.0:
		commit_objective("phase")


## Commits a ledger event and plays its side effects. Returns true when the event was newly recorded.
func commit_objective(id: String) -> bool:
	if gameplay_suspended or not progress.complete(id):
		return false
	if id == "extract":
		_dialogue.cancel()
		_clear_rounds()
		complete_mission()
		return true
	_dialogue.enqueue(id.replace(":", "_"))
	if id == "commit":
		var sound := "res://assets/audio/names/accepted.ogg"
		if ResourceLoader.exists(sound):
			_accepted.stream = load(sound)
			_accepted.play()
		var status := world.get_node("AccessStatus") as Label
		status.text = WildfireText.get_text("NAMES_ACCESS_ACCEPTED", "ACCEPTED / CIVILIAN ACCESS RESTORED")
		status.modulate = Color("85dacb")
		for gate in _civilian_gates:
			var texture := OptionalArt.texture("res://assets/environment/names/access_restored.png")
			if texture != null: # absent until the art is regenerated
				gate.texture = texture
	return true


func update_mission() -> void:
	if gameplay_suspended:
		return
	var x := player.position.x
	var sector := 0 if x < 4300.0 else (1 if x < 8800.0 else (2 if x < 12800.0 else (3 if x < 19800.0 else (4 if x < 24500.0 else 5))))
	if sector != _sector:
		_sector = sector
		_dialogue.enqueue("sector%d" % sector)
	for seal: Dictionary in _seals:
		if progress.has(seal["event"]) and not seal["wall"].is_open:
			seal["wall"].open()
	# Core stages can be fought from either side of cover; all spawn in the same defended recovery room.
	for encounter in _encounters:
		if encounter.manual_activation and x >= 19800.0 and x < 24200.0 and progress.can_start_formation(encounter.id):
			encounter.activate()
	for stage in range(1, 4):
		if progress.can_complete("defense:%d" % stage):
			commit_objective("defense:%d" % stage)
	var terminal: RecoveryTerminal = null
	for t in _terminals:
		if t.in_range() and not progress.has(t.objective):
			terminal = t
			break
	if terminal != null:
		if progress.can_complete(terminal.objective):
			show_prompt(context_glyph("attack") + " / " + WildfireText.get_text("NAMES_TAP_CONSOLE", "tap console") + " / "
				+ WildfireText.get_text("NAMES_TERMINAL_" + terminal.objective.replace(":", "_").to_upper(), terminal.caption))
		else:
			show_prompt(WildfireText.get_text("NAMES_TERMINAL_LOCKED", "TERMINAL LOCKED") + " / " + compute_objective())
			_dialogue.enqueue("hint")
		if Input.is_action_just_pressed("attack"):
			terminal.try_interact()
	elif x > 3650.0 and not progress.has("phase"):
		show_prompt(WildfireText.get_text("NAMES_PHASE_PROMPT", "MIRAGE / PHASE THROUGH THE WHITE SERVICE MARKER") + " / " + context_glyph("karate"))
	else:
		hide_prompt()
	_previous = player.position


func compute_objective() -> String:
	var current := progress.current()
	var text := "Civilian access accepted. Extract at the eastern gate."
	match current:
		"phase": text = "Clear service defenders. Mirage: phase through the white service marker."
		"signal": text = "Clear processing security. Aura: resonate at the eastern scanner control."
		"coolant": text = "Clear utility defenders. Oceanus: stabilize the archive coolant intake."
		"maintenance": text = "Titan: open the damaged maintenance wall. Protect the originals."
		"record:1": text = "Clear family archive defenders. Recover original set 1 on the low gallery."
		"record:2": text = "Clear residency defenders. Recover set 2 on the upper archive gallery."
		"record:3": text = "Clear civic defenders. Recover set 3 above the maintenance return."
		"isolate": text = "Use the registry entrance console to isolate the exclusion command."
		"defense:1": text = "Recovery 1/3: defeat the first finite security formation."
		"defense:2": text = "Recovery 2/3: defeat the second finite security formation."
		"defense:3": text = "Recovery 3/3: defeat the final security formation."
		"commit": text = "Commit all recovered identities at the district access console."
	return WildfireText.get_text("NAMES_OBJECTIVE_" + current.replace(":", "_").to_upper(), text)


func has_objective(id: String) -> bool:
	return progress.has(id)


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


func _clear_rounds() -> void:
	for n in get_tree().get_nodes_in_group("wildfire_rounds"):
		if is_ancestor_of(n):
			n.process_mode = Node.PROCESS_MODE_DISABLED
			n.queue_free()


func on_recovery_starting() -> void:
	_recovering_local = true
	_dialogue.cancel()
	_accepted.stop()
	_clear_rounds()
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
	_previous = player.position
	_recovering_local = false


func can_activate_checkpoint(shrine: PalaceObjective) -> bool:
	if gameplay_suspended:
		return false
	match str(shrine.name):
		"Service": return true
		"Hall": return progress.has("phase")
		"Utilities": return progress.has("signal")
		"Records": return progress.has("maintenance")
		"Core": return progress.has("record:3")
		"District": return progress.has("defense:3")
	return false


## Adds one environment sprite when its art file exists; access_denied sprites are remembered so the
## commit can swap them for the restored art.
func _art(art_name: String, at: Vector2, size: Vector2, z: int = -2) -> void:
	var path := "res://assets/environment/names/" + art_name + ".png"
	if not ResourceLoader.exists(path):
		return
	var texture := load(path) as Texture2D
	var sprite := Sprite2D.new()
	sprite.texture = texture
	sprite.position = at
	sprite.scale = size / texture.get_size()
	sprite.z_index = z
	sprite.name = "Art" + art_name
	sprite.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	world.add_child(sprite)
	if art_name == "access_denied":
		_civilian_gates.append(sprite)


func _build_artwork() -> void:
	for i in 10:
		_art("district", Vector2(1000 + i * 2800, 150), Vector2(2600, 1500), -8)
	for x in [1100.0, 1800.0, 5400.0, 6900.0, 7900.0]:
		_art("scanner", Vector2(x, 330), Vector2(280, 600))
	for x in [10600.0, 13700.0, 16000.0, 18100.0, 22200.0]:
		_art("archive", Vector2(x, 280), Vector2(520, 600))
	for terminal in _terminals:
		_art("terminal", terminal.position + Vector2(0, -80), Vector2(140, 170), -1)
	for x in [25600.0, 26500.0, 27100.0]:
		_art("access_denied", Vector2(x, 330), Vector2(460, 600))
		_art("civilians", Vector2(x - 200.0, 530), Vector2(270, 180), -1)
	var sectors := ["SEC.01 // SUBTERRANEAN SERVICE DUCT", "SEC.02 // BIOMETRIC PROCESSING HALL",
		"SEC.03 // UTILITIES & ARCHIVE COOLING", "SEC.04 // CITIZEN IDENTITY ARCHIVES",
		"SEC.05 // REGISTRY CENTRAL CORE VAULT", "SEC.06 // RESTORED DISTRICT PERIMETER"]
	var sector_xs := [400.0, 4400.0, 8900.0, 12900.0, 19900.0, 24600.0]
	for s in sectors.size():
		var label := Label.new()
		label.text = sectors[s]
		label.position = Vector2(sector_xs[s], 280)
		label.modulate = Color(0, 0.94, 1.0, 0.55)
		label.add_theme_font_size_override("font_size", 14)
		world.add_child(label)
	var marker := Label.new()
	marker.text = WildfireText.get_text("NAMES_SERVICE_ACCESS", "MIRAGE / SERVICE ACCESS")
	marker.position = Vector2(3750, 340)
	world.add_child(marker)
	var status := Label.new()
	status.name = "AccessStatus"
	status.text = WildfireText.get_text("NAMES_ACCESS_DENIED", "AMBER / IDENTITY DENIED")
	status.position = Vector2(24900, 340)
	status.modulate = Color("e6a650")
	world.add_child(status)


func _exit_tree() -> void:
	if is_instance_valid(player) and player.ability_used.is_connected(_on_ability):
		player.ability_used.disconnect(_on_ability)
	if _dialogue != null:
		_dialogue.cancel()
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("set_control_prompt_visible", true)
	super._exit_tree()
