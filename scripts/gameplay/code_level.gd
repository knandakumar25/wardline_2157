class_name CodeLevel
extends Node2D
## Base class of the code-built missions: it builds the world container, player, camera, HUD,
## checkpoints, memory fragments, speech, audio and pause menu, runs recovery after a fall or
## defeat, and ends the mission through the matching epilogue and scorecard.
##
## Subclasses override the "definition" functions below and the build hooks. Mission music must
## stay a literal `res://assets/music/wardline/mission-NN.ogg` string inside [method music_path]
## so `tools/assets/music_gain.py` can read it.
##
## Note: until the final switch the player scene still carries the C# script, so this class is the
## GDScript twin only; no scene uses it yet.

## Distance in pixels from a platform top to the player's body centre.
const FEET_OFFSET := 46.0
## How far below the world a fall is allowed before recovery.
const KILL_MARGIN := 130.0

## Which epilogue overlay each campaign mission uses, and where its scorecard leads. "next" is the
## next mission number for a mission scorecard; "act2" and "campaign" are the special scorecards of
## the Act II and final missions. "defer" waits one frame before showing results.
const EPILOGUES := {
	1: {"overlay": "TokyoRemembers", "next": 2, "defer": false},
	2: {"overlay": "WildfireAftermath", "next": 3, "defer": false},
	3: {"overlay": "NeonRustAftermath", "next": 4, "defer": true},
	5: {"overlay": "NamesWithoutNumbersAftermath", "next": 6, "defer": true},
	6: {"overlay": "CyberGraveAftermath", "next": 7, "defer": true},
	7: {"overlay": "FoundryForgeAftermath", "next": "act2", "defer": true},
	8: {"overlay": "StratosDocksAftermath", "next": 9, "defer": true},
	9: {"overlay": "SpireOuterHullAftermath", "next": 10, "defer": true},
	10: {"overlay": "CyberNexusAftermath", "next": 11, "defer": true},
	11: {"overlay": "ApexBastionAftermath", "next": 12, "defer": true},
	12: {"overlay": "JudgmentDayAftermath", "next": "campaign", "defer": true},
}

## True once the mission ended.
var mission_complete := false
## Memory fragments collected so far.
var memory_fragments_found := 0
## Plain-text current objective, readable by tests.
var current_objective := ""
## The mission speech queue.
var speech: MissionSpeechQueue
## True while the arrival cutscene freezes the mission.
var arrival_active := false
## The player node.
var player: PalaceOperative
## The camera following the player.
var camera: Camera2D
## Container for platforms and level geometry.
var world: Node2D
## Container for actors, gates and objectives.
var actors: Node2D
## The per-level score node.
var score: LevelScoreManager

var _mission_heading: Label
var _mission_briefing: Label
var _act_heading: Label
var _skyline: SkylineBackdrop
var _backdrop: Sprite2D
var _objective_label: RichTextLabel
var _fragment_label: Label
var _dialogue_label: Label
var _dialogue_panel: Control
var _controls_label: RichTextLabel
var _prompt_label: RichTextLabel
var _prompt_panel: Control
var _touch_controls: TouchControls
var _fragments: Array[PalaceObjective] = []
var _checkpoints: Array[PalaceObjective] = []
var _checkpoint := Vector2.ZERO
var _dialogue_remaining := 0.0
var _finishing := false
var _recovering := false
var _hint_roster: OperativeRoster
var _scorecard: CyberVictoryScorecard
var _max_combo := 1
var _previous_menu_prompt_visible := true
var _using_touch := TouchVisibility.is_mobile_build()
var _arrival_state: Array = []

## True when speech must wait: not in the tree, arrival cutscene, recovery, complete, paused or dead.
var speech_suspended: bool:
	get:
		return not is_inside_tree() or arrival_active or _recovering or mission_complete \
			or get_tree().paused or player == null or player.current_health <= 0


# ─── Level definition (override in subclasses) ──────────────────────────────

## True for the short city operations, which skip campaign progress and the scorecard.
func is_city_operation() -> bool:
	return false


## Title card text of a city operation.
func city_operation_title() -> String:
	return ""


## Called with the final score when a city operation ends.
func on_city_operation_finished(_final_score: int) -> void:
	pass


## Campaign mission number (1 to 12).
func mission_number() -> int:
	return 1


## World rectangle (x, y, width, height); the camera and fall check use it.
func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 9460, 2120)


## Where the player starts.
func start_position() -> Vector2:
	return Vector2.ZERO


## Painted backdrop path, or "" to use the procedural skyline.
func backdrop_path() -> String:
	return ""


## Colour scheme of the procedural skyline.
func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.NIGHT


## Tint multiplied into every platform.
func platform_tint() -> Color:
	return Color.WHITE


## Mission music resource; each mission returns its own literal path.
func music_path() -> String:
	return "res://assets/music/wardline/side-operation.ogg"


## Checkpoint shrines: array of {"name": String, "position": Vector2}.
func shrines() -> Array:
	return []


## Memory fragment positions.
func fragment_positions() -> Array[Vector2]:
	return []


## Builds platforms and other geometry (every mission overrides this).
func build_geometry() -> void:
	pass


## Builds objectives.
func build_objectives() -> void:
	pass


## Builds hazards.
func build_hazards() -> void:
	pass


## Spawns enemies.
func spawn_enemies() -> void:
	pass


## Runs once at the end of setup.
func on_level_ready() -> void:
	pass


## Runs every physics frame while the mission is live.
func update_mission() -> void:
	pass


## Runs when recovery begins (cancel transient combat here).
func on_recovery_starting() -> void:
	pass


## Runs when recovery finished.
func on_recovery_completed() -> void:
	pass


## Whether a shrine may be lit now.
func can_activate_checkpoint(_shrine: PalaceObjective) -> bool:
	return true


## The objective text for the HUD (may carry button-image markers).
func compute_objective() -> String:
	return "Reach the end of the mission"


## The opening subtitle line.
func intro_line() -> String:
	return ""


## Lets a mission replace the title card title.
func title_card_title(narrative_title: String) -> String:
	return narrative_title


## Lets a mission replace the title card objective.
func title_card_objective(narrative_objective: String) -> String:
	return narrative_objective


## Text shown on completion.
func completion_line() -> String:
	return "MISSION COMPLETE"


## The log text for the nth memory fragment.
func fragment_log(found: int) -> String:
	match found:
		1: return "ARCHIVE LOG: Every district kept a memory of its own."
		2: return "ARCHIVE LOG: The resistance began as neighbours sharing stories."
	return "ARCHIVE LOG: Nothing erased is ever truly gone."


# ─── Public state ───────────────────────────────────────────────────────────

## Total fragments in this mission.
func fragment_total() -> int:
	return _fragments.size()


## The last lit checkpoint position.
func checkpoint_position() -> Vector2:
	return _checkpoint


## The binding text for an action in the current input style.
func context_binding(action: String) -> String:
	if _using_touch:
		return WildfireText.get_text("WF_TOUCH_" + action.to_upper(), "Ability" if action == "karate" else action)
	return WildfireText.binding(action, _using_pad())


## Like [method context_binding] but with controller button images when on a pad.
func context_glyph(action: String) -> String:
	if _using_touch or not _using_pad():
		return context_binding(action)
	var service := _prompts()
	if service != null and service.has_method("marked_binding"):
		return service.call("marked_binding", action, true)
	if service != null and service.has_method("MarkedBinding"):
		return service.call("MarkedBinding", action, true)
	return context_binding(action)


## The live prompt service (still a C# autoload until the final switch), or null.
func _prompts() -> Node:
	return get_node_or_null("/root/InputPromptService")


## True when the last input came from a controller.
func _using_pad() -> bool:
	var service := _prompts()
	if service == null:
		return false
	return service.get("IsGamepad") == true or service.get("is_gamepad") == true


# ─── Lifecycle ──────────────────────────────────────────────────────────────

## Re-reads translated texts when the language changes.
func _notification(what: int) -> void:
	if what != NOTIFICATION_TRANSLATION_CHANGED or not is_inside_tree() or _controls_label == null:
		return
	_refresh_controls_hint()
	_update_fragment_label()
	var number := mission_number()
	if is_instance_valid(_mission_heading):
		var entry := LevelCatalog.get_entry(number)
		var title := WildfireText.english_uppercase(WildfireText.get_text("MISSION_%02d_TITLE" % number, entry["title"]))
		_mission_heading.text = WildfireText.format_named("MISSION_HEADING", "MISSION {number}: {title}", {"number": number, "title": title})
	if is_instance_valid(_mission_briefing):
		_mission_briefing.text = WildfireText.get_text("MISSION_%02d_BRIEFING" % number, _mission_briefing.text)
	if is_instance_valid(_act_heading):
		_act_heading.text = WildfireText.get_text("CAMPAIGN_ACT_I_TITLE" if number == 1 else "CAMPAIGN_ACT_II_TITLE", "ACT I" if number == 1 else "ACT II // THE UNREGISTERED")


## Builds the whole mission.
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		var prompt: Variant = global_node.get("_prompt_label")
		_previous_menu_prompt_visible = (prompt as CanvasItem).is_visible_in_tree() if prompt is CanvasItem else true
		global_node.call("set_control_prompt_visible", false)
		global_node.set("reached_finish", false)
	get_tree().paused = false
	if global_node != null:
		global_node.call("stop_menu_music")
	# The squad is rebuilt from campaign progress however this mission was reached; city
	# operations keep the squad the player brought, so resetting it would rewind campaign state.
	if not is_city_operation():
		CampaignProgress.prepare_mission(mission_number(), str(global_node.get("selected_character")) if global_node != null else "")
	_checkpoint = start_position()
	var environment := WorldEnvironment.new()
	environment.environment = load("res://assets/themes/cyber_glow.tres")
	add_child(environment)
	build_backdrop()
	world = Node2D.new()
	world.name = "PalaceGeometry"
	world.process_mode = Node.PROCESS_MODE_PAUSABLE
	add_child(world)
	actors = Node2D.new()
	actors.name = "Actors"
	actors.process_mode = Node.PROCESS_MODE_PAUSABLE
	add_child(actors)
	build_geometry()
	_add_ceiling()
	_build_player()
	score = LevelScoreManager.new()
	score.name = "GameManager"
	add_child(score)
	var combat_hud: CanvasLayer = (load("res://scenes/gameplay/cyber_combat_hud.tscn") as PackedScene).instantiate()
	combat_hud.name = "CyberCombatHud"
	add_child(combat_hud)
	# The final mission of an act ends on the combat-grade scorecard instead of auto-advancing.
	_scorecard = (load("res://scenes/ui/cyber_victory_scorecard.tscn") as PackedScene).instantiate()
	_scorecard.name = "CyberVictoryScorecard"
	add_child(_scorecard)
	player.combo_changed.connect(func(combo: int) -> void: _max_combo = maxi(_max_combo, combo))
	build_objectives()
	_build_shrines()
	_build_fragments()
	build_hazards()
	spawn_enemies()
	build_petals()
	_build_user_interface()
	var service := _prompts()
	if service != null:
		CyberShogun._call_either(service, "set_context", ["platformer", "left", "right", "jump", "attack", "karate", "dash", "escape"])
	InputPromptBinding.track(self, _refresh_controls_hint)
	_build_audio_and_pause()
	speech = MissionSpeechQueue.new()
	speech.name = "MissionSpeechQueue"
	speech.mission = self
	add_child(speech)
	if not is_city_operation():
		play_story_cue("m%02d.intro" % mission_number())
	show_speech_subtitle(intro_line(), 11.0)
	on_level_ready()
	print("%s: mission %d ready for %s" % [get_script().get_global_name(), mission_number(), player.active_profile.display_name])


## Backdrop parallax and the dialogue timer.
func _process(delta: float) -> void:
	update_backdrop()
	if mission_complete or get_tree().paused:
		return
	_dialogue_remaining = maxf(0.0, _dialogue_remaining - delta)
	_dialogue_panel.visible = _dialogue_remaining > 0.0


## Per-frame mission rules while the player is alive.
func _physics_process(_delta: float) -> void:
	if get_tree().paused or mission_complete or player == null or _recovering or player.current_health <= 0:
		return
	_update_shrines()
	collect_fragments()
	update_mission()
	# compute_objective may carry button-image markers; current_objective stays plain text for readers and tests.
	var objective := tr(compute_objective())
	current_objective = InputGlyphText.to_plain(objective)
	InputGlyphText.set_label(_objective_label, WildfireText.format_named("HUD_OBJECTIVE", "OBJECTIVE / {objective}", {"objective": objective}))
	if player.global_position.y > world_bounds().end.y + KILL_MARGIN:
		_recover_from_fall()


## Tracks which input style was used last so hints show the right controls.
func _input(event: InputEvent) -> void:
	var service := _prompts()
	if service != null:
		CyberShogun._call_either(service, "observe_input", [event])
	if _controls_label == null:
		return
	if event is InputEventScreenTouch:
		_using_touch = true
		_refresh_controls_hint()
	elif InputPromptBinding.deliberate_non_touch(event):
		_using_touch = false
		_refresh_controls_hint()


## Refreshes the controls hint when a new operative joins.
func _on_operative_unlocked(_operative_name: String) -> void:
	_refresh_controls_hint()


## Restores the menu prompt and unpauses.
func _exit_tree() -> void:
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("set_control_prompt_visible", _previous_menu_prompt_visible)
	if speech != null:
		speech.cancel()
	if _hint_roster != null and _hint_roster.operative_unlocked.is_connected(_on_operative_unlocked):
		_hint_roster.operative_unlocked.disconnect(_on_operative_unlocked)
	if get_tree() != null:
		get_tree().paused = false


# ─── Arrival presentation ───────────────────────────────────────────────────

## Freezes the whole mission under an arrival overlay (the Concrete Wildfire intro by default).
func begin_arrival_presentation(intro: CanvasLayer = null) -> void:
	if intro == null:
		intro = _make_overlay("ConcreteWildfireIntro")
	if arrival_active or not is_inside_tree():
		intro.free()
		return
	arrival_active = true
	# Capture the WHOLE tree first: disabling a parent pauses descendant audio automatically,
	# which would otherwise contaminate the saved pause flags.
	_capture_arrival_state(self)
	for state in _arrival_state:
		var node: Node = state["node"]
		node.process_mode = Node.PROCESS_MODE_DISABLED
		if node is CanvasLayer:
			node.visible = false
		if node is AudioStreamPlayer or node is AudioStreamPlayer2D:
			node.stream_paused = true
	_connect_finished(intro, _restore_arrival_state)
	# Removing just the overlay must also unfreeze the retained mission.
	intro.tree_exiting.connect(func() -> void:
		# The owner may be freed along with the overlay; never touch a disposed HUD on teardown.
		(func() -> void:
			if is_instance_valid(self) and is_inside_tree():
				_restore_arrival_state()).call_deferred())
	add_child(intro)


## Records every node's process mode, CanvasLayer visibility and audio pause flag.
func _capture_arrival_state(node: Node) -> void:
	var visible_before: Variant = node.visible if node is CanvasLayer else null
	var paused_before: Variant = node.stream_paused if (node is AudioStreamPlayer or node is AudioStreamPlayer2D) else null
	_arrival_state.append({"node": node, "mode": node.process_mode, "visible": visible_before, "paused": paused_before})
	for child in node.get_children():
		_capture_arrival_state(child)


## Puts every node back as it was and shows the intro line.
func _restore_arrival_state() -> void:
	if not arrival_active or not is_inside_tree():
		return
	arrival_active = false
	for state in _arrival_state:
		if is_instance_valid(state["node"]):
			state["node"].process_mode = state["mode"]
	# Audio pause flags are restored after the mode notifications have settled.
	for state in _arrival_state:
		var node: Node = state["node"]
		if not is_instance_valid(node):
			continue
		if node is CanvasLayer and state["visible"] != null:
			node.visible = state["visible"]
		if (node is AudioStreamPlayer or node is AudioStreamPlayer2D) and state["paused"] != null:
			node.stream_paused = state["paused"]
	_arrival_state.clear()
	show_speech_subtitle(intro_line(), 11.0)


## Makes a cutscene overlay by class name: the GDScript twin when it exists, else the C# class.
func _make_overlay(pascal_name: String) -> CanvasLayer:
	var gd_path := "res://scripts/ui/%s.gd" % pascal_name.to_snake_case()
	var cs_path := "res://scripts/ui/%s.cs" % pascal_name
	var script: Script = load(gd_path) if ResourceLoader.exists(gd_path) else load(cs_path)
	var layer: CanvasLayer = script.new()
	layer.name = pascal_name
	layer.layer = 40
	return layer


## Connects the overlay's finished signal, whichever spelling its script uses.
func _connect_finished(overlay: Object, callback: Callable) -> void:
	if overlay.has_signal("finished"):
		overlay.connect("finished", callback)
	else:
		overlay.connect("Finished", callback)


# ─── World construction helpers ─────────────────────────────────────────────

## Adds a platform to the geometry container.
func add_platform(x: float, top: float, width: float, height: float, surface: PalacePlatform.Surface = PalacePlatform.Surface.STONE, one_way: bool = false, platform_name: String = "") -> PalacePlatform:
	var platform := PalacePlatform.new()
	platform.position = Vector2(x, top)
	platform.size = Vector2(width, height)
	platform.surface = surface
	platform.one_way = one_way
	platform.modulate = platform_tint()
	if platform_name != "":
		platform.name = platform_name
	world.add_child(platform)
	return platform


## An invisible ceiling keeps the player inside the world.
func _add_ceiling() -> void:
	var bounds := world_bounds()
	var ceiling := add_platform(bounds.position.x - 200, bounds.position.y - 40, bounds.size.x + 400, 40, PalacePlatform.Surface.WALL, false, "WorldCeiling")
	ceiling.visible = false


## Height from a feet position up to the world's top edge.
func full_height_from(feet_y: float) -> float:
	return feet_y - world_bounds().position.y


## Adds a moving platform.
func add_mover(mover_name: String, at: Vector2, travel: Vector2, period: float) -> PalaceMovingPlatform:
	var mover := PalaceMovingPlatform.new()
	mover.name = mover_name
	mover.position = at
	mover.travel = travel
	mover.period = period
	world.add_child(mover)
	return mover


## Adds an ability gate; a [param gate_size] of Vector2.ZERO keeps the gate's default size.
func add_gate(gate_name: String, kind: AbilityGate.Kind, at: Vector2, gate_size: Vector2 = Vector2.ZERO) -> AbilityGate:
	var gate := AbilityGate.new()
	gate.name = gate_name
	gate.kind = kind
	gate.position = at
	if gate_size != Vector2.ZERO:
		gate.size = gate_size
	actors.add_child(gate)
	return gate


## Adds an always-on laser field hanging from [param top_position].
func add_laser_field(top_position: Vector2, length: float, damage: float = 999.0) -> CyberLaserGrid2D:
	var laser: CyberLaserGrid2D = (load("res://scenes/gameplay/cyber_laser_grid_2d.tscn") as PackedScene).instantiate()
	laser.position = top_position
	laser.beam_length = length
	laser.always_active = true
	laser.damage = damage
	actors.add_child(laser)
	return laser


## Adds a sentry that scores a point when defeated.
func add_sentry(sentry_name: String, at: Vector2, health: float) -> PalaceSentry:
	var sentry := PalaceSentry.new()
	sentry.name = sentry_name
	sentry.position = at
	sentry.max_health = health
	sentry.target = player
	sentry.defeated.connect(func() -> void: score.add_point())
	actors.add_child(sentry)
	return sentry


# ─── Backdrop ───────────────────────────────────────────────────────────────

## Builds the painted backdrop, or the procedural skyline when no painting exists yet.
func build_backdrop() -> void:
	var layer := CanvasLayer.new()
	layer.name = "BackdropLayer"
	layer.layer = -10
	add_child(layer)
	var path := backdrop_path()
	# A declared but missing backdrop (art awaiting regeneration) is skipped like an empty path.
	if path != "" and ResourceLoader.exists(path):
		_backdrop = Sprite2D.new()
		_backdrop.name = "PalaceGardenBackdrop"
		_backdrop.texture = load(path)
		# The painting is 2149x732; ~1700 px tall keeps it covering a full screen after parallax shifts.
		_backdrop.scale = Vector2.ONE * 2.35
		# Dimmed so bright lanterns and platform rims stay readable on top.
		_backdrop.modulate = Color(0.78, 0.8, 0.95)
		# Pixel art: nearest keeps its blocks crisp at this non-integer scale.
		_backdrop.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		layer.add_child(_backdrop)
		_backdrop.position = Vector2(960, 540)
	else:
		_skyline = SkylineBackdrop.new()
		_skyline.name = "SkylineBackdrop"
		_skyline.palette = skyline_palette()
		layer.add_child(_skyline)


## Moves the backdrop with the camera.
func update_backdrop() -> void:
	if camera == null:
		return
	var viewport := get_viewport().get_visible_rect().size
	var center := camera.get_screen_center_position()
	if _skyline != null:
		_skyline.camera_center = center
		_skyline.view_size = viewport
		return
	if _backdrop == null or _backdrop.texture == null:
		return
	# Grow the image on ultra-wide or tall windows so it always covers the viewport with room to scroll.
	var texture := _backdrop.texture.get_size()
	var factor := maxf(2.35, maxf(viewport.y * 1.25 / texture.y, viewport.x * 1.2 / texture.x))
	_backdrop.scale = Vector2.ONE * factor
	var half := texture * factor * 0.5
	var x := viewport.x * 0.5 - (center.x - viewport.x * 0.5) * 0.17
	var y := viewport.y * 0.5 - (center.y + 250.0) * 0.1 + 60.0
	# The image must always span the whole viewport: its edges can't move inside the screen edges.
	x = _clamp_span(x, viewport.x - half.x, half.x)
	y = _clamp_span(y, viewport.y - half.y, half.y)
	_backdrop.position = Vector2(x, y)


## Clamps between two bounds given in either order.
static func _clamp_span(value: float, a: float, b: float) -> float:
	return clampf(value, minf(a, b), maxf(a, b))


# ─── Player, shrines, fragments, atmosphere ─────────────────────────────────

## Instantiates the player and a camera that follows them.
func _build_player() -> void:
	player = (load("res://scenes/gameplay/palace_operative.tscn") as PackedScene).instantiate()
	# The combat HUD finds the player by this exact node name.
	player.name = "CyberShogun"
	player.position = start_position()
	player.player_defeated.connect(_on_player_defeated)
	actors.add_child(player)
	var bounds := world_bounds()
	camera = Camera2D.new()
	camera.name = "Camera2D"
	camera.limit_left = bounds.position.x
	camera.limit_right = bounds.end.x
	camera.limit_top = bounds.position.y
	camera.limit_bottom = bounds.end.y
	camera.position_smoothing_enabled = true
	camera.position_smoothing_speed = 7.0
	# Look slightly above the player so landing spots below stay visible.
	camera.offset = Vector2(0.0, -80.0)
	camera.zoom = Vector2.ONE * 0.95
	# The player is scaled 1.35x; compensate so the camera behaves as if on an unscaled parent.
	camera.scale = Vector2.ONE / player.scale.x
	player.add_child(camera)
	camera.make_current()


## Creates the checkpoint shrines.
func _build_shrines() -> void:
	for shrine_def: Dictionary in shrines():
		var shrine := PalaceObjective.new()
		shrine.name = shrine_def["name"]
		shrine.kind = "Checkpoint"
		shrine.position = shrine_def["position"]
		_checkpoints.append(shrine)
		actors.add_child(shrine)


## Creates the memory fragments.
func _build_fragments() -> void:
	for point in fragment_positions():
		var fragment := PalaceObjective.new()
		fragment.name = "MemoryFragment"
		fragment.kind = "Fragment"
		fragment.position = point
		_fragments.append(fragment)
		actors.add_child(fragment)


## Falling petals follow the camera.
func build_petals() -> void:
	var petals := CPUParticles2D.new()
	petals.name = "Petals"
	petals.position = Vector2(0, -620)
	petals.amount = 70
	petals.lifetime = 9.0
	petals.preprocess = 9.0
	petals.emission_shape = CPUParticles2D.EMISSION_SHAPE_RECTANGLE
	petals.emission_rect_extents = Vector2(1300, 10)
	petals.gravity = Vector2(-45, 70)
	petals.initial_velocity_min = 10.0
	petals.initial_velocity_max = 40.0
	petals.direction = Vector2(-1, 1)
	petals.spread = 30.0
	petals.color = Color(0.95, 0.6, 0.78, 0.8)
	petals.scale_amount_min = 1.8
	petals.scale_amount_max = 3.5
	petals.z_index = 20
	camera.add_child(petals)


## Lights a shrine the player stands next to and makes it the recovery point.
func _update_shrines() -> void:
	for shrine in _checkpoints:
		if shrine.activated or not can_activate_checkpoint(shrine):
			continue
		var offset := player.global_position - shrine.global_position
		if absf(offset.x) > 90.0 or offset.y > 20.0 or offset.y < -220.0:
			continue
		shrine.activate()
		_checkpoint = shrine.global_position + Vector2(0.0, -FEET_OFFSET - 4.0)
		show_dialogue("AXIOM-7: Recovery point synchronized. You will return here if you fall.", 5.0)


## Collects fragments the player touches.
func collect_fragments() -> void:
	for fragment in _fragments:
		if fragment.collected or player.global_position.distance_to(fragment.global_position + Vector2(0, -40)) > 80.0:
			continue
		fragment.set_collected()
		memory_fragments_found += 1
		score.points += 25
		play_story_cue("m%02d.fragment%d" % [mission_number(), memory_fragments_found])
		show_dialogue(fragment_log(memory_fragments_found), 8.0)
		_update_fragment_label()


# ─── Defeat and recovery ────────────────────────────────────────────────────

## Sends the player back to the checkpoint after a fall.
func _recover_from_fall() -> void:
	if _recovering:
		return
	_recovering = true
	if speech != null:
		speech.cancel()
	on_recovery_starting()
	player.reset_at_checkpoint(_checkpoint)
	# reset_at_checkpoint heals fully, so the penalty comes afterwards; it is too small to defeat anyone.
	player.take_damage(15.0)
	show_dialogue("You fell into the chasm. AXIOM-7 rerouted you to the last recovery point.", 4.0)
	_recovering = false
	on_recovery_completed()


## Starts recovery after the player is defeated.
func _on_player_defeated() -> void:
	if _recovering or mission_complete:
		return
	_recovering = true
	if speech != null:
		speech.cancel()
	on_recovery_starting()
	_respawn_after_delay()


## Waits briefly, then restores the player at the checkpoint.
func _respawn_after_delay() -> void:
	await get_tree().create_timer(0.9).timeout
	if not is_instance_valid(self) or not is_inside_tree() or player == null or not is_instance_valid(player) or mission_complete:
		return
	player.reset_at_checkpoint(_checkpoint)
	_recovering = false
	on_recovery_completed()
	show_dialogue("Systems restored at the last recovery point.", 4.0)


## Ends the mission: snapshots the result, freezes the scene (kept for Replay) and plays the
## epilogue, then shows the scorecard. City operations return before any campaign progress.
func complete_mission() -> void:
	if _finishing:
		return
	_finishing = true
	mission_complete = true
	if speech != null:
		speech.cancel()
	player.stop_movement()
	current_objective = "Mission complete"
	InputGlyphText.set_label(_objective_label, completion_line())
	_dialogue_panel.visible = true
	# Snapshot before any cinematic or asynchronous work: results describe the extraction instant.
	var final_score := score.points
	var peak_combo := _max_combo
	if is_city_operation():
		on_city_operation_finished(final_score)
		return
	var operative := "%s // %s" % [player.active_profile.civilian_name, player.active_profile.display_name]
	if _scorecard != null:
		_scorecard.configure_completion(mission_number(), final_score, _new_run_token(), _session_id())
	# Disable this whole mission, including pause input and physics. Overlays explicitly run Always.
	process_mode = Node.PROCESS_MODE_DISABLED
	for child in get_children():
		if child != _scorecard:
			_freeze_for_epilogue(child)
	var number := mission_number()
	if not EPILOGUES.has(number):
		if number == 4:
			_scorecard.show_act_scorecard(final_score, peak_combo, operative)
		else:
			_scorecard.show_scorecard(final_score, peak_combo, operative)
		return
	var entry: Dictionary = EPILOGUES[number]
	var overlay := _make_overlay(entry["overlay"])
	var show_results := func() -> void:
		if _scorecard == null:
			return
		match entry["next"]:
			"act2": _scorecard.show_act_ii_scorecard(final_score, peak_combo, operative)
			"campaign": _scorecard.show_campaign_complete_scorecard(final_score, peak_combo, operative)
			_: _scorecard.show_mission_scorecard(final_score, peak_combo, operative, entry["next"])
	_connect_finished(overlay, (func() -> void: _defer_results(show_results)) if entry["defer"] else show_results)
	# Extraction can run inside physics dispatch, so tree mutation is deferred.
	(func() -> void:
		if is_inside_tree():
			add_child(overlay)
		else:
			overlay.free()).call_deferred()


## A fresh unique id for this run, so a scorecard cannot be submitted twice.
static func _new_run_token() -> String:
	return "%d-%d" % [Time.get_ticks_usec(), randi()]


## The current session id, or -1 when there is no session.
func _session_id() -> int:
	var session := get_node_or_null("/root/SessionManager")
	if session != null:
		var id: Variant = session.get("current_session_id")
		if id == null:
			id = session.get("CurrentSessionId")
		if id != null:
			return int(id)
	return -1


## Runs [param show] on the next idle frame if the mission and scorecard are still alive.
func _defer_results(show: Callable) -> void:
	(func() -> void:
		if is_instance_valid(self) and is_inside_tree() and not is_queued_for_deletion() \
				and is_instance_valid(_scorecard) and _scorecard.is_inside_tree():
			show.call()).call_deferred()


## Stops every process and sound under [param node] so the epilogue plays over a still scene.
static func _freeze_for_epilogue(node: Node) -> void:
	node.process_mode = Node.PROCESS_MODE_DISABLED
	if node is AudioStreamPlayer or node is AudioStreamPlayer2D:
		node.stop()
	if node is CanvasLayer:
		node.visible = false
	for child in node.get_children():
		_freeze_for_epilogue(child)


# ─── User interface ─────────────────────────────────────────────────────────

## Builds the HUD: objective, fragments, controls hint, squad strip, touch controls, subtitles,
## title card and the prompt panel.
func _build_user_interface() -> void:
	var hud := CanvasLayer.new()
	hud.name = "MissionHUD"
	hud.layer = 5
	add_child(hud)
	var root := Control.new()
	root.name = "HUDRoot"
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	hud.add_child(root)
	# Sits below the combat HUD's points counter (top-right) so the two never overlap.
	var objective_panel := _new_panel(Vector2(-430, 84), Vector2(410, 84), Vector2(1, 0))
	root.add_child(objective_panel)
	var box := VBoxContainer.new()
	objective_panel.add_child(box)
	_objective_label = _new_rich_label(15, Color("#77efff"))
	box.add_child(_objective_label)
	_fragment_label = _new_label("", 13, Color("#ffcf8a"))
	box.add_child(_fragment_label)
	_update_fragment_label()
	_controls_label = _new_rich_label(14, Color.WHITE)
	_controls_label.add_theme_color_override("font_outline_color", Color.BLACK)
	_controls_label.add_theme_constant_override("outline_size", 4)
	_controls_label.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	_controls_label.offset_left = 20
	# Keep wrapped alternatives above both the subtitle panel and the squad row.
	_controls_label.offset_top = -200
	_controls_label.offset_right = -20
	_controls_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_controls_label.offset_bottom = -128
	root.add_child(_controls_label)
	_refresh_controls_hint()
	# Squad strip: who is unlocked/active; number keys and Tab swap between unlocked operatives.
	var squad := SquadStrip.new()
	squad.name = "SquadStrip"
	squad.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_RIGHT)
	squad.offset_left = -800 if mission_number() == 5 else -620
	squad.offset_top = -34
	squad.offset_right = -20
	squad.offset_bottom = -8
	root.add_child(squad)
	squad.bind(player)
	_touch_controls = TouchControls.create(TouchLayout.platformer())
	add_child(_touch_controls)
	_touch_controls.set_button_visible("squad_next", OperativeRoster.current().unlocked().size() > 1)
	_touch_controls.shown_changed.connect(_on_touch_controls_shown)
	_on_touch_controls_shown(_touch_controls.is_shown())
	_hint_roster = OperativeRoster.current()
	_hint_roster.operative_unlocked.connect(_on_operative_unlocked)
	_dialogue_panel = _new_panel(Vector2(-430, -116), Vector2(860, 80), Vector2(0.5, 1))
	root.add_child(_dialogue_panel)
	_dialogue_label = _new_label("", 14, Color("#ffe9c9"))
	_dialogue_panel.add_child(_dialogue_label)
	_dialogue_panel.visible = false
	_build_title_card(root)
	# Prompt: a persistent top-centre hint used by ability lessons; hidden until a lesson shows it.
	_prompt_panel = _new_panel(Vector2(-300, 90), Vector2(600, 64), Vector2(0.5, 0))
	root.add_child(_prompt_panel)
	_prompt_label = _new_rich_label(16, Color("#ffffff"))
	_prompt_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_prompt_panel.add_child(_prompt_label)
	_prompt_panel.visible = false


## Builds the fading mission title card (or the plain operation title for city operations).
func _build_title_card(root: Control) -> void:
	if is_city_operation():
		# No numbered heading: those fields stay null so a language change can't look up a campaign entry.
		var operation_card := _new_label(WildfireText.english_uppercase(tr(city_operation_title())), 34, Color("#77efff"))
		operation_card.name = "TitleCard"
		operation_card.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		operation_card.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
		operation_card.offset_left = -560
		operation_card.offset_right = 560
		operation_card.offset_top = -120
		operation_card.offset_bottom = 40
		root.add_child(operation_card)
		var fade := operation_card.create_tween()
		fade.tween_interval(3.2)
		fade.tween_property(operation_card, "modulate:a", 0.0, 1.2)
		fade.tween_callback(operation_card.queue_free)
		return
	var number := mission_number()
	var entry := LevelCatalog.get_entry(number)
	var narrative := get_node_or_null("/root/NarrativeManager")
	var title := str(narrative.call("get_level_title", entry["narrative_key"])) if narrative != null else ""
	var objective := str(narrative.call("get_level_objective", entry["narrative_key"])) if narrative != null else ""
	objective = title_card_objective(objective)
	if title.is_empty():
		title = entry["title"]
	title = WildfireText.english_uppercase(WildfireText.get_text("MISSION_%02d_TITLE" % number, title_card_title(title)))
	objective = WildfireText.get_text("MISSION_%02d_BRIEFING" % number, objective)
	var card := VBoxContainer.new()
	card.name = "TitleCard"
	card.mouse_filter = Control.MOUSE_FILTER_IGNORE
	card.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	card.offset_left = -560
	card.offset_right = 560
	card.offset_top = -120
	card.offset_bottom = 40
	if number == 1 or number == 5:
		# Missing translations return the key; keep the opening readable in every locale.
		var act_key := "CAMPAIGN_ACT_I_TITLE" if number == 1 else "CAMPAIGN_ACT_II_TITLE"
		var fallback := "ACT I" if number == 1 else "ACT II // THE UNREGISTERED"
		var act_title := tr(act_key)
		var act_heading := _new_label(fallback if act_title == act_key else act_title, 24, Color("#e4b777") if number == 5 else Color("#77efff"))
		act_heading.name = "ActHeading"
		_act_heading = act_heading
		act_heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		card.add_child(act_heading)
	var heading := _new_label(WildfireText.format_named("MISSION_HEADING", "MISSION {number}: {title}", {"number": number, "title": title}), 34, Color("#77efff"))
	heading.name = "MissionHeading"
	_mission_heading = heading
	heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	card.add_child(heading)
	if not objective.is_empty():
		var sub := _new_label(objective, 16, Color("#ffe9c9"))
		_mission_briefing = sub
		sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		card.add_child(sub)
	root.add_child(card)
	# Hold briefly, then fade; the tween belongs to the card so it dies with the scene.
	var tween := card.create_tween()
	tween.tween_interval(3.2)
	tween.tween_property(card, "modulate:a", 0.0, 1.2)
	tween.tween_callback(card.queue_free)


## Updates the "memory fragments x / y" counter (hidden when the mission has none).
func _update_fragment_label() -> void:
	if _fragment_label == null:
		return
	_fragment_label.text = "" if _fragments.is_empty() else WildfireText.format_named("HUD_FRAGMENTS", "MEMORY FRAGMENTS {found} / {total}", {"found": memory_fragments_found, "total": fragment_total()})


## Rebuilds the controls hint line for the current input device.
func _refresh_controls_hint() -> void:
	if _controls_label == null:
		return
	var can_swap := OperativeRoster.current().unlocked().size() > 1
	if _touch_controls != null:
		_touch_controls.set_button_visible("squad_next", can_swap)
	if _using_touch:
		InputGlyphText.set_label(_controls_label, WildfireText.get_text("WF_TOUCH_CONTROLS", "Use the touch controls to move, jump, attack and use abilities."))
		return
	var parts: Array[String] = [
		InputPromptBinding.marked("left", "Left"), InputPromptBinding.marked("right", "Right"),
		InputPromptBinding.marked("jump", "Jump"), InputPromptBinding.marked("attack", "Attack"),
		InputPromptBinding.marked("karate", "Ability"), InputPromptBinding.marked("dash", "Dash"),
		InputPromptBinding.marked("escape", "Pause")]
	var text := "  |  ".join(parts)
	if can_swap:
		text += "  |  " + InputPromptBinding.marked("squad_next", "Next operative") + "  |  " + InputPromptBinding.marked("squad_previous", "Previous operative")
	InputGlyphText.set_label(_controls_label, text)


## Adds the mission music on the Music bus at its measured gain, and the pause menu.
func _build_audio_and_pause() -> void:
	# Music sits about 9 LU under speech: the track's measured gain from assets/audio/music_gain.json.
	var music := AudioStreamPlayer.new()
	music.name = "AudioStreamPlayer"
	music.stream = load(music_path())
	music.bus = MusicGain.BUS
	music.volume_db = MusicGain.gain_db(music_path())
	music.autoplay = true
	add_child(music)
	# Lets the shared duck table lower this player behind pause and voiced lines.
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("register_score_player", music, MusicGain.gain_db(music_path()))
	var pause_layer := CanvasLayer.new()
	pause_layer.name = "CanvasLayer"
	add_child(pause_layer)
	pause_layer.add_child((load("res://scenes/gameplay/pause_menu.tscn") as PackedScene).instantiate())


## Shows a line: spoken catalogue lines go to the speech queue; others show as a subtitle unless
## speech is busy.
func show_dialogue(text: String, seconds: float) -> void:
	var cue := EnglishSpeechCatalog.find(text)
	if cue != null and speech != null:
		speech.enqueue(cue.id)
		return
	if speech != null and speech.busy():
		return
	show_speech_subtitle(text, seconds)


## Queues a story cue (m01.intro, m03.fragment1 and so on).
func play_story_cue(id: String) -> void:
	if speech != null:
		speech.enqueue(id)


## Shows the subtitle panel for [param seconds]; empty text is ignored.
func show_speech_subtitle(text: String, seconds: float) -> void:
	if text.is_empty():
		return
	_dialogue_label.text = text
	_dialogue_remaining = seconds
	_dialogue_panel.visible = true


## Shows the top-centre prompt (may carry button-image markers).
func show_prompt(text: String) -> void:
	InputGlyphText.set_label(_prompt_label, text)
	_prompt_panel.visible = true


## Hides the top-centre prompt.
func hide_prompt() -> void:
	_prompt_panel.visible = false


## The visible prompt as plain text, or "".
func prompt_text() -> String:
	return InputGlyphText.plain(_prompt_label) if _prompt_panel != null and _prompt_panel.visible else ""


## The controls hint as plain text.
func controls_hint_text() -> String:
	return InputGlyphText.plain(_controls_label)


## Shows or hides the touch controls and shifts the hint line out of their way.
func _on_touch_controls_shown(shown: bool) -> void:
	if _controls_label == null:
		return
	if shown:
		_using_touch = true
	_controls_label.anchor_left = 0.34 if shown else 0.0
	_controls_label.anchor_right = 0.76 if shown else 1.0
	_controls_label.offset_left = 0.0 if shown else 20.0
	_controls_label.offset_right = 0.0 if shown else -20.0
	_refresh_controls_hint()


## The touch controls node, or null.
func touch_controls_node() -> TouchControls:
	return _touch_controls


## A rich label using the HUD font.
static func _new_rich_label(font_size: int, color: Color) -> RichTextLabel:
	return InputGlyphText.create_label(font_size, color, load("res://assets/fonts/Orbitron-VariableFont.ttf"))


## The standard dark HUD panel with a cyan border.
static func _new_panel(offset: Vector2, panel_size: Vector2, anchor: Vector2) -> PanelContainer:
	var panel := PanelContainer.new()
	panel.position = offset
	panel.size = panel_size
	panel.anchor_left = anchor.x
	panel.anchor_right = anchor.x
	panel.anchor_top = anchor.y
	panel.anchor_bottom = anchor.y
	panel.offset_left = offset.x
	panel.offset_top = offset.y
	panel.offset_right = offset.x + panel_size.x
	panel.offset_bottom = offset.y + panel_size.y
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.015, 0.025, 0.06, 0.88)
	style.border_color = Color(0.1, 0.84, 1.0, 0.92)
	style.shadow_color = Color(0.1, 0.84, 1.0, 0.22)
	style.shadow_size = 6
	style.content_margin_left = 14
	style.content_margin_top = 10
	style.content_margin_right = 14
	style.content_margin_bottom = 10
	style.set_border_width_all(2)
	style.set_corner_radius_all(10)
	panel.add_theme_stylebox_override("panel", style)
	return panel


## A wrapping HUD label in the Orbitron font.
static func _new_label(text: String, font_size: int, color: Color) -> Label:
	var label := Label.new()
	label.text = text
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label.add_theme_font_size_override("font_size", font_size)
	label.add_theme_color_override("font_color", color)
	var font := load("res://assets/fonts/Orbitron-VariableFont.ttf") as FontFile
	if font != null:
		label.add_theme_font_override("font", font)
	return label
